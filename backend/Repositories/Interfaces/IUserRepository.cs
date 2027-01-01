using CustomerManagement.Api.Models;

namespace CustomerManagement.Api.Repositories.Interfaces
{
    public interface IUserRepository
    {
        Task<User?> GetByIdAsync(
            Guid id,
            CancellationToken cancellationToken = default);

        Task<User?> GetByUsernameAsync(
            string username,
            CancellationToken cancellationToken = default);
    }
}