---
title: "View and reactivate inactive customers"
ticket: ""
source: "_bmad-output/spec-customer-reactivation.md"
status: built
interactive: true
review: "low"
baseline_revision: "9b36f809af5cf39667203e6aa9ce4f6e83b360b0"
---

# Result: view and reactivate inactive customers

The backend is commit `877b48d`. The Angular step awaits maintainer review in the working tree.

## Verification & AC Proof

- **Unit**: `dotnet test tests/CustomerManagement.Api.Tests` (196 passed), and `npm test -- --watch=false` (20 passed) and `npm run build` (succeeded) from `frontend-angular/`.
- **Live API**: a temporary script called the running API on local PostgreSQL.
- **Live UI**: a temporary script drove Microsoft Edge against the running API and Angular app.

The live scripts created temporary customers and deleted them. The existing rows were unchanged.

Paths: `API` = `backend/Controllers/CustomersController.cs`, `SVC` = `backend/Services/CustomerService.cs`, `REPO` = `backend/Repositories/CustomerRepository.cs`, `TS` and `HTML` = `customer-inactive-list.ts` and `.html` in `frontend-angular/src/app/features/customers/customer-inactive-list/`, `ROUTES` = `frontend-angular/src/app/app.routes.ts`.

| ID | Implementation | Executed test | Observed result |
| --- | --- | --- | --- |
| INV-1 | Existing methods not edited | Live API: list, get-by-ID, update, delete | Pass; get-by-ID on an inactive customer returns 404 |
| INV-2 | Assistant code not edited | Live API: ID lookup and name search | Pass; not found while inactive, found once active |
| INV-3 | `REPO:104` | Live API: compare all fields before and after | Pass; the SQL sets `IsActive` only |
| INV-4 | `API:13` | Live API without a token; code inspection for the role | 401 pass; 403 NOT VERIFIED (the only demo user is an administrator) |
| INV-5 | `SVC:90`, `TS:30`, `TS:45` | Live API log and live UI console searched for test data | Pass; customer IDs and status codes only |
| REQ-01 | `API:102`, `REPO:93` | Live API | Pass |
| REQ-02 | `REPO:93` | Live API (first name), live UI (last name) | Pass |
| REQ-03 | `API:117`, `SVC:90` | Unit, live API, live UI | Pass |
| REQ-04 | `SVC:90` | Live API: repeat request | Pass; 204, customer unchanged |
| REQ-05 | `SVC:90` | Unit, live API | Pass; 404 `ProblemDetails` |
| REQ-06 | `customer-list.html` | Live UI | Pass |
| REQ-07 | `ROUTES:31` | Live UI while logged out | Pass; redirected to login |
| REQ-08 | `HTML` | Unit, live UI | Pass |
| REQ-09 | `HTML:8` | Unit | Pass |
| REQ-10 | `HTML` | Unit, live UI | Pass |
| REQ-11 | `HTML:10` | Unit | Pass |
| REQ-12 | `TS:45` | Unit, live UI | Pass |
| REQ-13 | `HTML:35` | Unit | Pass |
| REQ-14 | `TS:52` | Unit, live UI | Pass |
| REQ-15 | `TS:55` | Unit, live UI with a customer deleted by another session | Pass |

## Rulings

- **Reactivation uses one `ExecuteUpdateAsync` statement.** It cannot overwrite other fields with old values. Cost if wrong: future logic attached to `SaveChanges` does not run for reactivation.
- **"Already active" has no service unit test, although the spec lists one.** The service cannot tell that case from an inactive customer, so the live API check covers it. Cost if wrong: a later change to that behavior has no automated test.

## Review

- **Level**: low. The author made two passes over the diff, its callers and the project rules.
- **Verdict**: no defects found, and no findings rejected.
- **Coverage gap**: the BMad default is an independent review by a separate agent. It did not run.
