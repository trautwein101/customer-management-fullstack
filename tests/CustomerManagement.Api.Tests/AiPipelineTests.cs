using CustomerManagement.Api.Assistant.Simulated;
using CustomerManagement.Api.Extensions;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace CustomerManagement.Api.Tests
{
    /// <summary>
    /// T014: AddAiAssistant end to end, with in-memory configuration and NO credentials.
    /// Proves that function calling works through the real MEAI tool loop with the simulated
    /// provider, and that configuration and environment rules fail fast (T011, T012).
    /// </summary>
    public class AiPipelineTests
    {
        private static Dictionary<string, string?> ValidSimulatedSettings() => new()
        {
            ["AiAssistant:Provider"] = "Simulated",
            ["AiAssistant:Model"] = "simulated-v1",
            ["AiAssistant:MaxOutputTokens"] = "2048",
            ["AiAssistant:MaxToolIterations"] = "3",
            ["AiAssistant:TimeoutSeconds"] = "30",
            ["AiAssistant:MaxQuestionsPerMinute"] = "10",
            ["AiAssistant:MaxSearchResults"] = "10"
        };

        // ---------- Function calling through the real tool loop ----------

        [Fact]
        public async Task SimulatedProvider_RunsToolThroughFunctionInvocation_AndAnswersFromResult()
        {
            // Arrange
            using var provider = BuildServices(ValidSimulatedSettings());
            var chatClient = provider.GetRequiredService<IChatClient>();

            var toolCalls = 0;
            var countTool = AIFunctionFactory.Create(
                () => { toolCalls++; return new { activeCustomerCount = 4217 }; },
                "get_active_customer_count");

            // Act: one call from our side; MEAI calls the simulator twice and runs the tool in between
            var response = await chatClient.GetResponseAsync(
                [new ChatMessage(ChatRole.User, "How many active customers do we have?")],
                new ChatOptions { Tools = [countTool] });

            // Assert
            Assert.Equal(1, toolCalls);
            Assert.Equal("There are 4217 active customers.", response.Text);
        }

        [Fact]
        public void Pipeline_IsFunctionInvocationAroundSimulatedClient()
        {
            using var provider = BuildServices(ValidSimulatedSettings());
            var chatClient = provider.GetRequiredService<IChatClient>();

            // GetService walks the decorator chain: outer middleware first, then the inner client.
            var functionInvoker = chatClient.GetService<FunctionInvokingChatClient>();
            Assert.NotNull(functionInvoker);
            Assert.Equal(3, functionInvoker!.MaximumIterationsPerRequest);

            Assert.NotNull(chatClient.GetService<SimulatedChatClient>());
            Assert.Equal("Simulated", chatClient.GetService<ChatClientMetadata>()?.ProviderName);
        }

        // ---------- Configuration validation ----------

        [Fact]
        public void UnknownProvider_FailsAtStartup_ListingSupportedProviders()
        {
            var settings = ValidSimulatedSettings();
            settings["AiAssistant:Provider"] = "OpenAI";

            var ex = Assert.Throws<InvalidOperationException>(() => BuildServices(settings));

            Assert.Contains("OpenAI", ex.Message);
            Assert.Contains("Simulated", ex.Message);
            Assert.Contains("Anthropic", ex.Message);
        }

        [Fact]
        public void MissingProvider_FailsAtStartup()
        {
            var settings = ValidSimulatedSettings();
            settings.Remove("AiAssistant:Provider");

            Assert.Throws<InvalidOperationException>(() => BuildServices(settings));
        }

        [Theory]
        [InlineData("AiAssistant:Model", "Model")]
        [InlineData("AiAssistant:TimeoutSeconds", "TimeoutSeconds")]
        [InlineData("AiAssistant:MaxToolIterations", "MaxToolIterations")]
        public void MissingRequiredSetting_FailsStartupValidation(string key, string fieldName)
        {
            var settings = ValidSimulatedSettings();
            settings.Remove(key);
            using var provider = BuildServices(settings);

            var ex = Record.Exception(() => ValidateOnStart(provider));

            Assert.NotNull(ex);
            Assert.Contains(fieldName, ex!.ToString());
        }

        [Fact]
        public void SimulatedProvider_ValidConfiguration_PassesValidation_WithoutAnthropicSection()
        {
            using var provider = BuildServices(ValidSimulatedSettings());

            var ex = Record.Exception(() => ValidateOnStart(provider));

            Assert.Null(ex);
        }

        [Fact]
        public void AnthropicProvider_MissingEffort_FailsStartupValidation()
        {
            var settings = ValidSimulatedSettings();
            settings["AiAssistant:Provider"] = "Anthropic";
            settings["AiAssistant:Model"] = "claude-haiku-5-5";
            // No "Anthropic" section → Effort is missing.

            using var provider = BuildServices(settings);
            var ex = Record.Exception(() => ValidateOnStart(provider));

            Assert.NotNull(ex);
            Assert.Contains("Effort", ex!.ToString());
        }

        [Fact]
        public void AnthropicProvider_ValidConfiguration_PassesValidation_WithoutCallingTheApi()
        {
            var settings = ValidSimulatedSettings();
            settings["AiAssistant:Provider"] = "Anthropic";
            settings["AiAssistant:Model"] = "claude-haiku-5-5";
            settings["Anthropic:Effort"] = "low";

            // Production is allowed for a real provider. Only options are validated here;
            // IChatClient is never resolved, so no AnthropicClient is created and nothing is sent.
            using var provider = BuildServices(settings, "Production");
            var ex = Record.Exception(() => ValidateOnStart(provider));

            Assert.Null(ex);
        }

        // ---------- Environment restriction (T012) ----------

        [Theory]
        [InlineData("Development")]
        [InlineData("Testing")]
        public void SimulatedProvider_IsAllowed_InDevelopmentAndTesting(string environmentName)
        {
            using var provider = BuildServices(ValidSimulatedSettings(), environmentName);

            Assert.NotNull(provider.GetRequiredService<IChatClient>());
        }

        [Theory]
        [InlineData("Production")]
        [InlineData("Staging")]
        public void SimulatedProvider_IsRejected_OutsideDevelopmentAndTesting(string environmentName)
        {
            var ex = Assert.Throws<InvalidOperationException>(
                () => BuildServices(ValidSimulatedSettings(), environmentName));

            Assert.Contains(environmentName, ex.Message);
        }

        // ---------- Helpers ----------

        private static ServiceProvider BuildServices(
            Dictionary<string, string?> settings,
            string environmentName = AiAssistantExtensions.TestingEnvironment)
        {
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(settings)
                .Build();

            var services = new ServiceCollection();
            services.AddLogging();
            services.AddAiAssistant(configuration, new TestHostEnvironment(environmentName));

            return services.BuildServiceProvider();
        }

        /// <summary>
        /// Runs the same checks the host runs at startup for ValidateOnStart().
        /// </summary>
        private static void ValidateOnStart(IServiceProvider provider) =>
            provider.GetRequiredService<IStartupValidator>().Validate();

        private sealed class TestHostEnvironment(string environmentName) : IHostEnvironment
        {
            public string EnvironmentName { get; set; } = environmentName;
            public string ApplicationName { get; set; } = "CustomerManagement.Api.Tests";
            public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
            public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        }
    }
}
