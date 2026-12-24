<!-- Verified 2026-12-24 against 18c8851. -->

# customer-management-fullstack

Customer management app: ASP.NET Core Web API (.NET 10), EF Core with PostgreSQL, and an Angular 22 frontend. It is a portfolio and learning project, so explaining the work matters as much as finishing it. BMad planning output lives in `_bmad-output/`.

## Policy

- `.specify/memory/constitution.md` applies to all work, whichever workflow is used, and wins any conflict with this file.
- Never commit, push or merge unless the maintainer asks for that specific action, even when a skill's workflow says to. Leave changes in the working tree for review.
- Work on a `feature/<area>-<short-description>` branch; `main` changes only through a pull request.
- Get approval before adding or upgrading packages, deleting files or changing configuration.
- Never commit secrets. Use User Secrets or the gitignored `backend/appsettings.Development.json`, and keep only non-secret defaults in `backend/appsettings.json`.
- Never edit an existing file in `backend/Migrations/` by hand; add a new EF Core migration.
- Keep each change to its stated purpose. Propose unrelated cleanup separately.
- Explain the important decisions and tradeoffs in a change, and get approval for each step of multi-step work.

## Planning workflow

- Use BMad for new work. Spec Kit (`.specify/`, `specs/`, `speckit-*` skills) is kept but not in use; use it only when the maintainer asks.
- Never plan the same feature in both.

## Where things are

- Planning or reviewing any change, or adding an endpoint, service, repository or AI tool: read `.specify/memory/constitution.md`.
- Changing the AI assistant (`backend/Assistant/`, `frontend-angular/src/app/features/assistant/`): read `specs/001-ai-customer-assistant/contracts/`.
- Changing AI provider setup: `backend/Extensions/AiAssistantExtensions.cs` is the only file that may reference a provider SDK.
- Customizing BMad: use the `bmad-customize` skill, which writes to `_bmad/custom/`. Never edit `.agents/skills/` or `.claude/skills/bmad*`; updates overwrite them.
- Exclude `.agents/` and `.claude/skills/` from code searches; they are most of the tracked files.

## Running and verifying

- Backend build: `dotnet build backend/CustomerManagement.Api.slnx`. Plain `dotnet build` fails at the repo root.
- Backend tests: `dotnet test tests/CustomerManagement.Api.Tests`.
- Angular, from `frontend-angular/`: `npm test -- --watch=false`, then `npm run build`. Plain `npm test` stays in watch mode in a terminal.
- Run the checks for every project you changed before calling work done, and report failures. There is no CI to catch them.
- Run the API with `dotnet run --launch-profile https` from `backend/`; the frontend expects `https://localhost:7066`.
- Leave build warning MSB3277 (EF Core version mismatch) alone; the fix is deferred and needs approval.

## Conventions that differ from defaults

- A backend DTO change updates the matching Angular models in the same change.
- Angular forms use Signal Forms (`@angular/forms/signals`), not Reactive Forms.
- Assistant tools stay read-only: they may depend only on `ICustomerLookupService`.
- Format only the lines you change. Most Angular files do not match the Prettier config, so formatting whole files buries the real diff.

## Known pitfalls

- The API base URL is hard-coded in `auth.interceptor.ts`, `auth.service.ts`, `customer.ts` and `environment.ts` under `frontend-angular/src/`. Change all four together, or requests lose their login token.
