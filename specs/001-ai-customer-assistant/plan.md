# Implementation Plan: AI Customer Assistant

**Branch**: maintainer-created (suggested `feature/ai-customer-assistant`) | **Date**: 2026-12-05
(revised 2026-12-05: simulated provider by default) | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `/specs/001-ai-customer-assistant/spec.md`

## Summary

Add a read-only, natural-language assistant for administrators. A new `POST /api/assistant/ask`
endpoint, protected by the existing JWT + `Admin` role and a per-user rate limit, passes the
question to an `IChatClient` (Microsoft.Extensions.AI). The model can call exactly three approved
tools:
- `get_active_customer_count`
- `search_active_customers_by_name`
- `get_active_customer_by_id`

The tools are thin wrappers over a new **read-only** `ICustomerLookupService`. That service returns
a `CustomerSummaryDto` with no email or phone, so the model never has access to contact details. The
reply is checked for grounding, logged for audit and returned to a new standalone Angular
`Assistant` page built with Signals and RxJS.

**Default provider: simulated** (research.md R12). This is a learning project, so the default
`IChatClient` is a `SimulatedChatClient`:
- It needs no credentials, makes no network calls and costs nothing.
- It behaves like a model with function calling: it chooses an approved tool, MEAI's real tool loop
  runs our C# tool, and it writes an answer from the result.
- It follows the scenario catalog in `contracts/simulated-scenarios.md`.
- Documented trigger phrases simulate outages, timeouts, refusals and ungrounded replies.

**Optional provider: Anthropic.** The official `Anthropic` SDK's `IChatClient` adapter, with
**Claude Haiku 5.5 (`claude-haiku-5-5`)** as the recommended model (about $0.0005 per question). It
is turned on through configuration only (`AiAssistant:Provider` / `AiAssistant:Model`). The branch
is implemented and compiles, but **live verification is deferred** (research.md R2, R11).

**Framework decision**: MEAI alone. Microsoft Agent Framework is not needed for this feature (see
research.md R1).

## Technical Context

**Language/Version**: C# 14 on .NET 10 (backend); TypeScript ~6.0 strict on Angular 22 (frontend)

**Primary Dependencies**:
- New, already installed (T003):
  - `Microsoft.Extensions.AI` 11.0.1 (`ChatClientBuilder`, `UseFunctionInvocation`,
    `AIFunctionFactory`);
  - `Anthropic` 13.17.0 (`AsIChatClient()`; used only by the optional provider).
  - `UseLogging()` is intentionally left out, because at Debug level it would log customer data
    (research.md R9).
- Existing: ASP.NET Core, EF Core 10 + Npgsql, JwtBearer, plus ASP.NET Core's built-in rate limiter
  (no package).
- Frontend: no new packages.

**Storage**: the existing PostgreSQL `Customers` table, read only. No schema change, no migration.
Audit goes to structured logs (no new table).

**Testing**:
- Backend: xUnit + Moq.
  - Unit tests for the simulator, the lookup service, the tools and the grounding checker.
  - Moq-based `AssistantService` tests that capture `ChatOptions`.
  - **Pipeline tests**: `AssistantService` → the real `FunctionInvokingChatClient` →
    `SimulatedChatClient` → the real tools → a mocked lookup service.
- Frontend: Vitest + Angular `HttpTestingController`.
- Acceptance: a manual pass against the simulated provider using the scenario catalog
  (quickstart.md).
- **Zero live AI calls anywhere** (SC-009).

**Target Platform**: local development (Windows) with the ASP.NET Core API on `https://localhost:7066`
and the Angular dev server

**Project Type**: web application (existing `backend/` + `frontend-angular/` + `tests/`)

**Performance Goals**: answers within 10 s for 95% of supported questions (SC-001). The simulated
provider answers in milliseconds. The model-plus-tool loop is capped at 3 model round-trips.

**Constraints**:
- 30 s hard timeout (FR-024)
- 10 questions per user per minute (FR-023)
- questions of 1–500 characters (FR-004)
- at most 10 search results (FR-010)
- only ID, names, active status and created date are passed to the AI client (FR-019)
- $0 AI cost by default. The optional Haiku 5.5 provider costs about $0.0005 per question.
- the provider, model ID and limits come only from configuration (Principle VIII)

**Scale/Scope**: a handful of administrators and a few thousand customers.
- Backend: about 22 new files (including 8 test files) and 3 small edits to existing files.
- Angular: 5 new files and 2 small edits.

## Constitution Check

*GATE: must pass before Phase 0 research. Re-checked after Phase 1 design (and after the
2026-12-05 simulated-provider revision).*

