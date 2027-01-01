using CustomerManagement.Api.Data;
using CustomerManagement.Api.Models;
using CustomerManagement.Api.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CustomerManagement.Api.Repositories
{
    public class UserRepository : IUserRepository
    {
        private readonly ApplicationDbContext _context;

        public UserRepository(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<User?> GetByIdAsync(
            Guid id,
            CancellationToken cancellationToken = default)
        {
            return await _context.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    u => u.Id == id,
                    cancellationToken);
        }

        public async Task<User?> GetByUsernameAsync(
            string username,
            CancellationToken cancellationToken = default)
        {
            var normalizedUsername =
                username.Trim().ToLowerInvariant();

            return await _context.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    u => u.Username == normalizedUsername,
                    cancellationToken);
        }
    }
}