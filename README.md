# ProtectYou Claims Workbench

Take-home assessment (Chubb CECI, Fullstack Developer). A claims workbench with a lightweight FNOL intake flow: report a loss, then let an adjuster manage the resulting claim, attach documents, and message partner repairers.

> Status: backend and frontend are built and tested. See *Known gaps* for what is deliberately left out.

## Stack

| Layer | Choice | Why / alternative considered |
|---|---|---|
| Backend | C# / .NET 10, ASP.NET Core minimal API | Strong typing, fast to build. Alternative: Java/Spring Boot (not chosen, more boilerplate for this size). |
| Database | SQLite via EF Core | Zero setup, runs locally. Alternative: PostgreSQL (would use in production; EF Core makes the swap easy). |
| Frontend | Angular 21 + Angular Material (standalone components, signals) | Strong structure for a form- and table-heavy internal tool; accessible components out of the box. Alternative: React. |
| Tests | xUnit + WebApplicationFactory (backend), Vitest + Angular TestBed (frontend) | Real API tests run against a throwaway SQLite database. |

## Repository layout

```
backend/
  src/ClaimsWorkbench.Api/      API, domain, data access
  tests/ClaimsWorkbench.Tests/  unit + integration tests
frontend/                       Angular app
docs/
  AI_JOURNAL.md                 AI working journal (mandatory deliverable)
  ADR.md                        architecture decision records
  CLAIMS_WORKFLOW.md            simple claim workflow, flowchart, and enforced rules
```

## Domain model

- **Claimant**: person making the claim.
- **Policy**: cover type, coverage limit, excess, and effective dates.
- **Claim**: type (motor/property), status, assigned adjuster, priority, reserve, paid amount, version (for concurrency).
- **ClaimEvent**: append-only audit trail (status changes, reserve changes, notes).
- **ClaimDocument**: metadata for an uploaded file; file stored on disk.
- **RepairerMessage**: message to a partner repairer, delivered asynchronously via an outbox.

Outstanding exposure = reserve - paid.

Status flow: `New -> Triage -> Investigating -> Approved -> Settled -> Closed`; claims can be rejected from early stages and reopened to Investigating with a reason. See [the detailed workflow](docs/CLAIMS_WORKFLOW.md) for all transitions and conditions.

## API contract

