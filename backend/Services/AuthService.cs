using CustomerManagement.Api.Auth;
using CustomerManagement.Api.DTOs;
using CustomerManagement.Api.Models;
using CustomerManagement.Api.Options;
using CustomerManagement.Api.Repositories.Interfaces;
using CustomerManagement.Api.Services.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.EntityFrameworkCore;

namespace CustomerManagement.Api.Services
{
    public class AuthService : IAuthService
    {
        private readonly IUserRepository _userRepository;
        private readonly ITokenService _tokenService;
        private readonly IRefreshTokenRepository _refreshTokenRepository;
        private readonly JwtOptions _jwtOptions;

        private readonly PasswordHasher<User> _passwordHasher = new();

        public AuthService(
            IUserRepository userRepository,
            ITokenService tokenService,
            IRefreshTokenRepository refreshTokenRepository,
            IOptions<JwtOptions> jwtOptions)
        {
            _userRepository = userRepository;
            _tokenService = tokenService;
            _refreshTokenRepository = refreshTokenRepository;
            _jwtOptions = jwtOptions.Value;
        }

        public async Task<AuthenticationResult?> LoginAsync(
            LoginDto loginDto,
            CancellationToken cancellationToken = default)
        {
            var user = await _userRepository.GetByUsernameAsync(
                loginDto.Username,
                cancellationToken);

            if (user == null || !user.IsActive)
            {
                return null;
            }

            var result = _passwordHasher.VerifyHashedPassword(
                user,
                user.PasswordHash,
                loginDto.Password);

            if (result == PasswordVerificationResult.Failed)
            {
                return null;
            }

            var accessToken =
                _tokenService.GenerateAccessToken(user);

            var rawRefreshToken =
                _tokenService.GenerateRefreshToken();

            var refreshTokenHash =
                _tokenService.HashRefreshToken(rawRefreshToken);

            var now = DateTime.UtcNow;

            var refreshToken = new RefreshToken
            {
                UserId = user.Id,
                TokenHash = refreshTokenHash,
                TokenFamilyId = Guid.NewGuid(),
                CreatedAt = now,
                ExpiresAt = now.AddDays(
                    _jwtOptions.RefreshTokenExpirationDays)
            };

            _refreshTokenRepository.Add(refreshToken);

            await _refreshTokenRepository.SaveChangesAsync(
                cancellationToken);

            return new AuthenticationResult(
                accessToken,
                rawRefreshToken,
                refreshToken.ExpiresAt);
        }


     public async Task<AuthenticationResult?> RefreshAsync(
     string rawRefreshToken,
     CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(rawRefreshToken))
            {
                return null;
            }

            var tokenHash =
                _tokenService.HashRefreshToken(rawRefreshToken);

            var existingToken =
                await _refreshTokenRepository.GetByHashAsync(
                    tokenHash,
                    cancellationToken);

            if (existingToken == null)
            {
                return null;
            }

            var now = DateTime.UtcNow;

            // Detect reuse of a previously rotated token.
            if (existingToken.RevokedAt.HasValue)
            {
                if (existingToken.ReplacedByTokenId.HasValue)
                {
                    await _refreshTokenRepository.RevokeFamilyAsync(
                        existingToken.TokenFamilyId,
                        now,
                        cancellationToken);
                }

                return null;
            }

            // Reject expired tokens.
            if (existingToken.ExpiresAt <= now)
            {
                return null;
            }

            // Reject inactive users.
            if (!existingToken.User.IsActive)
            {
                return null;
            }

            var accessToken =
                _tokenService.GenerateAccessToken(existingToken.User);

            var newRawRefreshToken =
                _tokenService.GenerateRefreshToken();

            var newRefreshTokenHash =
                _tokenService.HashRefreshToken(newRawRefreshToken);

            var replacementToken = new RefreshToken
            {
                Id = Guid.NewGuid(),
                UserId = existingToken.UserId,
                TokenHash = newRefreshTokenHash,
                TokenFamilyId = existingToken.TokenFamilyId,
                CreatedAt = now,
                ExpiresAt = now.AddDays(
                    _jwtOptions.RefreshTokenExpirationDays)
            };

            existingToken.RevokedAt = now;
            existingToken.ReplacedByTokenId = replacementToken.Id;

            _refreshTokenRepository.Add(replacementToken);

            try
            {
                await _refreshTokenRepository.SaveChangesAsync(
                    cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                var tokenFamilyId = existingToken.TokenFamilyId;

                _refreshTokenRepository.ClearTrackedChanges();

                await _refreshTokenRepository.RevokeFamilyAsync(
                    tokenFamilyId,
                    DateTime.UtcNow,
                    cancellationToken);

                return null;
            }

            return new AuthenticationResult(
                accessToken,
                newRawRefreshToken,
                replacementToken.ExpiresAt);
        }


        public async Task LogoutAsync(
            string rawRefreshToken,
            CancellationToken cancellationToken = default)
                {
                    if (string.IsNullOrWhiteSpace(rawRefreshToken))
                    {
                        return;
                    }

                    var tokenHash =
                        _tokenService.HashRefreshToken(rawRefreshToken);

                    var existingToken =
                        await _refreshTokenRepository.GetByHashAsync(
                            tokenHash,
                            cancellationToken);

                    if (existingToken == null)
                    {
                        return;
                    }

                    await _refreshTokenRepository.RevokeFamilyAsync(
                        existingToken.TokenFamilyId,
                        DateTime.UtcNow,
                        cancellationToken);
                }


    }
}