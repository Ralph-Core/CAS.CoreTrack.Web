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
- Plan 04 adds (align scripts Ralph runs, in this order: `cch_align_1_SessionStatus.sql`,
  `cch_align_2_SignatureRoleUnique.sql`, `cch_align_3_Attachments.sql`):
  - `cch.Sessions.Status` (`Pending` or `Completed`, CHECK constraint).
  - `UX_Signatures_CoachingId_Role`: one signature per role per log (BR-SIG-006).
  - `cch.Attachments`: the supporting PDFs, one row each (original name, stored GUID name, size,
    checksum, `IsDeleted`). At most 5 live per log and at most 20 ever uploaded to one log, removed
    ones included (the lifetime cap, security audit M1).
  - Concurrency: `Status`, `IsDeleted` and `UpdatedAt` are EF concurrency tokens on `cch.Sessions`,
    so a second acknowledge, an edit after signing, a delete race or two edits at once answers 409.
    `UpdatedAt` is a token on `cch` only; Scorecard and Performance Evaluation use `Status` only.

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
| Business Unit | Yes | "Business Unit is required." A roster team (BR-ACC-010); narrows the Employee list, not saved |
| Employee Name | Yes | "Employee Name is required." Not oneself (BR-ACC-004); on the Team Roster (BR-ACC-010) |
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
5. PDF: a log can be rendered to PDF; the scope is checked on the log first. An active template can be
   chosen; with none the default layout is used (BR-CCH-003).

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

Test names start with the rule ID, e.g. `BR_CCH_002_others_requires_text`,
`BR_CCH_003_sixth_pdf_refused`, `BR_CCH_007_creator_cannot_delete_signed`
(`tests/CAS.CoreTrack.Application.Tests/Coaching/`).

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

All under `api/coaching` (`CoachingController`). 404 = missing, deleted or out of scope (one message);
403 = missing permission; 409 = a rule broken on a visible log; 400 = validation, errors keyed by
field. The two downloads are files, everything else is the `ApiResponse` envelope.

| Method | Route | Permission | Purpose and codes |
|--------|-------|------------|-------------------|
| POST | `table` | `coaching.view` | Paged list in scope; filters `departmentId` (current HRIS department), `businessUnitId` (current active roster team, BR-ACC-010). 200 |
| GET | `dashboard-summary?departmentId=&businessUnitId=` | `coaching.view` | Tiles: records, pending, completed, over the same rows as the table. 200 |
| GET | `mine` | `coaching.view` | Logs about the caller, newest first. 200 |
| GET | `{id}` | `coaching.view` | Detail with checklist, attachments, signatures and `version`. 200, 404 |
| GET | `form?departmentId=&employeeId=` | `coaching.view` | Checklists a new log offers. With `employeeId` the placement department wins and `coaching.create` plus create scope are needed (403, 404), and 409 when the employee is on no roster team (BR-ACC-010). 200 |
| POST | `` (root) | `coaching.create` | Create; multipart (`Ticks[i].*`, the two rich fields, signature, `files`). 200, 400, 404 |
| PUT | `{id}` | `coaching.edit` | Edit while Pending; multipart plus `RemovedAttachmentIds`. 200, 400, 404, 409 |
| DELETE | `{id}` | `coaching.delete` | Soft delete. 200, 404, 409 (creator, Completed) |
| POST | `{id}/acknowledge` | `coaching.acknowledge` | Response, commitment, signature and `version`. 200, 400, 404, 409 |
| GET | `{id}/attachments/{attachmentId}` | `coaching.view` | One supporting PDF; scope on the log first; `attachment` disposition, nosniff. 200, 404 |
| GET | `{id}/pdf?templateId=` | `coaching.view` | The log as PDF; `templateId` omitted = first active template or the default layout; an inactive id is 409. 200, 404, 409 |
| GET | `templates` | `coaching.view` | Active templates for the download dialog; may be `[]`. 200 |
| GET | `dropdowns/departments` | `coaching.view` | Roster picker (`IRosterPickerService`, BR-ACC-010). 200 |
| GET | `dropdowns/business-units?departmentId=` | `coaching.view` | Roster picker. 200 |
| GET | `dropdowns/employees?departmentId=&businessUnitId=` | `coaching.view` | Roster picker, never the caller; `businessUnitId` required (`[BindRequired]`). 200, 400 |

`POST ` (root) about an employee with no active roster row answers 409 "This employee is not on the Team Roster. Add them to a team before creating a record about them." (BR-ACC-010).

Upload limits: create and edit accept up to 70,000,000 bytes (`UploadRequestLimit`), acknowledge
16,000,000.

## Dependencies on other modules

- Access (Plan 01): `IRecordScope` with `ScopePolicies.EmployeeRecord` (the Scorecard's policy; HR reach
  None) on every call, and `IRecordLifecycle` for the signatures (roles `supervisor`, `employee`;
  BR-ACC-001 to BR-ACC-005, BR-SIG-001 to BR-SIG-009).
- File store: `IFileStore` writes the supporting PDFs (purpose `CoachingAttachment`, 10 MB) and
  `IRecordFileReader` serves them after the scope check.
- Rich text: the shared sanitiser and size caps (Scorecard Supervisor Comments pattern, BR-SCR-007)
  for the two rich fields and the acknowledgement's two.
- PDF: `QuestPdfRenderer` renders the `coaching` document; `RichTextPdf` is shared with Scorecard and
  Performance Evaluation.
