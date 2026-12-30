# Claim workflow and rules

This guide describes the workflow implemented in this demo. It separates rules the API enforces from the adjuster's recommended work, which the app does not enforce as a checklist.

## Roles

- **FNOL Intake Desk:** records a First Notice of Loss (FNOL). A valid report becomes a new, unassigned claim.
- **Adjuster:** reviews claims, assigns work, updates the status, records internal comments, reserves and payments, attaches documents, and contacts repairers.

The role selector is for demonstration only. It is not a login, and the API does not enforce role permissions.

## At a glance

```mermaid
flowchart TD
    A[Report a loss] --> B{Required details valid?}
    B -->|No| A
    B -->|Yes| C{Policy exists and loss date is covered?}
    C -->|No| A
    C -->|Yes| N[New - unassigned]

    N -->|Triage| T[Triage]
    N -->|Reject with reason| R[Rejected]
    T -->|Investigate| I[Investigating]
    T -->|Need information| W[Waiting for Information]
    T -->|Reject with reason| R
    I -->|Need information| W
    I -->|Reject with reason| R
    W -->|Information received| T
    W -->|Information received| I
    I -->|Photo + Estimate or Invoice + reserve above zero| V[Approval evidence is complete]
    V -->|Approve| P[Approved]

    P -->|More investigation needed| I
    P -->|Record payment| M[Payment recorded]
    M -->|Paid amount is greater than zero| S[Settled]
    S -->|Optional additional payment| M
    S -->|Close| X[Closed - unused reserve released]

    R -->|Reopen with reason| I
    X -->|Reopen with reason| I
```

The diagram shows the usual successful route, information-request route, and reject/reopen routes. A payment is allowed only while Approved or Settled; the API does not require the entire reserve to be paid before settlement or closure.

## 1. FNOL: report the loss

The intake user enters claimant name, email, phone, policy, loss date, and incident details. The API requires:

- Claimant name: present, at most 150 characters.
- Email: valid email format, at most 254 characters.
- Phone: present, at most 40 characters.
- Policy: an existing policy selected from the demo policy list.
- Incident details: present, at most 2,000 characters.
- Loss date: not in the future and inside the selected policy's coverage dates.

Invalid details or a loss date outside coverage are rejected; the claim is not created.

### Exact policy-date rule

There is **no single fixed policy period** for all claims. Each policy has its own `StartDate` and `EndDate`. The server compares calendar dates, inclusively:

`StartDate.Date <= LossDate.Date <= EndDate.Date`

A loss on the start date or end date is accepted; a loss one day before or after is rejected. Future loss dates are always rejected.

The demo seed creates policy dates relative to the time the database is first seeded:

- Start date = seed time minus that policy's configured months in force (currently 12–30 months).
- End date = seed time plus that policy's configured months until renewal (currently 3–11 months).
- The policy number suffix shows its start date in `DDMMYYYY` format, for example `AUTO-FL-30122025`.

Those are demo-data ranges, not an insurance standard. The exact dates for a claim appear under **Cover period** on its detail page. The FNOL policy selector currently lists policies active as of today; it does not connect to a real policy-administration system.

A valid FNOL creates a claim with:

- Status **New**, priority **Medium**, and no assigned adjuster.
- Reserve and paid amount both zero.
- A generated claim reference and an audit event recording that the FNOL was received.

### Priority in this demo

Every newly submitted FNOL is assigned **Medium**. The app does not calculate priority from the loss description, policy, damage, or urgency. The preloaded demo claims have Low, Medium, and High values set in seed data to demonstrate the labels; they are not produced by a scoring rule.

Adjusters can view, filter, and sort by priority, but there is currently no UI or API action to set or change it. During triage, urgency assessment is guidance only. As a suggested human interpretation—not an enforced rule—**High** can mean immediate safety risk or major urgent damage, **Medium** a normal review, and **Low** limited impact with no urgent action.

## 2. New and Triage

The adjuster finds unassigned FNOLs by switching the workbench to **All claims**. A claim can move from **New** to **Triage**, or be rejected with a reason.

Suggested triage work:

1. Check that the claimant and incident details are understandable.
2. If information is missing, move the claim to **Waiting for Information**, add an internal comment describing the request, and send the email manually outside the app.
3. Review the selected policy and loss date. In this demo, the API checks the stored policy dates only; it does not verify active coverage with an insurer.
4. Assess urgency and decide who should handle the claim.
5. Assign an adjuster, then move the claim to **Triage**.

**What the app enforces:** the allowed status transition and that an assignment refers to an existing adjuster. Assignment can be changed or cleared at any status.

When information is missing, move the claim from **Triage** or **Investigating** to **Waiting for Information** and add an internal comment describing what was requested. Send the email manually outside the app. When the information arrives, attach files under **Documents**, add a comment recording receipt, then move the claim back to **Triage** or **Investigating** as appropriate. Attachments are not required to enter or leave **Waiting for Information**. The app does not send emails or automatically verify delivery/replies; staff record the request and response in comments.

