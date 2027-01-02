namespace CustomerManagement.Api.Models
{
    public class Customer
    {

        public int Id { get; set; }

        public string FirstName { get; set; } = string.Empty;

        public string LastName { get; set; } = string.Empty;

        public string Email { get; set; } = string.Empty;

        public string? PhoneNumber { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public Guid TenantId { get; set; }

        public Tenant Tenant { get; set; } = null!;


    }
}
