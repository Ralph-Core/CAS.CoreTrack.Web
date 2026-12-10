# OVR (Ops Violation Report)

## Purpose

An OVR records a supervisor's formal report that one employee broke a rule. The supervisor picks
the employee (the position fills in) and up to 2 team leads, ticks the violations, offense levels,
policy violations and sanctions from a cascade the Admin maintains, writes four summaries and may
sign. The OVR is then Pending. The employee opens it, writes their own comments and commitments
and signs. The OVR is Completed only when both the Employee and the Supervisor have signed
(BR-OVR-004), and an employee-signed OVR is locked. One PDF is produced from a Word template.
Plan 07. Prototype: `docs/superpowers/specs/2026-11-20-coretrack/prototype-reference.md` section 2,
OVR.

An OVR is not a coaching log or a PIP: it records a breach and its sanction (see the glossary).
Nobody creates an OVR about themselves (BR-ACC-004).

## Carried over vs new

Old portal paths are under `C:\Users\Ralph.Magat\repos\core-ops-portal` (read only), client in
`cas.opsportal.web.client/src/features/ovr`, server in `Core.Agile.OpsPortal.Web.Server`
(`OvrViolationReportService`, `OvrViolationReportRepository`, `OvrViolationTypeRepository`).

Carried over (verified in the old code):

- The cascade: levels by ticked violation, items by level and violation, sanctions by violation
  and level, each falling back to "all" when unmapped; every group multi-select (BR-OVR-001;
  `hooks/useOvrForm.js:71-257`, `pages/DataEntry.jsx:224-300`).
- Employee with position auto-fill, up to 2 team leads (BR-OVR-002, the Department and Business Unit
  cascade amended by ADR 0011; the old optional Department is gone; `useOvrForm.js:259-310`, `DataEntry.jsx:182-219`).
- "Please specify" text on an "Others" item, saved as `Specifics` and printed in brackets
  (BR-OVR-002; `DataEntry.jsx:226-290`, `services/ovr.js:119-133`,
  `OvrViolationReportService.cs:549-575`).
- Four required rich-text write-ups at create and an optional supervisor signature (BR-OVR-003;
  `DataEntry.jsx:308-343`, `services/ovr.js:157-160`).
- The employee's own comment and signature on the acknowledge page, once, subject only
  (BR-OVR-004; `pages/EmployeeAcknowledgement.jsx:24-30`, `OvrViolationReportService.cs:410-470`).
- Completed = Employee and Supervisor both signed (BR-OVR-004;
  `OvrViolationReportRepository.cs:195-198`).
- Employee name, position and department taken from HRIS at create
  (`OvrViolationReportService.cs:72-83`).

New in CoreTrack:

- The four write-ups are enforced (the old form only showed asterisks, BR-OVR-003).
- "Others" is decided by `RequiresExplanation` on the item, not by hard-coded ids (policy items 9, 20, 24, 39; violation 8)
  (BR-OVR-002).
- Names saved on the report as snapshots (BR-OVR-005).
- Setup lists Admin only (BR-OVR-006).
- Delete follows the role table; the old delete had no checks (BR-OVR-007).
- Stored Pending / Completed status; one signature per role, DB-enforced (BR-OVR-004,
  BR-SIG-005, BR-SIG-006).
- Edit locked when the employee signs (BR-SIG-002); the old portal locked only when both signed.
- Record reach by access type and the senior-staff overlay, 404 outside scope (BR-ACC-001,
  BR-ACC-003, BR-ACC-005).

## Main entities

Schema `ovr` (the mapping follows `references/database/Current/ovr_tables.sql`, ADR 0008; `references/database/Sql/OVR_Schema.sql` is the design):

- Setup: `ViolationTypes`, `OffenseLevels`, `ViolationOffenseLevelMap` (which levels a violation
  offers), `OffenseItems` (on a violation + level pair, with `RequiresExplanation`), `SanctionTypes`,
  `ViolationOffenseLevelSanctionMap` (sanctions per violation + level). `Templates` holds the Word
  template.
- `ViolationReports`: the report, with the employee snapshot, `TeamLead1Id`, `TeamLead2Id`, the five
  text columns, stored `Status`, soft delete (`IsDeleted`), audit.