| Principle | How this design complies | Pre | Post |
|---|---|---|---|
| I. Layered architecture | Controller → `AssistantService` → `IChatClient` → tools → `ICustomerLookupService` → `ICustomerRepository`, all resolved through DI. `AssistantService` depends only on `IChatClient` (no provider types). The simulated and Anthropic clients are interchangeable implementations chosen in `Extensions/AiAssistantExtensions.cs`. | ✅ | ✅ |
| II. API contracts | DataAnnotations on the request DTO. ProblemDetails for 400/429/503 (401/403 come from the auth middleware). Angular models mirror the DTOs (contracts/assistant-api.md). The simulator's behavior is itself a contract (contracts/simulated-scenarios.md). | ✅ | ✅ |
| III. Secure configuration | The default provider needs **no secrets**. The optional Anthropic key lives only in User Secrets, an env var, the gitignored `appsettings.Development.json`, or `ant auth login`, and is never committed. `IOptions` with `ValidateOnStart`. Logs exclude question text, contact details and keys. | ✅ | ✅ |
| IV. Data access integrity | Two new EF Core LINQ queries, parameterized by EF. Async with a `CancellationToken`. No raw SQL. No schema change. | ✅ | ✅ |
| V. Test discipline | Unit tests for new logic. Pipeline tests through the real tool loop. Vitest specs for the service and component. All builds and tests run per increment, at no cost. | ✅ | ✅ |
| VI. Incremental, scoped | Six increments (0–5), one per story or concern. The simulator grows story by story. Existing customer CRUD is not changed. Live verification is explicitly deferred. | ✅ | ✅ |
| VII. Human oversight | Each increment is proposed, explained and approved before code is written. The maintainer commits. | ✅ | ✅ |
| VIII. Responsible AI | An allowlist of exactly 3 tools, registered in code. The simulator only calls offered tools. Typed and validated arguments. Read-only by design. Minimum data. Timeout, rate limit, audit log, grounding check. The prompt is versioned in source. The provider and model come from configuration. | ✅ | ✅ |
| IX. Tutor-led | The increment table below includes "concepts taught" and offers the maintainer the chance to hand-write code. | ✅ | ✅ |

There are no violations, and Complexity Tracking is empty. These are noted deferrals, not
violations:
- EF repository integration tests against PostgreSQL are a SHOULD in Principle V and are deferred to
  a later feature.
- **Live verification of the optional Anthropic provider** (connectivity, applying effort, the
  real-model acceptance pass) is deferred by the maintainer's decision (tasks.md "Deferred").

## Project Structure

### Documentation (this feature)

```text
specs/001-ai-customer-assistant/
├── spec.md
├── plan.md              # this file
├── research.md          # Phase 0 (R12 = simulated provider)
├── data-model.md        # Phase 1
├── quickstart.md        # Phase 1
├── contracts/
│   ├── assistant-api.md         # HTTP contract (backend ↔ Angular)
│   ├── assistant-tools.md       # AI tool contract (backend ↔ model)
│   └── simulated-scenarios.md   # simulated provider behavior (scenario catalog)
├── checklists/requirements.md
└── tasks.md
```

### Source Code (repository root)

