using CustomerManagement.Api.Options;
using CustomerManagement.Api.Services;
using Microsoft.AspNetCore.WebUtilities;
using OptionsFactory = Microsoft.Extensions.Options.Options;

namespace CustomerManagement.Api.Tests.Services
{
    public class RefreshTokenGenerationTests
    {
        private readonly TokenService _tokenService;


        public RefreshTokenGenerationTests()
        {
            var options = OptionsFactory.Create(new JwtOptions());
            _tokenService = new TokenService(options);
        }

        [Fact]
        public void GenerateRefreshToken_ReturnsExpectedLength()
        {
            var token = _tokenService.GenerateRefreshToken();

            Assert.Equal(86, token.Length);
        }

        [Fact]
        public void GenerateRefreshToken_ReturnsDifferentTokens()
        {
            var firstToken = _tokenService.GenerateRefreshToken();

            var secondToken = _tokenService.GenerateRefreshToken();

            Assert.NotEqual(firstToken, secondToken);
        }

        [Fact]
        public void GenerateRefreshToken_ReturnsUrlSafeCharacters()
        {
            var token = _tokenService.GenerateRefreshToken();

            Assert.Matches("^[A-Za-z0-9_-]+$", token);
        }

        [Fact]
        public void GenerateRefreshToken_DecodesTo64Bytes()
        {
            var token = _tokenService.GenerateRefreshToken();

            var bytes = WebEncoders.Base64UrlDecode(token);

            Assert.Equal(64, bytes.Length);
        }


        [Fact]
        public void HashRefreshToken_ReturnsExpectedLength()
        {
            var token = _tokenService.GenerateRefreshToken();

            var hash = _tokenService.HashRefreshToken(token);

            Assert.Equal(64, hash.Length);
        }

        [Fact]
        public void HashRefreshToken_SameInputReturnsSameHash()
        {
            var token = _tokenService.GenerateRefreshToken();

            var firstHash = _tokenService.HashRefreshToken(token);
            var secondHash = _tokenService.HashRefreshToken(token);

            Assert.Equal(firstHash, secondHash);
        }

        [Fact]
        public void HashRefreshToken_DifferentInputsReturnDifferentHashes()
        {
            var firstHash = _tokenService.HashRefreshToken("token-one");
            var secondHash = _tokenService.HashRefreshToken("token-two");

            Assert.NotEqual(firstHash, secondHash);
        }

        [Fact]
        public void HashRefreshToken_ReturnsExpectedSha256Hash()
        {
            var hash = _tokenService.HashRefreshToken("abc");

            Assert.Equal(
                "BA7816BF8F01CFEA414140DE5DAE2223B00361A396177A9CB410FF61F20015AD",
                hash);
        }
    }
}