- `ViolationRecords`, `OffenseRecords`, `SanctionRecords`: the ticks, one row per violation, offense
  item or sanction (UNIQUE per report), with name snapshots and `Specifics` on the first two.
- `Signatures`: one row per role (`Supervisor`, `Employee`) per report, UNIQUE (ReportId, Role).

### The five write-ups

| Column | Form label | Filled by | Required |
|--------|------------|-----------|----------|
| `DiscussionSummary` | Summary of Discussion | Supervisor, at create | Yes (BR-OVR-003) |
| `ViolationSummary` | Summary of Violation | Supervisor, at create | Yes |
| `SupervisorCommentsCommitments` | Supervisor Comments and Commitments | Supervisor, at create | Yes |
| `AdditionalNotes` | Note, Follow-up review plan date(s), etc. | Supervisor, at create | Yes |
| `EmployeeCommentsCommitments` | Employee Comments and Commitments | Employee, on the acknowledge page | Required there with the signature (BR-OVR-004), not at create |

Evidence: four editors marked required on create, `DataEntry.jsx:308-343` (field names
`summaryOfDiscussion`, `summaryOfViolation`, `supervisorComments`, `followUpNotes`), mapped to
those columns at `services/ovr.js:157-160`; employee comment null at create,
`OvrViolationReportService.cs:86`, set on acknowledge `:439-447`, required by
`EmployeeAcknowledgement.jsx:24-27`.

### Other fields

| Field | Required? | Notes |
|-------|-----------|-------|
| Employee | Yes | Not oneself (BR-ACC-004) |
| Position | Not a field to fill | Read-only, auto-filled (BR-OVR-002) |
| Department | No | Narrows the employee list; saved by the server |
| Team Lead(s) | At least 1, at most 2 | Open question (aw) |
| Violation, Offense level, Policy violation, Sanction | Not required by the old form | Multi-select; open question (aw) |
| "Please specify" | Yes when an item with `RequiresExplanation` is ticked | BR-OVR-002 |
| Supervisor signature | No | BR-OVR-003 |

## Lifecycle

1. Create: the supervisor (Admin, OM, BPM, DL, STL or TL) saves the report. Status Pending. With a
   Supervisor signature, one `Supervisor` row is written.
2. Edit of the form fields: until the employee has signed (BR-SIG-002), by Admin, OM or BPM on any report and DL, STL
   or TL on their own.
3. Supervisor signs (when the create had no supervisor signature): while the report is Pending,
   before or after the employee signs, by the creator or by Admin/OM/BPM (`ovr.edit` plus the
   record-level edit set, no employee-signed lock). Not an edit under BR-SIG-002; 409 if a
   Supervisor signature already exists; the subject employee can never sign as Supervisor
   (BR-OVR-004).
4. Acknowledge: the report's subject writes `EmployeeCommentsCommitments` and signs, once
   (BR-OVR-004).
5. Completed when both roles have signed; otherwise Pending.
6. Delete: soft, per the role table (BR-OVR-007).

## Business rules

See `docs/BUSINESS-RULES.md`.

- BR-OVR-001: the cascade and multiple ticks.
- BR-OVR-002: employee, team leads, "Others" specifics.
- BR-OVR-003: the four required write-ups, optional supervisor signature.
- BR-OVR-004: Completed needs Employee and Supervisor (overrides BR-SIG-001).
- BR-OVR-005: name snapshots.
- BR-OVR-006: setup lists Admin only.
- BR-OVR-007: delete follows the role table.
- BR-OVR-008: sanction list and map from data, `Open — decision #26`.
- Shared: BR-ACC-001 to BR-ACC-005, BR-SIG-002 to BR-SIG-007.

### Acceptance criteria

- BR-OVR-001: Given violation "Ops House Rules" ticked and mapped only to Moderate and Serious,
  then Offense level offers Moderate and Serious and not Extreme.
- BR-OVR-001: Given no violation ticked, then Offense level and Sanction are not shown.
- BR-OVR-001: Given a ticked violation with no level mapped at all, then Offense level offers every
  active level.