Base URL `http://localhost:5276/api`. Enums are strings. Every claim mutation returns the full updated claim, so the UI needs one round trip per action. Write requests send an optional `X-Actor` header (the acting adjuster's name) for the audit trail.

| Method | Path | Purpose |
|---|---|---|
| GET | `/claims?status=&adjusterId=&type=&priority=&overdue=&q=&sort=&page=&pageSize=` | Caseload list (paged) |
| GET | `/claims/{id}` | Claim detail: claimant, policy, timeline, documents, messages, `allowedTransitions` |
| POST | `/claims/{id}/status` | `{toStatus, expectedVersion, reason?}` |
| POST | `/claims/{id}/reserve` | `{amount, expectedVersion, reason}` |
| POST | `/claims/{id}/payments` | `{amount, expectedVersion, note?}` |
| POST | `/claims/{id}/assign` | `{adjusterId, expectedVersion}` |
| POST | `/claims/{id}/documents` | multipart `file`, `category` |
| GET | `/claims/{id}/documents/{docId}/content` | Download |
| POST | `/claims/{id}/messages` | `{repairerId, body}`: queued, delivered asynchronously |
| GET | `/workbench/summary?adjusterId=` | Open/overdue/high-priority counts, reserve, paid, outstanding exposure, counts by status |
| GET | `/adjusters`, `/repairers` | Lookups |
| GET | `/intake/policies` | Active demo policies available to the intake form |
| POST | `/intake/claims` | Submit a basic FNOL report; creates a new, unassigned claim |

Errors are RFC 7807 problem details: 404 not found, **409 stale version** (includes `currentVersion`), **422 business rule violated**, 500 unexpected.

## Failure handling

- Stale writes: optimistic concurrency, 409 with the current version; the UI offers a reload.
- Partial writes: status change and its audit event are saved in one transaction.
- Slow or failed delivery to repairers: outbox table plus background worker with retries; failures are visible on the claim.
- Stale responses in the UI: `switchMap` cancels superseded list requests.
- Orphaned files: a document file is deleted if its database row cannot be saved.
- Consistent error shape (RFC 7807 problem details); the UI shows the `detail` text.

## Run locally

Prerequisites: .NET 10 SDK, Node 20+ with npm.

**Windows, one step:** double-click `start.bat` (installs frontend packages on first run, starts the API and UI in two windows, opens http://localhost:4200). `test-all.bat` runs both test suites.

Or manually:

Backend (terminal 1). The database and demo data are created on first start:
```
cd backend/src/ClaimsWorkbench.Api
dotnet run --urls http://localhost:5276
```

Frontend (terminal 2):
```
cd frontend
npm install
npm start
```
Open http://localhost:4200. Use "Demo user" (top right) to switch between the FNOL intake dashboard and adjuster workbench. This is a demo persona selector, not authentication.

Tests:
```
cd backend && dotnet test      # 40 tests: workflow rules + API end-to-end
cd frontend && npm test -- --watch=false    # 13 tests
```

Things to try in the demo:
- Overdue badges and the exposure total on the home screen; click a status pill or "Overdue" to filter.
- Open a claim in Investigating, set a reserve, move it to Approved, record a payment, then Settled and Closed (watch exposure fall).
- Open the same claim in two tabs, change status in one, then try in the other: the stale-data message with a Reload action.
- Send a repairer message: it shows Pending, then Sent. Include `[fail]` in the text to simulate an outage and watch retries end as Failed.
- Reset all data: stop the API and delete `backend/src/ClaimsWorkbench.Api/data/`.

Backend URL: if the API runs elsewhere, change `API_BASE` in `frontend/src/app/core/config.ts`. CORS allows `http://localhost:4200` (config key `Cors:Origins`).

## Design decisions

Full reasoning, with alternatives, is in [docs/ADR.md](docs/ADR.md). In short:
- One modular service; rules live in a pure domain layer and are enforced server-side.
- Optimistic concurrency (version number, 409) instead of locks or last-write-wins.
- Claim change + audit event in one transaction.
- Messaging to repairers is async via a transactional outbox; everything the adjuster needs an answer to is synchronous.
- Exposure = reserve - paid over open claims; closing a claim releases unused reserve.
- UI organised around the adjuster's day: my caseload first, overdue and exposure up front, only legal next steps offered.

## Known gaps and what I would do next

In priority order:
1. **Authentication and authorisation** (OIDC, enforced roles, per-claim access). Demo personas are switchable in the UI; the API does not enforce them (ADR-006).
2. **PostgreSQL** instead of SQLite, with migrations instead of `EnsureCreated`; money sorting and aggregation in SQL (ADR-003). The SQLite native package currently triggers a NuGet vulnerability warning (NU1903); acceptable for a local demo, not for production.
3. **Real repairer integration** with idempotency keys; today delivery is simulated.
4. **Multi-currency and market rules** across the six markets; amounts are shown in USD.
5. **Real-time updates** (SignalR/SSE) instead of polling while a message is pending.
6. **Document handling**: virus scanning, object storage, previews; today files go to local disk with type and size checks only.
7. **Frontend tests** for the page components (only services, utilities and the dialog are covered) and an end-to-end browser test; accessibility audit.
8. **Observability**: structured logs, metrics on outbox backlog, request tracing.
9. FNOL is intentionally minimal: it uses seeded demo policies and does not verify coverage with a real policy-administration system.

## AI usage

See [docs/AI_JOURNAL.md](docs/AI_JOURNAL.md).
