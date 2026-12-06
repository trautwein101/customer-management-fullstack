using CustomerManagement.Api.Assistant;
using CustomerManagement.Api.Options;
using CustomerManagement.Api.Services;
using CustomerManagement.Api.Services.Interfaces;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using OptionsFactory = Microsoft.Extensions.Options.Options;

namespace CustomerManagement.Api.Tests
{
    /// <summary>
    /// T025: AssistantService with a MOCKED IChatClient. Captures exactly what the service sends
    /// (messages and ChatOptions) and checks how it classifies the reply. No AI, no cost.
    /// </summary>
    public class AssistantServiceTests
    {
        private const int MaxOutputTokens = 2048;

        [Fact]
        public async Task AskAsync_SendsSystemPromptAndQuestion()
        {
            var harness = new Harness("There are 12 active customers.");

            await harness.Service.AskAsync("How many active customers do we have?", "admin", CancellationToken.None);

            Assert.Collection(harness.SentMessages,
                m => { Assert.Equal(ChatRole.System, m.Role); Assert.Equal(AssistantPrompts.System, m.Text); },
                m => { Assert.Equal(ChatRole.User, m.Role); Assert.Equal("How many active customers do we have?", m.Text); });
        }

        [Fact]
        public async Task AskAsync_SendsOnlyApprovedTools_InAutoMode_WithConfiguredLimits()
        {
            var harness = new Harness("There are 12 active customers.");

            await harness.Service.AskAsync("How many active customers do we have?", "admin", CancellationToken.None);

            var options = harness.SentOptions!;
            Assert.Equal(["get_active_customer_count", "search_active_customers_by_name", "get_active_customer_by_id"],
                options.Tools!.Select(t => t.Name));
            Assert.IsType<AutoChatToolMode>(options.ToolMode);
            Assert.Equal(MaxOutputTokens, options.MaxOutputTokens);

            // research.md R2: sampling parameters are never set (rejected by Haiku 5.5)
            Assert.Null(options.Temperature);
            Assert.Null(options.TopP);
            Assert.Null(options.TopK);
        }

        [Fact]
        public async Task AskAsync_PlainReply_ReturnsAnswered()
        {
            var harness = new Harness("There are 12 active customers.");

            var result = await harness.Service.AskAsync("How many active customers?", "admin", CancellationToken.None);

            Assert.Equal(AssistantOutcome.Answered, result.Outcome);
            Assert.Equal("There are 12 active customers.", result.Answer);
        }

        [Theory]
        [InlineData("[DECLINED] I can only look up customer information.", AssistantOutcome.Declined, "I can only look up customer information.")]
        [InlineData("[UNSUPPORTED] I can help with three things.", AssistantOutcome.Unsupported, "I can help with three things.")]
        public async Task AskAsync_OutcomeTag_SetsOutcome_AndIsRemoved(string reply, AssistantOutcome expected, string expectedAnswer)
        {
            var harness = new Harness(reply);

            var result = await harness.Service.AskAsync("question", "admin", CancellationToken.None);

            Assert.Equal(expected, result.Outcome);
            Assert.Equal(expectedAnswer, result.Answer);
        }

        [Fact]
        public async Task AskAsync_WhenToolFoundNoMatch_ReturnsNoMatch_WithoutAnyTag()
        {
            // A tool sets NoMatchFound while the (mocked) tool loop runs.
            var harness = new Harness("No active customers match 'Zebulon'.",
                onCall: context => context.RecordNoMatch());

            var result = await harness.Service.AskAsync("Find customers named Zebulon", "admin", CancellationToken.None);

            Assert.Equal(AssistantOutcome.NoMatch, result.Outcome);
            Assert.Equal("No active customers match 'Zebulon'.", result.Answer);
        }

        [Fact]
        public async Task AskAsync_LinksCallerCancellation_ToTheAiCall()
        {
            // T041: the service sends a token linked to the caller's token plus its own timeout,
            // so cancelling the caller's request also cancels the AI call.
            using var cts = new CancellationTokenSource();
            cts.Cancel();
            var harness = new Harness("ok");

            await harness.Service.AskAsync("question", "admin", cts.Token);

            Assert.True(harness.SentTokenWasCancelled);
        }

        [Fact]
        public async Task AskAsync_ContentFilterFinish_ReturnsDeclinedWithPoliteMessage()
        {
            var harness = new Harness("", finishReason: ChatFinishReason.ContentFilter);

            var result = await harness.Service.AskAsync("question", "admin", CancellationToken.None);

            Assert.Equal(AssistantOutcome.Declined, result.Outcome);
            Assert.Equal(AssistantService.RefusalText, result.Answer);
        }

        [Fact]
        public async Task AskAsync_AnyClientException_ReturnsUnavailable()
        {
            var harness = new Harness("unused", throwOnCall: new InvalidOperationException("provider secret detail"));

            var result = await harness.Service.AskAsync("question", "admin", CancellationToken.None);

            Assert.Equal(AssistantOutcome.Unavailable, result.Outcome);
            Assert.DoesNotContain("secret", result.Answer);
        }

        // ---------- Test harness ----------

        private sealed class Harness
        {
            public AssistantService Service { get; }
            public List<ChatMessage> SentMessages { get; private set; } = [];
            public ChatOptions? SentOptions { get; private set; }
            public bool SentTokenWasCancelled { get; private set; }

            public Harness(
                string reply,
                Action<AssistantToolContext>? onCall = null,
                ChatFinishReason? finishReason = null,
                Exception? throwOnCall = null)
            {
                var context = new AssistantToolContext();
                var lookup = new Mock<ICustomerLookupService>();
                var tools = new CustomerAssistantTools(lookup.Object, context);

                var chatClient = new Mock<IChatClient>();
                chatClient
                    .Setup(c => c.GetResponseAsync(
                        It.IsAny<IEnumerable<ChatMessage>>(), It.IsAny<ChatOptions?>(), It.IsAny<CancellationToken>()))
                    .Callback<IEnumerable<ChatMessage>, ChatOptions?, CancellationToken>((messages, options, token) =>
                    {
                        SentMessages = messages.ToList();
                        SentOptions = options;
                        SentTokenWasCancelled = token.IsCancellationRequested;
                        onCall?.Invoke(context);
                        if (throwOnCall is not null) throw throwOnCall;
                    })
                    .ReturnsAsync(new ChatResponse(new ChatMessage(ChatRole.Assistant, reply))
                    {
                        FinishReason = finishReason ?? ChatFinishReason.Stop
                    });

                var options = OptionsFactory.Create(new AiAssistantOptions
                {
                    Provider = "Simulated",
                    Model = "simulated-v1",
                    MaxOutputTokens = MaxOutputTokens,
                    MaxToolIterations = 3,
                    TimeoutSeconds = 30,
                    MaxQuestionsPerMinute = 10,
                    MaxSearchResults = 10
                });

                Service = new AssistantService(chatClient.Object, tools, context, options,
                    NullLogger<AssistantService>.Instance);
            }
        }
    }
}
