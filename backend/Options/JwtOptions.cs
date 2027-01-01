using System.ComponentModel.DataAnnotations;

namespace CustomerManagement.Api.Options
{
    public class JwtOptions
    {
        public const string SectionName = "Jwt";

        [Required]
        public string Key { get; set; } = string.Empty;

        [Required]
        public string Issuer { get; set; } = string.Empty;

        [Required]
        public string Audience { get; set; } = string.Empty;

        [Range(1, 60)]
        public int AccessTokenExpirationMinutes { get; set; } = 15;

        [Range(1, 90)]
        public int RefreshTokenExpirationDays { get; set; } = 7;
    }
}