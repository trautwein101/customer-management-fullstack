namespace CustomerManagement.Api.Assistant
{
    /// <summary>
    /// Per-request record of what the approved tools did (data-model.md, research.md R6).
    /// Registered as a SCOPED service (one instance per HTTP request), filled by the tools while
    /// the tool loop runs, then read by AssistantService for:
    ///   - the grounding check (an ID in the answer must be retrieved OR queried),
    ///   - the NoMatch outcome (derived in code, no model tag),
    ///   - the audit log (tools used, number of customers returned).
    /// Tool calls within one request run one at a time (MEAI's default), so plain collections
    /// are sufficient.
    /// </summary>
    public class AssistantToolContext
    {
        private readonly List<string> _toolsUsed = [];
        private readonly HashSet<int> _retrievedCustomerIds = [];
        private readonly HashSet<int> _queriedCustomerIds = [];

        /// <summary>Names of the tools that ran, in order.</summary>
        public IReadOnlyList<string> ToolsUsed => _toolsUsed;

        /// <summary>IDs of customers the tools returned.</summary>
        public IReadOnlySet<int> RetrievedCustomerIds => _retrievedCustomerIds;

        /// <summary>IDs the tools were asked about (found or not), e.g. get_active_customer_by_id(999).</summary>
        public IReadOnlySet<int> QueriedCustomerIds => _queriedCustomerIds;

        /// <summary>True when a search returned 0 results or a looked-up ID wasn't found.</summary>
        public bool NoMatchFound { get; private set; }

        public void RecordToolCall(string toolName)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(toolName);
            _toolsUsed.Add(toolName);
        }

        public void RecordRetrievedCustomer(int customerId) => _retrievedCustomerIds.Add(customerId);

        public void RecordRetrievedCustomers(IEnumerable<int> customerIds)
        {
            ArgumentNullException.ThrowIfNull(customerIds);
            _retrievedCustomerIds.UnionWith(customerIds);
        }

        public void RecordQueriedCustomer(int customerId) => _queriedCustomerIds.Add(customerId);

        public void RecordNoMatch() => NoMatchFound = true;
    }
}
