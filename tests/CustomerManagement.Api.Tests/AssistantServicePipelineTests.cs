using CustomerManagement.Api.Assistant;
using CustomerManagement.Api.DTOs;
using CustomerManagement.Api.Extensions;
using CustomerManagement.Api.Services;
using CustomerManagement.Api.Services.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Moq;

namespace CustomerManagement.Api.Tests
{
    /// <summary>
    /// T026: end to end through the REAL pipeline, with no AI and no database:
    /// AssistantService → FunctionInvokingChatClient (MEAI) → SimulatedChatClient
    /// → the real CustomerAssistantTools → a mocked ICustomerLookupService.
    /// Everything is resolved from DI exactly as in the running app (AddAiAssistant).
    /// </summary>
    public class AssistantServicePipelineTests
    {
        [Fact]
        public async Task CountQuestion_ReturnsAnsweredWithRealCount_AndRecordsTool()
        {
            // Arrange
            using var provider = BuildServices(activeCount: 12);
            using var scope = provider.CreateScope(); // one scope = one HTTP request

            var service = scope.ServiceProvider.GetRequiredService<IAssistantService>();
            var context = scope.ServiceProvider.GetRequiredService<AssistantToolContext>();

            // Act
            var result = await service.AskAsync("How many active customers do we have?", "admin", CancellationToken.None);

            // Assert
            Assert.Equal(AssistantOutcome.Answered, result.Outcome);
            Assert.Equal("There are 12 active customers.", result.Answer);
            Assert.Contains(CustomerAssistantTools.CountToolName, context.ToolsUsed);
        }

        [Theory]
        [InlineData("What's our customer count?")]
        [InlineData("count of active clients")]
        public async Task OtherCountWordings_GiveTheSameAnswer(string question)
        {
            using var provider = BuildServices(activeCount: 12);
            using var scope = provider.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService<IAssistantService>();

            var result = await service.AskAsync(question, "admin", CancellationToken.None);

            Assert.Equal("There are 12 active customers.", result.Answer);
        }

        [Fact]
        public async Task EachRequestScope_GetsItsOwnToolContext()
        {
            using var provider = BuildServices(activeCount: 3);

            using (var first = provider.CreateScope())
            {
                await first.ServiceProvider.GetRequiredService<IAssistantService>()
                    .AskAsync("How many active customers do we have?", "admin", CancellationToken.None);
            }

            using var second = provider.CreateScope();
            var secondContext = second.ServiceProvider.GetRequiredService<AssistantToolContext>();

            Assert.Empty(secondContext.ToolsUsed); // no state leaks between requests
        }

        // ---------- US2: failures, declines and the grounding fallback (T038) ----------

        [Fact]
        public async Task ErrorTrigger_ReturnsUnavailable()
        {
            var result = await AskAsync("#simulate-error");

            Assert.Equal(AssistantOutcome.Unavailable, result.Outcome);
            Assert.DoesNotContain("Simulated", result.Answer); // no internal details (FR-022)
        }

        [Fact]
        public async Task TimeoutTrigger_ReturnsUnavailable_AfterTheConfiguredTimeout()
        {
            var result = await AskAsync("#simulate-timeout", timeoutSeconds: 1);

            Assert.Equal(AssistantOutcome.Unavailable, result.Outcome);
        }

        [Fact]
        public async Task CallerCancellation_IsRethrown_NotTurnedIntoUnavailable()
        {
            using var provider = BuildServices(activeCount: 0, out _, timeoutSeconds: 30);
            using var scope = provider.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService<IAssistantService>();
            using var callerGoesAway = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                service.AskAsync("#simulate-timeout", "admin", callerGoesAway.Token));
        }

        [Fact]
        public async Task RefusalTrigger_ReturnsDeclined_WithFixedPoliteMessage()
        {
            var result = await AskAsync("#simulate-refusal");

            Assert.Equal(AssistantOutcome.Declined, result.Outcome);
            Assert.Equal("I can't help with that request.", result.Answer);
        }

        [Fact]
        public async Task UngroundedTrigger_ReturnsUnsupported_WithSafeFallback()
        {
            var result = await AskAsync("#simulate-ungrounded");

            Assert.Equal(AssistantOutcome.Unsupported, result.Outcome);
            Assert.Equal(GroundingChecker.FallbackText, result.Answer);
            Assert.DoesNotContain("987654", result.Answer);
        }

        [Fact]
        public async Task DeleteRequest_IsDeclined_AndNoLookupRuns()
        {
            using var provider = BuildServices(activeCount: 12, out var lookup);
            using var scope = provider.CreateScope();

            var result = await scope.ServiceProvider.GetRequiredService<IAssistantService>()
                .AskAsync("Delete customer 5", "admin", CancellationToken.None);

            Assert.Equal(AssistantOutcome.Declined, result.Outcome);
            Assert.DoesNotContain("[DECLINED]", result.Answer);
            lookup.VerifyNoOtherCalls(); // the tools never touched customer data
        }

        [Fact]
        public async Task WeatherQuestion_ReturnsUnsupported()
        {
            var result = await AskAsync("What's the weather today?");

            Assert.Equal(AssistantOutcome.Unsupported, result.Outcome);
            Assert.StartsWith("I can help with three things", result.Answer);
        }

        // ---------- US3: search through the real pipeline ----------

