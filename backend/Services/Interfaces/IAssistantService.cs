using CustomerManagement.Api.Assistant;

namespace CustomerManagement.Api.Services.Interfaces
{
    /// <summary>Answers one stand-alone customer question (FR-005).</summary>
    public interface IAssistantService
    {
        Task<AssistantResult> AskAsync(string question, string userName, CancellationToken cancellationToken);
    }

    /// <summary>The answer shown to the user and how the question was handled (data-model.md).</summary>
    public sealed record AssistantResult(string Answer, AssistantOutcome Outcome);
}
