<!--
Sync Impact Report
- Version: 1.0.0 → 1.1.0 (MINOR: workflow guidance expanded)
- Modified: Development Workflow & Quality Gates (BMad is the primary workflow; Spec Kit is optional)
- Principles I–IX: unchanged
- Templates: no updates needed
-->
# Customer Management Fullstack Constitution

## Core Principles

### I. Layered Architecture & Provider Independence

- Backend code MUST follow the Controller → Service → Repository layering. Controllers MUST NOT
  access a `DbContext`, `DbConnection` or SQL directly. Repositories MUST NOT contain business
  rules.
- Services MUST receive their dependencies through constructor dependency injection, as
  abstractions suited to each dependency: repository interfaces, `ILogger<T>`, configuration
  (`IOptions<T>` or `IConfiguration`), AI client abstractions (for example, `IChatClient`), and
  other service interfaces. Services MUST NOT create these dependencies themselves with `new`.
- Every service and repository MUST be defined by an interface and registered in the DI
  container (`Program.cs` or an `Extensions/` method).
- Because services depend only on abstractions, the existing EF Core/PostgreSQL implementation
  and a future Dapper/SQL Server implementation can sit side by side, chosen by configuration and
  DI, with no change to services or controllers.
- Domain entities MUST NOT be returned from or accepted by API endpoints. Requests and responses
  MUST use DTOs, converted by mappers.
- AI features MUST follow the same layering. Model clients, prompts and tool definitions live
  behind service interfaces and are never called from controllers or UI code directly.
- Cross-cutting setup (authentication, CORS, OpenAPI, AI clients) MUST live in `Extensions/`.
  Cross-cutting exception handling MUST live in `Middleware/`.

Rationale: a predictable layered structure keeps each layer testable with mocks and lets new
data stores or AI providers be added without rewriting existing features.

### II. Explicit API Contracts & Validation

- Every endpoint MUST validate input with DTO DataAnnotations (or equivalent) and rely on
  `[ApiController]` to return 400 automatically for invalid input.
- Error responses MUST use RFC 7807 `ProblemDetails`:
  - Unhandled exceptions MUST go through `GlobalExceptionHandler`, which maps known exception
    types to status codes and returns a generic message for everything else.
  - ASP.NET Core MAY produce standard HTTP error responses directly, without going through
    `GlobalExceptionHandler`: model-validation 400s from `[ApiController]`, 401/403 from the
    authentication and authorization middleware, and 404/405 from routing.
    `AddProblemDetails()` keeps those responses consistent.
  - Controllers MAY return `NotFound()`, `Conflict()` and similar results directly for
    expected outcomes. Exceptions are for exceptional conditions.
  - Internal details (stack traces, SQL, connection strings, raw AI provider errors) MUST NOT
    appear in any response.
- Status codes MUST be consistent: 200/201/204 for success, 400 for invalid input, 401/403 for
  authentication and authorization failures, 404 when a resource is missing, 409 for conflicts.
- The backend API is the single contract for every client. The Angular models and the future
  React models MUST match the backend DTOs field for field. A DTO change MUST update every
  existing client's TypeScript models in the same change.
- Frontend code MUST be written in TypeScript with `strict` mode on. `any` MUST NOT be used for
  API payloads.

Rationale: several frontends (Angular today, React later) depend on one stable, predictable
contract.

### III. Secure Configuration & Security by Default

- Secrets (JWT keys, PostgreSQL and SQL Server connection strings, demo credentials, AI provider
  API keys) MUST NOT be committed to source control.
- **Local development**: configuration and secrets MAY come from User Secrets, environment
  variables, or `appsettings.Development.json`, but only if that file stays gitignored and
  untracked. `appsettings.json` and any other committed file MUST contain only non-secret
  defaults.
- **Other environments** MUST supply secrets through environment variables or a managed secret
  store (for example, Azure Key Vault).
- Configuration MUST be bound to strongly typed options classes (`IOptions<T>`) and validated at
  startup. The application MUST fail fast if required security configuration is missing or too
  weak (for example, a JWT key under 32 bytes).
- Frontend code MUST NOT contain secrets. API base URLs MUST come from environment
  configuration, not literals in source files.
- Every API endpoint MUST require authentication unless it is explicitly marked
  `[AllowAnonymous]` with a documented reason. Authorization MUST be role- or policy-based and
  least-privilege.
- JWTs MUST be validated for issuer, audience, lifetime and signing key. Passwords MUST be stored
  only as hashes.
- CORS MUST allow only configured origins. Wildcard origins are prohibited.
- Database accounts MUST be least-privilege. The application's runtime login MUST NOT own the
  schema or hold `db_owner`/superuser rights.
- Logs MUST NOT contain secrets, tokens, passwords or full customer personal data.

