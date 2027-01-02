namespace CustomerManagement.Api.Models
{
    public class User
    {
        public Guid Id { get; set; } = Guid.NewGuid();

        public string Username { get; set; } = string.Empty;

        public string PasswordHash { get; set; } = string.Empty;

        public string Role { get; set; } = "User";

        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public Guid TenantId { get; set; }

        //Navigation Propery
        public ICollection<RefreshToken> RefreshTokens { get; set; }
                = new List<RefreshToken>();

        public Tenant Tenant { get; set; } = null!;

    }
}
