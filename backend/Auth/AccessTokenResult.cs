namespace CustomerManagement.Api.Auth
{
    public record AccessTokenResult(
        string AccessToken,
        DateTime ExpiresAt);
}