- BR-OVR-001: Given a ticked violation and a ticked level where the pair has no row in the
  sanction map, then Sanction offers every active sanction.
- BR-OVR-001: Given Serious ticked and every ticked violation mapped to Serious, then only the
  Serious items of the ticked violations and the Serious "Others" item are offered; given one ticked
  violation unmapped for Serious, then every Serious item is offered.
- BR-OVR-001: Given 2 violations, 2 levels, 3 policy violations and 2 sanctions ticked, then all are
  saved as separate rows, and a repeat of the same item is refused (UNIQUE per report).
- BR-OVR-001: Given a level is unticked, then its ticked policy violations are cleared.
- BR-OVR-002: Given the Serious "Others" item (`RequiresExplanation` set) ticked and Specifics
  empty, then 400 on that item's Specifics; given text "Used phone on floor", then it is saved
  and printed as "Others (Used phone on floor)".
- BR-OVR-002: Given an item without `RequiresExplanation` ticked, then no Specifics field is shown.
- BR-OVR-002: Given 3 team leads, then it is refused; given none, then 400; given 2, then
  `TeamLead1Id` and `TeamLead2Id` are saved.
- BR-OVR-002 (amended, ADR 0011): Given an employee picked, then only the position is filled in; the
  Department and Business Unit stay as chosen.
- BR-OVR-002 (amended, ADR 0011): Given `dropdowns/employees` called without `departmentId` or without
  `businessUnitId`, then 400; given both, then the roster members of that team in the caller's scope, never
  the caller.
- BR-OVR-002 (amended, ADR 0011): Given the form submitted with no Department or no Business Unit, then
  the client shows "Department is required" / "Business Unit is required"; the Business Unit is not part of
  `CreateOvrRequest` and is not stored.
- BR-ACC-010: Given an employee with no active roster row, then `POST` and `GET employees/{id}/placement`
  answer 409 "This employee is not on the Team Roster. Add them to a team before creating a record about them.".
- BR-ACC-004: Given a supervisor creates an OVR with themselves as the employee, then it is
  refused.
- BR-OVR-003: Given a create with `DiscussionSummary`, `ViolationSummary`,
  `SupervisorCommentsCommitments` and `AdditionalNotes` filled and no supervisor signature, then
  it succeeds and the status is Pending.
- BR-OVR-003: Given a create with `AdditionalNotes` empty or `<p><br></p>`, then 400 on
  `AdditionalNotes`; the same for each of the other three.
- BR-OVR-003: Given a create with all four filled and `EmployeeCommentsCommitments` empty, then it
  succeeds.
- BR-OVR-004: Given the Supervisor signed and the Employee has not, then Pending.
- BR-OVR-004: Given the Employee acknowledges with comments and a signature and the Supervisor has
  signed, then Completed and locked for edit.
- BR-OVR-004: Given the Employee signed and no Supervisor signature exists, then Pending (BR-SIG-001
  does not apply).
- BR-OVR-004: Given the Employee signed and the Supervisor then signs, then Completed.
- BR-OVR-004: Given a Supervisor signature already exists, when another is sent, then 409.
- BR-OVR-004: Given the subject employee, when they sign as Supervisor, then it is refused.
- BR-OVR-004: Given an Employee signature already on the report, when a second is sent, then 409.
- BR-OVR-004: Given an acknowledge with an empty `EmployeeCommentsCommitments` or no signature,
  then 400.
- BR-OVR-004: Given a caller who is not the report's subject, when they acknowledge, then it is
  refused.
- BR-SIG-002: Given the employee has signed, when the creator (a TL) edits the report, then 409.
- BR-OVR-005: Given a saved report and the sanction renamed in setup afterwards, then the report
  and its PDF still show the saved name.
- BR-OVR-006: Given a caller with ADMIN, then `ovrsettings.*` work; given OM, BPM, DL, STL, TL,
  HR or Agent, then 403.
- BR-OVR-007: Given a signed report, when its creator (a TL) deletes it, then 409; when Admin, OM
  or BPM deletes it, then it is deleted (soft, child rows kept).
