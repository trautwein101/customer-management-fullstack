using System.ComponentModel.DataAnnotations;

namespace CustomerManagement.Api.DTOs
{
    /// <summary>
    /// Body of POST /api/assistant/ask (contracts/assistant-api.md, data-model.md, FR-004).
    /// </summary>
    public class AskAssistantRequestDto
    {
        /// <summary>
        /// The question, 1–500 characters.
        /// [Required] also rejects empty and whitespace-only strings: for strings,
        /// RequiredAttribute fails when string.IsNullOrWhiteSpace(value) is true
        /// (AllowEmptyStrings defaults to false), so no extra rule is needed.
        /// </summary>
        [Required(ErrorMessage = "Please enter a question.")]
        [StringLength(500, MinimumLength = 1,
            ErrorMessage = "Questions must be between 1 and 500 characters.")]
        public string Question { get; set; } = string.Empty;
    }
}