**What it does not provide or enforce:** a triage checklist, a required assignment before leaving Triage, priority changes, severity rules, or supervisor approval. Repairer messages are only for repairers.

## 3. Investigating

Move a triaged claim to **Investigating** when evidence gathering or assessment is needed. Suggested work includes reviewing the incident account, estimates, photos, reports, and repairer information; identifying what is still unknown; and recording the basis for the decision.

Available tools and evidence rules in the claim detail screen:

- Attach a non-empty PDF, JPG/JPEG, PNG, DOCX, or TXT file up to 10 MB. Attachments can be added at any status.
- Before moving from **Investigating** to **Approved**, attach at least one **Photo** and either an **Estimate** or an **Invoice**. This demo applies the same baseline to Motor and Property claims. A police report is not universally required because many losses do not involve police.
- Add an internal comment of up to 2,000 characters; it is added to the claim timeline with the acting demo user and time, and is not emailed.
- Queue a message to an existing repairer. The body is required and limited to 2,000 characters; delivery runs asynchronously. A simulated failure is tried up to three times total.
- Set or update the reserve, subject to the financial rules below.

The approval gate checks the attachment categories, not the file contents, and is a simple demo rule rather than a universal insurance standard. The app does not require repairer messages, investigation notes, fraud checks, liability findings, or coverage decisions as separate fields.

## 4. Set the reserve and decide

A reserve is the estimated amount set aside for the claim. It can be changed only while the claim is open (not Closed or Rejected), and:

- It cannot be less than the amount already paid.
- It cannot exceed the selected policy's coverage limit.
- A reason is required for every reserve change.
- It must be greater than zero before moving to **Approved**.
- An approval also requires a **Photo** and either an **Estimate** or an **Invoice** attachment.

The API allows a reserve of zero before approval if nothing has been paid. It does not subtract the policy excess from the coverage-limit check.

From **Investigating**, the adjuster can:

- Move to **Approved** after setting a reserve greater than zero.
- Move to **Rejected** with a reason.

**Approved** means the claim has passed this demo's decision point. It is not a separate supervisor sign-off or an external coverage determination.

## 5. Record payment, settle, and close

- Payments can be recorded only in **Approved** or **Settled**.
- Each payment must be greater than zero.
- Total paid cannot exceed the current reserve. Increase the reserve first if more is needed, while staying within the policy limit.
- At least one payment (`Paid > 0`) is required to move from **Approved** to **Settled**.
- The app does not require `Paid` to equal the reserve before settling or closing. Additional payments can be recorded while Settled.
- **Settled** can move to **Closed**. On close, any unused reserve is reduced to equal the amount paid, releasing the remainder from outstanding exposure.

`Outstanding = Reserve - Paid`. The workbench exposure total excludes Closed and Rejected claims. Recording a payment updates the demo claim balance; it does not transfer money through a bank or payment provider.

## 6. Reject and reopen

Rejection is available only from **New**, **Triage**, or **Investigating**, and always requires a non-empty reason. There is no direct transition from Approved or Settled to Rejected.

Closed and Rejected claims can be reopened to **Investigating** with a reason. The app does not have a separate Reopened status. An Approved claim can also return to Investigating for more work; that transition does not currently require a reason.

## Allowed status transitions

| Current status | Allowed next status | Additional condition |
|---|---|---|
| New | Triage | No extra status condition |
| New | Rejected | Reason required |
| Triage | Investigating | No extra status condition |
| Triage | Waiting for Information | No API condition; recommended comment and manual email |
| Triage | Rejected | Reason required |
| Investigating | Approved | Photo and either Estimate or Invoice attached; reserve must be greater than zero |
| Investigating | Waiting for Information | No API condition; recommended comment and manual email |
| Investigating | Rejected | Reason required |
| Waiting for Information | Triage | Information received; continue triage |
| Waiting for Information | Investigating | Information received; continue investigation |
| Approved | Settled | Paid amount must be greater than zero |
| Approved | Investigating | Return for more work; no reason currently required |
| Settled | Closed | Unused reserve is released |
| Closed | Investigating | Reopen reason required |
| Rejected | Investigating | Reopen reason required |

Any transition not listed above is rejected by the API.

## Rules that apply throughout the workflow

- Claim changes include an expected version. If another user has changed the claim since it was loaded, the API returns **409 Conflict** instead of overwriting newer data; reload before retrying.
- Status, comment, reserve, payment, and assignment changes are recorded in the claim timeline. The UI sends the selected demo user's name as the actor; this is not authenticated identity.
- New claims become overdue when they have not been touched for more than 2 days. Other open claims, including **Waiting for Information**, become overdue after more than 7 days without an update. Waiting does not pause this timer; adding a comment updates the activity time. Closed and Rejected claims are excluded.
- Rejection, status progression, reserves, and payments are domain rules; intake and investigation checklists are guidance only.

## Important demo limitations

This workflow is suitable for demonstrating a basic claim lifecycle. It does not provide real authentication, external policy verification, fraud/liability checks, supervisor authority controls, actual payment processing, automatic claimant email, or insurer notifications. Those would need to be added for production use.
