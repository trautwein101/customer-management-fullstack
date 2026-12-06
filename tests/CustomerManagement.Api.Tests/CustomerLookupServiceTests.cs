using CustomerManagement.Api.Models;
using CustomerManagement.Api.Options;
using CustomerManagement.Api.Repositories.Interfaces;
using CustomerManagement.Api.Services;
using Moq;
using OptionsFactory = Microsoft.Extensions.Options.Options;

namespace CustomerManagement.Api.Tests
{
    /// <summary>
    /// The read-only lookup service the AI tools depend on (research.md R3, R4).
    /// T023 (count), T058 (search), T067 (by ID).
    /// </summary>
    public class CustomerLookupServiceTests
    {
        private const int MaxSearchResults = 10;

        private readonly Mock<ICustomerRepository> _repository = new();

        private CustomerLookupService CreateService() =>
            new(_repository.Object, OptionsFactory.Create(new AiAssistantOptions
            {
                Provider = "Simulated",
                Model = "simulated-v1",
                MaxOutputTokens = 2048,
                MaxToolIterations = 3,
                TimeoutSeconds = 30,
                MaxQuestionsPerMinute = 10,
                MaxSearchResults = MaxSearchResults
            }));

        // ---------- T023: count ----------

        [Fact]
        public async Task CountActiveAsync_ReturnsRepositoryCount()
        {
            // Arrange
            using var cts = new CancellationTokenSource();
            _repository
                .Setup(r => r.CountActiveAsync(cts.Token))
                .ReturnsAsync(12);

            // Act
            var count = await CreateService().CountActiveAsync(cts.Token);

            // Assert: the value and the cancellation token are passed through unchanged
            Assert.Equal(12, count);
            _repository.Verify(r => r.CountActiveAsync(cts.Token), Times.Once);
            _repository.VerifyNoOtherCalls(); // read-only: nothing else on the repository is touched
        }

        // ---------- T058: search by name ----------

        [Fact]
        public async Task Search_TrimsTheTerm()
        {
            _repository
                .Setup(r => r.SearchActiveByNameAsync("smi", It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync([]);

            var result = await CreateService().SearchActiveByNameAsync("  smi  ", CancellationToken.None);

            Assert.Null(result.Error);
            Assert.Equal("smi", result.Value!.SearchTerm);
        }

        [Theory]
        [InlineData("")]
        [InlineData("s")]
        [InlineData("   s   ")]
        public async Task Search_TermShorterThan2_ReturnsError_WithoutCallingRepository(string term)
        {
            var result = await CreateService().SearchActiveByNameAsync(term, CancellationToken.None);

            Assert.Equal("Search text must be at least 2 characters.", result.Error);
            _repository.VerifyNoOtherCalls();
        }

        [Fact]
        public async Task Search_TermLongerThan100_ReturnsError_WithoutCallingRepository()
        {
            var result = await CreateService().SearchActiveByNameAsync(new string('a', 101), CancellationToken.None);

            Assert.Equal("Search text must be at most 100 characters.", result.Error);
            _repository.VerifyNoOtherCalls();
        }

        [Fact]
        public async Task Search_AsksForOneExtra_AndReportsHasMore()
        {
            var eleven = Enumerable.Range(1, MaxSearchResults + 1).Select(id => Customer(id)).ToList();
            _repository
                .Setup(r => r.SearchActiveByNameAsync("smith", MaxSearchResults + 1, It.IsAny<CancellationToken>()))
                .ReturnsAsync(eleven);

            var result = await CreateService().SearchActiveByNameAsync("smith", CancellationToken.None);

            Assert.Equal(MaxSearchResults, result.Value!.Customers.Count);
            Assert.True(result.Value.HasMore);
        }

        [Fact]
        public async Task Search_MapsToCustomerSummaryDto()
        {
            var created = new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc);
            _repository
                .Setup(r => r.SearchActiveByNameAsync("smith", It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync([Customer(5, "Ana", "Smith", created)]);

            var result = await CreateService().SearchActiveByNameAsync("smith", CancellationToken.None);

            var summary = Assert.Single(result.Value!.Customers);
            Assert.Equal(5, summary.Id);
            Assert.Equal("Ana", summary.FirstName);
            Assert.Equal("Smith", summary.LastName);
            Assert.True(summary.IsActive);
            Assert.Equal(created, summary.CreatedAt);
            Assert.False(result.Value.HasMore);
        }

        // ---------- T067: by ID ----------

        [Theory]
        [InlineData(0)]
        [InlineData(-3)]
        public async Task GetById_NotPositive_ReturnsError_WithoutCallingRepository(int id)
        {
            var result = await CreateService().GetActiveByIdAsync(id, CancellationToken.None);

            Assert.Equal("Customer ID must be a positive whole number.", result.Error);
            _repository.VerifyNoOtherCalls();
        }

        [Fact]
        public async Task GetById_RepositoryReturnsNull_ReturnsNotFound()
        {
            _repository.Setup(r => r.GetByIdAsync(999)).ReturnsAsync((Customer?)null);

            var result = await CreateService().GetActiveByIdAsync(999, CancellationToken.None);

            Assert.Null(result.Error);
            Assert.Null(result.Value);
        }

        [Fact]
        public async Task GetById_ActiveCustomer_MapsToCustomerSummaryDto()
        {
            var created = new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc);
            _repository.Setup(r => r.GetByIdAsync(42)).ReturnsAsync(Customer(42, "Maria", "Lopez", created));

            var result = await CreateService().GetActiveByIdAsync(42, CancellationToken.None);

            Assert.Equal(42, result.Value!.Id);
            Assert.Equal("Maria", result.Value.FirstName);
            Assert.Equal("Lopez", result.Value.LastName);
            Assert.Equal(created, result.Value.CreatedAt);
        }

        // ---------- Helpers ----------

        private static Customer Customer(int id, string first = "Ana", string last = "Smith", DateTime? created = null) =>
            new()
            {
                Id = id,
                FirstName = first,
                LastName = last,
                Email = $"private{id}@example.com",
                PhoneNumber = "555-0100",
                IsActive = true,
                CreatedAt = created ?? DateTime.UtcNow
            };
    }
}
