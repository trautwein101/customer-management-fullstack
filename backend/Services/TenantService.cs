using CustomerManagement.Api.Auth;
using CustomerManagement.Api.Services.Interfaces;

namespace CustomerManagement.Api.Services
{
    public class TenantService : ITenantService
    {
        private readonly IHttpContextAccessor _httpContextAccessor;

        public TenantService(
            IHttpContextAccessor httpContextAccessor)
        {
            _httpContextAccessor = httpContextAccessor;
        }

        public Guid? GetTenantId()
        {
            var user = _httpContextAccessor.HttpContext?.User;

            if (user?.Identity?.IsAuthenticated != true)
            {
                return null;
            }

            var tenantClaim = user.FindFirst(
                CustomClaimTypes.TenantId)?.Value;

            if (Guid.TryParse(tenantClaim, out var tenantId)
                && tenantId != Guid.Empty)
            {
                return tenantId;
            }

            return null;
        }
    }
}