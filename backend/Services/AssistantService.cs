using System.Diagnostics;
using CustomerManagement.Api.Assistant;
using CustomerManagement.Api.Options;
using CustomerManagement.Api.Services.Interfaces;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;

namespace CustomerManagement.Api.Services
{
    /// <summary>
    /// Orchestrates one question: builds the messages and ChatOptions, calls the IChatClient
    /// pipeline (which runs the approved tools automatically), then classifies the reply.
    /// Depends only on IChatClient, so it works the same with the simulated or a real provider.
    /// </summary>
    public class AssistantService : IAssistantService
    {
        private const string DeclinedTag = "[DECLINED]";
        private const string UnsupportedTag = "[UNSUPPORTED]";

        /// <summary>Returned for a model safety refusal (research.md R2): truthful, not "unavailable".</summary>
        public const string RefusalText = "I can't help with that request.";

        /// <summary>Never shown as a 200 answer: the controller turns Unavailable into a 503.</summary>
        public const string UnavailableText = "The assistant is temporarily unavailable. Please try again later.";

        private readonly IChatClient _chatClient;
        private readonly CustomerAssistantTools _tools;
        private readonly AssistantToolContext _toolContext;
        private readonly AiAssistantOptions _options;
        private readonly ILogger<AssistantService> _logger;

        public AssistantService(
            IChatClient chatClient,
            CustomerAssistantTools tools,
            AssistantToolContext toolContext,
            IOptions<AiAssistantOptions> options,
            ILogger<AssistantService> logger)
        {
            _chatClient = chatClient;
            _tools = tools;
            _toolContext = toolContext;
            _options = options.Value;
            _logger = logger;
        }

        public async Task<AssistantResult> AskAsync(string question, string userName, CancellationToken cancellationToken)
        {
            var stopwatch = Stopwatch.StartNew();

            // The outcome written to the audit log can differ from the one returned
            // (an ungrounded answer is logged as Ungrounded but returned as Unsupported).
            var (result, auditOutcome) = await AnswerAsync(question, cancellationToken);

            AssistantAudit.Write(_logger, userName, auditOutcome, _toolContext.ToolsUsed,
                _toolContext.RetrievedCustomerIds.Count, stopwatch.ElapsedMilliseconds, question.Length);

            return result;
        }

        private async Task<(AssistantResult Result, AssistantOutcome AuditOutcome)> AnswerAsync(
            string question, CancellationToken cancellationToken)
        {
            // Each question stands alone (FR-005): system prompt + this question, no history.
            List<ChatMessage> messages =
            [
                new(ChatRole.System, AssistantPrompts.System),
                new(ChatRole.User, question)
            ];

            // Only the approved tools; the model decides whether to call them (Auto).
            // No Temperature/TopP/TopK: not supported by the target model (research.md R2).
            var chatOptions = new ChatOptions
            {
                Tools = _tools.GetApprovedTools(),
                ToolMode = ChatToolMode.Auto,
                MaxOutputTokens = _options.MaxOutputTokens
            };

            // research.md R5: our own timeout, linked to the caller's token (client disconnect).
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(_options.TimeoutSeconds));

            ChatResponse response;
            try
            {
                response = await _chatClient.GetResponseAsync(messages, chatOptions, timeout.Token);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // The caller went away: not a failure of the assistant. Let ASP.NET Core handle it.
                throw;
            }
            catch (Exception ex)
            {
                // Any provider failure or our timeout. Only the exception TYPE is logged: messages
                // can contain provider details or data (FR-022). No provider types referenced.
                _logger.LogWarning("Assistant AI call failed: {ExceptionType}", ex.GetType().Name);
                return Result(UnavailableText, AssistantOutcome.Unavailable);
            }

            return Classify(response);
        }

        /// <summary>Outcome classification order from data-model.md.</summary>
        private (AssistantResult, AssistantOutcome) Classify(ChatResponse response)
        {
            // 1. Declined: the model's safety refusal, or the [DECLINED] tag.
            if (response.FinishReason == ChatFinishReason.ContentFilter)
            {
                return Result(RefusalText, AssistantOutcome.Declined);
            }

            var text = response.Text.Trim();

            if (TryStripTag(text, DeclinedTag, out var declined))
            {
                return Result(declined, AssistantOutcome.Declined);
            }

            // 2. Unsupported: the [UNSUPPORTED] tag (help and follow-up replies; their example
            //    "Show me customer 42" is guidance, not a fact, so they skip the grounding check).
            if (TryStripTag(text, UnsupportedTag, out var unsupported))
            {
                return Result(unsupported, AssistantOutcome.Unsupported);
            }

            //    ...or an answer that mentions an unverified customer ID (research.md R6):
            //    replaced by the fallback, returned as Unsupported, audited as Ungrounded.
            if (!GroundingChecker.IsGrounded(text, _toolContext))
            {
                return (new AssistantResult(GroundingChecker.FallbackText, AssistantOutcome.Unsupported),
                    AssistantOutcome.Ungrounded);
            }

            // 3. NoMatch is decided in code from what the tools found, not by the model.
            // 4. Answered: everything else.
            return Result(text, _toolContext.NoMatchFound ? AssistantOutcome.NoMatch : AssistantOutcome.Answered);
        }

        private static (AssistantResult, AssistantOutcome) Result(string answer, AssistantOutcome outcome) =>
            (new AssistantResult(answer, outcome), outcome);

        private static bool TryStripTag(string text, string tag, out string answer)
        {
            if (text.StartsWith(tag, StringComparison.Ordinal))
            {
                answer = text[tag.Length..].TrimStart();
                return true;
            }

            answer = text;
            return false;
        }
    }
}
