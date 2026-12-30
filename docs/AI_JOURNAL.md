# AI Working Journal

**Tool:** Claude Code (VS Code extension). Everything in this repository was produced with it, directed by me.

This journal records, for each stage: what I asked for, what Claude generated, what I personally reviewed, which problems were found (and by whom), how each result was verified, and what I took from it. I have tried to be exact about who did what, including the places where I did not check something myself.

## Summary

| Area | Who decided | Who wrote | How it was verified |
|---|---|---|---|
| Stack: .NET + SQLite backend | Claude proposed, I accepted | Claude | Builds; 24 automated tests; real HTTP calls |
| Stack: **Angular + Material (Azure)** | **Me** (overrode React) | Claude, inside a project I created | Build; 10 automated tests; I ran the app |
| Domain rules, API contract, exposure logic | Claude proposed, I accepted | Claude | Automated tests for each rule |
| Scope, order of work, "explain before coding" | **Me** | n/a | n/a |
| One-click run script | **Me** (asked for it) | Claude | Provided; I ran the app with it |

**Honest limits.** I ran the application locally and used it in the browser. I have **not** yet run the test suites myself or read the generated code line by line; the test results reported below come from Claude running them in my environment. Before the walkthrough I intend to do both so I can explain the code. Most of the defects listed were found by Claude's own checks, not by me.

## Stage-by-stage log

### 1. Understanding the brief before any code
- **I asked:** I pasted the assessment and, once Claude had started scaffolding, told it to stop and tell me what it had understood before continuing.
- **Claude produced:** A summary of the task, the grading rubric and its weights, a proposed stack and plan. It also pointed out two things I had not settled: I had not explicitly told it to build, and the email (public repo or ZIP) conflicts with the PDF (private repo preferred).
- **I reviewed:** I read the summary and only then let it continue. This was deliberate: the rubric weights decomposition and decisions (50%) above code, so I wanted the design agreed first.
- **Verified:** By reading the summary against the brief.
- **Learned:** Asking an AI to restate the task is a cheap way to catch misunderstandings before they become code. The submission-format conflict remains mine to settle with the hiring contact.

### 2. Frontend framework: I overrode the AI's choice
- **Claude proposed:** React with Vite.
- **I decided:** Angular, because it is the framework I know best and I have to defend every decision in the walkthrough. I also chose Angular Material with the Azure/Blue palette.
- **What followed:** The AI's environment could not download packages (the npm registry returned 403), so it could not run `ng new`. It first checked a folder I had downloaded and correctly concluded it was the Angular CLI source code rather than an installable tool. I created the project myself and installed Angular Material; Claude then wrote the application inside it.
- **Verified:** Claude confirmed the project's Angular version (21), that dependencies were installed, and that it builds.
- **Learned:** The AI adapts well to a stack I choose, but only if I do the parts it cannot reach. The reasoning for choosing Angular is recorded in ADR-009.

### 3. Domain model and API design (backend)
- **I asked:** For a full-stack Claims Workbench, with the backend first.
- **Claude generated:** An ASP.NET Core minimal API with EF Core and SQLite; entities for claim, claimant, policy, adjuster, repairer, audit event, document and repairer message; a claim status state machine; reserve / paid / outstanding-exposure rules; optimistic concurrency (version number, HTTP 409); an outbox with a background worker for repairer messages; consistent problem-details errors; seed data.
- **I reviewed:** I reviewed the design as presented (the endpoint list, the rules and the failure handling in the README and ADRs) against the brief's guiding questions: exposure, sync vs async, partial writes, stale data. I did not read the source line by line.
- **Problems identified:**
  - SQLite cannot `SUM` or sort `decimal` columns. Claude found this while writing the list and summary queries, aggregated in memory, removed sorting by money, and recorded the limitation in ADR-003 rather than hiding it.
  - The first draft recomputed the "overdue" rule in two places. See stage 5.
- **Verified:** The solution builds; 24 automated tests pass (Claude ran them); Claude also started the API and called it with real requests, confirming that a stale write returns a 409 with a clear message and that the summary endpoint returns the expected figures.
- **Learned:** A "zero-setup" database choice has a real cost, and the honest move is to document it. Putting business rules in a pure domain layer made them easy to test one by one.

### 4. Tests
- **I asked:** For meaningful coverage of the core paths, not just a smoke test.
- **Claude generated:** Backend: rule tests (allowed and forbidden transitions, reason required to reject or reopen, reserve needed to approve, payment needed to settle) and end-to-end API tests against a throwaway database (filtering and search, status change bumps the version and logs an event, stale version returns 409 and changes nothing, reserve limits, payments reduce exposure, closing releases reserve, document type validation and download, message delivery, retry then failure). Frontend: API client, error mapping and dialog validation tests.
- **Verified:** 24 backend and 10 frontend tests pass (run by Claude).
- **Gaps I accept and have documented:** The two page components (workbench and claim detail) have no component tests and there is no browser end-to-end test. This is listed under "next steps" in the README.
- **Not yet done by me:** Running the suites myself (`test-all.bat`). I plan to, and to break a rule on purpose to confirm a test fails.

