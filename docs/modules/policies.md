# Policies (Policy Documents)

## Purpose

An administrator publishes a Word policy document to a department, to business units or to
specific employees. Every employee in that audience must read it and acknowledge it with a
signature. Management signs the document in one or more named roles, and can sign an individual
employee's copy. The dashboard shows, per document, how many of the required employees have
acknowledged; the summary page lists every required employee as Acknowledged or Pending and lets
a publisher add employees later. Preview and download give the signed Word copy, stamped on the
fly. Plan 06. Prototype: `docs/superpowers/specs/2026-11-20-coretrack/prototype-reference.md`
section 2, Policies and File Manager.

A policy acknowledgement is not a scorecard, a performance evaluation or a coaching log: it has
no score, no comment and no Pending / Completed status on the document (see the glossary). The
status here is per employee, Acknowledged or Pending (BR-POL-004).

## Carried over vs new

Old portal paths are under `C:\Users\Ralph.Magat\repos\core-ops-portal` (read only), client in
`cas.opsportal.web.client/src/features/document_policy`, server in
`Core.Agile.OpsPortal.Web.Server` (`PolicyController`, `DocumentPolicyServices`,
`PolicyDocumentHelper`, `PolicyDocumentTemplateRepository`, `PolicyEmployeeAcknowledgmentRepository`).
`PC`, `DPS`, `TplRepo` and `AckRepo` below are those files.

Carried over (verified in the old code):

- Three assignment levels (Department Only, Business Unit, Specific Employees) and the rows each
  writes (BR-POL-002; `DPS:43-93`); document name up to 550 characters
  (`PolicyDocumentTemplateConfig.cs:15-31`).
- The Department Lead sees documents that have a permission row for their department
  (BR-POL-001; `TplRepo:29-35`); soft delete keeps files, rows, acknowledgements and signatures
  (`TplRepo:134-160`).
- Who must acknowledge is worked out at query time from active employees, so new hires in scope
  appear as Pending and people who leave scope drop out (BR-POL-004; `AckRepo:80-102`).
- Add Employee later, with the `added` / `skipped` answer and the reasons `not_found`,
  `already_acknowledged`, `already_assigned` (BR-POL-004; `DPS:402-443`).
- Acknowledgement is a signature only, no comment, not gated on management signatures (BR-POL-005;
  `PC:162-183`).
- Management signs in a role; any `policy.sign` holder may sign any role; Sign Copy only after the
  employee acknowledged, and the copy signature replaces the Management slot in that employee's copy
  (BR-POL-006; `DPS:564-574`, `PolicyDocumentHelper.cs:44-57`).
- Word templates with `{EmployeeSignature}` and `{ManagementSignature}` style placeholders; the
  signature image followed by "First Last / MMMM dd, yyyy hh:mm:ss tt"; unfilled placeholders blanked
  (BR-POL-003; `PolicyDocumentHelper.cs:70-78,157,175,183`).
- Download of an acknowledged employee's copy named `{Document}_{First}_{Last}`, with the old text
  "This employee has not acknowledged the document." when not acknowledged (`DPS:270-297`).
- Dashboard card and table views, Preview, Document Summary with Add Employee and Sign Copy,
  and the employee page "ACKNOWLEDGE AND SIGN" (prototype; `PolicyTable.jsx`, `PolicyCards.jsx`,
  `AcknowledgementDocument.jsx`).

New in CoreTrack:

- One acknowledgement per employee per document, enforced by the database and answered 409 with a
  clear message; the old portal had no assignment check, no deleted check and no unique key, and a
  repeat post silently succeeded (BR-POL-005).
- Every route is scoped: a document outside the caller's reach, or a deleted one, answers 404; the old
  Department Lead filter applied to the dashboard list only (BR-POL-001, BR-ACC-005).
- The Senior Team Lead sees assigned documents only (the old portal gave STL the admin dashboard);
  Team Lead and Agent likewise (BR-POL-001).
- An employee row matches on the employee id alone, so a specifically assigned employee who transfers
  stays assigned; progress counts only required employees; "already assigned" covers coverage by
  department or business unit (BR-POL-004).
- The assignment label is derived (Department over Business Unit over Specific Employees), so Add
  Employee does not change a department document's label (BR-POL-002).
- A Department Lead publishes and adds employees only within their own department (BR-POL-002,
  BR-POL-004).
- Required signers are data (`ManagementRoles` and `DocumentManagementRoleMap`); with none named,
  "Management" applies (BR-POL-006).
- A re-signed management or copy signature keeps the earlier one as history (BR-POL-006, BR-SIG-007).
- The signed copy is stamped with OpenXML in memory and previewed in the browser; no Microsoft
  Graph conversion and no cached files on disk. `.docx` only (BR-POL-003; Ralph 2026-12-02).
