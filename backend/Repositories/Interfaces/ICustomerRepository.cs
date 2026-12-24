using CustomerManagement.Api.Models;

namespace CustomerManagement.Api.Repositories.Interfaces
{
    public interface ICustomerRepository
    {
        Task<List<Customer>> GetAllAsync();
        Task<Customer?> GetByIdAsync(int id);
        Task<Customer> AddAsync(Customer customer);
        Task UpdateAsync(Customer customer);
        Task DeleteAsync(Customer customer);

        Task<List<Customer>> GetInactiveAsync();

        // Updates only IsActive. Returns false when no customer has that ID.
        Task<bool> SetActiveAsync(int id, bool isActive);

        // AI Customer Assistant (read-only): counted in the database, not by loading rows
        Task<int> CountActiveAsync(CancellationToken cancellationToken);

        // AI Customer Assistant (read-only): case-insensitive partial match on first or last name
        Task<List<Customer>> SearchActiveByNameAsync(string term, int take, CancellationToken cancellationToken);

    }
}
