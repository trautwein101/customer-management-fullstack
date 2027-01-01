using CustomerManagement.Api.Auth;
using CustomerManagement.Api.DTOs;

namespace CustomerManagement.Api.Services.Interfaces
{
    public interface IAuthService
    {
        Task<AuthenticationResult?> LoginAsync(
            LoginDto loginDto,
            CancellationToken cancellationToken = default);

        Task<AuthenticationResult?> RefreshAsync(
            string rawRefreshToken,
            CancellationToken cancellationToken = default);

        Task LogoutAsync(
            string rawRefreshToken,
            CancellationToken cancellationToken = default);
    }
}