- BR-OVR-007: Given an unsigned report, when its creator deletes it, then it is deleted.
- BR-OVR-008: Given the setup is the migrated OPS General Standards of Conduct data, then the form
  offers those sanctions; given Admin changes the sanction map, then the form offers the new list
  without a release.
- BR-ACC-005: Given an OVR outside the caller's scope, when they open it or its PDF, then 404.

## Roles and permissions

Reach per access type is BR-ACC-001; the table shows the action permissions. Grants are in
`references/database/Sql/App_Menus_And_Grants.sql` (Ralph's working copy, not committed); the pattern follows PIP.

| Role / access type | Permission string | What it allows |
|--------------------|-------------------|----------------|
| Admin, OM, BPM, DL, STL, TL | `ovr.view` | List and open OVRs in their scope, download the PDF |
| Admin, OM, BPM, DL, STL, TL | `ovr.create` | Save an OVR about someone else (BR-ACC-004) |
| Admin, OM, BPM, DL, STL, TL | `ovr.edit` | Edit until the employee signs (Admin/OM/BPM any, DL/STL/TL their own; BR-SIG-002) |
| Admin, OM, BPM, DL, STL, TL | `ovr.delete` | Delete (Admin/OM/BPM any; DL/STL/TL their own, unsigned only; BR-OVR-007) |
| Every access type except HR_PERSONNEL  | `ovr.acknowledge` | Open, comment on and sign OVRs about themselves (BR-ACC-002, BR-OVR-004) |
| Agent | `ovr.view` | Own OVRs only |
| HR Personnel | none | No OVR record permission (decision #2 = D2, BR-ACC-001) |
| Admin, OM, BPM (any report in scope); DL, STL, TL (only the report's creator) | `ovr.edit` | Also gates supervisor-sign (add the Supervisor signature while Pending), without the employee-signed lock; the subject employee can never sign as Supervisor (BR-OVR-004, rulings R10, R12) |
| ADMIN only | `ovrsettings.view`, `ovrsettings.create`, `ovrsettings.edit`, `ovrsettings.delete` | Maintain violation types, offense levels, offense items and sanctions (BR-OVR-006); the ADMIN access type is checked as well as the permission |

## Endpoints

Summary only; Swagger holds the full reference. Controller `ViolationReportsController`, base
`api/violation-reports`. The setup endpoints (`OvrSettingsController`, base `api/ovr-settings`) are listed
after this table.

| Method | Route | Permission | Purpose |
|--------|-------|------------|---------|
| POST | `table` | `ovr.view` | Scoped DataTable (filters `departmentId`, `businessUnitId`) |
| GET | `dashboard-summary` | `ovr.view` | Total / Pending / Completed over the table's rows |
| GET | `mine` | `ovr.view` | Reports about the caller (My records) |
| GET | `{id}` | `ovr.view` | Detail with ticks, signatures and `canEdit` / `canDelete` / `canAcknowledge` / `canSupervisorSign` |
| GET | `cascade?violationTypeIds=&offenseLevelIds=` | `ovr.view` | Options of every cascade step (BR-OVR-001) |
| POST | (base) | `ovr.create` | Create; supervisor signature optional (BR-OVR-003) |
| PUT | `{id}` | `ovr.edit` | Edit the form fields until the employee signs (BR-SIG-002) |
| DELETE | `{id}` | `ovr.delete` | Soft delete (BR-OVR-007) |
| POST | `{id}/acknowledge` | `ovr.acknowledge` | Subject's comments + signature + version (BR-OVR-004) |
| POST | `{id}/supervisor-sign` | `ovr.edit` | Supervisor signature while Pending (R10, R12) |
| GET | `{id}/pdf` | `ovr.view` | `OVR-{id}.pdf` from the saved names (BR-OVR-005) |
| GET | `employees/{employeeId}/placement` | `ovr.create` | Position (the form uses it) and department from HRIS (BR-OVR-002); 409 for an employee on no roster team (BR-ACC-010) |
| GET | `dropdowns/departments`, `dropdowns/business-units?departmentId=` | `ovr.view` | Roster pickers (`IRosterPickerService`, BR-ACC-010) |
| GET | `dropdowns/employees?departmentId=&businessUnitId=` | `ovr.view` | Roster members of the team, never the caller; BOTH ids required (`[BindRequired]`, 400 otherwise; BR-OVR-002 amended) |
| GET | `dropdowns/team-leads` | `ovr.create` | Active operations Team Leads and Managers |

### Setup endpoints (BR-OVR-006)

Controller `OvrSettingsController`, base `api/ovr-settings`. Admin only: every action needs its `ovrsettings.*`
permission AND the caller's REAL access types to include ADMIN (reads too; the report form reads its options through
`GET cascade`). A caller who passes the permission but is not Admin gets 409 "Only an Administrator can maintain the
OVR setup." (403 is only for a missing permission, ADR 0006). Writes are refused during an Admin role preview (ADR 0007,
`PreviewReadOnlyMiddleware`; none of these actions is `[ReadDuringPreview]`). Lists return retired rows too
(`isActive: false`); a delete retires the row (ADR 0002) and `PUT` with `isActive: true` reactivates it.

| Method | Route | Permission | Purpose |
|--------|-------|------------|---------|
| GET, POST | `violation-types`, `offense-levels`, `sanction-types`, `offense-items` | `ovrsettings.view`, `ovrsettings.create` | List (display order) / create |
| GET, PUT, DELETE | `{list}/{id}` (same four lists) | `ovrsettings.view`, `ovrsettings.edit`, `ovrsettings.delete` | One row / edit (code editable, reactivate) / retire |
| GET, POST | `level-map` | `ovrsettings.view`, `ovrsettings.create` | Violation x level pairs / add a pair (`violationTypeId`, `offenseLevelId`) |
| DELETE | `level-map/{mapId}` | `ovrsettings.delete` | Remove a pair; 409 while it still has offense items or sanction rules |
| GET, POST | `sanction-map` | `ovrsettings.view`, `ovrsettings.create` | Pair -> sanction rules / add (`violationTypeId`, `offenseLevelId`, `sanctionTypeId`) |
| DELETE | `sanction-map/{mapId}` | `ovrsettings.delete` | Remove a rule (real delete: the map tables have no `IsActive`) |

Codes (`code`) are required, trimmed and unique across all rows including retired ones (the deployed constraints are not
filtered by `IsActive`): 409 with a clear message. An offense item's code is unique within its violation + level. An item
and a sanction rule need their violation x level pair in the level map (409 "not mapped" otherwise); a violation may be
null only on a level's "Others" item (`requiresExplanation`). Missing or retired referenced rows are 409.

## Dependencies on other modules

- Access (BR-ACC-001 to BR-ACC-005): record reach and the senior-staff overlay.
- Signature lifecycle (BR-SIG-002 to BR-SIG-007), overridden for completion by BR-OVR-004.
- Employee and department data (HRIS) for the position and team leads; the Team Roster for the Department, Business Unit and Employee pickers (ADR 0011).

## Home (Portal dashboard)

Three sources in `Application/Features/Ovr/OvrHomeSources.cs`, found by the assembly scan (key `ovr`):

- **Awaiting** (`OvrAwaitingSource`, BR-ACC-007 / BR-OVR-004): about me, available, `Status = Pending` and no `Employee`
  signature. Pending with the employee signed and the Supervisor not is waiting on the Supervisor: not counted.
- **Recent activity** (`OvrRecentSource`, BR-ACC-008): scoped under the EmployeeRecord policy. Action "acknowledged"
  (no actor) when the subject was the last writer, else "updated" / "created" with the last writer as actor.
- **Violations, 30 days tile** (`OvrViolationsTileSource`, BR-ACC-009): value = available OVRs in the caller's scope
  with `CreatedAt >= Manila midnight 30 days before today` (`IDateTimeProvider.Now.Date.AddDays(-30)`, inclusive; the
  table has no separate report-date column, and the list's ReportDate is `CreatedAt`). Hint = the subjects' CURRENT HRIS
  team ("Business Unit": the subject's current active roster team, `RosterTeamNames`, BR-ACC-010; not the
  saved `DepartmentName`, which is a department), counted over the same scoped rows, most frequent first, ties by name
  (ordinal), at most two, joined " · "; no hint when the value is 0 or no team is known.

## Technical notes

- EF: 12 tables under `Persistence/Configurations/CurrentApplication/Tables/Ovr`, mapped from `references/database/Current/ovr_tables.sql` (ADR 0008).
- PDF: `OvrDocument` renders through `IPdfRenderer` from the report's saved snapshots, not live setup names.
- Client: `features/violationReports` (list, form, detail, acknowledge) and `features/violationReports/setup` (Admin setup lists and the two maps).

## Known gotchas

- Decision #26 (live sanction list and map) is unanswered as of 2026-12-03. The live lists are a
  stand-in: the OPS General Standards of Conduct data copied by `Migration/02_OVR_Migration.sql`
  (already run on dev). A later answer is an Admin data change in Settings, no code change, and
  BR-OVR-008 stays `Open — decision #26` until then.
- Completed needs BOTH signatures (BR-OVR-004), unlike other modules (BR-SIG-001). Pending with
  the employee signed is normal: it is waiting on the Supervisor, and Home's "awaiting" does not
  count it. Supervisor-sign is not an edit, so the employee-signed lock does not stop it
  (rulings R10, R12).
- The lookup-code unique constraints (`ViolationTypeCode`, `OffenseLevelCode`, `SanctionCode`,
  `OffenseCode`) are plain, not filtered by `IsActive`, as deployed (ADR 0002 would filter them).
  A retired code can never be reused; the setup validators check all rows, retired included.
- Cascade errors on edit and create (an inactive, unknown or not-offered violation, level, item or
  sanction) answer 400, not CONVENTIONS' 409. This is a documented module exception (Coaching has
  the same). Ticks already on the report survive retirement on edit, but must still fit the
  cascade (ruling R14).
- The OVR menu rows (group `#violation-reports`, Data Entry, Dashboard, My Records, Settings) exist
  only in Ralph's working copy of `references/database/Sql/App_Menus_And_Grants.sql` (ADR 0008
  section 5: `references/database` is not committed). They were run on dev (.4) on 2026-12-04, and
  the grants checked: 30 OVR menu grants and 36 `ovr*` permission grants. Any other database needs
  the script run before its sidebar shows the OVR group; until then it has only the old single
  `/violation-reports` row.
