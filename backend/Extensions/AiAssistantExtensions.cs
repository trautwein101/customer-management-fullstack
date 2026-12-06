using System.Text.Json;
using System.Threading.RateLimiting;
using Anthropic;
using Microsoft.AspNetCore.Mvc;
using CustomerManagement.Api.Assistant;
using CustomerManagement.Api.Assistant.Simulated;
using CustomerManagement.Api.Options;
using CustomerManagement.Api.Services;
using CustomerManagement.Api.Services.Interfaces;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CustomerManagement.Api.Extensions
{
    /// <summary>
    /// Registers the AI Customer Assistant's IChatClient (research.md R5, R11, R12).
    /// This is the ONLY place that knows which AI provider is used; everything else depends on
    /// IChatClient. Provider and model come from configuration only.
    /// </summary>
    public static class AiAssistantExtensions
    {
        public const string SimulatedProvider = "Simulated";
        public const string AnthropicProvider = "Anthropic";

        /// <summary>Rate-limiter policy applied to AssistantController.</summary>
        public const string RateLimitPolicy = "assistant";

        /// <summary>Environment name used by automated tests (allowed for the simulated provider).</summary>
        public const string TestingEnvironment = "Testing";

        public static IServiceCollection AddAiAssistant(
            this IServiceCollection services,
            IConfiguration configuration,
            IHostEnvironment environment)
        {
            ArgumentNullException.ThrowIfNull(configuration);
            ArgumentNullException.ThrowIfNull(environment);

            var aiSection = configuration.GetSection(AiAssistantOptions.SectionName);

            // 1. Typed, validated options. ValidateOnStart = a bad configuration stops the app at
            //    startup (naming the field), not on the first question.
            services.AddOptions<AiAssistantOptions>()
                .Bind(aiSection)
                .ValidateDataAnnotations()
                .ValidateOnStart();

            // 2. The provider must be known now, to decide what to register.
            var provider = aiSection[nameof(AiAssistantOptions.Provider)];
            if (string.IsNullOrWhiteSpace(provider))
            {
                throw new InvalidOperationException(
                    $"{AiAssistantOptions.SectionName}:{nameof(AiAssistantOptions.Provider)} is required. " +
                    $"Supported providers: {SimulatedProvider}, {AnthropicProvider}.");
            }

            // 3. Provider switch: build the innermost, provider-specific IChatClient.
            Func<IServiceProvider, IChatClient> createProviderClient;

            if (provider.Equals(SimulatedProvider, StringComparison.OrdinalIgnoreCase))
            {
                // T012: the simulated provider (and its #simulate-* triggers) is development-only.
                EnsureSimulatedProviderIsAllowed(environment);

                createProviderClient = sp => new SimulatedChatClient(
                    sp.GetRequiredService<IOptions<AiAssistantOptions>>().Value.Model);
            }
            else if (provider.Equals(AnthropicProvider, StringComparison.OrdinalIgnoreCase))
            {
                // Optional provider: its settings are bound and validated only when selected.
                services.AddOptions<AnthropicOptions>()
                    .Bind(configuration.GetSection(AnthropicOptions.SectionName))
                    .ValidateDataAnnotations()
                    .ValidateOnStart();

                // Compiles and is configuration-tested; live verification and applying Effort
                // are deferred (tasks.md D2, D4).
                createProviderClient = sp =>
                {
                    var ai = sp.GetRequiredService<IOptions<AiAssistantOptions>>().Value;
                    var anthropic = sp.GetRequiredService<IOptions<AnthropicOptions>>().Value;

                    // No key configured: the SDK falls back to ANTHROPIC_API_KEY or `ant auth login`.
                    var client = string.IsNullOrWhiteSpace(anthropic.ApiKey)
                        ? new AnthropicClient()
                        : new AnthropicClient { ApiKey = anthropic.ApiKey };

                    return client.AsIChatClient(ai.Model, ai.MaxOutputTokens);
                };
            }
            else
            {
                throw new InvalidOperationException(
                    $"Unknown AI provider '{provider}' in {AiAssistantOptions.SectionName}:" +
                    $"{nameof(AiAssistantOptions.Provider)}. " +
                    $"Supported providers: {SimulatedProvider}, {AnthropicProvider}.");
            }

            // 4. The same MEAI pipeline for every provider: the provider client wrapped by the
            //    function-invocation middleware, which runs approved tools automatically.
            //    Registered as a singleton IChatClient: the clients are stateless, and the tools
            //    (scoped, per request) are passed in ChatOptions.Tools on each call.
            services.AddChatClient(createProviderClient)
                .UseFunctionInvocation(
                    // No logger: like UseLogging() (research.md R9), the tool loop's detailed
                    // logs can contain tool arguments and results (customer data).
                    loggerFactory: NullLoggerFactory.Instance,
                    configure: functionInvoker =>
                    {
                        // Caps model round-trips per question. Math.Max only guards the setter;
                        // a missing or invalid value is reported by ValidateOnStart.
                        functionInvoker.MaximumIterationsPerRequest = Math.Max(1,
                            aiSection.GetValue<int>(nameof(AiAssistantOptions.MaxToolIterations)));
                    });

            // 5. Per-request services (scoped = one instance per HTTP request). The tool context
            //    records what this request's tools did, so it must never be shared between users.
            services.AddScoped<AssistantToolContext>();
            services.AddScoped<ICustomerLookupService, CustomerLookupService>();
            services.AddScoped<CustomerAssistantTools>();
            services.AddScoped<IAssistantService, AssistantService>();

            // 6. Rate limit (FR-023): MaxQuestionsPerMinute per signed-in user, no queue.
            services.AddRateLimiter(limiter =>
            {
                limiter.AddPolicy(RateLimitPolicy, httpContext =>
                {
                    var limit = httpContext.RequestServices
                        .GetRequiredService<IOptions<AiAssistantOptions>>().Value.MaxQuestionsPerMinute;

                    return RateLimitPartition.GetFixedWindowLimiter(
                        partitionKey: httpContext.User.Identity?.Name ?? "anonymous",
                        factory: _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = limit,
                            Window = TimeSpan.FromMinutes(1),
                            QueueLimit = 0
                        });
                });

                limiter.OnRejected = async (context, cancellationToken) =>
                {
                    var httpContext = context.HttpContext;

                    // FR-026: rejected requests never reach AssistantService, so audit them here.
                    var logger = httpContext.RequestServices.GetRequiredService<ILoggerFactory>()
                        .CreateLogger(AssistantAudit.LoggerCategory);
                    AssistantAudit.Write(logger, httpContext.User.Identity?.Name ?? "unknown",
                        AssistantOutcome.RateLimited, [], customersReturned: 0, elapsedMilliseconds: 0,
                        questionLength: null);

                    httpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                    await httpContext.Response.WriteAsJsonAsync(new ProblemDetails
                    {
                        Status = StatusCodes.Status429TooManyRequests,
                        Title = "Too many questions",
                        Detail = "Please wait a moment before asking another question."
                    }, options: (JsonSerializerOptions?)null, contentType: "application/problem+json",
                        cancellationToken: cancellationToken);
                };
            });

            return services;
        }

        private static void EnsureSimulatedProviderIsAllowed(IHostEnvironment environment)
        {
            if (environment.IsDevelopment() || environment.IsEnvironment(TestingEnvironment))
            {
                return;
            }

            throw new InvalidOperationException(
                $"The {SimulatedProvider} AI provider is only allowed in the Development or " +
                $"{TestingEnvironment} environment. Configure a real provider for " +
                $"'{environment.EnvironmentName}'.");
        }
    }
}