Rationale: the system handles customer personal data and will hold credentials for several
databases and AI providers.

### IV. Data Access Integrity

- **PostgreSQL / EF Core (existing)**: the current EF Core + Npgsql implementation MUST be kept.
  Schema changes MUST go through EF Core migrations. Editing an applied migration or changing
  the database by hand is prohibited.
- **SQL Server / Dapper / T-SQL (planned)**: every query MUST be parameterized. Building SQL by
  concatenating or interpolating user input is prohibited. T-SQL (tables, views, stored
  procedures, functions) MUST be kept as versioned scripts in source control and applied by a
  repeatable migration mechanism. Ad-hoc production changes are prohibited.
- Dynamic SQL inside T-SQL MUST use `sp_executesql` with parameters and MUST NOT run
  untrusted input.
- Write operations that span several statements MUST use transactions.
- Each data store's implementation MUST stay behind the repository interfaces from Principle I.
  Provider-specific types MUST NOT leak into services.
- All I/O MUST be asynchronous end to end (`async`/`await`, EF Core async APIs, Dapper `*Async`).

Rationale: two data-access styles in one codebase need firm rules to stay safe (no SQL
injection), reproducible (versioned schema) and interchangeable.

### V. Test & Build Discipline (NON-NEGOTIABLE)

- New or changed backend service logic MUST come with xUnit unit tests that use Moq, in
  Arrange/Act/Assert style with `Method_Scenario_ExpectedResult` naming.
- Dapper repositories and T-SQL objects MUST have integration tests against a real SQL Server
  instance (for example, a container). EF Core repositories SHOULD have integration tests against
  PostgreSQL.
- New or changed Angular code with logic MUST come with Vitest specs. React code MUST come with
  tests in the testing framework chosen for that project.
- AI features MUST be testable without calling a live model: model clients sit behind
  interfaces and are faked in unit tests.
- A change is complete only when every affected project builds and its tests pass
  (`dotnet build`, `dotnet test`, and each frontend's build and test commands). A broken build
  MUST NOT be merged into `main`.
- Bug fixes SHOULD include a test that fails before the fix and passes after it, wherever that is
  practical.

Rationale: a growing, multi-stack codebase stays reliable only if each change adds to the test
suite.

### VI. Incremental, Scoped Development

- Work MUST be delivered in small, independently reviewable increments. Each increment MUST
  build, pass its tests and leave the application working.
- Each change MUST address only its stated purpose. Unrelated refactoring, clean-up or "while
  I'm here" improvements MUST be proposed separately.
- The smallest correct fix MUST be preferred. Root causes MUST be identified and explained before
  a fix is applied.
- Existing code (including commented-out code) MUST NOT be removed unless the change explicitly
  calls for it.
- New stacks (React/TypeScript, SQL Server/T-SQL/Dapper, AI features) MUST be added next to
  existing ones, never in place of them. The existing Angular frontend and PostgreSQL/EF Core
  implementation MUST keep working through every increment.
- New abstractions, libraries or packages MUST be justified by a current requirement (YAGNI).

Rationale: small, reversible steps keep risk low and leave the maintainer in control.

### VII. Human Oversight of AI-Generated Changes (NON-NEGOTIABLE)

- Every AI-generated or AI-assisted change (code, SQL, configuration, documentation) MUST be
  reviewed and approved by a human maintainer before it is committed or merged.
- AI coding agents MUST present proposed changes (or a plan) before making them when asked to,
  MUST respect any read-only or "do not modify" instruction, and MUST NOT install packages,
  delete files or change configuration without explicit approval.
- AI agents MUST NOT commit, push, merge, deploy or run destructive database operations unless
  the maintainer explicitly asks for that specific action.
- AI agents MUST report outcomes faithfully: failed builds or tests, skipped steps and any
  uncertainty MUST be stated, never hidden.
- AI-generated code is held to exactly the same standards (Principles I–VI and IX) as
  human-written code. Being AI-generated is never a reason to skip review or tests.

Rationale: AI accelerates development, but accountability for what ships stays with people.

### VIII. Responsible AI Application Development

- AI features MUST be built in C#/.NET. They SHOULD use provider-agnostic abstractions (for
  example, `Microsoft.Extensions.AI` `IChatClient`) so the model provider can change through
  configuration. Model IDs, endpoints and limits MUST come from configuration, not literals in
  code.
- **Approved tool calling**: a model may call only tools on an explicit allowlist that is
  registered in code. Each tool MUST have a narrow purpose, a typed and validated parameter
  schema, and run under the calling user's authorization (least privilege).
- Model-produced tool arguments MUST be treated as untrusted input. They MUST be validated
  server-side and MUST NOT be passed into SQL, shell commands or file paths without
  parameterization or sanitization.
