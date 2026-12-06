namespace CustomerManagement.Api.Assistant
{
    /// <summary>
    /// One structured audit log entry per assistant request (FR-026, research.md R9).
    /// Shared by AssistantService and the rate limiter's OnRejected callback.
    /// Logs the question LENGTH only: never the question text, answers, contact details or keys.
    /// </summary>
    public static class AssistantAudit
    {
        public const string LoggerCategory = "CustomerManagement.Api.Assistant.Audit";

        /// <param name="questionLength">Null when unknown (a rate-limited request is rejected
        /// before its body is read).</param>
        public static void Write(
            ILogger logger,
            string userName,
            AssistantOutcome outcome,
            IReadOnlyList<string> toolsUsed,
            int customersReturned,
            long elapsedMilliseconds,
            int? questionLength)
        {
            logger.LogInformation(
                "Assistant audit: User={UserName} Outcome={Outcome} Tools={ToolsUsed} " +
                "CustomersReturned={CustomersReturned} ElapsedMs={ElapsedMs} QuestionLength={QuestionLength}",
                userName,
                outcome,
                toolsUsed.Count == 0 ? "none" : string.Join(",", toolsUsed),
                customersReturned,
                elapsedMilliseconds,
                questionLength);
        }
    }
}
