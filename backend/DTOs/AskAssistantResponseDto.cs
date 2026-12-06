namespace CustomerManagement.Api.DTOs
{
    /// <summary>
    /// 200 response of POST /api/assistant/ask (contracts/assistant-api.md, data-model.md).
    /// </summary>
    public class AskAssistantResponseDto
    {
        /// <summary>The answer in plain sentences, with any outcome tag removed.</summary>
        public string Answer { get; set; } = string.Empty;

        /// <summary>
        /// One of "Answered", "NoMatch", "Declined" or "Unsupported". Sent as a string so the
        /// Angular model can mirror it as a string union. The audit-only outcomes
        /// (Ungrounded, Unavailable, RateLimited) never appear in a 200 body.
        /// </summary>
        public string Outcome { get; set; } = string.Empty;
    }
}
