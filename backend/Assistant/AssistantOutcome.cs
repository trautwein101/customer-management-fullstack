namespace CustomerManagement.Api.Assistant
{
    /// <summary>
    /// How a question ended (data-model.md). Used in responses and in the audit log (FR-026).
    /// </summary>
    public enum AssistantOutcome
    {
        // Returned in a 200 response body
        Answered,
        NoMatch,
        Declined,
        Unsupported,

        // Audit-only: never appear in a 200 body
        /// <summary>The reply cited an ID that wasn't retrieved or queried; the user sees the
        /// safe fallback with outcome Unsupported.</summary>
        Ungrounded,

        /// <summary>AI provider error or timeout; the API returns 503.</summary>
        Unavailable,

        /// <summary>Rejected by the rate limiter; the API returns 429.</summary>
        RateLimited
    }
}
