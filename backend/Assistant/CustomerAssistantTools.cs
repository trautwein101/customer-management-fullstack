using System.ComponentModel;
using System.Text.Json;
using CustomerManagement.Api.Services.Interfaces;
using Microsoft.Extensions.AI;

namespace CustomerManagement.Api.Assistant
{
    /// <summary>
    /// The approved, read-only AI tools (contracts/assistant-tools.md). This is the allowlist
    /// (FR-012): the model can only call what <see cref="GetApprovedTools"/> returns.
    /// Scoped (one per HTTP request) so each tool records into that request's
    /// <see cref="AssistantToolContext"/>.
    /// </summary>
    public sealed class CustomerAssistantTools
    {
        public const string CountToolName = "get_active_customer_count";
        public const string SearchToolName = "search_active_customers_by_name";
        public const string ByIdToolName = "get_active_customer_by_id";

        // camelCase JSON results, matching the contract: { "activeCustomerCount": 12 }.
        // Based on MEAI's defaults, which include the type resolver MEAI requires.
        private static readonly JsonSerializerOptions ResultJson = new(AIJsonUtilities.DefaultOptions)
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        private readonly ICustomerLookupService _lookup;
        private readonly AssistantToolContext _context;

        public CustomerAssistantTools(ICustomerLookupService lookup, AssistantToolContext context)
        {
            _lookup = lookup;
            _context = context;
        }

        /// <summary>The tool definitions sent to the AI client in ChatOptions.Tools.</summary>
        public IList<AITool> GetApprovedTools() =>
        [
            AIFunctionFactory.Create(GetActiveCustomerCountAsync, new AIFunctionFactoryOptions
            {
                Name = CountToolName,
                Description = "Returns the number of active customers.",
                SerializerOptions = ResultJson
            }),
            AIFunctionFactory.Create(SearchActiveCustomersByNameAsync, new AIFunctionFactoryOptions
            {
                Name = SearchToolName,
                Description = "Finds active customers whose first or last name contains the text " +
                              "(case-insensitive). At most 10 results.",
                SerializerOptions = ResultJson
            }),
            AIFunctionFactory.Create(GetActiveCustomerByIdAsync, new AIFunctionFactoryOptions
            {
                Name = ByIdToolName,
                Description = "Gets one active customer by numeric ID.",
                SerializerOptions = ResultJson
            })
        ];

        // The CancellationToken is supplied by the tool loop; it is not a model-visible parameter.
        [Description("Returns the number of active customers.")]
        private async Task<ActiveCustomerCountResult> GetActiveCustomerCountAsync(CancellationToken cancellationToken)
        {
            _context.RecordToolCall(CountToolName);
            var count = await _lookup.CountActiveAsync(cancellationToken);
            return new ActiveCustomerCountResult(count);
        }

        // Returns CustomerSearchResult, or ToolError for invalid input (the model explains it).
        private async Task<object> SearchActiveCustomersByNameAsync(
            [Description("The text to look for in first or last names, 2 to 100 characters.")] string name,
            CancellationToken cancellationToken)
        {
            _context.RecordToolCall(SearchToolName);

            var result = await _lookup.SearchActiveByNameAsync(name, cancellationToken);
            if (result.Error is not null)
            {
                return new ToolError(result.Error);
            }

            var search = result.Value!;
            _context.RecordRetrievedCustomers(search.Customers.Select(c => c.Id));
            if (search.Customers.Count == 0)
            {
                _context.RecordNoMatch();
            }

            return search;
        }

        // Returns CustomerSummaryDto, NotFoundResult or ToolError.
        private async Task<object> GetActiveCustomerByIdAsync(
            [Description("The customer's numeric ID, a positive whole number.")] int customerId,
            CancellationToken cancellationToken)
        {
            _context.RecordToolCall(ByIdToolName);

            // Recorded whether or not it is found, so "No active customer with ID 999 was found"
            // passes the grounding check (research.md R6).
            _context.RecordQueriedCustomer(customerId);

            var result = await _lookup.GetActiveByIdAsync(customerId, cancellationToken);
            if (result.Error is not null)
            {
                return new ToolError(result.Error);
            }

            if (result.Value is null)
            {
                _context.RecordNoMatch();
                return new NotFoundResult(Found: false);
            }

            _context.RecordRetrievedCustomer(result.Value.Id);
            return result.Value;
        }

        /// <summary>Tool result: a count only, never customer records or contact details.</summary>
        public sealed record ActiveCustomerCountResult(int ActiveCustomerCount);

        /// <summary>Tool result for invalid arguments: { "error": "..." }.</summary>
        public sealed record ToolError(string Error);

        /// <summary>Tool result when no active customer has the ID: { "found": false }.</summary>
        public sealed record NotFoundResult(bool Found);
    }
}
