using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.Extensions.AI;

namespace CustomerManagement.Api.Assistant.Simulated
{
    /// <summary>
    /// The default, development-only IChatClient (research.md R12). It behaves like an LLM with
    /// function calling, but predictably and for free:
    ///   Call 1 (last message is the question): ask SimulatedQuestionMatcher for a plan, then
    ///          reply with text or with FunctionCallContent for approved tools.
    ///   Call 2 (last message holds FunctionResultContent, added by MEAI's tool loop after it ran
    ///          OUR tool): turn the tool results into a sentence using fixed templates.
    /// Behavior is specified in specs/001-ai-customer-assistant/contracts/simulated-scenarios.md.
    /// No network, no credentials, no randomness, no dependencies.
    /// </summary>
    public sealed class SimulatedChatClient : IChatClient
    {
        public const string ProviderName = "Simulated";

        private readonly string _modelId;
        private readonly ChatClientMetadata _metadata;
        private readonly SimulatedQuestionMatcher _matcher = new();

        public SimulatedChatClient(string modelId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(modelId);
            _modelId = modelId;
            _metadata = new ChatClientMetadata(ProviderName, providerUri: null, defaultModelId: modelId);
        }

        public async Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(messages);
            cancellationToken.ThrowIfCancellationRequested();

            var conversation = messages as IReadOnlyList<ChatMessage> ?? messages.ToList();
            var toolResults = conversation.LastOrDefault()?.Contents
                .OfType<FunctionResultContent>()
                .ToList() ?? [];

