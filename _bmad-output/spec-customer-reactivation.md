---
title: View and reactivate inactive customers
source: Maintainer request, 2026-12-24
references:
  - .specify/memory/constitution.md
  - specs/001-ai-customer-assistant/spec.md
---

# View and reactivate inactive customers

## Intent & Invariants

An administrator can make a customer inactive by clearing "Active" on the edit form. The customer then disappears from the application, because every read returns active customers only. This change adds a list of inactive customers and an action that makes one active again.

### Invariants

- **INV-1**: The existing customer list, get-by-ID, update and delete operations shall keep their current routes, inputs and results.
- **INV-2**: The AI assistant shall not count, find or return inactive customers.
- **INV-3**: Reactivation shall change only the customer's active status.
- **INV-4**: The new endpoints shall require the `Admin` role.
- **INV-5**: The new code shall not write customer names, emails or phone numbers to backend logs or the browser console.

### Out of scope

- Opening, editing or deleting a customer while it is inactive.
- A deactivate button; the edit form already does this.
- Bulk reactivation, search, paging, or a history of who changed the status and when.

### Must not change

- The database schema: `IsActive` already exists, so no migration is needed.
- `CustomerDto`, the matching Angular `Customer` model, and `ICustomerLookupService`.
- Installed packages and configuration.

## Requirements

### API

- **REQ-01**: WHEN an administrator sends `GET /api/customers/inactive`, the API shall return 200 with every inactive customer, and no active customers, as a `CustomerDto` array.
- **REQ-02**: The API shall order the inactive list by last name, then first name.
- **REQ-03**: WHEN an administrator sends `POST /api/customers/{id}/reactivate` for an inactive customer, the API shall save the customer as active and return 204.
- **REQ-04**: IF the customer is already active, THEN the reactivate endpoint shall return 204 without changing the customer.
- **REQ-05**: IF no customer has the given ID, THEN the reactivate endpoint shall return 404 as `ProblemDetails`.

| Request | State | Result |
| --- | --- | --- |
| `GET /inactive` | No inactive customers | 200, `[]` |
| `POST /{id}/reactivate` | Inactive | 204, now active |
| `POST /{id}/reactivate` | Already active (repeat click, second tab) | 204, unchanged |
| `POST /{id}/reactivate` | Unknown or deleted ID | 404 |
| Either endpoint | No valid token | 401 |
| Either endpoint | Valid token without the `Admin` role | 403 |

### Angular

- **REQ-06**: The customer list page shall link to an inactive customers page at `/customers/inactive`.
- **REQ-07**: The inactive customers page shall use the existing login guard.
- **REQ-08**: WHEN the page opens, it shall load the inactive customers and show each one's first name, last name, email and phone, with a Reactivate button.
- **REQ-09**: WHILE the list is loading, the page shall show a loading message.
- **REQ-10**: IF there are no inactive customers, THEN the page shall show "No inactive customers found."
- **REQ-11**: IF the list fails to load, THEN the page shall show an error message instead of the empty message.
- **REQ-12**: WHEN the administrator selects Reactivate, the page shall send the request without a confirmation prompt.
- **REQ-13**: WHILE a reactivation is in progress, the page shall disable the Reactivate buttons.
- **REQ-14**: WHEN reactivation succeeds, the page shall reload the inactive list.
- **REQ-15**: IF reactivation fails, THEN the page shall show an error message and keep the list visible.

## Verification

### Automated

| Covers | Test |
| --- | --- |
| REQ-03, REQ-04, REQ-05, INV-3 | xUnit and Moq tests of the customer service: inactive, already active and unknown ID. Prior art: `CustomerServiceTests.cs`. |
| INV-2 | Existing assistant tests stay green without edits to their assertions. |
| REQ-01, REQ-03 (client side) | Vitest: the Angular service sends the correct method and URL. Prior art: `assistant/services/assistant.spec.ts`. |
| REQ-08 to REQ-15 | Vitest: page specs for loading, list, empty, load failure, in progress, success and reactivation failure. Prior art: `assistant/assistant.spec.ts`. |

Run `dotnet build backend/CustomerManagement.Api.slnx`, `dotnet test tests/CustomerManagement.Api.Tests`, then `npm test -- --watch=false` and `npm run build` from `frontend-angular/`.

### Live, against local PostgreSQL with demo data

The test project has no database or HTTP integration tests, so these checks prove the queries, routes and authorization.

1. Deactivate two customers through the edit form. Confirm they leave the main list and appear on the inactive page in the correct order (REQ-01, REQ-02, REQ-06, REQ-08).
2. Ask the assistant about one of them. Confirm it is not found (INV-2).
3. Reactivate that customer. Confirm it leaves the inactive page and returns to the main list with its other fields unchanged (REQ-03, REQ-14, INV-3).
4. Call reactivate again for the same ID, then for an unknown ID. Expect 204, then 404 (REQ-04, REQ-05).
5. Call both endpoints without a token. Expect 401 (INV-4).
6. Open `/customers/inactive` while logged out. Confirm the redirect to login (REQ-07).
7. Repeat list, get-by-ID, update and delete on an active customer. Get an inactive customer by ID and expect 404 (INV-1).

### Review

- Confirm both endpoints inherit the controller's `Admin` role requirement. The 403 case has no live check because the only demo user is an administrator (INV-4).
- Confirm the new code logs customer IDs only (INV-5).
