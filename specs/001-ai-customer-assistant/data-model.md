# Data Model: AI Customer Assistant

There are no database changes. The feature reads the existing `Customer` entity
(`backend/Models/Customer.cs`) through new read-only projections.

| Type | Kind | Fields | Rules |
|---|---|---|---|
| `CustomerSummaryDto` | backend DTO (tool output) | `Id:int`, `FirstName`, `LastName`, `IsActive:bool`, `CreatedAt:DateTime` | **Never** email or phone (FR-019). Built from active customers only. |
| `CustomerSearchResult` | backend record (tool output) | `SearchTerm`, `Customers: CustomerSummaryDto[]` (≤10), `HasMore:bool` | Term trimmed, 2–100 characters |
| `AskAssistantRequestDto` | API input | `Question:string` | `[Required]`, `[StringLength(500, MinimumLength = 1)]`, and not whitespace-only (FR-004) |
| `AskAssistantResponseDto` | API output | `Answer:string`, `Outcome:string` | `Outcome` is one of `Answered`, `NoMatch`, `Declined`, `Unsupported` |
| `AssistantOutcome` | enum (internal + logs) | `Answered`, `NoMatch`, `Declined`, `Unsupported`, `Ungrounded`, `Unavailable`, `RateLimited` | The last three are audit-only and never appear in a 200 body: `Ungrounded` is returned as `Unsupported` with fallback text; `Unavailable` becomes 503; `RateLimited` becomes 429 and is logged in the rate limiter's `OnRejected` callback |
| `AssistantToolContext` | scoped, per request | `ToolsUsed: List<string>`, `RetrievedCustomerIds: HashSet<int>`, `QueriedCustomerIds: HashSet<int>`, `NoMatchFound: bool` | Feeds the grounding check (an ID is grounded if retrieved **or** queried) and the audit log. Tools set `NoMatchFound` when a search returns 0 results or an ID isn't found. |
| `AiAssistantOptions` | options, section `AiAssistant` (provider-neutral) | `Provider` (`"Simulated"` default, or `"Anthropic"`), `Model` (`"simulated-v1"`; with Anthropic `"claude-haiku-5-5"`), `MaxOutputTokens` (2048), `MaxToolIterations` (3), `TimeoutSeconds` (30), `MaxQuestionsPerMinute` (10), `MaxSearchResults` (10) | Every field is required with **no C# defaults**: `Provider`/`Model` are `[Required]`, and the numbers use `[Range]` starting at 1. An unknown provider, a missing model or a missing limit fails at startup. Values in parentheses live in `appsettings.json`. |
| `AnthropicOptions` | options, section `Anthropic` (provider-specific, **optional provider**) | `ApiKey?`, `Effort` (`"low"`) | Bound and validated **only when `Provider` = `"Anthropic"`**. `ApiKey` is a secret from User Secrets, an env var or the gitignored `appsettings.Development.json` only, and optional with an `ant auth login` profile. `ToString()` hides it. `Effort` is one of `low`/`medium`/`high` (applying it is deferred). |
| `SimulatedChatClient` | `IChatClient` implementation (default provider) | the model ID to report (from `AiAssistantOptions.Model`) | Has no state and no dependencies. Its behavior is defined by contracts/simulated-scenarios.md. |

**Outcome classification**, applied by `AssistantService` in this order:
1. `Declined`: the model's safety refusal (`ChatFinishReason.ContentFilter`), or an answer starting
   with the `[DECLINED]` tag (a modification or contact-details request).
2. `Unsupported`: an answer starting with the `[UNSUPPORTED]` tag (off-topic), or an ungrounded
   answer replaced by the fallback.
3. `NoMatch`: **derived in code** when `AssistantToolContext.NoMatchFound` is true. No tag is
   involved.
4. `Answered`: everything else.

Tags are a prompt convention (contracts/assistant-tools.md), and the service removes them before
returning the answer.

Angular mirrors the HTTP contract types (`AskAssistantRequest`, `AskAssistantResponse`,
`AssistantOutcome`) in `features/assistant/models/assistant.model.ts`.