- The file is saved before the row; a failed save leaves no orphan document (BR-POL-002).
- The summary filter defaults to All (BR-POL-004).
- The Home tile "Policy acknowledgement" and the Home awaiting / recent-activity rows for Policy
  Documents (BR-POL-004, `docs/modules/dashboard.md`).
- Delete confirmation says what really happens (the old text said "permanently").

## Main entities

Schema `pol` (`references/database/Sql/Policy_Schema.sql`, DESIGN NOTES at its top):

- `pol.Documents`: the policy document: name, original file name, soft delete, created by and at.
  Plan 06 adds `StoredFileName` (the file store's generated name; NULL for a migrated document whose
  file is not copied yet) through the align script `Manual/pol_align_1_StoredFileName.sql`, which
  Ralph runs (ADR 0008).
- `pol.DocumentPermissions`: the assignment rows (department; department and team; department, team
  and employee). The audience is these rows read against today's employees (BR-POL-004).
- `pol.Acknowledgments`: one row per employee per document, with the signature image and time;
  unique on (document, employee) (`UQ_Acknowledgments_Document_Employee`).
- `pol.ManagementRoles`: the signer roles (display name, `TemplatePlaceholder`, display order,
  active); the seeded role is `Management`.
- `pol.DocumentManagementRoleMap`: the roles a document requires; no rows means `Management`.
- `pol.ManagementSignatures`: one ACTIVE signature per document and role
  (`UX_ManagementSignatures_Document_Role_Active`), older ones soft-deleted.
- `pol.EmployeeAdminSignatures`: the per-employee copy signature, one active per document and
  employee (`UX_EmployeeAdminSignatures_Document_Employee_Active`).
- Employee, department and team names come from the HRIS directory views, read only.

## Lifecycle

1. Publish: an Admin, OM, BPM or DL (`policy.create`) uploads a `.docx`, names it, picks exactly one
   audience level and, optionally, the required management signers (BR-POL-002, BR-POL-003, BR-POL-006).
2. Required set: computed from the rows against active employees (BR-POL-004). Nothing is
   materialised.
3. Acknowledge: each required employee opens the document (preview of their own copy) and signs once
   (BR-POL-005).
4. Management signs the document in each required role, and may sign an acknowledged employee's copy
   (BR-POL-006). Neither is a precondition for acknowledging.
5. Add employees later (BR-POL-004).
6. Delete: soft; the document leaves every list and answers 404 (BR-POL-001).

## Business rules

IDs are in `docs/BUSINESS-RULES.md`; all are `Proposed`.

- BR-POL-001: access by manage reach and assigned reach; 404 outside both; soft delete.
- BR-POL-002: exactly one assignment level; the rows written; derived label; DL publishes only into
  their own department; file saved before the row.
- BR-POL-003: `.docx` only; stamped in memory; preview and download as `.docx`; migrated file missing is 409.
- BR-POL-004: required set at query time; Acknowledged / Pending; progress; add employees later; tile.
- BR-POL-005: one acknowledgement per employee per document; 404 / 409 cases.
- BR-POL-006: required signers; management signature with history; copy signature.
- Related: BR-ACC-001 to BR-ACC-005, BR-ACC-007, BR-ACC-008, BR-SIG-004, BR-SIG-006, BR-SIG-007.

### Acceptance criteria

Test names start with the rule ID, e.g. `BR_POL_005_SecondAcknowledgement_Gets409`,
`BR_POL_004_NewHireInDepartment_AppearsPending` (`tests/CAS.CoreTrack.Application.Tests/Policies/`).
The values below are examples; the access-type codes are the stable codes, never names.

- BR-POL-001: Given an Admin, OM or BPM, then the dashboard table lists every live document.
- BR-POL-001: Given a Department Lead of department 5 and documents A (a permission row for
  department 5 and one for department 7), B (department 7 only), then the table lists A and not B,
  and `GET /{B}/summary` answers 404.
- BR-POL-001: Given a Team Lead, STL or Agent assigned document C, then `GET /mine` lists C, the
  employee page opens, `POST /table` returns no rows and `POST /{C}/employees` answers 404
  (outside manage reach); given a caller with no `policy.*` permission (HR_PERSONNEL under D2), then every route
  answers 403.
- BR-POL-001: Given a document that is neither assigned to nor managed by the caller, then every route
  answers 404, the same as a missing id.
- BR-POL-001: Given an Admin who deletes document C, then it is soft-deleted (`IsDeleted`, who and
  when set), the files, rows, acknowledgements and signatures remain, and a second delete answers 404;
  given a DL who deletes a document outside their department, then 404.
