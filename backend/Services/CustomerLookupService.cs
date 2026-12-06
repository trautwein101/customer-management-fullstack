using CustomerManagement.Api.DTOs;
using CustomerManagement.Api.Models;
using CustomerManagement.Api.Options;
using CustomerManagement.Api.Repositories.Interfaces;
using CustomerManagement.Api.Services.Interfaces;
using Microsoft.Extensions.Options;

namespace CustomerManagement.Api.Services
{
    /// <summary>Read-only customer lookups for the AI Customer Assistant (research.md R3, R4).</summary>
    public class CustomerLookupService : ICustomerLookupService
    {
        public const int MinSearchLength = 2;
        public const int MaxSearchLength = 100;

        private readonly ICustomerRepository _repository;
        private readonly int _maxSearchResults;

        public CustomerLookupService(ICustomerRepository repository, IOptions<AiAssistantOptions> options)
        {
            _repository = repository;
            _maxSearchResults = options.Value.MaxSearchResults;
        }

        public Task<int> CountActiveAsync(CancellationToken cancellationToken)
        {
            return _repository.CountActiveAsync(cancellationToken);
        }

        public async Task<LookupResult<CustomerSearchResult>> SearchActiveByNameAsync(
            string name, CancellationToken cancellationToken)
        {
            var term = (name ?? string.Empty).Trim();

            if (term.Length < MinSearchLength)
                return LookupResult<CustomerSearchResult>.Fail($"Search text must be at least {MinSearchLength} characters.");
            if (term.Length > MaxSearchLength)
                return LookupResult<CustomerSearchResult>.Fail($"Search text must be at most {MaxSearchLength} characters.");

            // "Take N+1": one extra row tells us more exist, without a second COUNT query (R4).
            var customers = await _repository.SearchActiveByNameAsync(term, _maxSearchResults + 1, cancellationToken);

            var summaries = customers.Take(_maxSearchResults).Select(ToSummary).ToList();
            return LookupResult<CustomerSearchResult>.Ok(
                new CustomerSearchResult(term, summaries, HasMore: customers.Count > _maxSearchResults));
        }

        public async Task<LookupResult<CustomerSummaryDto?>> GetActiveByIdAsync(int id, CancellationToken cancellationToken)
        {
            if (id <= 0)
                return LookupResult<CustomerSummaryDto?>.Fail("Customer ID must be a positive whole number.");

            cancellationToken.ThrowIfCancellationRequested();

            // Reuses the existing method, which already returns active customers only. It has no
            // CancellationToken, and its signature stays unchanged (research.md R4 note).
            var customer = await _repository.GetByIdAsync(id);

            return LookupResult<CustomerSummaryDto?>.Ok(customer is null ? null : ToSummary(customer));
        }

        /// <summary>The only mapping the AI ever sees: no email, no phone (FR-019).</summary>
        private static CustomerSummaryDto ToSummary(Customer customer) => new()
        {
            Id = customer.Id,
            FirstName = customer.FirstName,
            LastName = customer.LastName,
            IsActive = customer.IsActive,
            CreatedAt = customer.CreatedAt
        };
    }
}
