namespace CustomerManagement.Api.DTOs
{
    /// <summary>
    /// The limited, read-only view of a customer that the AI assistant may see and share
    /// (data-model.md, FR-019). It deliberately has NO Email or PhoneNumber property:
    /// contact details cannot reach the AI client because they are not in the type.
    /// </summary>
    public class CustomerSummaryDto
    {
        public int Id { get; set; }

        public string FirstName { get; set; } = string.Empty;

        public string LastName { get; set; } = string.Empty;

        public bool IsActive { get; set; }

        public DateTime CreatedAt { get; set; }
    }
}