- BR-POL-001: Given the delete confirmation, then the wording does not say "permanently".
- BR-POL-002: Given a create with `DepartmentIds [5]` and `EmployeeIds [101]`, then it is refused (400);
  given none of the three lists, then 400.
- BR-POL-002: Given `BusinessUnitIds [12]` where team 12 belongs to department 5, then one row is
  written (5, 12, none).
- BR-POL-002: Given `EmployeeIds [101]` where employee 101 is in department 5, team 12, then one row
  is written (5, 12, 101); given employee 101 has no department, then 400.
- BR-POL-002: Given `DepartmentIds [5, 5]`, then one row is written.
- BR-POL-002: Given a department document to which employee 101 is later added, then its label is
  still "Department"; a team document is "Business Unit"; an employee-only document is "Specific
  Employees".
- BR-POL-002: Given a DL of department 5 who targets department 7, a business unit of another
  department, or an employee of another department, then 400 keyed to that field; targeting
  department 5 succeeds.
- BR-POL-002: Given a document name of 551 characters, then 400; given a name with surrounding
  spaces, then it is trimmed.
- BR-POL-002: Given the file store fails, then no document row exists; given the row save fails after
  the file was stored, then the stored file is removed.
- BR-POL-003: Given a `.docx` upload, then it is stored under a generated name and the original name
  is kept; given a `.doc`, a `.pdf` or a file over 10 MB, then 400 and nothing is stored.
- BR-POL-003: Given a template with `{EmployeeSignature}` split across two runs and a
  `{ManagementSignature}` in a table and in the footer, then the preview of an acknowledged employee's
  copy shows the employee's signature and name/time, and both management slots filled.
- BR-POL-003: Given an employee who has not acknowledged, then the preview of their copy has
  `{EmployeeSignature}` blank (no placeholder text left).
- BR-POL-003: Given a signature that is not a PNG or JPEG data URL, then its slot is blank and the
  response is 200, not 500.
- BR-POL-003: Given a migrated document with no stored file name, then preview and download answer 409
  "This document's file is not available yet (migrated)."
- BR-POL-003: Given preview or download, then the response carries `Content-Disposition: attachment`,
  `X-Content-Type-Options: nosniff` and no-store, and no copy is written to disk.
- BR-POL-004: Given department 5 with active employees A, B and inactive C, a department row for 5 and
  A acknowledged, then required is 2, acknowledged 1, pending 1, progress 50.
- BR-POL-004: Given a new active employee D in department 5, then D appears as Pending and progress
  becomes 33 (1 of 3); given B becomes inactive, then B drops out.
- BR-POL-004: Given a business-unit row (5, team 12), then an employee of department 5 in team 13 is
  not required; given an employee row for 101 and 101 transfers to department 7, then 101 is still
  required.
- BR-POL-004: Given an employee who acknowledged and then left the audience, then the summary lists
  them as Acknowledged but the progress counts only required employees.
- BR-POL-004: Given Add Employees `[101, 102, 103, 104, 105]` where 101 is unknown, 102 already
  acknowledged, 103 already required, 104 outside a DL caller's department and 105 valid, then
  `added` is [105] and `skipped` carries `not_found`, `already_acknowledged`, `already_assigned`,
  `outside_department`; given an empty list, then 400 "Select at least one employee."
- BR-POL-004: Given the summary with no status filter, then both Acknowledged and Pending are listed.
- BR-POL-004: Given 3 of 4 required pairs acknowledged in the caller's reach, then the tile is 75 with
  hint "3 of 4 signatures"; 1 of 3 gives 33; 2 of 3 gives 67; 1 of 8 (12.5) gives 13; nothing required
  gives 0 and no hint.
- BR-POL-005: Given a required employee, a valid signature and an unacknowledged document, then 200 and
  one row with the caller as employee and the server time.
- BR-POL-005: Given the same employee posts again, then 409 "You have already acknowledged this
  document."; given two simultaneous posts, then one 200 and one 409 (the unique key).
- BR-POL-005: Given a caller who is neither assigned nor in manage reach, then 404; given a manager
  who is not assigned, then 409 "This document is not assigned to you."; given a deleted document, then
  404.
- BR-POL-005: Given an acknowledgement with management signatures missing, then it still succeeds.
- BR-POL-006: Given a document published with no roles named, then its required signer is "Management";
  given roles [HR Manager, Management] named, then both are required, in display order; given an
  inactive role id, then 400.
- BR-POL-006: Given a management signature for a role that is not required by the document, then 400.
- BR-POL-006: Given the first signature for a role, then one active row; given a re-sign, then the old
  row is soft-deleted, one new active row exists, and the history is kept; given two simultaneous
  signs, then one 200 and one 409.