- The Violations tile's "business unit" is the subject's CURRENT roster team (`RosterTeamNames`), not the
  saved `DepartmentName`; its date is `CreatedAt` (no report-date column).
- The Team Lead picker matches HRIS `Position` containing "Team Lead" or "Manager"
  (`OvrReader.cs`). If live titles differ, the picker comes up short; check them on dev.
- `dropdowns/team-leads` needs `ovr.create`, though the edit page also uses it; every current
  grant pairs `ovr.create` with `ovr.edit`.
- A retired "Others" tick whose `RequiresExplanation` was later switched on can leave the form
  unable to submit: the 400 lands on a field the page does not render. Admin should not flip the
  flag on an item already used on reports.
- The old client treats "Others" by hard-coded ids (policy items 9, 20, 24 and 39 in `useOvrForm.js:99`, `services/ovr.js:88` and `DataEntry.jsx:17-22`; violation 8 in `DataEntry.jsx:16`) and the old form
  enforced no required field; CoreTrack uses `RequiresExplanation` and enforces the four write-ups.
- Offense levels have no table of their own on a report: they are stored only through the ticked
  policy violations (`OffenseRecords.OffenseLevelId`), as in the old portal, and the detail derives
  the levels from the items. So a ticked level with no policy violation under it is refused with 400
  on `OffenseLevelIds[i]` (ruling R14), never silently dropped.