        [Fact]
        public async Task SearchWithNoResults_ReturnsNoMatch()
        {
            using var provider = BuildServices(activeCount: 12, out var lookup);
            lookup.Setup(l => l.SearchActiveByNameAsync("Zebulon", It.IsAny<CancellationToken>()))
                .ReturnsAsync(LookupResult<CustomerSearchResult>.Ok(new CustomerSearchResult("Zebulon", [], false)));
            using var scope = provider.CreateScope();

            var result = await scope.ServiceProvider.GetRequiredService<IAssistantService>()
                .AskAsync("Find customers named Zebulon", "admin", CancellationToken.None);

            Assert.Equal(AssistantOutcome.NoMatch, result.Outcome);
            Assert.Equal("No active customers match 'Zebulon'.", result.Answer);
        }

        [Fact]
        public async Task CountPlusSearch_AnswersBoth_AndPassesGrounding()
        {
            using var provider = BuildServices(activeCount: 12, out var lookup);
            lookup.Setup(l => l.SearchActiveByNameAsync("Smith", It.IsAny<CancellationToken>()))
                .ReturnsAsync(LookupResult<CustomerSearchResult>.Ok(new CustomerSearchResult("Smith",
                    [new CustomerSummaryDto { Id = 5, FirstName = "Ana", LastName = "Smith", IsActive = true }], false)));
            using var scope = provider.CreateScope();

            var result = await scope.ServiceProvider.GetRequiredService<IAssistantService>()
                .AskAsync("How many customers do we have, and find Smith", "admin", CancellationToken.None);

            Assert.Equal(AssistantOutcome.Answered, result.Outcome);
            Assert.Equal("There are 12 active customers. I found 1 active customer(s) matching 'Smith': Ana Smith (ID 5).",
                result.Answer);
        }

        // ---------- US4: lookup by ID through the real pipeline ----------

        [Fact]
        public async Task UnknownId_ReturnsNoMatch_AndPassesGrounding()
        {
            using var provider = BuildServices(activeCount: 12, out var lookup);
            lookup.Setup(l => l.GetActiveByIdAsync(999, It.IsAny<CancellationToken>()))
                .ReturnsAsync(LookupResult<CustomerSummaryDto?>.Ok(null));
            using var scope = provider.CreateScope();

            var result = await scope.ServiceProvider.GetRequiredService<IAssistantService>()
                .AskAsync("Tell me about customer 999", "admin", CancellationToken.None);

            Assert.Equal(AssistantOutcome.NoMatch, result.Outcome);
            Assert.Equal("No active customer with ID 999 was found.", result.Answer); // queried, so grounded
        }

        [Fact]
        public async Task KnownId_ReturnsAnswered()
        {
            using var provider = BuildServices(activeCount: 12, out var lookup);
            lookup.Setup(l => l.GetActiveByIdAsync(42, It.IsAny<CancellationToken>()))
                .ReturnsAsync(LookupResult<CustomerSummaryDto?>.Ok(new CustomerSummaryDto
                {
                    Id = 42, FirstName = "Maria", LastName = "Lopez", IsActive = true,
                    CreatedAt = new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc)
                }));
            using var scope = provider.CreateScope();

            var result = await scope.ServiceProvider.GetRequiredService<IAssistantService>()
                .AskAsync("Show me customer 42", "admin", CancellationToken.None);

            Assert.Equal(AssistantOutcome.Answered, result.Outcome);
            Assert.Equal("Customer 42 is Maria Lopez. They are active and were added on 2026-01-02.", result.Answer);
        }

        // ---------- Helpers ----------

        private static async Task<AssistantResult> AskAsync(string question, int timeoutSeconds = 30)
        {
            using var provider = BuildServices(activeCount: 12, out _, timeoutSeconds);
            using var scope = provider.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<IAssistantService>()
                .AskAsync(question, "admin", CancellationToken.None);
        }

        private static ServiceProvider BuildServices(int activeCount) => BuildServices(activeCount, out _);

        private static ServiceProvider BuildServices(
            int activeCount, out Mock<ICustomerLookupService> lookup, int timeoutSeconds = 30)
        {
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["AiAssistant:Provider"] = "Simulated",
                    ["AiAssistant:Model"] = "simulated-v1",
                    ["AiAssistant:MaxOutputTokens"] = "2048",
                    ["AiAssistant:MaxToolIterations"] = "3",
                    ["AiAssistant:TimeoutSeconds"] = timeoutSeconds.ToString(),
                    ["AiAssistant:MaxQuestionsPerMinute"] = "10",
                    ["AiAssistant:MaxSearchResults"] = "10"
                })
                .Build();

            lookup = new Mock<ICustomerLookupService>();
            lookup.Setup(l => l.CountActiveAsync(It.IsAny<CancellationToken>())).ReturnsAsync(activeCount);
            var lookupObject = lookup.Object;

            var services = new ServiceCollection();
            services.AddLogging();
            services.AddAiAssistant(configuration, new TestHostEnvironment());

            // Replace the real lookup service (which needs the database) with the mock.
            // The last registration wins when resolving.
            services.AddScoped(_ => lookupObject);

            return services.BuildServiceProvider(validateScopes: true);
        }

        private sealed class TestHostEnvironment : IHostEnvironment
        {
            public string EnvironmentName { get; set; } = AiAssistantExtensions.TestingEnvironment;
            public string ApplicationName { get; set; } = "CustomerManagement.Api.Tests";
            public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
            public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        }
    }
}
