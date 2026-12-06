using System.Globalization;
using System.Text.RegularExpressions;

namespace CustomerManagement.Api.Assistant
{
    /// <summary>
    /// Safety net against the most harmful fabrication, an invented customer (research.md R6,
    /// FR-025). Every customer ID mentioned in an answer must have been retrieved OR queried by a
    /// tool in this request. It doesn't check names or counts word by word (documented limit).
    /// </summary>
    public static partial class GroundingChecker
    {
        /// <summary>Shown instead of an answer that mentions an unverified customer ID.</summary>
        public const string FallbackText =
            "I couldn't verify that answer against the customer records, so I can't show it. " +
            "Please try asking in a different way.";

        public static bool IsGrounded(string answer, AssistantToolContext context)
        {
            ArgumentNullException.ThrowIfNull(context);

            if (string.IsNullOrEmpty(answer))
            {
                return true;
            }

            foreach (Match match in IdReference().Matches(answer))
            {
                var id = int.Parse(match.Groups["id"].Value, CultureInfo.InvariantCulture);
                if (!context.RetrievedCustomerIds.Contains(id) && !context.QueriedCustomerIds.Contains(id))
                {
                    return false;
                }
            }

            return true;
        }

        // "ID 42", "id: 42", "#42", "customer 42", "customer ID 42", "customer #42".
        // Numbers that follow none of these (for example "12 active customers") are not IDs.
        // Up to 9 digits keeps int.Parse safe.
        [GeneratedRegex(@"(?:\bcustomer(?:\s+id)?\s*[:#]?\s*|\bid\s*[:#]?\s*|#\s*)(?<id>\d{1,9})\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex IdReference();
    }
}