- On edit, a tick already on the report is exempt only from "must be active" (Admin may have
  retired it since); it must still fit the cascade of what is ticked now, like a new tick (400
  otherwise, ruling R14). Names are copied again on every save until the employee signs.
- `ovr.ViolationReports` has no rowversion; `UpdatedAt` is an EF concurrency token (no schema
  change). Edit, acknowledge, supervisor-sign and delete all write the report row, so two overlapping requests answer 409 (the later one). An edit (PUT) carries no
  version, so two edits from two browsers are last-writer-wins, as PIP; acknowledge carries a version and a stale one is refused (409). Two saves within the same DATETIME tick (3 ms) are not told apart.
- Team leads must come from the Team Lead picker (active operations employees whose position names
  Team Lead or Manager, as PIP's manager picker); the old form offered the employee list instead.
- Setup writes that race (two Admins adding the same code or map pair) can answer 500 instead of
  409: the check-then-insert has no `DbUpdateException` mapping (template-wide).

## Open questions

The lettered items are in `docs/BUSINESS-RULES.md` under "Open questions for Ralph".

- (av) Built (server-side cascade check); Ralph to confirm (BR-OVR-001).
- (aw) Required fields beyond the four write-ups (BR-OVR-002).
- (ax) Stricter enforcement than the old form (BR-OVR-002, BR-OVR-003).
- (ay) Label and requirement of the fourth write-up and the employee comment (BR-OVR-003).
- (az) Settled by controller rulings R10 and R12, not open: supervisor-sign while Pending (BR-OVR-004).
- (ba) Built (Settings maintain both maps); Ralph to confirm (BR-OVR-006).
- (ak) also covers OVR: a Supervisor signature stays on a report after a later edit by Admin, OM or BPM (security note L1, Plan 07).
- (bb) Decision #26 (BR-OVR-008).

## Parked decisions (2026-12-04)

Ralph parked these on 2026-12-04, to come back to after the live test. What runs today is the built
default shown in each item, so none of them blocks testing. Tick each one when it is answered, then
update the rule or gotcha it names.

- [ ] **Decision #26: which sanctions the live OVR offers** (BR-OVR-008, (bb)). Stakeholder answer
      needed. Today the lists are the OPS General Standards of Conduct data copied by migration 02.
      Answering it is an Admin data change in Settings, with no code change or release; then mark
      BR-OVR-008 decided.
- [ ] **Team Lead picker titles** (BR-OVR-002). The picker takes HRIS `Position` containing "Team Lead"
      or "Manager" (`OvrReader.cs`, as PIP's manager picker). Check the live titles on dev:
      `SELECT DISTINCT Position FROM <HRIS employee view> WHERE Position LIKE '%Team Lead%' OR Position LIKE '%Manager%';`
      If a real supervisor title is missed (for example "Supervisor" or "TL"), that is a code change
      in `OvrReader.cs`.
- [ ] **Server-side cascade enforcement** ((av), BR-OVR-001). Built: a tick the cascade would not
      offer is refused with 400, where the old server trusted the client. Confirm it stays.
- [ ] **Required fields** ((aw), (ax), BR-OVR-002, BR-OVR-003). Built: an employee, 1 to 2 team leads,
      the four write-ups and the "Please specify" text are required, which the old form never
      enforced. Open: whether at least one violation, offense level and sanction must also be
      required.
- [ ] **Fourth write-up and employee comment** ((ay), BR-OVR-003). Confirm the label for
      `AdditionalNotes` ("Note, Follow-up review plan date(s), etc." in the old form), and that the
      employee's comment (`EmployeeCommentsCommitments`) is not required when the report is created.
- [ ] **Settings maintains both maps** ((ba), BR-OVR-006). Built: Admin edits the violation + level
      map and the violation + level -> sanction map, and offense items hang off a violation + level
      pair. Confirm.
- [ ] **Supervisor signature after a later edit** ((ak), security note L1). An edit by someone other
      than the signer keeps the existing Supervisor signature, so it can sit over text the signer did
      not see (shared with PIP). Confirm, or pick one of the following: drop the Supervisor signature
      on an edit by someone else, refuse edits once it exists except by the signer, or keep an edit
      history.
- [ ] **HR-only users and My Records** ((d), all modules). HR_PERSONNEL is granted the My Records
      menu row but holds no `ovr.view`, so an HR-only user who clicks it lands on the unauthorized
      page; it works only for an HR user who also holds AGENT. Coaching, PIP and Performance
      Evaluation behave the same. Decide once for every module.

Not a decision, still to test: the `UpdatedAt` concurrency check on SQL Server (two overlapping
writes answer 409). It is the optional check in section F of the test guide.
