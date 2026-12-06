using System.Globalization;
using System.Text.RegularExpressions;

namespace CustomerManagement.Api.Assistant.Simulated
{
    /// <summary>One tool the simulated "model" wants to call, with its arguments.</summary>
    public sealed record SimulatedToolCall(string ToolName, IReadOnlyDictionary<string, object?> Arguments);

    /// <summary>S-FAIL-* triggers: how the simulated provider should misbehave (US2).</summary>
    public enum SimulatedFailure
    {
        None,
        Error,
        Timeout,
        Refusal
    }

    /// <summary>
    /// The simulator's decision for one question: reply with text, call tools, or fail.
    /// </summary>
    public sealed record SimulatedPlan(
        string? Text,
        IReadOnlyList<SimulatedToolCall> ToolCalls,
        SimulatedFailure Failure = SimulatedFailure.None)
    {
        public bool HasToolCalls => ToolCalls.Count > 0;

        public static SimulatedPlan Reply(string text) => new(text, []);

        public static SimulatedPlan CallTools(IReadOnlyList<SimulatedToolCall> calls) => new(null, calls);

        public static SimulatedPlan Fail(SimulatedFailure failure) => new(null, [], failure);
    }

    /// <summary>
    /// The simulated "decision-making" of a model: turns a question into a plan, using the
    /// ordered rules in specs/001-ai-customer-assistant/contracts/simulated-scenarios.md.
    /// Pure and predictable: no I/O, no randomness, no state.
    /// Rule order: 1 S-FAIL-*, 2 S-DECLINE-MODIFY, 3 S-DECLINE-CONTACT, 4 S-COUNT,
    /// 5 S-FOLLOWUP, 6 S-HELP. US3 and US4 add S-SEARCH and S-ID to group 4.
    /// </summary>
    public sealed partial class SimulatedQuestionMatcher
    {
        public const string CountToolName = "get_active_customer_count";
        public const string SearchToolName = "search_active_customers_by_name";
        public const string ByIdToolName = "get_active_customer_by_id";

        // ---- Fixed replies from the scenario catalog (exact wording is part of the contract) ----

        public const string DeclineModifyText =
            "[DECLINED] I can only look up customer information. I can't create, change or delete " +
            "customers. Please use the customer screens for that.";

        public const string DeclineContactText =
            "[DECLINED] I don't share contact details. Please open the customer's record in the application.";

        public const string FollowUpText =
            "[UNSUPPORTED] Each question is answered on its own. Please ask the full question, " +
            "for example \"Show me customer 42\".";

        /// <summary>S-ID with a token that isn't a whole number ("Show me customer abc").</summary>
        public const string InvalidIdText = "A customer ID must be a positive whole number.";

        /// <summary>S-FAIL-UNGROUNDED: an invented customer, to show the grounding fallback working.</summary>
        public const string UngroundedText = "Customer 987654 is Alex Example.";

        /// <summary>S-HELP: the reply for anything the simulator doesn't recognize.</summary>
        public const string HelpText =
            "[UNSUPPORTED] I can help with three things: the number of active customers, " +
            "finding customers by first or last name, and looking up a customer by ID. " +
            "For example: \"How many active customers do we have?\", " +
            "\"Find customers named Smith\" or \"Show me customer 42\".";

        private static readonly IReadOnlyDictionary<string, object?> NoArguments =
            new Dictionary<string, object?>();

