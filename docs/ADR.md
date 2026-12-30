# Architecture Decision Records

Short records of the decisions that shaped the Claims Workbench. Each lists the context, the decision, and what was given up.

## ADR-001: One backend service, modular inside

**Context.** The brief asks whether the backend is one service or several. Claims, documents and repairer messaging are all small, share one transactional boundary (a claim change and its audit event must commit together), and are built by one person in a few hours.

**Decision.** One ASP.NET Core service. Inside it, business rules live in `Domain/` (pure, no I/O), orchestration in `Services/`, HTTP in `Endpoints/`. Repairer delivery sits behind an interface (`IRepairerGateway`) and an outbox table.

**Trade-off.** Distributed services would add network failure modes and distributed transactions for no benefit at this size. The outbox and gateway boundary are the seams where a messaging service could be split out later.

## ADR-002: .NET 10 minimal API + EF Core

**Decision.** C#/.NET over Java/Spring Boot. Minimal APIs keep the endpoint surface in one readable file. EF Core gives change tracking and optimistic concurrency with little code. `WebApplicationFactory` makes real end-to-end API tests cheap.

**Alternative.** Spring Boot is equally capable; not chosen because of more boilerplate for a project this size.

## ADR-003: SQLite for the database

**Decision.** SQLite, via EF Core. Zero setup, a reviewer can run the app with one command, and the schema is created and seeded on startup.

**Trade-offs and consequences.**
- SQLite stores `decimal` as text, so SQL cannot `SUM` or sort money. Totals are aggregated in memory over open claims (small set), and sorting by money is not offered. With PostgreSQL both would be done in SQL.
- No row-level concurrency features; handled in the application (ADR-004).
- A production deployment would use PostgreSQL or SQL Server; the code uses no SQLite-specific features, so the swap is a connection string and provider package.
- Money is `decimal` in a single reporting currency (USD in the UI). Multi-currency across the six markets is out of scope.

## ADR-004: Optimistic concurrency with a version number

**Context.** Two adjusters can open the same claim. A blind overwrite would silently lose one change, which is unacceptable for reserves and payments.

**Decision.** Every claim has an integer `Version`. Write requests carry `expectedVersion`. The service rejects a mismatch with **409** plus the current version, and EF Core's concurrency token catches the race between read and write. The UI shows the message with a **Reload** action rather than overwriting.

**Alternatives.** Pessimistic locks (hurt when someone leaves a claim open); last-write-wins (loses data); ETag/If-Match headers (equivalent, but a body field is simpler for a JSON client).

Documents and messages do not bump the version: they append rows and do not edit claim data.

## ADR-005: Audit events written in the same transaction

**Decision.** Each claim change appends a `ClaimEvent` in the same `SaveChanges` call, so history can never disagree with state. The timeline in the UI is driven by this table.

## ADR-006: Demo personas; no authentication yet

**Decision.** A demo-user selector switches between the FNOL intake dashboard and seeded adjuster personas. Writes send the selected name as an `X-Actor` header for the audit trail. The intake persona can submit a report using a seeded policy; adjusters use the existing caseload workbench.

**Consequence.** This is only a UI demo: anyone can switch personas, and the API does not enforce roles. Real authentication (OIDC, with roles and per-claim access) is the first production gap; the actor lookup is isolated in one function, so it is a contained change.

## ADR-007: Async repairer messaging through a transactional outbox

**Context.** Sending to an external repairer can be slow or fail. The adjuster should not wait for it, and a failure should not lose the message.

**Decision.** Sending a message inserts a `Pending` row plus an audit event in one transaction and returns immediately. A background worker delivers pending rows, retries with a growing delay, and after 3 failed attempts marks the message `Failed` and logs an event. The UI polls every 5 seconds while a message is pending.

**Synchronous vs async.** Status, reserve, payment and assignment changes are synchronous: the adjuster needs the result, and the rules must hold before returning. Messaging is async. Document upload is synchronous (file first, row second; the file is deleted if the row fails).

**Trade-off.** At-least-once delivery: a crash between a successful send and the database update could cause a duplicate. A production gateway would send an idempotency key.

## ADR-008: Server-enforced workflow and exposure rules

**Decision.** The status state machine and money rules live in the backend only (`ClaimWorkflow`, `ClaimService`); the UI offers only the transitions the API reports as allowed (`allowedTransitions`).

Rules: reserve cannot exceed the policy limit or fall below what is paid; payments cannot exceed the outstanding reserve and need Approved/Settled status; approval needs a reserve; settlement needs a payment; reject/reopen need a reason; closing releases the unused reserve.

**Exposure** = reserve − paid, summed over open (not Closed/Rejected) claims. Releasing reserve on close keeps this number honest.

## ADR-009: Angular with Material, signals for state

**Context.** The adjuster tool is table-, filter- and form-heavy, used all day, and needs to be accessible and consistent.

**Decision.** Angular (standalone components, signals, new control flow) with Angular Material. Chosen for its strong structure for forms and tables and because the author knows it best; Material supplies accessible tables, selects, dialogs and snackbars. Alternative considered: React (more flexible, but more libraries to choose for routing, forms and tables).

**State management.** No store library. Server state is fetched per page and held in component signals; the only shared state is the selected adjuster (a small service). Each mutation response is the full updated claim, so one round trip refreshes the screen with no cache invalidation to get wrong.

**Freshness and failure in the UI.**
- List requests use `switchMap`, so an older slow response cannot overwrite a newer one.
- Every screen has loading, empty and error-with-retry states.
- 409 shows the server's message with a Reload action.
- Backend failures surface the API's `detail` text; network failure shows a clear "cannot reach the server" message.

## ADR-010: UX shaped by the adjuster's day

- **Start on "My caseload"**, sorted by priority then age, because the adjuster's first question is "what needs me now?".
- **Overdue** is a first-class number and filter, defined by explicit SLAs (new claims untouched for 2 days, other open claims untouched for 7).
- **Exposure** is on the home screen, and on each claim, because reserve discipline is the adjuster's core responsibility.
- **Status pills** double as filters, one click from the summary to the list.
- **Next step** shows only legal actions, so the adjuster cannot attempt an invalid change.
- Colour is never the only signal; chips carry text, overdue has an icon and label.