```text
backend/
├── Assistant/                         # NEW – everything AI-specific
│   ├── AssistantPrompts.cs            # versioned system prompt (const string)
│   ├── CustomerAssistantTools.cs      # the 3 approved tools ([Description] methods)
│   ├── AssistantToolContext.cs        # per-request record: tools used, IDs retrieved/queried, no-match flag
│   ├── AssistantOutcome.cs            # outcome enum (response + audit values)
│   ├── GroundingChecker.cs            # verifies IDs in the answer were retrieved or queried
│   └── Simulated/
│       ├── SimulatedQuestionMatcher.cs  # question → planned reply / tool calls (pure, table-tested)
│       └── SimulatedChatClient.cs       # IChatClient: two-call flow + answer templates
├── Controllers/AssistantController.cs # NEW – POST /api/assistant/ask
├── DTOs/AskAssistantRequestDto.cs     # NEW
├── DTOs/AskAssistantResponseDto.cs    # NEW
├── DTOs/CustomerSummaryDto.cs         # NEW – no email/phone
├── DTOs/CustomerSearchResult.cs       # NEW – search tool output (≤10 + HasMore)
├── Extensions/AiAssistantExtensions.cs# NEW – options, provider switch, IChatClient pipeline, rate limiter
├── Options/AiAssistantOptions.cs      # DONE (T004)
├── Options/AnthropicOptions.cs        # DONE (T005) – used only by the optional provider
├── Services/Interfaces/ICustomerLookupService.cs  # NEW – read-only surface
├── Services/Interfaces/IAssistantService.cs       # NEW
├── Services/CustomerLookupService.cs  # NEW
├── Services/AssistantService.cs       # NEW
├── Repositories/Interfaces/ICustomerRepository.cs # EDIT – +2 read methods
├── Repositories/CustomerRepository.cs # EDIT – implement them
├── appsettings.json                   # DONE (T006/T007) – Provider "Simulated"
└── Program.cs                         # EDIT – AddAiAssistant(), UseRateLimiter()

tests/CustomerManagement.Api.Tests/
├── Simulated/SimulatedChatClientTests.cs  # NEW – scenario catalog, table-driven
├── AiPipelineTests.cs                 # NEW – AddAiAssistant + tool loop + provider switch
├── CustomerLookupServiceTests.cs      # NEW
├── CustomerAssistantToolsTests.cs     # NEW
├── AssistantServiceTests.cs           # NEW (Moq IChatClient: captures ChatOptions)
├── AssistantServicePipelineTests.cs   # NEW (simulated provider, end to end, incl. failure triggers)
├── GroundingCheckerTests.cs           # NEW
└── AskAssistantRequestDtoTests.cs     # NEW – DataAnnotations validation

frontend-angular/src/
├── environments/environment.ts        # NEW – apiBaseUrl (used by new code only)
└── app/
    ├── app.spec.ts                    # DONE (T002)
    ├── app.routes.ts                  # EDIT – add 'assistant' route + authGuard
    └── features/
        ├── customers/customer-list/customer-list.html  # EDIT – add "Ask the assistant" link
        └── assistant/                 # NEW
            ├── assistant.ts / .html / .scss
            ├── assistant.spec.ts
            ├── models/assistant.model.ts
            └── services/assistant.ts (+ assistant.spec.ts)
```

**Structure Decision**: keep the existing three projects (`backend/`, `frontend-angular/`, `tests/`).
AI-specific code goes in its own `backend/Assistant/` folder, with the simulator in
`Assistant/Simulated/`, so the feature is easy to find and explain. The existing
`CustomersController`, `CustomerService` and customer components stay as they are.

## Delivery Increments (tutor-led, Principles VI and IX)

Each increment works the same way:
1. I propose the increment.
2. You approve it, and choose whether I write the code or you do while I guide.
3. It builds and its tests pass.
4. You review and commit.

| # | Increment | Spec coverage | Concepts taught |
|---|---|---|---|
| 0 | Setup: packages and options (done); simulated configuration; `SimulatedChatClient` (two-call flow, count and help scenarios); the `AddAiAssistant()` provider switch (Simulated + optional Anthropic); a pipeline test proving function calling through the real MEAI tool loop | FR-021, FR-028, FR-029 | NuGet, `IOptions<T>` + `ValidateOnStart`, implementing `IChatClient`, `FunctionCallContent`/`FunctionResultContent`, configuration-driven provider selection |
| 1 | Count, end to end: repository `CountActiveAsync`, lookup service, 1 tool, `AssistantService`, controller. Test in Swagger. | US1, FR-001, FR-004/5/8/12/14 | `AIFunctionFactory`, the `UseFunctionInvocation` loop, `CancellationToken`, pipeline tests |
| 2 | Safety: simulator decline, follow-up and failure triggers; timeout; error handling; grounding check; rate limiter; audit logging | US2, FR-013/15–18/20/22–26 | Timeouts with linked tokens, provider-neutral error handling, `AddRateLimiter`, structured logging |
| 3 | Angular assistant page: route, link, Signal Form, RxJS call, error mapping (400/401/429/503) | FR-002/3/6/7, SC-007 | Signals, Signal Forms validators, `HttpClient` + `finalize`, functional guards |
| 4 | Name search: repository `SearchActiveByNameAsync`, tool, 10-item cap + `hasMore`, simulator search and multi-part questions | US3, FR-009/10/16 | LINQ `Contains` → parameterized SQL, the "take N+1" trick, parallel tool calls |
| 5 | Lookup by ID: tool over the existing `GetByIdAsync`, simulator ID scenario | US4, FR-011 | Reusing existing code, input validation in tools |

After increment 5, run the quickstart acceptance pass on the simulated provider (SC-001…SC-009).

**Deferred (optional live provider)**: credentials, applying `Effort`, an opt-in live connectivity
test, and the real-model acceptance pass (tasks.md "Deferred").

## Complexity Tracking

No violations. Nothing to justify. The simulated provider adds two small classes. It replaces the
credential setup, the live-test attribute and the paid acceptance pass on the main path.
