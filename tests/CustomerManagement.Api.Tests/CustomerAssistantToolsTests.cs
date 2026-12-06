using System.Text.Json;
using CustomerManagement.Api.Assistant;
using CustomerManagement.Api.DTOs;
using CustomerManagement.Api.Services;
using CustomerManagement.Api.Services.Interfaces;
using Microsoft.Extensions.AI;
using Moq;

namespace CustomerManagement.Api.Tests
{
    /// <summary>
    /// T024: the approved AI tools (contracts/assistant-tools.md). The tools are invoked directly
    /// through their AIFunction, exactly as MEAI's tool loop invokes them.
    /// </summary>
    public class CustomerAssistantToolsTests
    {
        [Fact]
        public async Task CountTool_ReturnsActiveCustomerCount_AndRecordsToolCall()
        {
            // Arrange
            var (tools, context) = CreateTools(activeCount: 12);
            var countTool = GetTool(tools, CustomerAssistantTools.CountToolName);

            // Act
            var json = await InvokeAsJsonAsync(countTool);

            // Assert: the contract shape { "activeCustomerCount": 12 }
            Assert.Equal(12, json.GetProperty("activeCustomerCount").GetInt32());
            Assert.Equal([CustomerAssistantTools.CountToolName], context.ToolsUsed);
        }

        [Fact]
        public void GetApprovedTools_ReturnsExactlyTheApprovedToolNames()
        {
            var (tools, _) = CreateTools(activeCount: 0);

            var names = tools.GetApprovedTools().Select(t => t.Name).ToList();

            // FR-012: the allowlist, exactly these 3 names.
            Assert.Equal(["get_active_customer_count", "search_active_customers_by_name", "get_active_customer_by_id"], names);
        }

        // ---------- T068: get_active_customer_by_id ----------

        [Fact]
        public async Task ByIdTool_Found_ReturnsSummary_AndRecordsRetrievedAndQueriedId()
        {
            var (tools, context) = CreateTools(activeCount: 0, byId: LookupResult<CustomerSummaryDto?>.Ok(Summary(42)));

            var json = await InvokeAsJsonAsync(GetTool(tools, CustomerAssistantTools.ByIdToolName), ("customerId", 42));

            Assert.Equal(42, json.GetProperty("id").GetInt32());
            Assert.Contains(42, context.RetrievedCustomerIds);
            Assert.Contains(42, context.QueriedCustomerIds);
            Assert.Equal([CustomerAssistantTools.ByIdToolName], context.ToolsUsed);
            Assert.False(context.NoMatchFound);
        }

        [Fact]
        public async Task ByIdTool_NotFound_ReturnsFoundFalse_RecordsQueriedId_AndSetsNoMatch()
        {
            var (tools, context) = CreateTools(activeCount: 0, byId: LookupResult<CustomerSummaryDto?>.Ok(null));

            var json = await InvokeAsJsonAsync(GetTool(tools, CustomerAssistantTools.ByIdToolName), ("customerId", 999));

            Assert.False(json.GetProperty("found").GetBoolean());
            Assert.Contains(999, context.QueriedCustomerIds);
            Assert.Empty(context.RetrievedCustomerIds);
            Assert.True(context.NoMatchFound);
        }

        [Fact]
        public async Task ByIdTool_InvalidId_ReturnsErrorObject()
        {
            var (tools, context) = CreateTools(activeCount: 0,
                byId: LookupResult<CustomerSummaryDto?>.Fail("Customer ID must be a positive whole number."));

            var json = await InvokeAsJsonAsync(GetTool(tools, CustomerAssistantTools.ByIdToolName), ("customerId", -3));

            Assert.Equal("Customer ID must be a positive whole number.", json.GetProperty("error").GetString());
            Assert.False(context.NoMatchFound);
        }

