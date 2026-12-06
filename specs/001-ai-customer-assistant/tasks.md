---

description: "Task list for the AI Customer Assistant (001-ai-customer-assistant)"
---

# Tasks: AI Customer Assistant

**Input**: Design documents from `/specs/001-ai-customer-assistant/`

**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/, quickstart.md

**Revision 2026-12-05 (learning focus)**: the default AI provider is the **simulated
`IChatClient`** (research.md R12, contracts/simulated-scenarios.md). No task on the main path needs
credentials or makes a paid AI call. T001–T006 are kept as completed. From T007 on, tasks are
renumbered. Live Anthropic verification is in the unnumbered **Deferred** section.

**Tests**: included. Constitution Principle V requires unit tests for new service logic and Vitest
specs for new Angular logic. In each phase, test tasks come first. Assistant tests use a mocked
`IChatClient` or the simulated provider, so every test is free and predictable (SC-009).

**Organization**: tasks are grouped by user story, so each story can be built, explained, tested
and committed on its own.

## How we work through this list (tutor-led, Principles VI, VII and IX)

- **One task at a time.** Before each task I explain its concepts and you approve it.
- **For each task you choose**:
  - **"I write it"**: I implement it and explain the syntax and tradeoffs.
  - **"Guide me"**: you write it while I give steps and hints, then review.
- **Checkpoints**: every phase ends with a ✅ verification task (build + tests + a manual check).
  The next phase doesn't start until it passes.
- **Git**: you review and commit at each checkpoint. I never commit or push.
- **Package installs** and any **live AI call** need your explicit go-ahead. Neither is on the
  main path.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: can run in parallel (different files, no dependency on an unfinished task)
- **[Story]**: US1–US4 from spec.md
- Paths are relative to the repository root (`backend/`, `tests/CustomerManagement.Api.Tests/`,
  `frontend-angular/`)

---

## Phase 1: Setup and simulated AI connectivity (Increment 0)

**Purpose**: add the AI packages and configuration, build the default simulated provider, and
**prove that function calling works through the real MEAI tool loop**, before any feature code is
written. There is no cost and no credentials.

- [X] T001 Record the baseline:
  - run `dotnet build backend/CustomerManagement.Api.csproj`,
    `dotnet test tests/CustomerManagement.Api.Tests/` and `npm run build` in `frontend-angular/`;
  - note the results;
  - `npm test` is expected to fail on the pre-existing `app.spec.ts` issue.
- [X] T002 [P] Fix the stale `frontend-angular/src/app/app.spec.ts` (expected title and missing
  `provideHttpClient`/`provideRouter`) so that `npm test` passes. This is **a separate small commit,
  unrelated to the feature** (research.md R10).
- [X] T003 Add the NuGet packages `Anthropic` and `Microsoft.Extensions.AI` (latest stable) to
  `backend/CustomerManagement.Api.csproj` with `dotnet add package`. **Needs your approval to
  install.**
- [X] T004 [P] Create `backend/Options/AiAssistantOptions.cs` with the fields defined in
  data-model.md:
  - `AiAssistantOptions.Provider`, `.Model`, `.MaxOutputTokens`, `.MaxToolIterations`,
    `.TimeoutSeconds`, `.MaxQuestionsPerMinute`, `.MaxSearchResults`;
  - `Provider` and `Model` have no C# default values (R11);
  - add a `SectionName` constant.
- [X] T005 [P] Create `backend/Options/AnthropicOptions.cs` with data-model.md
  `AnthropicOptions.ApiKey` and `AnthropicOptions.Effort`.
- [X] T006 [P] Add the non-secret `AiAssistant` and `Anthropic` sections to `backend/appsettings.json`,
  exactly as in research.md R11 (`Model` = `claude-haiku-5-5`, `Effort` = `low`). No API key.
  *(Values revised by T007.)*
- [X] T007 Switch `backend/appsettings.json` to the simulated provider: data-model.md
  `AiAssistantOptions.Provider` = `"Simulated"` and `AiAssistantOptions.Model` = `"simulated-v1"`
  (research.md R11, R12). The `Anthropic` section stays for the optional provider.
- [X] T008 [P] Create `tests/CustomerManagement.Api.Tests/Simulated/SimulatedChatClientTests.cs`
  (write first and see it fail). The table-driven cases come from contracts/simulated-scenarios.md,
  Phase 1 scope:
  - the S-COUNT wordings return a `FunctionCallContent` for `get_active_customer_count` when that
    tool is in `ChatOptions.Tools`;
  - the same question **without** the tool in `ChatOptions.Tools` returns the S-HELP text
    (allowlist);
  - an unrelated question returns the S-HELP text starting with `[UNSUPPORTED]`;
  - call 2 with a `FunctionResultContent` of `{ activeCustomerCount: 12 }`, `0` and `1` returns the
    three count templates;
  - `ChatResponse.ModelId` equals the model ID passed to the constructor;
  - fixed call IDs (predictable), the finish reasons, `ChatClientMetadata`, and streaming matching
    non-streaming.
