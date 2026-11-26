# Coaching

## Purpose

A coaching log records a supervisor's coaching of one employee: which checklist items were
covered (Follow Through, OPS Performance, OPS House Rules Violation, OPS PIP), what the concern
was, the supervisor's notes, optional supporting PDFs and the supervisor's signature. The log is
then Pending. The coached employee reads it, enters a response and a commitment and signs; it is
then Completed and locked (BR-CCH-004). A PDF of the log can be produced from a template.
Plan 04. Prototype: `docs/superpowers/specs/2026-11-20-coretrack/prototype-reference.md`
section 2, Coaching.

Coaching is not a scorecard or a performance evaluation: it has no scores, no period and no
rating (see the glossary). Nobody creates a log about themselves (BR-ACC-004).

## Carried over vs new

Old portal paths are under `C:\Users\Ralph.Magat\repos\core-ops-portal` (read only), client in
`cas.opsportal.web.client/src/features/coaching`, server in `Core.Agile.OpsPortal.Web.Server`.

Carried over (verified in the old code):

- The four checklists, each with an "Others" box that needs text when ticked (BR-CCH-001,
  BR-CCH-002).
- Supporting documents are PDF only (BR-CCH-003).
- The coaching date is the save date, stamped by the server (BR-CCH-003).
- The employee must enter a response, a commitment and a signature (BR-CCH-004).
- The log cannot be edited once the employee has signed (BR-CCH-004).
- Edit by Admin, OM, BPM or the creator; delete by the same, with the creator limited to unsigned
  logs (BR-SIG-002, BR-CCH-007).

New in CoreTrack:

- Checklists live in settings, so an item can be added, renamed or retired without a release; a
  retired item is hidden on new logs and kept on old ones (BR-CCH-005).
- Items can be limited to departments, and the department is saved on each log (BR-CCH-005,
  BR-CCH-006).
- Several supporting PDFs per log (cap of 5); the old form kept one file (BR-CCH-003).
- The creator's delete of a signed log is refused (409); the old portal emailed a deletion request
  to the OM and BPM holders (BR-CCH-007). No coaching email is built.
- Stored Pending / Completed status, one signature per role, a version check on acknowledge
  (BR-SIG-005, BR-SIG-006, BR-CCH-004).
- Record reach by access type and the senior-staff overlay, enforced on every action (BR-ACC-001,
  BR-ACC-003, BR-ACC-005): a log outside the caller's scope answers 404.
- A refused action on a visible log answers 409 (the old portal answered 403, open question (ab)).
- The PDF is rendered by CoreTrack from the template layout; the old portal merged a Word
  template and zipped it with the attachment.

## Main entities

Schema `cch` (`references/database/Sql/Coaching_Schema.sql`, DESIGN NOTES at its top):

- `cch.Sessions`: the log. Employee, department, the concern and notes fields, the employee's
  response and commitment, soft delete (BR-SIG-007). The coaching date is `CreatedAt`.
- `cch.Signatures`: one row per role (`supervisor`, `employee`).
- `cch.ItemRecords`: one row per ticked checkbox; `Specifics` holds the "Others" text.
- `cch.Categories` and `cch.Items`: the four checklists and their checkboxes; "Others" is an item
  with `RequiresExplanation = 1`.
- `cch.CategoryItemMap` and `cch.DepartmentItemMap`: which category an item sits under, and which
  departments an item is limited to (no rows = every department).
- `cch.Templates`: the templates offered for the PDF.
- Plan 04 adds (align scripts Ralph runs): a stored Status on the log, one signature per role, and
  `cch.Attachments` for the supporting PDFs.

### Checklists and seeded items

Four categories, 19 items (seed in `Coaching_Schema.sql` section 6). The item named "Others"
requires an explanation.

| Category (code) | Items in order |
|-----------------|----------------|
| Follow Through Coaching (FTC) | Quality Assurance; Peer Coaching; Side-by-Side Coaching; Client Request Coaching; Others |
| Ops Performance Coaching (OPC) | Monthly Scorecard; Mishandled Cases; Audit Error; Client Escalations/Concerns; Others |
| Ops House Rules Violation Coaching (HRV) | OPS House Rules; Program Specific House Rules; Training COC; CORE COC on Attendance; Others |
| Ops PIP Coaching (PIP) | Quality Assurance; Monthly Scorecard; Overall Performance; Others |

### Fields and what is required

Enforced as the old form and acknowledgement page do (sources in BR-CCH-001 to BR-CCH-004), plus
the CoreTrack rules.

Supervisor, on data entry (the log is Pending when saved):

