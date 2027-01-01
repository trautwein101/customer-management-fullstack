namespace CustomerManagement.Api.Auth
{
    public record AuthenticationResult(
        AccessTokenResult AccessToken,
        string RefreshToken,
        DateTime RefreshTokenExpiresAt);
}