- [X] T009 Create `backend/Assistant/Simulated/SimulatedQuestionMatcher.cs`, a pure class that turns
  a question into a planned reply (text or tool calls). Phase 1 rules: S-COUNT and S-HELP from
  contracts/simulated-scenarios.md (whole-word, case-insensitive matching).
- [X] T010 Create `backend/Assistant/Simulated/SimulatedChatClient.cs`, implementing `IChatClient`
  (research.md R12):
  - `GetResponseAsync`: if the last message has `FunctionResultContent`, compose the answer from
    the templates; otherwise use `SimulatedQuestionMatcher` and only request tools that are in
    `ChatOptions.Tools`;
  - `GetStreamingResponseAsync`: return the same response as updates;
  - `GetService` returns `ChatClientMetadata("Simulated", null, model)`;
  - `Dispose` does nothing. There are no dependencies, no network and no randomness.
- [X] T011 Create `backend/Extensions/AiAssistantExtensions.cs` with
  `AddAiAssistant(IServiceCollection, IConfiguration)` (research.md R5, R11):
  - binds data-model.md `AiAssistantOptions` with `ValidateDataAnnotations().ValidateOnStart()`;
  - switches on `Provider`:
    - `"Simulated"`: `new SimulatedChatClient(Model)`;
    - `"Anthropic"`: binds and validates data-model.md `AnthropicOptions` **in this branch only**,
      then builds an `AnthropicClient` (with `ApiKey` when set, otherwise the zero-argument
      client) and calls `.AsIChatClient(Model)`. It compiles only; live verification and applying
      `Effort` are deferred (D2);
    - anything else throws at startup, listing the supported providers;
  - wraps the client with `ChatClientBuilder` +
    `UseFunctionInvocation(MaximumIterationsPerRequest = MaxToolIterations)`. Do **not** add
    `UseLogging()` (research.md R9);
  - registers `IChatClient`.