- Scorecard: the department-placement helper. The pickers are the shared roster pickers
  (`IRosterPickerService`, ADR 0011), scoped by `EmployeeRecord`, under `coaching.view`.
- Portal Home: `CoachingAwaitingSource` and `CoachingRecentSource` (BR-ACC-007, BR-ACC-008); the
  `coaching` key in `DashboardModules`; My Records at `/coaching/my-records`
  (`docs/modules/dashboard.md`).
- System Settings (Plan 10): will manage checklists and templates; until then they are seeded.
- No email is built (ruling R15).

## Known gotchas

- Step 0 of any test guide, and a merge precondition: run `cch_align_1`, `cch_align_2`, `cch_align_3`
  (`references/database/Manual/`) and `App_Menus_And_Grants.sql` (`references/database/Sql/`) twice; the
  second run reports 0/0/0/0. Without `cch.Sessions.Status` and `cch.Attachments` the module fails.
- Also step 0, on every machine and environment: set `Files:Root` to an absolute folder outside the
  web root (the agreed value is `C:\systemroot\cas\system_documents\coretrack` on the server and on
  development machines; see `docs/modules/access.md`) in that environment's `appsettings.<Environment>.json`, then
  restart the API. Coaching is the first module that stores files. With `Files:Root` empty, the first
  request that needs the file store fails with `InvalidOperationException: Files:Root is not
  configured` (`LocalFileRoot`, fail-closed by design; see `docs/modules/access.md`). Uploads land
  in `<Files:Root>\coaching-attachments\`.
- Deploy precondition: IIS `maxAllowedContentLength` must be at least 70,000,000 bytes to match
  `UploadRequestLimit` (5 PDFs of 10 MB plus the rich fields). Below that, IIS refuses a large upload
  with its own 404.13 page before the API answers (compare `docs/modules/scorecard.md`).
- "Signed" means the EMPLOYEE signed (glossary); a supervisor-signed log is Pending and editable.
- Two rich fields, not three: the old form's "Concern / Issue / Incident" section holds
  `PerfConcerns` and `SupervisorNotes`. Start, Stop and Continue Doing are mapped and shown read-only
  only on migrated logs that have text.
- The employee's response and commitment on acknowledge are rich text too, with the same sanitiser.
- The edit page is its own route, `/coaching/:id/edit`, reusing the entry form (not inline on the
  detail like Performance Evaluation).
- The detail page shows only the ticked checklists, or "No checklist items were ticked."; the detail
  DTO still carries the full checklist because the edit page needs it.
- PDF content: it prints the ticked items only (retired ones included as recorded), not the old
  form's blank boxes, so a later settings change never alters a signed log's PDF (BR-SIG-008). It
  repeats both signature blocks on the response page, as the old OPS F002 template did. The template
  name is not printed; `templateId` only selects and validates.
- Templates: with no active `cch.Templates` row the PDF still renders the default layout and
  `GET /templates` returns `[]`; the dialog then says the standard layout is used. Both migrated
  templates render the same layout today (open question (ad)).
- PDF residuals (shared with Scorecard and Performance Evaluation): more than 16 consecutive
  whitespace characters print collapsed; legacy or migrated rich text that fails the PDF's HTML check
  (for example Quill `style` attributes) prints as plain words cut at 4,000 characters with
  " [...]". The detail page is unaffected. Spot-check a long migrated log.
- Migrated attachments: the old files are not in the CoreTrack file store, so a migrated log shows
  its file name as "Not available (migrated)" with no download (R4, open question (z)).
- A removed attachment is soft-deleted and its file stays on disk; it still counts toward the
  20-upload lifetime cap. A log edited past 20 uploads needs a new log.
- A stale checklist (retired or department-changed item) answers 400 on `Ticks[i]` or `DepartmentId`;
  the client reloads `/form` and keeps the typed text, files and signature.

## Open questions

The lettered items are in `docs/BUSINESS-RULES.md` under "Open questions for Ralph".

- (z) Migrated attachment files: the old files are not in the CoreTrack file store, so migrated
  logs have no attachment download until Ralph copies them. Source on the production server:
  `C:\systemroot\cas\system_documents\ops_portal\coaching\attachment_files\<CoachingId>\<original name>`
  (old portal `BaseFileLocation` + `ops_portal\coaching\...`, CoachingService.cs:32/157; one file
  per log). A copy script would store each file under `<Files:Root>\coaching-attachments\` with a
  GUID name (as `IFileStore` does: PDF signature check, SHA-256, size) and insert the matching
  `cch.Attachments` row (original name in `FileName`, `CreatedBy`/`CreatedAt` from the session).
- (aa) `Migration/05_Coaching_Migration.sql` having run on the dev database is unconfirmed.
- (ab) The 5-PDF cap, 409 instead of the old 403, and no approval email on a creator's delete of a
  signed log (the old portal answered 200 "forwarded for approval" and emailed the OM and BPM
  holders): confirm.
- (ac) HR: holds no coaching permission (D2); the Coaching My Records menu row is granted to HR (BR-ACC-002) but an HR-only caller is refused until Scorecard open question (d) is answered.
- (ad) Template layouts: should each template in `cch.Templates` have its own layout, or is one
  template enough? Today the download dialog offers the active templates but both migrated ones render
  the same layout (final review ruling I2); the dialog and `templateId` stay until Ralph decides.