            return toolResults.Count > 0
                ? AnswerFromToolResults(conversation, toolResults)                    // call 2
                : await PlanFromQuestionAsync(conversation, options, cancellationToken); // call 1
        }

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            // Same answer as the non-streaming call, delivered as updates.
            var response = await GetResponseAsync(messages, options, cancellationToken);
            foreach (var update in response.ToChatResponseUpdates())
            {
                yield return update;
            }
        }

        public object? GetService(Type serviceType, object? serviceKey = null)
        {
            ArgumentNullException.ThrowIfNull(serviceType);

            if (serviceKey is not null)
            {
                return null;
            }

            if (serviceType == typeof(ChatClientMetadata))
            {
                return _metadata;
            }

            return serviceType.IsInstanceOfType(this) ? this : null;
        }

        public void Dispose()
        {
            // Nothing to release: no HTTP client, no unmanaged resources.
        }

        // ---------- Call 1: decide ----------

        private async Task<ChatResponse> PlanFromQuestionAsync(
            IReadOnlyList<ChatMessage> conversation, ChatOptions? options, CancellationToken cancellationToken)
        {
            // The simulator reads only the latest user question; the system prompt is ignored.
            var question = conversation.LastOrDefault(m => m.Role == ChatRole.User)?.Text ?? string.Empty;

            var offeredToolNames = options?.Tools?
                .Select(tool => tool.Name)
                .ToHashSet(StringComparer.Ordinal) ?? [];

            var plan = _matcher.Match(question, offeredToolNames);

            switch (plan.Failure)
            {
                case SimulatedFailure.Error:
                    // Like a provider outage. The service must not show this text to the user.
                    throw new HttpRequestException("Simulated provider error (#simulate-error).");

                case SimulatedFailure.Timeout:
                    // Like a provider that never answers: wait until the caller's timeout cancels us.
                    await Task.Delay(Timeout.Infinite, cancellationToken);
                    break;

                case SimulatedFailure.Refusal:
                    // Like a model safety refusal: no text, finish reason ContentFilter.
                    return new ChatResponse(new ChatMessage(ChatRole.Assistant, string.Empty))
                    {
                        ModelId = _modelId,
                        FinishReason = ChatFinishReason.ContentFilter
                    };
            }

            if (!plan.HasToolCalls)
            {
                return TextResponse(plan.Text!);
            }

            // Fixed call IDs (call_1, call_2, ...) keep results predictable.
            var calls = plan.ToolCalls
                .Select((call, index) => (AIContent)new FunctionCallContent(
                    callId: $"call_{index + 1}",
                    name: call.ToolName,
                    arguments: call.Arguments.Count > 0
                        ? new Dictionary<string, object?>(call.Arguments)
                        : null))
                .ToList();

            return new ChatResponse(new ChatMessage(ChatRole.Assistant, calls))
            {
                ModelId = _modelId,
                FinishReason = ChatFinishReason.ToolCalls
            };
        }

        // ---------- Call 2: answer from tool results ----------

        private ChatResponse AnswerFromToolResults(
            IReadOnlyList<ChatMessage> conversation,
            IReadOnlyList<FunctionResultContent> toolResults)
        {
            // Results only carry a CallId; find the matching call to know which tool produced each.
            var callsById = conversation
                .SelectMany(m => m.Contents.OfType<FunctionCallContent>())
                .GroupBy(call => call.CallId)
                .ToDictionary(group => group.Key, group => group.Last());

            var sentences = toolResults.Select(result =>
                callsById.TryGetValue(result.CallId, out var call)
                    ? Describe(call, result)
                    : SimulatedQuestionMatcher.HelpText);

            return TextResponse(string.Join(" ", sentences));
        }

        /// <summary>Answer templates from the scenario catalog. Only values from the result are used.</summary>
        private static string Describe(FunctionCallContent call, FunctionResultContent result)
        {
            var json = ToJson(result.Result);

            return call.Name switch
            {
                SimulatedQuestionMatcher.CountToolName
                    when TryGetInt(json, "activeCustomerCount", out var count) => count switch
                    {
                        0 => "There are currently no active customers.",
                        1 => "There is 1 active customer.",
                        _ => $"There are {count} active customers."
                    },
                SimulatedQuestionMatcher.SearchToolName => DescribeSearch(json),
                SimulatedQuestionMatcher.ByIdToolName => DescribeById(call, json),
                _ => SimulatedQuestionMatcher.HelpText
            };
        }

        private static string DescribeById(FunctionCallContent call, JsonElement json)
        {
            if (TryGetString(json, "error", out var error))
            {
                return error;
            }

            if (TryGetProperty(json, "found", out var found) && found.ValueKind == JsonValueKind.False)
            {
                // The ID comes from the call's arguments (it was queried, so it's grounded).
                var queriedId = call.Arguments?.TryGetValue("customerId", out var value) == true ? value : null;
                return $"No active customer with ID {queriedId} was found.";
            }

            TryGetInt(json, "id", out var id);
            TryGetString(json, "firstName", out var first);
            TryGetString(json, "lastName", out var last);
            var added = TryGetProperty(json, "createdAt", out var createdAt) && createdAt.TryGetDateTime(out var date)
                ? date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                : "an unknown date";

            return $"Customer {id} is {first} {last}. They are active and were added on {added}.";
        }

        private static string DescribeSearch(JsonElement json)
        {
            if (TryGetString(json, "error", out var error))
            {
                return error;
            }

            TryGetString(json, "searchTerm", out var term);
            var customers = TryGetProperty(json, "customers", out var list) && list.ValueKind == JsonValueKind.Array
                ? list.EnumerateArray().ToList()
                : [];

            if (customers.Count == 0)
            {
                return $"No active customers match '{term}'.";
            }

            var names = customers.Select(c =>
            {
                TryGetString(c, "firstName", out var first);
                TryGetString(c, "lastName", out var last);
                TryGetInt(c, "id", out var id);
                return $"{first} {last} (ID {id})";
            });

            var answer = $"I found {customers.Count} active customer(s) matching '{term}': {string.Join(", ", names)}.";

            if (TryGetProperty(json, "hasMore", out var hasMore) && hasMore.ValueKind == JsonValueKind.True)
            {
                answer += " More customers match. Try a more specific name or a customer ID.";
            }

            return answer;
        }

        // ---------- Helpers ----------

        private ChatResponse TextResponse(string text) =>
            new(new ChatMessage(ChatRole.Assistant, text))
            {
                ModelId = _modelId,
                FinishReason = ChatFinishReason.Stop
            };

        /// <summary>The tool loop usually hands results over as JsonElement; accept any object.</summary>
        private static JsonElement ToJson(object? value) =>
            value is JsonElement element ? element : JsonSerializer.SerializeToElement(value);

        /// <summary>Finds a property, ignoring the property name's casing.</summary>
        private static bool TryGetProperty(JsonElement json, string propertyName, out JsonElement value)
        {
            value = default;
            if (json.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            foreach (var property in json.EnumerateObject())
            {
                if (string.Equals(property.Name, propertyName, StringComparison.OrdinalIgnoreCase))
                {
                    value = property.Value;
                    return true;
                }
            }

            return false;
        }

        private static bool TryGetInt(JsonElement json, string propertyName, out int value)
        {
            value = 0;
            return TryGetProperty(json, propertyName, out var element)
                && element.ValueKind == JsonValueKind.Number
                && element.TryGetInt32(out value);
        }

        private static bool TryGetString(JsonElement json, string propertyName, out string value)
        {
            value = string.Empty;
            if (TryGetProperty(json, propertyName, out var element) && element.ValueKind == JsonValueKind.String)
            {
                value = element.GetString() ?? string.Empty;
                return true;
            }

            return false;
        }
    }
}
