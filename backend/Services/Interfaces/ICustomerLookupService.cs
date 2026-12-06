using CustomerManagement.Api.DTOs;

namespace CustomerManagement.Api.Services.Interfaces
{
    /// <summary>
    /// The read-only boundary between the AI tools and customer data (research.md R3).
    /// It has no create, update or delete methods, so an AI tool cannot change data even by mistake.
    /// Results never contain contact details (CustomerSummaryDto, FR-019).
    /// </summary>
    public interface ICustomerLookupService
    {
        Task<int> CountActiveAsync(CancellationToken cancellationToken);

        /// <summary>Active customers whose first or last name contains the text (2–100 characters).</summary>
        Task<LookupResult<CustomerSearchResult>> SearchActiveByNameAsync(string name, CancellationToken cancellationToken);

        /// <summary>One active customer, or a null Value when no active customer has that ID.</summary>
        Task<LookupResult<CustomerSummaryDto?>> GetActiveByIdAsync(int id, CancellationToken cancellationToken);
    }
}
