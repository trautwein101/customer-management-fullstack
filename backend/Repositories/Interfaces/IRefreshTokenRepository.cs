using CustomerManagement.Api.Models;

namespace CustomerManagement.Api.Repositories.Interfaces
{
    public interface IRefreshTokenRepository
    {
        Task<RefreshToken?> GetByHashAsync(
            string tokenHash,
            CancellationToken cancellationToken = default);

        Task<List<RefreshToken>> GetByFamilyIdAsync(
            Guid tokenFamilyId,
            CancellationToken cancellationToken = default);

        Task<List<RefreshToken>> GetByUserIdAsync(
            Guid userId,
            CancellationToken cancellationToken = default);

        void Add(RefreshToken refreshToken);

        Task SaveChangesAsync(
            CancellationToken cancellationToken = default);

        Task<int> RevokeFamilyAsync(
            Guid tokenFamilyId,
            DateTime revokedAt,
            CancellationToken cancellationToken = default);

        void ClearTrackedChanges();

    }
}