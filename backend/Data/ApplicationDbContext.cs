using CustomerManagement.Api.Models;
using CustomerManagement.Api.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CustomerManagement.Api.Data
{
    public class ApplicationDbContext : DbContext
    {
        private readonly ITenantService _tenantService;

        public ApplicationDbContext(
            DbContextOptions<ApplicationDbContext> options,
            ITenantService tenantService)
            : base(options)
        {
            _tenantService = tenantService;
        }

        public Guid? CurrentTenantId =>
            _tenantService.GetTenantId();

        public DbSet<Customer> Customers => Set<Customer>();

        public DbSet<User> Users => Set<User>();

        public DbSet<Tenant> Tenants => Set<Tenant>();

        public DbSet<RefreshToken> RefreshTokens
            => Set<RefreshToken>();

        protected override void OnModelCreating(
            ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.ApplyConfigurationsFromAssembly(
                typeof(ApplicationDbContext).Assembly);

            modelBuilder.Entity<Customer>()
                .HasQueryFilter(c =>
                    CurrentTenantId.HasValue &&
                    c.TenantId == CurrentTenantId);
        }
    }
}