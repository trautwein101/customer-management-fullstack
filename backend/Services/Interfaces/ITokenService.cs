using CustomerManagement.Api.Auth;
using CustomerManagement.Api.Models;

namespace CustomerManagement.Api.Services.Interfaces
{
    public interface ITokenService
    {
        AccessTokenResult GenerateAccessToken(User user);

        string GenerateRefreshToken();

        string HashRefreshToken(string refreshToken);
    }
}