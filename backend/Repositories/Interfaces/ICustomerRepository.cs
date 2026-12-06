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

        // AI Customer Assistant (read-only): counted in the database, not by loading rows
        Task<int> CountActiveAsync(CancellationToken cancellationToken);

        // AI Customer Assistant (read-only): case-insensitive partial match on first or last name
        Task<List<Customer>> SearchActiveByNameAsync(string term, int take, CancellationToken cancellationToken);

    }
}