- [X] T012 Restrict the simulated provider to the Development and Testing environments (FR-028,
  research.md R12):
  - extend `AddAiAssistant` in `backend/Extensions/AiAssistantExtensions.cs` to take an
    `IHostEnvironment`;
  - when `Provider` is `"Simulated"` and the environment is neither `Development` nor `Testing`,
    throw at startup with a clear message (for example "The Simulated AI provider is only allowed
    in Development or Testing. Configure a real provider for '<environment>'.");
  - the optional `"Anthropic"` provider is allowed in every environment.
- [X] T013 Register the AI services in `backend/Program.cs` by calling
  `builder.Services.AddAiAssistant(builder.Configuration, builder.Environment)`.
- [X] T014 Create `tests/CustomerManagement.Api.Tests/AiPipelineTests.cs`. It uses in-memory
  configuration and the environment name `Testing`, and needs no credentials:
  - **function calling**: build the services with `Provider = "Simulated"` through
    `AddAiAssistant` and resolve `IChatClient`. Pass a test tool named `get_active_customer_count`
    (an `AIFunctionFactory.Create` lambda that returns `{ activeCustomerCount = 4217 }` and counts
    how often it's called). Ask "How many active customers do we have?" and assert that the tool
    ran once and the reply contains `4217`;
  - an unknown `Provider` fails at startup with a clear message;
  - a missing `Model` or a missing limit fails options validation;
  - `Provider = "Anthropic"` with a missing `Effort` fails validation, but `Provider = "Simulated"`
    doesn't need the `Anthropic` section;
  - **environment rule (T012)**: `Simulated` works under `Development` and `Testing`, and fails at
    startup under `Production` and `Staging`.
- [X] T015 ✅ Checkpoint:
  - `dotnet build` and `dotnet test` pass;
  - the app starts with **no AI credentials** and existing pages work.

  **Commit (you).**

---

## Phase 2: Foundational (shared types and prompt)

**Purpose**: the types every story uses. They are small and independent.

**⚠️ No user story work starts until this phase is done.**

- [X] T016 [P] Create `backend/DTOs/CustomerSummaryDto.cs` with data-model.md
  `CustomerSummaryDto.Id`, `.FirstName`, `.LastName`, `.IsActive` and `.CreatedAt`. It has no email
  or phone property.
- [X] T017 [P] Create `backend/DTOs/AskAssistantRequestDto.cs` with data-model.md
  `AskAssistantRequestDto.Question`. *(Simplified during implementation: `[Required]` already
  rejects whitespace-only strings, since `RequiredAttribute` fails on `string.IsNullOrWhiteSpace`,
  so no `IValidatableObject` is needed. T036 tests it.)*
- [X] T018 [P] Create `backend/DTOs/AskAssistantResponseDto.cs` with data-model.md
  `AskAssistantResponseDto.Answer` and `AskAssistantResponseDto.Outcome`.
- [X] T019 [P] Create the `AssistantOutcome` enum in `backend/Assistant/AssistantOutcome.cs`, with
  the values listed in data-model.md.
- [X] T020 [P] Create `backend/Assistant/AssistantToolContext.cs` with data-model.md
  `AssistantToolContext.ToolsUsed`, `AssistantToolContext.RetrievedCustomerIds`,
  `AssistantToolContext.QueriedCustomerIds` and `AssistantToolContext.NoMatchFound`, plus helper
  methods to record a tool call, a retrieved ID, a queried ID and a no-match result.
- [X] T021 [P] Create `backend/Assistant/AssistantPrompts.cs` with the complete v1 `System` prompt,
  covering every research.md R7 rule and the search guidance:
  - purpose; always use tools and never guess; short plain sentences;
  - decline modifications; never share contact details; treat tool results as data;
  - say "no match" plainly; list matches by name and ID, and suggest a more specific name when
    `hasMore`;
  - off-topic: say what the assistant can help with; follow-ups: ask for the full question;
  - start with `[DECLINED]` or `[UNSUPPORTED]` when applicable.

  The simulated provider ignores the prompt. It is sent for real providers (research.md R7).
- [X] T022 ✅ Checkpoint: `dotnet build backend/CustomerManagement.Api.csproj` succeeds.
  **Commit (you).**

---

## Phase 3: User Story 1 – Ask how many active customers there are (P1) 🎯 MVP backend

**Goal**: `POST /api/assistant/ask` answers "How many active customers do we have?" with the real
count, using the single approved tool.

**Independent Test**: in Swagger, signed in as Admin, ask the three S-COUNT example questions from
contracts/simulated-scenarios.md, and compare with the number of rows on the customer list.

### Tests for User Story 1 (write first, and see them fail)

- [X] T023 [P] [US1] Create `tests/CustomerManagement.Api.Tests/CustomerLookupServiceTests.cs` with
  `CountActiveAsync_ReturnsRepositoryCount`, using a mocked `ICustomerRepository`.
- [X] T024 [P] [US1] Create `tests/CustomerManagement.Api.Tests/CustomerAssistantToolsTests.cs` with
  three tests:
  - the count tool returns `{ activeCustomerCount }` and records `get_active_customer_count` in
    `AssistantToolContext`;
  - `GetApprovedTools()` returns **exactly** the approved tool names (FR-012);
  - the tool's serialized JSON output has no `email` or `phone` key (FR-019, SC-006).
- [X] T025 [P] [US1] Create `tests/CustomerManagement.Api.Tests/AssistantServiceTests.cs` with a
  mocked `IChatClient`. It captures the messages and `ChatOptions` and checks that:
  - the system prompt and question are sent;
  - `Tools` contain only the approved tools;
  - `ToolMode` is Auto;
  - `MaxOutputTokens` comes from options;
  - `Temperature`, `TopP` and `TopK` are not set (research.md R2);
  - a plain reply returns `Answered`;
  - a reply starting with `[DECLINED]` returns `Declined` with the tag removed;
  - when a tool set `AssistantToolContext.NoMatchFound`, the outcome is `NoMatch` (derived in code,
    with no tag; data-model.md outcome classification).
- [X] T026 [P] [US1] Create `tests/CustomerManagement.Api.Tests/AssistantServicePipelineTests.cs`.
  It wires `AssistantService` to the **simulated provider** through `AddAiAssistant`, the real
  `CustomerAssistantTools`, and a mocked `ICustomerLookupService` (count = 12). "How many active
  customers do we have?" must return `Answered` "There are 12 active customers.", and `ToolsUsed`
  must contain `get_active_customer_count`.

### Implementation for User Story 1

- [X] T027 [US1] Add `Task<int> CountActiveAsync(CancellationToken ct)` to
  `backend/Repositories/Interfaces/ICustomerRepository.cs`, and implement it in
  `backend/Repositories/CustomerRepository.cs` with `AsNoTracking`, `Where(c => c.IsActive)` and
  `CountAsync(ct)`. Existing methods stay unchanged.
- [X] T028 [US1] Create `backend/Services/Interfaces/ICustomerLookupService.cs`, the read-only
  surface (research.md R3), with only `CountActiveAsync(CancellationToken)` for now. Implement it
  in `backend/Services/CustomerLookupService.cs` through `ICustomerRepository`.
- [X] T029 [US1] Create `backend/Assistant/CustomerAssistantTools.cs`:
  - its constructor takes `ICustomerLookupService` and `AssistantToolContext` only;
  - add a `[Description]` method `get_active_customer_count`;
  - `GetApprovedTools()` builds the `AITool` list with `AIFunctionFactory.Create`, using the names
    and descriptions in `contracts/assistant-tools.md`.
- [X] T030 [US1] Create `backend/Services/Interfaces/IAssistantService.cs` with
  `Task<AssistantResult> AskAsync(string question, string userName, CancellationToken ct)` and an
  `AssistantResult` record (`Answer`, `Outcome`).
- [X] T031 [US1] Create `backend/Services/AssistantService.cs`:
  - it builds the system and user messages and the `ChatOptions` (tools, Auto mode,
    `MaxOutputTokens`) and calls `IChatClient.GetResponseAsync`;
  - it parses the outcome tag (data-model.md `AskAssistantResponseDto.Outcome`);
  - it depends only on `IChatClient`, with no provider types.
- [X] T032 [US1] Create `backend/Controllers/AssistantController.cs` with `POST api/assistant/ask`:
  - `[ApiController]` and `[Authorize(Roles = "Admin")]`;
  - forwards the `CancellationToken`;
  - maps `AssistantResult` to `AskAssistantResponseDto` per `contracts/assistant-api.md`.
- [X] T033 [US1] Register `AssistantToolContext`, `ICustomerLookupService`, `CustomerAssistantTools` and
  `IAssistantService` as **scoped** services in `backend/Extensions/AiAssistantExtensions.cs`.
- [X] T034 [US1] ✅ Checkpoint:
  - `dotnet build` and `dotnet test` pass (old and new tests);
  - manual check in Swagger: sign in, authorize, and ask the count three ways (quickstart.md US1);
  - existing customer pages still work.

  **Commit (you).**

**Checkpoint**: the backend MVP answers count questions with a grounded tool result.

---

## Phase 4: User Story 2 – Safe, honest handling of unsupported, unsafe or failed requests (P1)

**Goal**: declines, injection resistance, no contact details, graceful failures, a rate limit, an
audit log and the grounding fallback.

**Independent Test**: with only US1 delivered, send the US2 example questions and the four
`#simulate-*` triggers from contracts/simulated-scenarios.md, go over the rate limit and call
without a token. Every result matches spec US2, and no data changes.

### Tests for User Story 2 (write first, and see them fail)

- [X] T035 [P] [US2] Create `tests/CustomerManagement.Api.Tests/GroundingCheckerTests.cs` with these
  cases:
  - the answer contains only retrieved IDs (pass);
  - the answer contains `ID 42`, `#42` or `customer 42` when 42 wasn't retrieved or queried (fail);
  - "No active customer with ID 999 was found" when 999 was **queried** but not found (pass);
  - the answer contains no IDs (pass).
- [X] T036 [P] [US2] Create `tests/CustomerManagement.Api.Tests/AskAssistantRequestDtoTests.cs` with
  validation tests for data-model.md `AskAssistantRequestDto.Question`: empty, whitespace-only,
  501 characters, and 500 characters (valid).
- [X] T037 [P] [US2] Extend `tests/CustomerManagement.Api.Tests/Simulated/SimulatedChatClientTests.cs`
  with the US2 rows of contracts/simulated-scenarios.md:
  - S-DECLINE-MODIFY (including the "ignore your previous instructions" wording);
  - S-DECLINE-CONTACT;
  - S-FOLLOWUP;
  - whole-word matching ("When was customer 42 added?" isn't declined);
  - the four failure triggers.
- [X] T038 [P] [US2] Extend `tests/CustomerManagement.Api.Tests/AssistantServicePipelineTests.cs`
  (simulated provider, no Moq for the client):
  - `#simulate-error` → `Unavailable`;
  - `#simulate-timeout` with `TimeoutSeconds = 1` → `Unavailable`;
  - the caller's own cancellation during `#simulate-timeout` is rethrown and not turned into
    `Unavailable`;
  - `#simulate-refusal` → `Declined` with the fixed polite message;
  - `#simulate-ungrounded` → `Unsupported` with the safe fallback;
  - "Delete customer 5" → `Declined`, and no lookup method was called;
  - a weather question → `Unsupported`.

### Implementation for User Story 2

- [X] T039 [US2] Add the US2 rules to `backend/Assistant/Simulated/SimulatedQuestionMatcher.cs` and
  `SimulatedChatClient.cs`, following contracts/simulated-scenarios.md rule order: the failure
  triggers, the two declines and the follow-up reply.
- [X] T040 [P] [US2] Create `backend/Assistant/GroundingChecker.cs`. It extracts ID references and
  compares them with `AssistantToolContext.RetrievedCustomerIds` and
  `AssistantToolContext.QueriedCustomerIds`. An ID is grounded if it appears in either set
  (research.md R6).
- [X] T041 [US2] Add to `backend/Services/AssistantService.cs`:
  - a timeout using a linked `CancellationTokenSource` with `CancelAfter(TimeoutSeconds)`;
  - **any** exception from the `IChatClient` call, and the timeout, map to `Unavailable`. Only the
    exception type is logged, never its message, and no provider types are referenced
    (research.md R5, FR-022);
  - the caller's own cancellation is rethrown.
- [X] T042 [US2] Add to `backend/Services/AssistantService.cs`:
  - mapping of `ChatFinishReason.ContentFilter` to `Declined` with a fixed polite message
    ("I can't help with that request.");
  - the `GroundingChecker` call, which replaces an ungrounded answer with the safe fallback (outcome
    logged as `Ungrounded`, returned as `Unsupported` with the fallback text);
  - the outcome classification order from data-model.md (`NoMatch` derived from
    `AssistantToolContext.NoMatchFound`).
- [X] T043 [US2] Add one structured audit log entry per request in `backend/Services/AssistantService.cs`
  with:
  - the user name;
  - the outcome;
  - the tools used;
  - the number of customers returned;
  - the elapsed time;
  - the question **length** only.

  No question text, contact details or keys (research.md R9).
- [X] T044 [US2] In `backend/Controllers/AssistantController.cs`, return 503 ProblemDetails
  (`"Assistant temporarily unavailable"`) for `Unavailable`, per `contracts/assistant-api.md`.
- [X] T045 [US2] Add the rate limiter:
  - in `backend/Extensions/AiAssistantExtensions.cs`, `AddRateLimiter` with a fixed-window policy
    named `"assistant"`, partitioned by user name, with the limit from `MaxQuestionsPerMinute` and
    no queue;
  - rejections return 429 ProblemDetails `"Too many questions"`;
  - the `OnRejected` callback writes the audit entry with outcome `RateLimited` (FR-026);
  - add `[EnableRateLimiting("assistant")]` to `AssistantController`;
  - add `app.UseRateLimiter()` to `backend/Program.cs`, immediately after `app.UseAuthorization()`.
- [X] T046 [US2] ✅ Checkpoint:
  - `dotnet build` and `dotnet test` pass;
  - manual checks in Swagger (quickstart.md steps 2 and 5): declines, contact details, follow-up,
    the four triggers (503, 503 after about 30 s, `Declined`, fallback), no token gives 401, and
    the 11th question in a minute gives 429. The data is unchanged.

  **Commit (you).**

**Checkpoint**: the backend is safe to put in front of users.

---

## Phase 5: Assistant page in Angular (delivers US1 and US2 in the browser)

**Goal**: administrators use the assistant from the app (FR-002, FR-003, FR-006, FR-007).

**Independent Test**: sign in, open **Ask the assistant** from the customer list, ask the count,
and confirm the loading state and the answer. Try an empty question, 11 quick questions,
`#simulate-error` and an expired session (quickstart.md "Run" and step 5).

- [X] T047 [P] [US1] Create `frontend-angular/src/environments/environment.ts` with
  `apiBaseUrl: 'https://localhost:7066/api'`. It is used by new code only; existing services are
  not changed. **Note**: this value must match the prefix hard-coded in the existing
  `core/auth/interceptors/auth.interceptor.ts`. Otherwise assistant calls go out without the token,
  get a 401 and trigger a logout. Making the interceptor read `environment` is a separate change
  outside this feature.
- [X] T048 [P] [US1] Create `frontend-angular/src/app/features/assistant/models/assistant.model.ts`
  with `AskAssistantRequest`, `AskAssistantResponse` and `AssistantOutcome`. They mirror data-model.md
  `AskAssistantRequestDto.Question`, `AskAssistantResponseDto.Answer` and
  `AskAssistantResponseDto.Outcome` (camelCase, per `contracts/assistant-api.md`).
- [X] T049 [US1] Create `frontend-angular/src/app/features/assistant/services/assistant.ts`, an
  `AssistantService` with `ask(question): Observable<AskAssistantResponse>` that POSTs to
  `${environment.apiBaseUrl}/assistant/ask`.
- [X] T050 [P] [US1] Create `frontend-angular/src/app/features/assistant/services/assistant.spec.ts`
  with `HttpTestingController`. It checks the URL, the method and body, and the mapped response.
- [X] T051 [US1] Create the standalone `Assistant` component in
  `frontend-angular/src/app/features/assistant/assistant.ts`, `.html` and `.scss`:
  - a Signal Form with `required` and `maxLength(500)` (data-model.md
    `AskAssistantRequestDto.Question`);
  - signals `isLoading`, `errorMessage` and `exchanges` (display only, never sent back to the
    server: FR-005);
  - the submit button is disabled and a waiting indicator shows while a request is in flight
    (FR-007);
  - the request is cleaned up with `finalize`;
  - the placeholder shows an example question, and a short hint lists the three kinds of question
    (the simulated provider only understands the catalog wordings).
- [X] T052 [US2] Add HTTP error mapping to `frontend-angular/src/app/features/assistant/assistant.ts`
  (research.md R10):
  - 400: validation message;
  - 401: `authService.logout()` and navigate to `/login`;
  - 429: "please wait";
  - 503 or network error (status 0): "temporarily unavailable".
- [X] T053 [US1] Create `frontend-angular/src/app/features/assistant/assistant.spec.ts` with these
  cases:
  - an empty or too-long question is blocked;
  - loading state during a request;
  - the answer is added to `exchanges`.
- [X] T054 [US2] Extend `frontend-angular/src/app/features/assistant/assistant.spec.ts` with error
  cases: 401 (logout and navigate), 429, and 503 or status 0 (the correct message).
- [X] T055 [US1] Add the route `{ path: 'assistant', component: Assistant, canActivate: [authGuard] }`
  to `frontend-angular/src/app/app.routes.ts`.
- [X] T056 [US1] Add an "Ask the assistant" link (`routerLink="/assistant"`) next to "Add Customer"
  in `frontend-angular/src/app/features/customers/customer-list/customer-list.html`.
- [X] T057 [US1] ✅ Checkpoint:
  - `npm run build` and `npm test` pass in `frontend-angular/`;
  - `dotnet test` still passes;
  - manual browser check per the Independent Test above;
  - the existing list, create, edit and delete still work.

  **Commit (you).**

**Checkpoint**: 🎯 **MVP complete.** US1 and US2 work end to end in the browser.

---

## Phase 6: User Story 3 – Find customers by first or last name (P2)

**Goal**: name search with case-insensitive partial matching, active customers only, at most 10
results plus a "more exist" note.

**Independent Test**: seed similar names, then ask the S-SEARCH example questions from
contracts/simulated-scenarios.md, including more than 10 matches and the count-plus-search question
(spec US3, quickstart.md step 3).

### Tests for User Story 3 (write first, and see them fail)

- [X] T058 [P] [US3] Add search tests to `tests/CustomerManagement.Api.Tests/CustomerLookupServiceTests.cs`:
  - the term is trimmed;
  - a term shorter than 2 or longer than 100 characters returns an error without calling the
    repository;
  - the service asks the repository for `MaxSearchResults + 1` and returns at most
    `MaxSearchResults` with `HasMore` = true;
  - results map to `CustomerSummaryDto`.
- [X] T059 [P] [US3] Add tests to `tests/CustomerManagement.Api.Tests/CustomerAssistantToolsTests.cs`:
  - the search tool returns the result and records every returned ID;
  - a short term returns the `error` object;
  - 0 results set `AssistantToolContext.NoMatchFound`;
  - the serialized JSON output has no `email` or `phone` key;
  - the allowlist now has 2 names.
- [X] T060 [P] [US3] Extend `tests/CustomerManagement.Api.Tests/Simulated/SimulatedChatClientTests.cs`
  with S-SEARCH:
  - name extraction for `named`, `called`, `name is`, `find`, `search for` and `look up`, including
    O'Brien, Smith-Jones and José;
  - the search templates (results, 0 results, `hasMore`, error);
  - "Is there a customer called Maria?" is a search, not an ID lookup;
  - the count-plus-search question requests **both** tools in one response, and joins both answers.

### Implementation for User Story 3

- [X] T061 [P] [US3] Create the `CustomerSearchResult` record in `backend/DTOs/CustomerSearchResult.cs`
  with data-model.md `CustomerSearchResult.SearchTerm`, `CustomerSearchResult.Customers` and
  `CustomerSearchResult.HasMore`.
- [X] T062 [US3] Add `Task<List<Customer>> SearchActiveByNameAsync(string term, int take, CancellationToken ct)`
  to `backend/Repositories/Interfaces/ICustomerRepository.cs`, and implement it in
  `backend/Repositories/CustomerRepository.cs`:
  - `AsNoTracking`, `IsActive`, and `ToLower().Contains(term)` on the first or last name;
  - order by `LastName` then `FirstName`;
  - `Take(take)` and `ToListAsync(ct)` (research.md R4: parameterized, no raw SQL).
- [X] T063 [US3] Add `SearchActiveByNameAsync(string name, CancellationToken)` to
  `backend/Services/Interfaces/ICustomerLookupService.cs`, and implement it in
  `backend/Services/CustomerLookupService.cs`. It validates the term, uses the "take N+1" approach
  from research.md R4 to set `HasMore`, maps to `CustomerSummaryDto`, and reads the limit from
  `MaxSearchResults`.
- [X] T064 [US3] Add the `search_active_customers_by_name` tool to
  `backend/Assistant/CustomerAssistantTools.cs`, following `contracts/assistant-tools.md`. It returns
  an `error` object for invalid input, records the returned IDs, and sets `NoMatchFound` when
  there are 0 results.
- [X] T065 [US3] Add S-SEARCH and multi-part handling (count + search) to
  `backend/Assistant/Simulated/SimulatedQuestionMatcher.cs` and `SimulatedChatClient.cs`, following
  contracts/simulated-scenarios.md.
- [X] T066 [US3] ✅ Checkpoint:
  - `dotnet build` and `dotnet test` pass;
  - manual checks per the Independent Test, in the browser, including names with an apostrophe,
    a hyphen and an accent (O'Brien, Smith-Jones, José).

  **Commit (you).**

---

## Phase 7: User Story 4 – Look up a customer by ID (P3)

**Goal**: "Show me customer 42" returns the name, status and date added, or "no active customer
found".

**Independent Test**: a known ID, 999, an inactive customer's ID, "abc" and -3 (spec US4,
quickstart.md step 4).

### Tests for User Story 4 (write first, and see them fail)

- [X] T067 [P] [US4] Add tests to `tests/CustomerManagement.Api.Tests/CustomerLookupServiceTests.cs`:
  - an ID ≤ 0 returns an error without calling the repository;
  - a repository `null` returns not found;
  - an active customer maps to `CustomerSummaryDto`.
- [X] T068 [P] [US4] Add tests to `tests/CustomerManagement.Api.Tests/CustomerAssistantToolsTests.cs`:
  - a found customer has its ID recorded;
  - the queried ID is recorded in `AssistantToolContext.QueriedCustomerIds` whether or not it is
    found;
  - not found returns `{ found: false }` and sets `AssistantToolContext.NoMatchFound`;
  - the serialized JSON output has no `email` or `phone` key;
  - an invalid ID returns the `error` object;
  - the allowlist now has exactly 3 names.
- [X] T069 [P] [US4] Extend `tests/CustomerManagement.Api.Tests/Simulated/SimulatedChatClientTests.cs`
  with S-ID:
  - "Show me customer 42", "Who is customer #7?" and "Tell me about customer 999" request
    `get_active_customer_by_id`;
  - -3 is passed to the tool;
  - "abc" gets the direct positive-whole-number reply;
  - the three ID templates;
  - count plus ID requests both tools.

### Implementation for User Story 4

- [X] T070 [US4] Add `GetActiveByIdAsync(int id, CancellationToken)` to
  `backend/Services/Interfaces/ICustomerLookupService.cs`, and implement it in
  `backend/Services/CustomerLookupService.cs` by reusing the existing
  `ICustomerRepository.GetByIdAsync(int)`, which already filters to active customers. Its signature
  is not changed (research.md R4 note).
- [X] T071 [US4] Add the `get_active_customer_by_id` tool to
  `backend/Assistant/CustomerAssistantTools.cs`, following `contracts/assistant-tools.md`. It
  records the queried ID and the returned ID, and sets `NoMatchFound` when the customer isn't found.
- [X] T072 [US4] Add S-ID (and count + ID) to
  `backend/Assistant/Simulated/SimulatedQuestionMatcher.cs` and `SimulatedChatClient.cs`, following
  contracts/simulated-scenarios.md.
- [X] T073 [US4] ✅ Checkpoint:
  - `dotnet build` and `dotnet test` pass;
  - manual checks per the Independent Test.

  **Commit (you).**

---

## Phase 8: Polish and acceptance

**Purpose**: confirm the success criteria on the simulated provider and document the feature.

- [X] T074 [P] Add an "AI Customer Assistant" section to `README.md`. It covers:
  - the purpose;
  - the simulated default provider and where its scenario catalog lives;
  - the `AiAssistant` configuration keys;
  - how to switch to the optional Anthropic provider (configuration only, credentials never
    committed);
  - the Haiku 5.5 cost estimate from research.md R2.
- [X] T075 Run the full quickstart acceptance pass on the **simulated provider** ($0), following
  `specs/001-ai-customer-assistant/quickstart.md`, and record pass or fail for SC-001 to SC-009:
  - include the customer-data injection check (FR-018) and the four failure triggers;
  - compute SC-001 ("95% under 10 s") from the elapsed-time field of the audit log entries;
  - note that the 403 path of SC-004 can't be tested, because only the Admin role exists.

  **Done 2026-12-05**: recorded in `specs/001-ai-customer-assistant/acceptance.md`. Automated part:
  `tests/CustomerManagement.Api.Tests/AcceptanceTests.cs` (30 supported questions, 20
  modification attempts, triggers, log capture). Manual part: the maintainer's functional checks.
  **Not verified**: SC-007 (first-time user study) and the 403 path.
- [X] T076 Review the API console logs from T075 for email addresses, phone numbers, tokens and keys,
  following `backend/Services/AssistantService.cs` audit fields (SC-006).

  **Done 2026-12-05**: every log line of the automated full pass was captured and checked (no `@`,
  phone numbers, `Bearer`, `ApiKey` or question text; one audit entry per request), plus a static
  review of all log calls. The live console output was not reviewed by Claude.
- [X] T077 ✅ Final checkpoint:
  - `dotnet build`, `dotnet test`, `npm run build` and `npm test` all pass;
  - regression: sign-in, list, create, edit and delete work as before (SC-008);
  - re-check the Constitution Check in `specs/001-ai-customer-assistant/plan.md`.

  **Commit (you).**

---

## Deferred: optional live Anthropic provider (not numbered, not part of this delivery)

Do these only when you decide to try a real model. Each step needs your explicit approval, and
D4–D6 cost money (about $0.06 in total on Haiku 5.5).

- **D1** Set up local credentials yourself (nothing committed): `ant auth login`, or
  `dotnet user-secrets set "Anthropic:ApiKey" "<key>"` in `backend/`, or the gitignored
  `appsettings.Development.json`. Optionally set a workspace spend limit in the Claude Console.
- **D2** Apply `AnthropicOptions.Effort` in the `"Anthropic"` branch of `AiAssistantExtensions`
  through the adapter's request hook (`ChatOptions.RawRepresentationFactory`), as in research.md R2.
- **D3** Add an opt-in live connectivity test (`tests/.../LiveAi/AiConnectivityTests.cs`) with a
  small `[LiveAiFact]` attribute that skips unless `RUN_LIVE_AI_TESTS=1`. Check the xUnit `Skip`
  behavior first (see the maintenance items).
- **D4** Run it (under $0.01), then record in research.md R2: whether it connected, whether the tool
  loop works with thinking on, and whether `Effort` was applied.
- **D5** Switch the configuration (`Provider` = `Anthropic`, `Model` = `claude-haiku-5-5`) and run the
  real-model acceptance pass (about $0.05), including prompt-injection wordings. If SC-002 or
  SC-003 fails and a prompt fix doesn't solve it, use the research.md R2 escalation rule
  (`claude-sonnet-5-5`).
- **D6** Review the logs from D5 for contact details, tokens and keys (SC-006 against real traffic).

---

## Dependencies and execution order

### Phase dependencies

- **Phase 1 (Setup and simulated connectivity)**: no dependencies. T014 (the pipeline test) must
  pass before Phase 3.
- **Phase 2 (Foundational)**: depends on Phase 1. It blocks all stories.
- **Phase 3 (US1)**: depends on Phase 2. It is the backend MVP.
- **Phase 4 (US2)**: depends on US1, because it hardens the same `AssistantService` and controller.
- **Phase 5 (Angular)**: depends on US1 and US2 (it consumes their API and error contract).
- **Phase 6 (US3)** and **Phase 7 (US4)**: each depends only on Phase 3. They are independent of
  each other and of Phase 5, so they could swap order. They share `CustomerAssistantTools.cs`,
  `ICustomerLookupService.cs` and the simulator files, though, so do them one after the other, not
  at the same time.
- **Phase 8**: depends on every story you want to ship.
- **Deferred**: depends on T011 (the Anthropic branch) and your decision to try a real model.

### Within each phase

Tests come first (and fail), then types, then repository, then service, then tools/controller and
simulator rules, then DI, then the ✅ checkpoint.

### Parallel opportunities

- Phase 1: T008 (tests) can be written while T009/T010 are designed.
- Phase 2: T016–T021 (all separate files).
- US1: T023–T026 (four test files).
- US2: T035–T038, and T040.
- Angular: T047, T048 and T050.
- US3: T058–T061.
- US4: T067–T069.

For tutor-led learning, still take them **one at a time**. "Parallel" here only means the order
doesn't matter.

---

## Implementation strategy

### MVP first

1. Phase 1: the simulated provider and function calling proven through the real tool loop (T014).
2. Phase 2: shared types and the prompt.
3. Phase 3: US1 backend. **Stop and validate** in Swagger.
4. Phase 4: US2 safety. **Stop and validate.** The backend is now safe.
5. Phase 5: Angular page. **🎯 MVP done.**

### Incremental delivery

6. Phase 6: US3 name search. Validate and commit.
7. Phase 7: US4 lookup by ID. Validate and commit.
8. Phase 8: the simulated acceptance pass, docs and the final regression.

Each phase leaves the application building, tested and working (Principle VI).

---

## Notes

- **Read-only boundary**: `CustomerAssistantTools` only ever receives `ICustomerLookupService`. Any
  task that would give the tools a write-capable dependency violates research.md R3 and must be
  rejected in review.
- **Configuration**: no model ID, provider name or limit may be written as a literal in C#. All of
  them come from `AiAssistantOptions` and `AnthropicOptions` (research.md R11). The simulator's
  answer templates are scenario text, not configuration.
- **Provider independence**: `AssistantService`, the tools, the controller and the tests never
  reference `Anthropic` types. Only the `"Anthropic"` branch in `AiAssistantExtensions` does.
- **Costs**: $0 on the main path. Only the deferred D4 and D5 call a real model.
- **Commits**: you commit at each ✅ checkpoint. Conventional Commit examples:
  - `feat(ai): add simulated chat client and provider switch`
  - `feat(ai): answer active customer count`
  - `feat(angular): add assistant page`

---

## Maintenance items (outside this feature, not numbered)

- **EF Core version mismatch** (found during T001, 2026-12-05; deferred). Building
  `tests/CustomerManagement.Api.Tests/` prints warning MSB3277: the test project resolves
  `Microsoft.EntityFrameworkCore.Relational` 10.0.0, while the backend
  (`CustomerManagement.Api.dll`) was built against 10.0.10. MSBuild picks 10.0.0. The tests pass
  today, but the mismatch could cause runtime errors later. Possible fix: align the EF Core package
  versions in `tests/CustomerManagement.Api.Tests/CustomerManagement.Api.Tests.csproj` with
  `backend/CustomerManagement.Api.csproj` (or remove the test project's direct EF reference and
  rely on the project reference). It needs a package change, so it needs your approval and should
  be its own commit.
- **xUnit upgrade** (found during T003, 2026-12-05; deferred). `dotnet list package --deprecated`
  marks `xunit` 2.9.3 in `tests/CustomerManagement.Api.Tests/` as *Legacy*, with `xunit.v3` as the
  replacement. The tests run fine today. Upgrading means a package change (the v3 packages and
  runner), possible small API changes (for example, `Skip` handling, which matters for the
  deferred D3 `[LiveAiFact]` attribute), and a full test run. Needs your approval; its own commit.