| Field | Required? | Notes |
|-------|-----------|-------|
| Campaign/Department | No (shown, saved by the server) | BR-CCH-006; not chosen freely |
| Employee Name | Yes | "Employee Name is required." Not oneself (BR-ACC-004) |
| Checklist ticks | No minimum | BR-CCH-001 |
| "Others" text | Yes, only when that "Others" item is ticked | BR-CCH-002; old messages "Please specify General Coaching." (Follow Through), "Please specify." (the other three) |
| Describe performance concerns or issues (be specific and include dates and examples) | Yes | "Performance Concerns or Issues are required." Rich text |
| Supervisor Notes | Yes | "Supervisor Notes are required." Rich text |
| Supporting Documents | No | PDF only, up to 5, 10 MB each (BR-CCH-003) |
| Supervisor signature | Yes | "Supervisor signature is required." |
| Coaching date | Not a field | Server date at save (BR-CCH-003) |

Start Doing, Stop Doing and Continue Doing are commented out of the old form. They stay stored
and are shown read-only only on a log that has them (migrated logs).

Employee, on acknowledgement:

| Field | Required? | Message |
|-------|-----------|---------|
| Employee response | Yes | "Employee response is required" |
| Employee commitment | Yes | "Employee commitment is required" |
| Employee signature | Yes | "Employee signature is required" |

## Lifecycle

1. Create: the supervisor (Admin, OM, BPM, DL, STL or TL) saves the log with their signature
   (role `supervisor`); status Pending (BR-SIG-001). The coaching date is the save date.
2. Edit: while Pending only, by Admin, OM or BPM on any log and DL, STL or TL on their own
   (BR-SIG-002). The coaching date and the department do not change; supporting PDFs can be added
   or removed (a removed file is soft-deleted, not erased). A Completed log answers 409.
3. Acknowledge: only the coached employee (BR-ACC-002); response, commitment and signature (role
   `employee`); status Completed and the log is locked (BR-CCH-004).
4. Delete: Admin, OM and BPM any log, even Completed; DL, STL and TL their own and only while
   Pending (BR-CCH-007). Soft delete; attachments are kept (BR-SIG-007).
5. PDF: a log can be rendered to PDF from an active template; the scope is checked on the log first.

## Business rules

IDs are in `docs/BUSINESS-RULES.md`; all are `Proposed`.

- BR-CCH-001: four checklists and their items.
- BR-CCH-002: "Others" needs an explanation.
- BR-CCH-003: PDF-only supporting documents; coaching date is the server save date.
- BR-CCH-004: the log locks when the employee responds and signs.
- BR-CCH-005: checklist items managed in settings; retired items; department fit.
- BR-CCH-006: department saved on each log.
- BR-CCH-007: delete rules for signed logs.
- Related: BR-ACC-001 to BR-ACC-005, BR-SIG-001 to BR-SIG-009.

### Acceptance criteria

Test names use the rule ID, e.g. `BR_CCH_002_OthersTickedWithoutText_Returns400`.

- BR-CCH-001: Given the checklists are read for a department with no department limits, then there
  are 4 categories and 19 active items, and Follow Through lists Quality Assurance, Peer Coaching,
  Side-by-Side Coaching, Client Request Coaching, Others in that order.
- BR-CCH-001: Given a save with no checkbox ticked and the other required fields filled, then it
  succeeds.
- BR-CCH-001: Given a save with Peer Coaching and Audit Error ticked, then two item rows are saved,
  one under Follow Through and one under Ops Performance.
- BR-CCH-002: Given Follow Through "Others" is ticked with text "   " (spaces), when the log is
  saved, then it is refused (400) on that field and nothing is saved.
- BR-CCH-002: Given OPS PIP "Others" is ticked with text "Late logins", then the text is saved with
  that tick.
- BR-CCH-002: Given text "x" is sent for "Peer Coaching", which needs no explanation, then the
  tick is saved and the text is not stored.
- BR-CCH-003: Given an uploaded file that is not a PDF (for example `notes.docx`), then the save is
  refused and no file is stored.
- BR-CCH-003: Given a log already holding 5 live PDFs, when a sixth is added, then it is refused.
- BR-CCH-003: Given a PDF over 10 MB, then it is refused.
- BR-CCH-003: Given a log created on 2026-12-08 and edited on 2026-12-10, then its coaching date is
  still 2026-12-08, and the request carried no date.
- BR-CCH-003: Given a caller outside the log's scope, when they download one of its PDFs, then the
  answer is 404.
- BR-CCH-004: Given a Pending log, when the employee sends response "Understood", commitment "I
  will log in on time" and a signature, then the status is Completed and the log is locked.
- BR-CCH-004: Given a missing response, commitment or signature, then it is refused and the log
  stays Pending.
- BR-CCH-004: Given a Completed log, when its creator edits it, then the answer is 409.
- BR-CCH-004: Given the employee acknowledges with a version that is no longer current, then the
  answer is 409.
