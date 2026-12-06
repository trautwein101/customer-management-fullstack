# customer-management-fullstack
Full-stack customer management application featuring ASP.NET Core Web API, PostgreSQL, Angular, and React frontends implemented in TypeScript. AI Spec Driven Development later incorporated.

## Contents
- [Tech stack and structure](#tech-stack-and-structure)
- [Getting started](#getting-started)
- [AI Customer Assistant](#ai-customer-assistant)
- [Spec-Driven Development with GitHub Spec Kit](#spec-driven-development-with-github-spec-kit)
- [Tests](#tests)

## Tech stack and structure

| Folder | What it is |
|---|---|
| `backend/` | ASP.NET Core Web API (.NET 10, C# 14), EF Core 10 with PostgreSQL, JWT authentication (Admin role), ProblemDetails errors, Microsoft.Extensions.AI |
| `frontend-angular/` | Angular 22 standalone app with Signal Forms, signals and an auth guard and interceptor; unit tests with Vitest |
| `frontend-react/` | Planned React frontend (not started) |
| `tests/CustomerManagement.Api.Tests/` | xUnit and Moq tests for the backend |
| `specs/` | Spec Kit feature specifications, plans, contracts and task lists |
| `.specify/` | Spec Kit configuration, templates, scripts and the project constitution |

## Getting started

Prerequisites: .NET 10 SDK, Node.js with npm, and PostgreSQL running locally.

1. Configure the connection string and demo admin credentials **outside source control**: User
   Secrets or the gitignored `backend/appsettings.Development.json`.
2. Start the API (from `backend/`). In Development, Swagger UI is available:
   ```
   dotnet run --launch-profile https
   ```
3. Start the Angular app:
   ```
   cd frontend-angular
   npm install
   npm start
   ```
4. Sign in as the demo admin to manage customers and use **Ask the assistant**.

## AI Customer Assistant

Administrators can ask plain-English questions about customers from the Angular app (**Ask the
assistant** on the customer list, or `POST /api/assistant/ask`). The assistant is **read-only** and
can answer three kinds of question:

- how many active customers there are ("How many active customers do we have?");
- finding active customers by first or last name ("Find customers named Smith");
- looking up an active customer by ID ("Show me customer 42").

It never shares contact details, declines requests to change data, and answers each question on
its own, without memory of earlier questions. The full specification, plan, contracts and
acceptance record are in [specs/001-ai-customer-assistant](specs/001-ai-customer-assistant).

### Architecture

```
Angular /assistant page ──POST /api/assistant/ask (JWT, Admin, rate-limited)──▶ AssistantController
  → AssistantService            builds the prompt and options; timeout, grounding check, audit log
  → IChatClient (MEAI)          FunctionInvokingChatClient → provider client (Simulated or Anthropic)
      ↳ CustomerAssistantTools  3 approved, read-only tools (the allowlist)
  → ICustomerLookupService      read-only: count, search by name, get by ID (no contact details)
  → ICustomerRepository         EF Core LINQ, parameterized, active customers only
```

- **Provider independence.** `AssistantService` depends only on `IChatClient` from
  [Microsoft.Extensions.AI](https://learn.microsoft.com/dotnet/ai/microsoft-extensions-ai). The
  provider is chosen in one place, `Extensions/AiAssistantExtensions.cs`, from configuration.
- **Function calling.** MEAI's function-invocation middleware runs the tools the model asks for,
  up to `MaxToolIterations` round-trips. Only the 3 approved tools are ever offered.
- **Read-only by construction.** The tools can only reach `ICustomerLookupService`, which has no
  create, update or delete methods. Tool results use `CustomerSummaryDto` (ID, names, status, date
  added) and never include email or phone.
- **Safety.** A per-request timeout returns a friendly 503. A per-user rate limit returns 429. A
  grounding check replaces any answer that mentions a customer ID no tool returned or looked up.
  Requests to change data or share contact details are declined.
- **Auditing.** Each request writes one log entry: user, outcome, tools used, customers returned,
  elapsed time and the question **length**. The question text is never logged.

### Default provider: simulated ($0)

By default the assistant uses `SimulatedChatClient`, a predictable stand-in for a language model
that still uses real function calling through the same pipeline. It needs **no API key and costs
nothing**. The questions it understands and its exact answers are listed in
[contracts/simulated-scenarios.md](specs/001-ai-customer-assistant/contracts/simulated-scenarios.md).
For safety it can only be selected in the `Development` and `Testing` environments.

Development-only failure triggers exercise the error paths: `#simulate-error` (503),
`#simulate-timeout` (503 after `TimeoutSeconds`), `#simulate-refusal` (declined) and
`#simulate-ungrounded` (safe fallback).

### Configuration (`appsettings.json`, section `AiAssistant`)

| Key | Default | Meaning |
|---|---|---|
| `Provider` | `Simulated` | `Simulated` or `Anthropic` |
| `Model` | `simulated-v1` | Model ID reported or used by the provider |
| `MaxOutputTokens` | `2048` | Answer length limit |
| `MaxToolIterations` | `3` | Model round-trips per question |
| `TimeoutSeconds` | `30` | After this, the user gets "temporarily unavailable" |
| `MaxQuestionsPerMinute` | `10` | Per-user rate limit |
| `MaxSearchResults` | `10` | Customers returned by a name search |

Every value is required and validated at startup; there are no defaults in code.

### Optional: a real model (Anthropic)

Switching is configuration only. No code changes are needed:

1. Set `AiAssistant:Provider` to `Anthropic` and `AiAssistant:Model` to `claude-haiku-5-5`.
2. Provide credentials **outside source control**: `ant auth login`, or
   `dotnet user-secrets set "Anthropic:ApiKey" "<key>"` in `backend/`, or the `ANTHROPIC_API_KEY`
   environment variable. Never commit a key.

The estimated cost on Claude Haiku 5.5 is about **$0.0005 per question** (research.md R2). Live
verification of this provider is deferred (see "Deferred" in
[tasks.md](specs/001-ai-customer-assistant/tasks.md)).

## Spec-Driven Development with GitHub Spec Kit

The AI Customer Assistant was built with [GitHub Spec Kit](https://github.com/github/spec-kit) and
an AI coding agent, in a **tutor-led, human-in-the-loop** workflow. Specifications come first; the
code follows them.

| Step | Command | Output |
|---|---|---|
| 1. Principles | `/speckit-constitution` | [.specify/memory/constitution.md](.specify/memory/constitution.md): 9 principles, including layered architecture, secure configuration, test discipline, human oversight and responsible AI |
| 2. Specify | `/speckit-specify` | [spec.md](specs/001-ai-customer-assistant/spec.md): user stories, functional requirements and measurable success criteria; no technology choices |
| 3. Plan | `/speckit-plan` | [plan.md](specs/001-ai-customer-assistant/plan.md), [research.md](specs/001-ai-customer-assistant/research.md), [data-model.md](specs/001-ai-customer-assistant/data-model.md), [contracts/](specs/001-ai-customer-assistant/contracts), [quickstart.md](specs/001-ai-customer-assistant/quickstart.md) |
| 4. Tasks | `/speckit-tasks` | [tasks.md](specs/001-ai-customer-assistant/tasks.md): 77 ordered, test-first tasks grouped by user story, with checkpoints |
| 5. Analyze | `/speckit-analyze` | A read-only consistency check of spec, plan, tasks and constitution; findings were fixed before coding |
| 6. Implement | `/speckit-implement` | The code, one phase at a time: tests first (red), then the implementation (green), then a build-and-test checkpoint |
| 7. Accept | quickstart.md | [acceptance.md](specs/001-ai-customer-assistant/acceptance.md): pass or fail per success criterion, with the evidence |

How the workflow was run:
- **Human oversight.** Each phase was explained, then approved by the maintainer before it was
  built. The maintainer reviews and makes every commit.
- **Specs change first.** When the approach changed (for example, adopting the simulated provider
  so learning costs nothing), the spec, plan, contracts and tasks were revised before any code.
- **Test-first.** Each user story's tests were written and seen to fail before the implementation.
- **Small, working increments.** The application builds and passes all tests at every checkpoint.

## Tests

```
dotnet test tests/CustomerManagement.Api.Tests
cd frontend-angular && npm test && npm run build
```

The backend suite includes unit tests, pipeline tests through the real MEAI tool loop, and an
automated acceptance pass on the simulated provider (`AcceptanceTests.cs`). That pass covers 30
supported questions, 20 modification attempts, the failure triggers, and audit-log checks for
personal data. No test calls a real AI service.