### 5. A fix that did not fix anything (AI error, caught on review)
- **What happened:** The list endpoint recompiled the "overdue" expression for every row. When asked to tidy it, Claude's first edit only renamed things, still recompiled each time, and added a comment claiming a test kept the two versions of the rule in agreement, a test that did not yet exist.
- **Resolution:** Claude replaced it with a plain method and then wrote the missing test (`Overdue_function_matches_sql_expression`), so the SQL rule and the in-memory rule cannot drift apart.
- **Learned:** Comments and "fixes" from an AI have to be checked against what the code actually does. A claim in a comment is not evidence.

### 6. Bug no test would have caught: dates and time zones
- **What happened:** While writing the frontend, Claude noticed SQLite returns dates with no time-zone marker, so a browser would treat them as local time and show wrong times.
- **Resolution:** A UTC conversion was added to the database context so the API sends a trailing `Z`. The backend tests still pass, and a real API response was checked to confirm the format.
- **Learned:** Cross-layer problems appear when both sides are built together, and automated tests on one side will not find them.

### 7. Frontend
- **I asked:** For an Angular UI using Material.
- **Claude generated:** A caseload screen (my claims by default, summary tiles for open / overdue / high-priority claims and outstanding exposure, status pills that filter, search, filters, sorting, paging) and a claim screen (details, financials, timeline, legal next steps only, reserve and payment dialogs, document upload, repairer messages that refresh while pending, a Reload prompt when data is stale). UX reasoning is in ADR-010.
- **I reviewed:** I ran the application locally and used it in the browser.
- **Problem identified (by Claude):** the production build failed because Angular tried to download Google Fonts through my company's TLS proxy ("unable to get local issuer certificate"). The build looked like it had hung because of the failed network fetch. Claude diagnosed it, turned off font inlining in the production configuration, and the build now finishes in about 4 seconds. It also raised the bundle-size warning threshold, since Angular Material makes the bundle larger than the default budget.
- **Verified:** Production build succeeds; unit tests pass; a CORS preflight check against the running API with the app's origin and custom header succeeded.
- **Learned:** Environment constraints (corporate proxy, blocked package registry) shaped the work more than the code did, and the AI needed them explained or discovered.

### 8. Guardrail hit
- **What happened:** In one verification command Claude included `rm -rf` to reset the demo database. My permission rules deny that command, so it was blocked. Claude did not look for a way around it; it re-ran the check without deleting anything.
- **Learned:** Permission rules are worth setting before letting an AI run commands.

### 9. Running everything in one step
- **I asked:** For a single way to start everything.
- **Claude generated:** `start.bat` (installs packages on first run, starts API and UI, opens the browser) and `test-all.bat`; the README documents both.
- **Verified:** I ran the application using it.

### 10. Documentation
- **Claude generated:** README (run steps, API contract, failure handling, design decisions, known gaps in priority order) and ten ADRs, each with alternatives and trade-offs.
- **I reviewed:** I read the README and ADR structure and checked the decisions match what I chose (Angular, Material, SQLite as a deliberate local-first choice).
- **Learned:** Writing down what was *not* done and why (no authentication, SQLite, simulated repairer delivery) makes the work easier to defend than silence.

## What I verified myself, and what I still will

| Check | Status |
|---|---|
| Application runs locally and I used it in the browser | Done by me |
| Backend and frontend tests pass | Run by Claude; I will re-run with `test-all.bat` |
| Generated code read and understood | Not yet; I will read the domain rules, `ClaimService` and the claim page before the walkthrough |
| Behaviour under two simultaneous editors (409 path) | Covered by an automated test; I will try it by hand in two browser tabs |
| Repairer outage path (`[fail]` in a message) | Covered by an automated test; I will try it by hand |

## What I learned about working with AI

1. **Direct the design, delegate the typing.** The decisions that mattered (Angular, scope, asking for an explanation first) were mine; the AI was fastest on scaffolding, tests and documentation.
2. **Make it state its understanding first.** That caught an unresolved conflict in the brief before any code existed.
3. **Treat explanations as claims, not evidence.** The "fix" with a false comment (stage 5) looked correct until checked against the code and tests.
4. **Verification has to cross layers.** The time-zone bug passed every test on one side and would have shown wrong times in the UI.
5. **The AI's environment is not mine.** Blocked package installs, a proxy and permission rules each changed the plan; naming constraints early saves time.
6. **Pace versus quality.** The AI produced a working full-stack system in a fraction of the time I would need by hand, but that speed moves the effort to review and verification. I am treating the review of the generated code as my main remaining task, not as optional.