- BR-CCH-005: Given an item that has been retired, when the checklists are read for a new log, then
  it is not listed; when an existing log that used it is opened, then it still shows ticked.
- BR-CCH-005: Given an item mapped to department 7 only, when the checklists are read for
  department 7, then it is listed; for department 12, then it is not; an item with no department
  rows is listed for both.
- BR-CCH-005: Given a new log ticking an item that is retired or not available to its department,
  then it is refused (400); given an edit of a log that already has the retired item ticked, then
  the tick may stay.
- BR-CCH-006: Given a log created for an employee placed in department 7, then the log holds
  department 7 and its name, and an edit does not change it.
- BR-CCH-007: Given a Completed log, when its creator (a TL) deletes it, then the answer is 409.
- BR-CCH-007: Given a Completed log, when Admin, OM or BPM deletes it, then it is deleted (soft).
- BR-CCH-007: Given a Pending log, when its creator deletes it, then it is deleted.
- BR-CCH-006: Given a create request whose DepartmentId (12) differs from the server-resolved department (7), then it is refused (400) on DepartmentId.
- BR-ACC-004: Given a supervisor creates a log with themselves as the employee, then it is refused and nothing is saved.
- BR-ACC-002: Given a Pending log, when anyone other than the coached employee who can see it tries to acknowledge, then the answer is 409; the coached employee succeeds.
- BR-CCH-003: Given a log already holding 5 live PDFs, when an edit removes one and adds one, then it is accepted (the cap counts live attachments after the edit); when an edit adds a sixth live one, then it is refused (400).

## Roles and permissions

Reach per access type is BR-ACC-001; the table shows the action permissions. Grants are in
`references/database/Sql/App_Menus_And_Grants.sql`.

| Role / access type | Permission string | What it allows |
|--------------------|-------------------|----------------|
| Admin, OM, BPM, DL, STL, TL | `coaching.view` | List and open logs in their scope, download PDFs and attachments |
| Admin, OM, BPM, DL, STL, TL | `coaching.create` | Save a log about someone else (BR-ACC-004) |
| Admin, OM, BPM, DL, STL, TL | `coaching.edit` | Edit while Pending (Admin/OM/BPM any, DL/STL/TL their own) |
| Admin, OM, BPM, DL, STL, TL | `coaching.delete` | Delete (Admin/OM/BPM any; DL/STL/TL their own, Pending only; BR-CCH-007) |
| Every access type except HR_PERSONNEL | `coaching.acknowledge` | Open and acknowledge logs about themselves (BR-ACC-002) |
| Agent | `coaching.view` | Own logs only |
| HR Personnel | none | No coaching permission (decision #2 = D2, BR-ACC-001). HR is granted the My Records menu row (BR-ACC-002), but an HR-only caller is refused (403) on view and acknowledge until open question (d) is answered, as for Scorecard. A person holding HR plus another access type uses that type's grants. |

Menus: a Coaching group under Performance with Data Entry, Dashboard and My Records (HR sees
the group and My Records only).

## Endpoints

<!-- Summary only. The full API reference lives in Swagger/OpenAPI. -->

| Method | Route | Permission | Purpose |
|--------|-------|------------|---------|
| | | | To be listed when Plan 04 builds the API |

## Dependencies on other modules

To be filled when the module is built. Known now: Access (Plan 01) for scope and the signature
lifecycle; the shared department-placement helper used by Scorecard and Performance Evaluation;
the file store for supporting PDFs; Portal Home sources (awaiting signature, recent activity);
System Settings (Plan 10) for managing checklists and templates.

## Known gotchas

To be filled during the build. Known now:

- "Signed" means the EMPLOYEE signed (glossary); a supervisor-signed log is Pending and editable.
- The old form's heading "Concern / Issue / Incident" holds two required editors (concerns and
  supervisor notes), stored in `PerfConcerns` and `SupervisorNotes`; the Start / Stop / Continue
  Doing columns are mapped but no longer on the form.

## Open questions

The lettered items are in `docs/BUSINESS-RULES.md` under "Open questions for Ralph".

- (z) Migrated attachment files: the old files are not in the CoreTrack file store, so migrated
  logs have no attachment download until Ralph copies them.
- (aa) `Migration/05_Coaching_Migration.sql` having run on the dev database is unconfirmed.
- (ab) The 5-PDF cap, 409 instead of the old 403, and no approval email on a creator's delete of a
  signed log (the old portal answered 200 "forwarded for approval" and emailed the OM and BPM
  holders): confirm.
- (ac) HR: holds no coaching permission (D2); the Coaching My Records menu row is granted to HR (BR-ACC-002) but an HR-only caller is refused until Scorecard open question (d) is answered.
