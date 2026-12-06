namespace CustomerManagement.Api.DTOs
{
    /// <summary>
    /// Result of the name search tool (data-model.md CustomerSearchResult, contracts/assistant-tools.md).
    /// </summary>
    /// <param name="SearchTerm">The trimmed term that was searched for.</param>
    /// <param name="Customers">At most MaxSearchResults active customers, without contact details.</param>
    /// <param name="HasMore">True when more customers match than were returned.</param>
    public sealed record CustomerSearchResult(
        string SearchTerm,
        IReadOnlyList<CustomerSummaryDto> Customers,
        bool HasMore);
}
