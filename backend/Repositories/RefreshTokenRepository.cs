using CustomerManagement.Api.Data;
using CustomerManagement.Api.Models;
using CustomerManagement.Api.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CustomerManagement.Api.Repositories
{
    public class RefreshTokenRepository
        : IRefreshTokenRepository
    {
        private readonly ApplicationDbContext _context;

        public RefreshTokenRepository(
            ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<RefreshToken?> GetByHashAsync(
            string tokenHash,
            CancellationToken cancellationToken = default)
        {
            return await _context.RefreshTokens
                .Include(rt => rt.User)
                .FirstOrDefaultAsync(
                    rt => rt.TokenHash == tokenHash,
                    cancellationToken);
        }

        public async Task<List<RefreshToken>> GetByFamilyIdAsync(
            Guid tokenFamilyId,
            CancellationToken cancellationToken = default)
        {
            return await _context.RefreshTokens
                .Where(rt => rt.TokenFamilyId == tokenFamilyId)
                .ToListAsync(cancellationToken);
        }

        public async Task<List<RefreshToken>> GetByUserIdAsync(
            Guid userId,
            CancellationToken cancellationToken = default)
        {
            return await _context.RefreshTokens
                .Where(rt => rt.UserId == userId)
                .ToListAsync(cancellationToken);
        }

        public void Add(RefreshToken refreshToken)
        {
            _context.RefreshTokens.Add(refreshToken);
        }

        public async Task SaveChangesAsync(
            CancellationToken cancellationToken = default)
        {
            await _context.SaveChangesAsync(cancellationToken);
        }

        public async Task<int> RevokeFamilyAsync(
            Guid tokenFamilyId,
            DateTime revokedAt,
            CancellationToken cancellationToken = default)
        {
            return await _context.RefreshTokens
                .Where(rt =>
                    rt.TokenFamilyId == tokenFamilyId &&
                    rt.RevokedAt == null)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(
                        rt => rt.RevokedAt,
                        revokedAt),
                    cancellationToken);
        }

        public void ClearTrackedChanges()
        {
            _context.ChangeTracker.Clear();
        }

    }
}