- BR-POL-006: Given a signature, then SignedByUserId is the login user id, SignedByEmployeeId and name
  are the caller's, and the time is the server's.
- BR-POL-006: Given a copy signature for an employee who has not acknowledged, then 409 "This
  employee has not acknowledged the document yet."; given one who has, then that employee's copy shows
  the copy signature in the `{ManagementSignature}` slot and other employees' copies are unchanged.
- BR-POL-006: Given a caller without `policy.sign`, then 403 on both signature routes.

## Roles and permissions

Permission strings are in the `app.Permissions` catalog and granted in
`references/database/Sql/App_Menus_And_Grants.sql`. Access-type codes, never names, decide reach
(BR-POL-001).

| Role / access type | Permission string | What it allows |
|--------------------|-------------------|----------------|
| Admin, OM, BPM, DL | `policy.view` | Dashboard table and cards, document summary, preview, download of an acknowledged copy: Admin, OM, BPM all live documents; DL documents with a permission row for the DL's department |
| Admin, OM, BPM, DL | `policy.create` | Publish a document (DL: own department only, BR-POL-002) |
| Admin, OM, BPM, DL | `policy.edit` | Add employees to a document in manage reach (BR-POL-004) |
| Admin, OM, BPM, DL | `policy.sign` | Management signatures and copy signatures on documents in manage reach (BR-POL-006) |
| Admin, OM, BPM, DL | `policy.delete` | Soft delete a document in manage reach (BR-POL-001) |
| Every access type except HR_PERSONNEL | `policy.acknowledge` | Open and acknowledge documents assigned to the caller (BR-POL-005); My Records |
| STL, TL, Agent | `policy.view` | Their assigned documents only (employee page, `GET /mine`); no table, no summary, no publish |
| HR Personnel | none | No Policies permission (decision #2 = D2, BR-ACC-001). HR is granted the Policies My Records menu row (BR-ACC-002), but an HR-only caller is refused (403) until open question (d) is answered. The register's HR row (all documents, publish, sign, delete) applies only if decision #2 widens HR (open question (am)) |

Reach notes. The Department Lead's reach follows the DL's CURRENT department. The senior-staff
overlay does not apply (BR-ACC-003): an acknowledgement is not a performance record, and employees
reach their own acknowledgement under BR-ACC-002. Per-employee figures for the Home tile and the
recent-activity feed use the shared scope service with the Policies reach: Admin, OM, BPM all; DL
own department; STL own team and sub-team; TL own team; Agent own; HR none.

Menus: a Policies group under Compliance (sort 2) with Dashboard at `/policies` (Admin, OM, BPM, DL)
and My Records at `/policies/my-records` (all 8 access types incl. HR, BR-ACC-002). STL, TL and Agent
reach their documents through My Records. The old `/policies` row moves under the group.

## Endpoints

<!-- Placeholder: filled in the Task 6 documentation pass (PIP precedent). -->

To be written in Plan 06 Task 6, after the controller is built. All routes will be under
`api/policies`; 404 = missing, deleted or out of reach; 403 = missing permission; 409 = a rule broken
on a visible document; 400 = validation keyed by field.

| Method | Route | Permission | Purpose and codes |
|--------|-------|------------|-------------------|
| TBD | TBD | TBD | Task 6 |

## Dependencies on other modules

<!-- Placeholder: filled in the Task 6 documentation pass. -->

To be written in Plan 06 Task 6. Expected: the shared file store and its allow-list for the
`PolicyDocument` purpose; the shared record-scope service (`ScopePolicies.Policy`); the shared
signature validation and Saved Signatures; the directory views for employees, departments and teams;
Portal Home sources and the Policy acknowledgement tile (`docs/modules/dashboard.md`); the audit
interceptor and `IDateTimeProvider`.

## Known gotchas

<!-- Placeholder: filled in the Task 6 documentation pass. -->

To be written in Plan 06 Task 6. Known already: run `Manual/pol_align_1_StoredFileName.sql` and
`App_Menus_And_Grants.sql` (twice; the second run reports 0/0/0/0) before any test of this module;
migrated documents have no preview until the policy files are copied (open question (ao)); migrated
acknowledgements may hold user ids (open question (ap)).

## Open questions

Lettered, in `docs/BUSINESS-RULES.md`:

- (m) Answered 2026-12-02: the required set and the tile formula (BR-POL-004).
- (am) HR Personnel and Policies under D2.
- (ao) Migrated policy files must be copied before preview works.
- (ap) Migrated acknowledgements may carry old user ids.
- (aq) Default signer when roles are added later.
- Related: (d) HR-only My Records.
