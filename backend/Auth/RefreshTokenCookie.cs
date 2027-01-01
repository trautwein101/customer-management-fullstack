using Microsoft.AspNetCore.Http;

namespace CustomerManagement.Api.Auth
{
    public static class RefreshTokenCookie
    {
        public const string Name = "refreshToken";

        public static CookieOptions CreateOptions(
            DateTime expiresAt)
        {
            return new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
                SameSite = SameSiteMode.Strict,
                Expires = new DateTimeOffset(expiresAt),
                Path = "/api/Auth",
                IsEssential = true
            };
        }

        public static CookieOptions CreateDeleteOptions()
        {
            return new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
                SameSite = SameSiteMode.Strict,
                Path = "/api/Auth",
                IsEssential = true
            };
        }
    }
}