        [Fact]
        public async Task ByIdTool_Output_HasNoContactDetails()
        {
            var (tools, _) = CreateTools(activeCount: 0, byId: LookupResult<CustomerSummaryDto?>.Ok(Summary(42)));

            var json = await InvokeAsJsonAsync(GetTool(tools, CustomerAssistantTools.ByIdToolName), ("customerId", 42));

            Assert.DoesNotContain("email", json.GetRawText(), StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("phone", json.GetRawText(), StringComparison.OrdinalIgnoreCase);
        }

        // ---------- T059: search_active_customers_by_name ----------

        [Fact]
        public async Task SearchTool_ReturnsResult_AndRecordsEveryReturnedId()
        {
            var (tools, context) = CreateTools(activeCount: 0, search: Found("smi", [Summary(5), Summary(8)]));

            var json = await InvokeAsJsonAsync(GetTool(tools, CustomerAssistantTools.SearchToolName), ("name", "smi"));

            Assert.Equal("smi", json.GetProperty("searchTerm").GetString());
            Assert.Equal(2, json.GetProperty("customers").GetArrayLength());
            Assert.False(json.GetProperty("hasMore").GetBoolean());
            Assert.Equal([5, 8], context.RetrievedCustomerIds.Order());
            Assert.Equal([CustomerAssistantTools.SearchToolName], context.ToolsUsed);
            Assert.False(context.NoMatchFound);
        }

        [Fact]
        public async Task SearchTool_InvalidTerm_ReturnsErrorObject()
        {
            var (tools, context) = CreateTools(activeCount: 0,
                search: LookupResult<CustomerSearchResult>.Fail("Search text must be at least 2 characters."));

            var json = await InvokeAsJsonAsync(GetTool(tools, CustomerAssistantTools.SearchToolName), ("name", "s"));

            Assert.Equal("Search text must be at least 2 characters.", json.GetProperty("error").GetString());
            Assert.False(context.NoMatchFound);
        }

        [Fact]
        public async Task SearchTool_ZeroResults_SetsNoMatchFound()
        {
            var (tools, context) = CreateTools(activeCount: 0, search: Found("Zebulon", []));

            await InvokeAsJsonAsync(GetTool(tools, CustomerAssistantTools.SearchToolName), ("name", "Zebulon"));

            Assert.True(context.NoMatchFound);
        }

        [Fact]
        public async Task SearchTool_Output_HasNoContactDetails()
        {
            var (tools, _) = CreateTools(activeCount: 0, search: Found("smi", [Summary(5)]));

            var json = await InvokeAsJsonAsync(GetTool(tools, CustomerAssistantTools.SearchToolName), ("name", "smi"));

            Assert.DoesNotContain("email", json.GetRawText(), StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("phone", json.GetRawText(), StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public async Task CountTool_Output_HasNoContactDetails()
        {
            var (tools, _) = CreateTools(activeCount: 12);
            var countTool = GetTool(tools, CustomerAssistantTools.CountToolName);

            var json = await InvokeAsJsonAsync(countTool);
            var serialized = json.GetRawText();

            // FR-019 / SC-006: nothing sent to the AI client may contain contact details
            Assert.DoesNotContain("email", serialized, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("phone", serialized, StringComparison.OrdinalIgnoreCase);
        }

        // ---------- Helpers ----------

        private static (CustomerAssistantTools Tools, AssistantToolContext Context) CreateTools(
            int activeCount,
            LookupResult<CustomerSearchResult>? search = null,
            LookupResult<CustomerSummaryDto?>? byId = null)
        {
            var lookup = new Mock<ICustomerLookupService>();
            lookup.Setup(l => l.CountActiveAsync(It.IsAny<CancellationToken>())).ReturnsAsync(activeCount);
            if (search is not null)
            {
                lookup.Setup(l => l.SearchActiveByNameAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync(search);
            }
            if (byId is not null)
            {
                lookup.Setup(l => l.GetActiveByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync(byId);
            }

            var context = new AssistantToolContext();
            return (new CustomerAssistantTools(lookup.Object, context), context);
        }

        private static LookupResult<CustomerSearchResult> Found(string term, List<CustomerSummaryDto> customers) =>
            LookupResult<CustomerSearchResult>.Ok(new CustomerSearchResult(term, customers, HasMore: false));

        private static CustomerSummaryDto Summary(int id) => new()
        {
            Id = id,
            FirstName = "Ana",
            LastName = "Smith",
            IsActive = true,
            CreatedAt = new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc)
        };

        private static AIFunction GetTool(CustomerAssistantTools tools, string name) =>
            tools.GetApprovedTools().OfType<AIFunction>().Single(t => t.Name == name);

        private static async Task<JsonElement> InvokeAsJsonAsync(AIFunction tool, params (string Name, object? Value)[] arguments)
        {
            var args = new AIFunctionArguments();
            foreach (var (name, value) in arguments)
            {
                args[name] = value;
            }

            var result = await tool.InvokeAsync(args);
            return result is JsonElement element ? element : JsonSerializer.SerializeToElement(result);
        }
    }
}
