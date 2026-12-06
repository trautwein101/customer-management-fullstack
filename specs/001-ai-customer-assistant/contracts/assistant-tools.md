# Contract: AI Tools (the allowlist, FR-012)

The tools are registered with `AIFunctionFactory.Create`. No other function is ever sent to the
model. All are read-only and active customers only.

| Tool name | Description given to the model | Parameters | Returns |
|---|---|---|---|
| `get_active_customer_count` | Returns the number of active customers. | none | `{ "activeCustomerCount": 12 }` |
| `search_active_customers_by_name` | Finds active customers whose first or last name contains the text (case-insensitive). At most 10 results. | `name: string` (2–100 characters) | `CustomerSearchResult`, or `{ "error": "Search text must be at least 2 characters." }` |
| `get_active_customer_by_id` | Gets one active customer by numeric ID. | `customerId: int` (>0) | `CustomerSummaryDto`, `{ "found": false }`, or `{ "error": "Customer ID must be a positive whole number." }` |

**Rules**:
- Invalid arguments return an `error` object rather than throwing, so the model can explain the
  problem to the user.
- Every returned customer ID is added to `AssistantToolContext.RetrievedCustomerIds`.
- Every ID passed to `get_active_customer_by_id` is added to `AssistantToolContext.QueriedCustomerIds`,
  so a reply such as "No active customer with ID 999 was found" passes the grounding check.
- A search with 0 results, or an ID that isn't found, sets `AssistantToolContext.NoMatchFound`.
- At most 3 model round-trips per question.
- The tools are the same for every provider. The simulated provider (contracts/simulated-scenarios.md)
  requests them by these exact names and argument names (`name`, `customerId`), and only when they
  are in `ChatOptions.Tools`.

**Outcome tag** (a system prompt convention): the model may begin its answer with `[DECLINED]` or
`[UNSUPPORTED]`. The service removes the tag and sets `Outcome`. There is no `[NO_MATCH]` tag:
`NoMatch` is derived in code from `AssistantToolContext.NoMatchFound` (data-model.md). With no tag
and no match flag, the outcome is `Answered`.
