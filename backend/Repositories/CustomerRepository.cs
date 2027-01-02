using CustomerManagement.Api.Data;
using CustomerManagement.Api.Models;
using CustomerManagement.Api.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CustomerManagement.Api.Repositories
{
    public class CustomerRepository : ICustomerRepository
    {

        private readonly ApplicationDbContext _context;

        public CustomerRepository(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<List<Customer>> GetAllAsync()
        {

            return await _context.Customers
                     .AsNoTracking()
                     .Where(c => c.IsActive)
                     .OrderBy(c => c.LastName)
                     .ToListAsync();

        }

        public async Task<Customer?> GetByIdAsync(int id)
        {
            return await _context.Customers
                            .AsNoTracking()
                            .Where(c => c.IsActive)
                            .FirstOrDefaultAsync(c => c.Id == id);

        }


        public async Task<int> CountActiveAsync(CancellationToken cancellationToken)
        {
            // Translates to SELECT COUNT(*) ... WHERE "IsActive"; no rows are loaded
            return await _context.Customers
                            .AsNoTracking()
                            .Where(c => c.IsActive)
                            .CountAsync(cancellationToken);
        }

        public async Task<List<Customer>> SearchActiveByNameAsync(string term, int take, CancellationToken cancellationToken)
        {
            // research.md R4: EF Core turns the term into a SQL parameter (no injection risk),
            // and ToLower().Contains() translates on PostgreSQL and SQL Server alike.
            var lowerTerm = term.ToLower();

            return await _context.Customers
                            .AsNoTracking()
                            .Where(c => c.IsActive &&
                                        (c.FirstName.ToLower().Contains(lowerTerm) ||
                                         c.LastName.ToLower().Contains(lowerTerm)))
                            .OrderBy(c => c.LastName)
                            .ThenBy(c => c.FirstName)
                            .Take(take)
                            .ToListAsync(cancellationToken);
        }


        public async Task<Customer> AddAsync(Customer customer)
        {
            var tenantId = _context.CurrentTenantId
                ?? throw new UnauthorizedAccessException(
                    "A valid tenant identity is required.");

            customer.TenantId = tenantId;

            _context.Customers.Add(customer);

            await _context.SaveChangesAsync();

            return customer;
        }


        public async Task UpdateAsync(Customer customer)
        {
            var existingCustomer = await _context.Customers
                .FirstOrDefaultAsync(c => c.Id == customer.Id);

            if (existingCustomer == null)
            {
                throw new KeyNotFoundException(
                    $"Customer with ID {customer.Id} was not found.");
            }

            existingCustomer.FirstName = customer.FirstName;
            existingCustomer.LastName = customer.LastName;
            existingCustomer.Email = customer.Email;
            existingCustomer.PhoneNumber = customer.PhoneNumber;
            existingCustomer.IsActive = customer.IsActive;

            await _context.SaveChangesAsync();
        }


        public async Task DeleteAsync(Customer customer)
        {
            var existingCustomer = await _context.Customers
                .FirstOrDefaultAsync(c => c.Id == customer.Id);

            if (existingCustomer == null)
            {
                throw new KeyNotFoundException(
                    $"Customer with ID {customer.Id} was not found.");
            }

            _context.Customers.Remove(existingCustomer);

            await _context.SaveChangesAsync();
        }


        public async Task<List<Customer>> GetInactiveAsync()
        {
            return await _context.Customers
                            .AsNoTracking()
                            .Where(c => !c.IsActive)
                            .OrderBy(c => c.LastName)
                            .ThenBy(c => c.FirstName)
                            .ToListAsync();
        }


        public async Task<bool> SetActiveAsync(int id, bool isActive)
        {
            // One UPDATE of one column, with no entity loaded first, so it cannot
            // overwrite other fields with stale values
            var rowsUpdated = await _context.Customers
                            .Where(c => c.Id == id)
                            .ExecuteUpdateAsync(s => s.SetProperty(c => c.IsActive, isActive));

            return rowsUpdated > 0;
        }


    }
}
