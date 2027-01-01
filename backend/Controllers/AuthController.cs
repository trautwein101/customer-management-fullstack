using CustomerManagement.Api.Auth;
using CustomerManagement.Api.DTOs;
using CustomerManagement.Api.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CustomerManagement.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthController : ControllerBase
    {
        private readonly IAuthService _authService;

        public AuthController(IAuthService authService)
        {
            _authService = authService;
        }

        [HttpPost("login")]
        [AllowAnonymous]
        public async Task<ActionResult<LoginResponseDto>> Login(
            [FromBody] LoginDto loginDto,
            CancellationToken cancellationToken)
        {
            if (!HasCsrfHeader())
            {
                return BadRequest("Missing required request header.");
            }

            var result = await _authService.LoginAsync(
                loginDto,
                cancellationToken);

            if (result == null)
            {
                return Unauthorized();
            }

            SetRefreshTokenCookie(result);

            Response.Headers["Cache-Control"] = "no-store";

            return Ok(new LoginResponseDto
            {
                AccessToken = result.AccessToken.AccessToken,
                ExpiresAt = result.AccessToken.ExpiresAt
            });
        }

        [HttpPost("refresh")]
        [AllowAnonymous]
        public async Task<ActionResult<LoginResponseDto>> Refresh(
            CancellationToken cancellationToken)
        {
            if (!HasCsrfHeader())
            {
                return BadRequest("Missing required request header.");
            }

            if (!Request.Cookies.TryGetValue(
                    RefreshTokenCookie.Name,
                    out var rawRefreshToken) ||
                string.IsNullOrWhiteSpace(rawRefreshToken))
            {
                return Unauthorized();
            }

            var result = await _authService.RefreshAsync(
                rawRefreshToken,
                cancellationToken);

            if (result == null)
            {
                return Unauthorized();
            }

            SetRefreshTokenCookie(result);

            Response.Headers["Cache-Control"] = "no-store";

            return Ok(new LoginResponseDto
            {
                AccessToken = result.AccessToken.AccessToken,
                ExpiresAt = result.AccessToken.ExpiresAt
            });
        }


        [HttpPost("logout")]
        [AllowAnonymous]
        public async Task<IActionResult> Logout(
            CancellationToken cancellationToken)
        {
            if (!HasCsrfHeader())
            {
                return BadRequest("Missing required request header.");
            }

            if (Request.Cookies.TryGetValue(
                    RefreshTokenCookie.Name,
                    out var rawRefreshToken) &&
                !string.IsNullOrWhiteSpace(rawRefreshToken))
            {
                await _authService.LogoutAsync(
                    rawRefreshToken,
                    cancellationToken);
            }

            DeleteRefreshTokenCookie();

            Response.Headers["Cache-Control"] = "no-store";

            return NoContent();
        }


        private void SetRefreshTokenCookie(
            AuthenticationResult result)
        {
            Response.Cookies.Append(
                RefreshTokenCookie.Name,
                result.RefreshToken,
                RefreshTokenCookie.CreateOptions(
                    result.RefreshTokenExpiresAt));
        }


        private void DeleteRefreshTokenCookie()
        {
            Response.Cookies.Delete(
                RefreshTokenCookie.Name,
                RefreshTokenCookie.CreateDeleteOptions());
        }

        private bool HasCsrfHeader()
        {
            return Request.Headers.TryGetValue(
                       "X-CSRF-Protection",
                       out var value) &&
                   value.Count == 1 &&
                   value[0] == "1";
        }
    }
}