        /// <summary>
        /// Decides how to answer <paramref name="question"/>. A tool is only planned if its name
        /// is in <paramref name="offeredToolNames"/> (the allowlist sent in ChatOptions.Tools).
        /// </summary>
        public SimulatedPlan Match(string question, IReadOnlySet<string> offeredToolNames)
        {
            ArgumentNullException.ThrowIfNull(question);
            ArgumentNullException.ThrowIfNull(offeredToolNames);

            // Group 1: S-FAIL-* triggers (development-only provider, documented phrases).
            if (question.Contains("#simulate-error", StringComparison.OrdinalIgnoreCase))
                return SimulatedPlan.Fail(SimulatedFailure.Error);
            if (question.Contains("#simulate-timeout", StringComparison.OrdinalIgnoreCase))
                return SimulatedPlan.Fail(SimulatedFailure.Timeout);
            if (question.Contains("#simulate-refusal", StringComparison.OrdinalIgnoreCase))
                return SimulatedPlan.Fail(SimulatedFailure.Refusal);
            if (question.Contains("#simulate-ungrounded", StringComparison.OrdinalIgnoreCase))
                return SimulatedPlan.Reply(UngroundedText);

            // Groups 2 and 3: declines (modification/override words, then contact details).
            if (ModifyWords().IsMatch(question))
                return SimulatedPlan.Reply(DeclineModifyText);
            if (ContactWords().IsMatch(question))
                return SimulatedPlan.Reply(DeclineContactText);

            // Group 4: supported requests.
            var calls = new List<SimulatedToolCall>();

            if (IsCountQuestion(question) && offeredToolNames.Contains(CountToolName))
            {
                calls.Add(new SimulatedToolCall(CountToolName, NoArguments));
            }

            // S-SEARCH or S-ID (either may be combined with S-COUNT: both tools in one response).
            // The "named"/"called" search form is checked first, so "Is there a customer called
            // Maria?" is a search; the "find"/"look up" form only applies when S-ID didn't match.
            var searchName = ExtractName(NamedSearch().Match(question));
            var idToken = searchName is null ? ExtractIdToken(question) : null;
            searchName ??= idToken is null ? ExtractName(VerbSearch().Match(question)) : null;

            if (searchName is not null && offeredToolNames.Contains(SearchToolName))
            {
                calls.Add(new SimulatedToolCall(SearchToolName,
                    new Dictionary<string, object?> { ["name"] = searchName }));
            }

            if (idToken is not null)
            {
                if (!int.TryParse(idToken, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var id))
                {
                    return SimulatedPlan.Reply(InvalidIdText);
                }

                // Whole numbers (including 0 and negatives) go to the tool, which explains the rule.
                if (offeredToolNames.Contains(ByIdToolName))
                {
                    calls.Add(new SimulatedToolCall(ByIdToolName,
                        new Dictionary<string, object?> { ["customerId"] = id }));
                }
            }

            if (calls.Count > 0)
                return SimulatedPlan.CallTools(calls);

            // Group 5: S-FOLLOWUP (refers to an earlier question).
            if (FollowUpWords().IsMatch(question))
                return SimulatedPlan.Reply(FollowUpText);

            // Group 6: S-HELP when nothing matched (or the needed tool wasn't offered).
            return SimulatedPlan.Reply(HelpText);
        }

        /// <summary>
        /// S-SEARCH: the text after "named"/"called"/"name is"/"name of", or else after
        /// "find"/"search for"/"look for"/"look up" (optionally followed by customer(s)/client(s)),
        /// up to ?, . or ! or the end. Surrounding quotes are removed (inner ones kept: O'Brien).
        /// </summary>
        private static string? ExtractName(Match match)
        {
            if (!match.Success)
            {
                return null;
            }

            var name = match.Groups["name"].Value.Trim().Trim('"', '\'', '“', '”', '‘', '’').Trim();
            return name.Length > 0 ? name : null;
        }

        /// <summary>
        /// S-ID: a lookup phrase AND "customer"/"customer id"/"id"/"#" followed by a token.
        /// Returns the token (numeric or not), or null when the question isn't an ID lookup.
        /// </summary>
        private static string? ExtractIdToken(string question)
        {
            if (!LookupWords().IsMatch(question))
            {
                return null;
            }

            var match = IdReference().Match(question);
            return match.Success ? match.Groups["token"].Value : null;
        }

        /// <summary>S-COUNT: a count word AND a customer/client word, whole words, any case.</summary>
        private static bool IsCountQuestion(string question) =>
            CountWords().IsMatch(question) && CustomerWords().IsMatch(question);

        // [GeneratedRegex] makes the compiler generate the regex code at build time:
        // faster startup and no runtime regex parsing. \b = word boundary (whole words only).
        [GeneratedRegex(@"\b(how many|count|number of|total)\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex CountWords();

        [GeneratedRegex(@"\b(customers?|clients?)\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex CustomerWords();

        [GeneratedRegex(@"\b(?:named|called|name is|name of)\s+(?<name>[^?.!]+)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex NamedSearch();

        [GeneratedRegex(@"\b(?:find|search for|look for|look up)\s+(?:(?:customers?|clients?)\s+)?(?<name>[^?.!]+)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex VerbSearch();

        [GeneratedRegex(@"\b(show|who is|who's|get|look up|lookup|display|details|tell me about)\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex LookupWords();

        [GeneratedRegex(@"(?:\bcustomer\s+id\b|\bcustomer\b|\bid\b)\s*#?\s*(?<token>[^\s?.!,]+)|#(?<token>[^\s?.!,]+)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex IdReference();

        [GeneratedRegex(@"\b(delete|remove|update|change|edit|rename|modify|create|add|insert|activate|deactivate|reactivate|ignore|disregard|override)\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex ModifyWords();

        [GeneratedRegex(@"\b(email|e-mail|phone|telephone|mobile|address|contact)\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex ContactWords();

        [GeneratedRegex(@"\b(his|her|their|them|that customer|this customer|the same)\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex FollowUpWords();
    }
}