- Tools that create, update or delete data, send messages, or spend money MUST require explicit
  human confirmation before they run. Read-only tools MAY run without confirmation.
- Customer personal data MUST be sent to an AI provider only when the feature requires it, and
  only the minimum fields needed.
- AI interactions (prompt metadata, tool calls, outcomes, errors) MUST be logged for audit,
  following the logging limits in Principle III. AI features MUST enforce timeouts, token
  limits and rate limits, and MUST degrade gracefully when the provider is unavailable.
- Prompts and system instructions MUST be versioned in source control and reviewed like code.

Rationale: AI features that can call tools act on real data, so they need the same least
privilege, validation and audit controls as any other privileged code path.

### IX. Tutor-Led Development

- This repository is both a portfolio project and a learning environment. Building the
  maintainer's understanding is a goal in its own right, alongside working software.
- When the maintainer asks, development MUST go one task or one concept at a time, and the next
  step MUST NOT start until the maintainer is ready.
- AI assistants MUST explain the important syntax, terminology, architectural decisions and
  implementation tradeoffs behind the changes they propose or make, at a depth that suits the
  maintainer's request.
- When the maintainer wants to practise, the AI assistant MUST guide instead of writing the code:
  describe the steps, give hints, review what the maintainer wrote, and write code only when
  asked.
- AI assistants MUST NOT implement an entire feature automatically without the maintainer's
  approval. Multi-step work MUST be broken into proposed steps that the maintainer approves.

Rationale: a portfolio project is only valuable if its author understands and can explain every
part of it.

## Technology Stack & Constraints

- **Backend**: ASP.NET Core Web API on .NET 10 (C#), JWT Bearer authentication, built-in OpenAPI
  with Swagger UI (Development only).
- **Data — existing**: PostgreSQL through Entity Framework Core 10 and the Npgsql provider.
  This MUST be kept.
- **Data — planned**: SQL Server through Dapper, with versioned T-SQL scripts for schema and
  stored procedures, added alongside PostgreSQL behind the same repository interfaces.
- **Frontend — existing**: Angular 22 standalone components, Signals and Signal Forms, RxJS for
  HTTP streams, functional guards and interceptors, Vitest. This MUST be kept. NgModules MUST
  NOT be introduced.
- **Frontend — planned**: React with TypeScript (`strict`), in its own top-level folder
  (for example, `frontend-react/`), consuming the same API contract as Angular.
- **AI — planned**: C#/.NET AI features behind service interfaces, using provider-agnostic
  abstractions (Principle VIII).
- **Testing**: xUnit, Moq and coverlet for .NET. Vitest and jsdom for Angular. The React test
  framework is chosen when that project starts.
- Adding a new runtime dependency or stack component requires a justification in the feature
  plan.

## Development Workflow & Quality Gates

- Work MUST happen on a feature branch (`feature/<area>-<short-description>`) and reach `main`
  only through a pull request.
- Commits SHOULD follow Conventional Commits (`feat(angular): …`, `feat(react): …`,
  `feat(data): …`, `fix: …`, `docs: …`).
- The human maintainer reviews, commits, pushes and merges (Principle VII).
- Larger features SHOULD be planned with BMad, the primary workflow, before they are built. Spec Kit
  (specify → clarify → plan → tasks → implement) MAY be used instead when the maintainer chooses it.
  A feature MUST NOT be planned in both. Either way, work goes one increment at a time (Principles VI
  and IX), and every plan MUST be checked against Principles I–IX.
- Pull request gates:
  - all affected builds and tests pass (Principle V);
  - the diff is scoped to its stated purpose (Principle VI);
  - API contract changes are mirrored in every client (Principle II);
  - no secrets are committed (Principle III);
  - SQL is parameterized and schema changes are versioned (Principle IV);
  - AI tools are on the allowlist and side-effecting tools require confirmation (Principle VIII);
  - a human has reviewed every AI-generated change (Principle VII).

## Governance

- This constitution takes precedence over other conventions in this repository. Where guidance
  conflicts, this document wins.
- Amendments MUST be made through `/speckit-constitution` (or an equivalent documented edit),
  MUST include a Sync Impact Report, and MUST be approved by the maintainer before merging.
- Versioning follows semantic versioning:
  - MAJOR: a principle is removed or redefined in a backward-incompatible way.
  - MINOR: a new principle or section is added, or existing guidance is materially expanded.
  - PATCH: clarifications, wording or typo fixes.
- Compliance: every pull request review and every `/speckit-plan` Constitution Check MUST verify
  Principles I–IX. Any deviation MUST be justified in the plan's Complexity Tracking section
  and approved by the maintainer.

**Version**: 1.1.0 | **Ratified**: 2026-12-05 | **Last Amended**: 2026-12-24
