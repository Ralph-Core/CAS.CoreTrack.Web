# CoreTrack build: design

- **Date:** 2026-11-20
- **Owner:** Ralph Magat (SysDev & Integration Team), sole developer
- **Status:** Approved for execution. Changes go through an ADR or a new revision of this file.
- **Plans:** `docs/superpowers/plans/2026-11-20-ct-*.md`, one per module or phase (index in §9)

## 1. Intent

Rebuild the Core Ops Portal as **CoreTrack**. It runs on the CAS system template that is
already in this repo, against the new `[cas.coretrack]` database, and must be signed off
in UAT by **Monday, March 8, 2027**.

There are two views:

- **Portal (Dashboard) view** — every Ops Portal module, with field-level parity with the
  live portal and the CoreTrack look from the approved prototype (v34).
- **Executive view** — the management overview built from the stakeholder reference designs.

Each module is built as one vertical slice: rules, data, API, UI, tests and docs. The access
model and the signature lifecycle are built once and shared by every module.

## 2. Goals, non-goals, anti-goals

**Goals**

1. Every Ops Portal module runs on CoreTrack with the same fields, labels, order, required
   rules, columns, row menus and dialogs as the live portal. The only differences are the
   prototype's deliberate layout changes (see `2026-11-20-coretrack/prototype-reference.md` §1).
2. The **RBAC matrix (2026-10-14)** is enforced on the server for every action. Records
   outside the caller's scope answer 404 (ADR 0006).
3. **Signed means final.** A record's status, signatures and snapshots are saved at submit
   and frozen when the employee signs.
4. **Migrated data shows exactly what the old portal showed.** This is verified per module
   against `[cas.ops_portal]`.
5. The four requested features ship before UAT: HR view-only access, the completed-evaluation
   email, evaluation reminders, and Announcements with its Change Log tab.
6. Every business rule has an ID in `docs/BUSINESS-RULES.md` and at least one test named
   after it.

**Non-goals**

- No change to the old portal, the old database or the super-application database.
- No new modules beyond the prototype.
- Repository and Wiki are built only if decision 25 brings them into scope (their slot goes to
  Announcements otherwise; see §5).
- No mobile app. The responsive web view is enough.

**Anti-goals**

- No copied access checks per module: scoping lives in one service (ADR 0006).
- No re-reading of live data on signed records (attendance, SFR3 scores, lookup names).
- No hard deletes on CoreTrack tables (ADR 0002).
- No new UI library, palette or font. The template's shadcn/Tailwind tokens and the prototype
  patterns are enough.

## 3. Constraints (every plan inherits these verbatim)

1. **Template rules.** Everything in `docs/CONVENTIONS.md` and `docs/ARCHITECTURE.md` holds,
   except where ADRs 0001–0006 say otherwise. In particular:
   - no `try`/`catch` in controllers;
   - services return `ApiResponse`;
   - no EF Core in `Application`;
   - no direct clock — always `IDateTimeProvider`;
   - permission strings are identical on the server and the client.
2. **Database.** `references/database/` is the schema of record (ADR 0001). Scripts are
   re-runnable and are applied twice to a scratch copy before they are called done. **Agents
   never run SQL against a shared server (172.16.254.3 or .4); Ralph runs it.**
3. **Mapping.** Mapping follows the schema files exactly (ADR 0003):
   - `ToTable(name, schema)`;
   - PascalCase columns, named explicitly;
   - entity properties named after the columns (`SessionId`);
   - entities implement `IAuditableRecord`.
4. **Availability.** `IsDeleted` / `IsActive` decide what reaches the frontend (ADR 0002).
   Services read available rows only. Unique indexes and guards are scoped to available rows.
5. **Access.** Access control reads the `app.*` tables (ADR 0005). Every record service goes
   through `IRecordScope` (Plan 00), and out-of-scope records answer 404 (ADR 0006).
   - 403 is only for a missing `[HasPermission]`.
   - 409 is for a rule broken on a visible record (for example, editing after signing).
6. **Rules.** Each module plan registers its rules in `docs/BUSINESS-RULES.md` first. The rule
   ID is cited at the enforcement point (`// BR-PEV-004`), and tests are named after it
   (`BR_PEV_004_...`).
7. **Client.**
   - TypeScript strict; no `enum`.
   - API calls go through `createCrudApi` / `createCrudQueries`.
   - Pages stay at 100 lines or fewer.
   - `npm run build` and `npm run lint` are clean.
   - Layouts are checked at 1280, 900 and 380 px, in light and dark.
8. **Tests.**
   - `dotnet build CAS.CoreTrack.Web.sln` passes with 0 warnings.
   - `dotnet test` passes.
   - The client has no test runner: logic sits in pure `.ts` functions, checked through
     builds and browser walk-throughs.
9. **Secrets.** `appsettings.Development.json` and `appsettings.Production.json` are never
   committed. SMTP and Graph credentials are read from configuration on the server only.
10. **Git.**
    - One branch per plan: `ct/NN-<slug>`.
    - Stage only the paths the task lists; never `git add -A`. Never `git stash`.
    - Commit messages follow `feat(<module>): ...` / `fix(...)` / `docs: ...`, with the
      attribution trailer the session specifies.
    - Nothing is pushed, merged or deployed without Ralph.
11. **Stakeholder-facing text** (UI copy, emails, user guides, release notes) never mentions AI
    assistance.
12. **Agents.** Lanes, hand-offs and gates follow `docs/AGENT-WORKFLOW.md`; shared facts are in
    `.claude/context/coretrack-brief.md`.

## 4. Inputs (read before the plan that names them)

| Input | Where |
| --- | --- |
| Timeline | `references/timeline/Coretrack_Project_Timeline_Updated.xlsx` (Summary + Timeline sheets) |
| Business rules deck v2 (35 slides) | `references/business rules/Coretrack Business Rules, Decisions and Logic.pptx` (.pdf alongside); extracted per module in `2026-11-20-coretrack/business-rules-reference.md` |
| Prototype v34 (Portal + Executive) | claude.ai artifact (may not be reachable); page-level notes in `2026-11-20-coretrack/prototype-reference.md` |
| Executive reference designs | `C:\Users\Ralph.Magat\Desktop\Documents\Coretrack\References\*.html` |
| Database design | `references/database/Sql/<Module>_Schema.sql` (DESIGN NOTES), `Manual/`, `Migration/` |
| Old system (behaviour source of truth, read only) | `C:\Users\Ralph.Magat\repos\core-ops-portal` — client `cas.opsportal.web.client/src/features/{dashboard,scorecard,performance_evaluation,coaching,pip,ovr,document_policy,sfr3,evr_attendance,system_settings,global,auth}`, server `Core.Agile.OpsPortal.Web.Server/{Controllers,Core,Persistence,Infrastructure,email_template}` |
| Decisions | `docs/adr/0001`–`0006` |

## 5. Phases and schedule (fixed to the timeline; sign-off Mar 8, 2027)

The timeline's dates do not move. Work that the timeline has no row for is absorbed into an
existing window, and each absorption is marked ▲ with its risk.

| Plan | Timeline rows | Window | Scope |
| --- | --- | --- | --- |
| 00 Foundation | 2.1.2, 2.2, 2.3, 2.4 | Nov 20 – Dec 1 | The items below. |
| 01 Dashboard | 2.5.1 | Dec 2 | Home: greeting, tiles, module rows with "awaiting your signature" counts, Recent activity; Announcements carousel placeholder. |
| 02 Scorecard | 2.5.2 | Dec 3 – Dec 4 | Full module; summary-report snapshot. |
| 03 Performance Evaluation | 2.5.3 | Dec 7 – Dec 10 | Full module; weighted score and bands; department templates; ▲ HR view-only mode (feature 1). |
| 04 Coaching | 2.5.4 | Dec 11 | Full module; item records. |
| 05 PIP | 2.5.5 | Dec 14 | Full module; weekly check-ins with their own signatures. |
| 06 Policies + File Manager | 2.5.6 | Dec 15 – Dec 16 | Documents, assignment, acknowledgments, signer roles; File Manager with Trash. |
| 07 OVR | 2.5.7 | Dec 17 – Dec 18 | Cascade; name snapshots; two-role completion; Admin-only setup lists. |
| 08 SFR3 Analytics | 2.5.8 | Dec 21 – Dec 22 | Imports with `IsCurrent`; analytic dashboard tabs. |
| 09 Trainee Attendance | 2.5.9 | Dec 23 – Dec 29 | 7 pages; EVR lifecycle; rule sets; rosters. |
| 10 System Settings | 2.5.10 | Jan 4 | SFR3 Employee Details; ▲ HR Access, Evaluation Notifications, Evaluation Reminders pages (settings only). |
| 11 Dashboard View verification | 2.6 | Jan 5 – Jan 8 | Migrated-data checks per module; full walkthrough; fixes. |
| 12 Notifications | 2.7 (allowance) | Jan 11 – Jan 12 | ▲ Email queue and send log, completed-evaluation email to HR with PDF, quarterly reminder job. |
| 13 Executive view | 3.1–3.4.4, 3.4.6–3.6 | Jan 13 – Feb 15 (minus Feb 4–5) | Scope confirmation, executive schema, layout, Overview, Reporting & Analytics, Performance Management, Policies & Sign-offs, links, checks. |
| 14 Announcements + Change Log | 3.4.5 slot | Feb 4 – Feb 5 | ▲ Board, composer, Dashboard carousel, Change Log tab, viewer tracking. Runs here only if decision 25 keeps Repository/Wiki out. |
| 15 UAT and go-live | 4.1–4.5 | Feb 16 – Mar 8 | UAT scripts and environment, two rounds, fixes, sign-off, go-live checklist. |

Plan 00 (Foundation) covers:

- connect to `[cas.coretrack]`;
- **move access control to `app.*`** (ADR 0005, absorbed ▲);
- the **`IRecordScope` scoping service** (ADR 0006, ▲);
- the signature lifecycle engine;
- the layout and CoreTrack branding;
- the role previews;
- the common page parts: row-action menu, form sections, record page shell, signature dialog,
  file upload, rich text;
- PDF and email abstractions (interfaces only);
- removing the template samples.

Milestones: Dashboard View ready for internal review **Jan 12** · Executive View ready
**Feb 15** · UAT sign-off **Mar 8**.

**Schedule risks (▲) and their fallbacks**

| Risk | Fallback, decided now |
| --- | --- |
| Foundation absorbs the access move and scoping service (2 extra days of work in a 7-day window). | Template cleanup (Plan 00 Task 12) is cut first and moves to Plan 11. |
| HR view-only inside the 3-day PEV window. | The HR-mode client shell moves to Plan 10. The server rules stay in Plan 03, because PEV tests depend on them. |
| Notifications use the whole Phase 2 allowance. | Any Phase 2 overrun is taken from Plan 12. The reminder job then ships in Plan 13's buffer (3.6, Feb 12–15), and the completion email ships first. |
| Announcements depends on decision 25. | If Repository/Wiki are confirmed in scope, Announcements moves to the Phase 3 allowance (3.6, Feb 12–15). The Executive view buffer drops to zero, and this is reported to stakeholders. |
| Decision 26 (sanction list) not answered by Dec 17. | OVR ships with the stand-in list in data (seed), and the map is editable by Admin, so no code change is needed later. |

## 6. Architecture

Everything below is built once in Plan 00 and reused by every module.

**6.1 Access (ADR 0005).**

- Entities and configurations for `app.UserAccess`, `UserAccessTypes`, `Permissions`,
  `UserAccessTypePermissions`, `SystemMenus` and `UserAccessTypeMenus` replace the template's
  `dbo` mappings.
- `CurrentUser` resolves permissions through `app.UserAccess → UserAccessTypePermissions →
  Permissions`. It also exposes the caller's **access type codes**:
  `ADMIN`, `OPERATIONS_MANAGER`, `BUSINESS_PROCESS_MANAGER`, `HR_PERSONNEL`, `DEPARTMENT_LEAD`,
  `SENIOR_TEAM_LEAD`, `TEAM_LEAD`, `AGENT` (seeded in `App_Schema.sql` §6.1).
- `UserAccessRepository` builds the menu tree from `SystemMenus` joined through
  `UserAccessTypeMenus`.
- `IAuditableEntity` is merged into `IAuditableRecord` (INT ids).

**6.2 Employee directory.** `IEmployeeDirectory` (Application interface, Infrastructure
implementation) answers:

- an employee's name, position, department and business unit (HRIS views — see the view
  mapping in Plan 00 Task 3);
- the caller's own employee id;
- a team lead's team members;
- a department's employees;
- who is senior staff (OM, BPM, STL).

The Team Roster (`app.RosterTeams`, `app.EmployeeRosters`) is the source for teams and direct
reports, as in decision 12's assumption.

**6.3 Record scope (ADR 0006).** `IRecordScope` takes a module's `ScopePolicy` (from
`ScopePolicies.<Module>`) and gives three things:

1. `Apply(IQueryable<T>)` — the list and table filter, applied before paging.
2. `EnsureCanViewAsync(record)` — throws `NotFoundException` when the record is out of scope.
3. `EnsureCanCreateAbout(employeeId)`, `EnsureCanEdit(record)`, `EnsureCanDelete(record)`,
   `EnsureCanSign(record, role)` — each throws `ConflictException` for a rule break, or
   `NotFoundException` when the record is out of scope.

Policies are data:

- reach per access type (All / Department / TeamAndSubTeam / Team / Own);
- the HR read-only flag;
- the senior-staff overlay;
- the self-record ban;
- the edit-until-signed rule;
- delete-signed by which types;
- extra actors (e.g. the PIP creator for check-ins).

**6.4 Signature lifecycle.** `RecordLifecycle` provides:

- `Pending → Completed` transitions;
- one signature per role per record (DB unique);
- the signed lock;
- the saved-signature picker (max 3 active, `app.EmployeeSavedSignatures`);
- the signature image format kept as in the old portal (data URL).

Each module supplies its completion rule (employee signed; OVR: employee **and** supervisor;
PIP: the PIP and every live check-in).

**6.5 Snapshots.** Module services copy the values they freeze at submit, and refresh them
until the employee signs. Copied values include attendance from `app.StaffingLogsView` (the old portal's `vw_staffings`), SFR3 scores
`WHERE IsCurrent = 1`, and lookup names. No read path recomputes a snapshot for a signed record.

**6.6 Files.** One `IFileStore` (Infrastructure): GUID file names under a configured root
outside the web root, an allow-list per purpose, and a size limit. File Manager (`fmg`) and
module attachments use it. Downloads check the parent record's scope first.

**6.7 Documents and email.**

- `IPdfRenderer` renders module PDFs from the module's DTO, matching the old portal's
  templates. The library follows Decision D3 (§11).
- `IEmailSender` and `IEmailQueue` (a background hosted queue) carry configuration-based
  sender settings (decision 9).
- Both interfaces land in Plan 00. Implementations land in the first plan that needs them:
  the PDF renderer and a direct SMTP sender in Plan 02 (the signed scorecard PDF email is
  carried-over behaviour). Plan 12 adds the background queue, the send log, the HR
  notification and the reminders.

**6.8 Background jobs.** A hosted service with a Manila-time schedule (Plan 12) runs the
reminder schedule and the Announcements windows. There is no external scheduler.

**6.9 Client shell.**

- `DashboardLayout` with the prototype's sidebar sections: Overview, Performance, Compliance,
  Analytics & training, Administration.
- The profile menu holds the Portal | Executive switch and the role previews.
- Shared components:
  - `RowActionsMenu` (untitled first column, ⋯, destructive actions last);
  - `FormSection` (title and explanation on the left);
  - `RecordPageShell` (avatar header, facts strip, Signatures side panel with timeline);
  - `SignatureDialog` (Draw / Saved);
  - `SignHerePad`, `CheckTileGroup`, `FileDropzone`, `RichTextField`, `PeriodPicker`
    (This month / Last month / Last 3 months), `SummaryTiles`, `StatusBadge`.

## 7. Data model

Every module maps the tables in its own schema file; nothing new is invented in code.

- New tables (Announcements, HR access settings, notification log, reminder settings, the
  executive views) are added to a schema file first, through `database-engineer` (ADR 0001).
- Migration scripts `05`–`07` (cch, scr, pev) and the still-to-write `pol`, `evr` and `fmg`
  scripts are run by Ralph before the module's verification day (Plan 11).

| Schema | File | Plan |
| --- | --- | --- |
| `app` | `App_Schema.sql` | 00, 10 |
| `scr` | `Scorecard_Schema.sql` | 02 |
| `pev` | `Performance_Evaluation_Schema.sql` | 03 |
| `cch` | `Coaching_Schema.sql` | 04 |
| `pip` | `PIP_Schema.sql` | 05 |
| `pol`, `fmg` | `Policy_Schema.sql`, `FileManager_Schema.sql` | 06 |
| `ovr` | `OVR_Schema.sql` | 07 |
| `sfr3` | `SFR3_Schema.sql` | 08 |
| `evr` | `EVR_Attendance_Schema.sql` | 09 |
| `app` (settings, announcements) | new sections in `App_Schema.sql` | 10, 12, 14 |
| `exe` (views) | new `Executive_Schema.sql` | 13 |

## 8. Permissions and navigation

- **Permission codes** come from the `app.Permissions` catalog (61 codes, all lowercase,
  `<module>.<action>`). Modules use the existing codes before adding any:
  `scorecard.*`, `performanceevaluation.*` (incl. `.email`), `coaching.*`, `pip.*`, `ovr.*`,
  `ovrsettings.*`, `policy.*` (incl. `.sign`), `filemanager.*`, `sfr3.create`/`.view`, `evr.*`,
  `savedsignature.*`, `systemsettings.*`, `global.view`. The catalog in `App_Schema.sql` §6.2 is
  the exact list. New codes are added there first: `announcement.*` (Plan 14) and
  `executive.view` (Plan 13).
- **Grants** follow the RBAC matrix (`business-rules-reference.md` §0). Each plan's
  permission-seed task writes the grant rows.
- **Menus** are one row per menu in `app.SystemMenus`, granted through `UserAccessTypeMenus`.
  The sidebar order follows the prototype.
- **Administration** (System Settings, Announcements) is Admin only, pending decision 4.

## 9. Plan index

| # | File | Owner agents (lead first) |
| --- | --- | --- |
| 00 | `2026-11-20-ct-00-foundation.md` | backend-engineer, database-engineer, frontend-engineer |
| 01 | `2026-11-20-ct-01-dashboard.md` | frontend-engineer, backend-engineer |
| 02 | `2026-11-20-ct-02-scorecard.md` | backend-engineer, frontend-engineer |
| 03 | `2026-11-20-ct-03-performance-evaluation.md` | backend-engineer, frontend-engineer |
| 04 | `2026-11-20-ct-04-coaching.md` | backend-engineer, frontend-engineer |
| 05 | `2026-11-20-ct-05-pip.md` | backend-engineer, frontend-engineer |
| 06 | `2026-11-20-ct-06-policies-file-manager.md` | backend-engineer, frontend-engineer, security-auditor |
| 07 | `2026-11-20-ct-07-ovr.md` | backend-engineer, frontend-engineer |
| 08 | `2026-11-20-ct-08-sfr3-analytics.md` | backend-engineer, frontend-engineer, database-engineer |
| 09 | `2026-11-20-ct-09-trainee-attendance.md` | backend-engineer, frontend-engineer |
| 10 | `2026-11-20-ct-10-system-settings.md` | backend-engineer, frontend-engineer |
| 11 | `2026-11-20-ct-11-dashboard-view-verification.md` | qa-engineer, database-engineer |
| 12 | `2026-11-20-ct-12-notifications.md` | backend-engineer, security-auditor |
| 13 | `2026-11-20-ct-13-executive-view.md` | business-analyst, database-engineer, frontend-engineer |
| 14 | `2026-11-20-ct-14-announcements-change-log.md` | backend-engineer, frontend-engineer |
| 15 | `2026-11-20-ct-15-uat-and-go-live.md` | qa-engineer, release-manager, documentation-manager |

Each module plan has the same shape: header → global constraints → decisions it depends on →
review focus → file structure → tasks (rules → schema/mapping → server → tests → client →
verification → docs) → what it produces → spec coverage.

## 10. Testing

| Level | What | Where |
| --- | --- | --- |
| Rules | Pure rule functions (bands, review length, completion, cascade, health) | `tests/CAS.CoreTrack.Application.Tests/<Module>/` — named `BR_<AREA>_<NNN>_...` |
| Services | NSubstitute fakes for `IUnitOfWork`, `IQueryExecutor`, `IRecordScope`, `ICurrentUser`, `IDateTimeProvider` (existing pattern in `UserAccessServiceTests`) | same |
| Scope | One theory per module over the eight access types × own / team / department / other / senior-staff / self | `ScopePolicyTests` (Plan 00) plus a module row set |
| SQL | Every new or changed script applied twice to a scratch database; row counts unchanged on the second run | Ralph runs it; the plan gives the commands |
| Migration parity | Old vs new counts and spot-checks per module | Plan 11 queries |
| Client | `npm run build`, `npm run lint`, browser walk-through against the real API (MSW for UI-only work) | per plan |

## 11. Decisions this design makes (Ralph confirms or overrides)

- **D1 · Access type codes.** Scope policies key on `app.UserAccessTypes.AccessTypeCode`, never
  on display names.
- **D2 · HR scope.** Until decision 2 is answered, the HR Personnel access type follows the
  prototype: SFR3 Performance Evaluation only, read-only, through the authorized-HR-email list.
  It is implemented as a policy flag, so either answer is a data change.
- **D3 · PDF library.** Use the library the old portal uses for its document templates, so the
  PDFs match. If it is not licensable for CoreTrack, use QuestPDF Community (check that the
  licence terms fit before adding it).
- **D4 · Rich text.** One editor component, `RichTextField`, wrapping the editor the old portal
  uses. Stored as sanitised HTML; the server sanitises on save.
- **D5 · Signature images.** Kept in the same format as the old portal, so migrated signatures
  render unchanged.
- **D6 · Dates.** The server writes Manila time through `IDateTimeProvider`. DB defaults
  (`GETDATE()`) must never fill a column: the servers run at UTC-8, so they would store US Pacific
  time (ADR 0009, which replaces "fallback only").
- **D7 · Template samples.** `Categories` and `Items` (backend, client, menu rows) are removed in
  Plan 00. The generator's reference modules become System Configuration.

## 12. Open stakeholder decisions and the plan each blocks

| # | Decision | Blocks | Default if unanswered by the plan's start |
| --- | --- | --- | --- |
| 1 | Role tables carry over | 00 | Yes (matrix of Oct 14) |
| 2 | HR scope | 03, 10 | D2 |
| 3 | Admin may create records about anyone | 00 | Yes |
| 4 | OM/BPM on SFR3 Employee Details / Reminders | 10 | Admin + OM + BPM for SFR3 Employee Details (as today); reminders Admin |
| 5–6 | HR sees Pending; multiple HR emails | 03, 10 | Yes; yes |
| 7–9 | "Completed" = employee signed; SFR3 only; sender | 12 | Yes; yes; configuration value, blocks go-live only |
| 10–15 | Reminder deadlines, schedule, source, required set, time, holiday | 12 | Prototype values. #13 (required set) has no default: all SFR3 employees on the Team Roster with no Completed evaluation dated in the quarter, flagged to Ralph. |
| 16–20 | Change Log admin, entry source, "viewed", HR-only, reminders | 14 | Prototype values |
| 21–25 | Executive KPI sources, weighting, pending sign-offs, roles, Repository/Wiki | 13, 14 | Plan 13 Task 1 gets the answers; no build of an unanswered KPI |
| 26 | Live sanction list and map | 07 | Stand-in list seeded as data |

## 13. Left to the builder

- Component internals, file splits under the 100-line page rule, and query shapes.
- Index additions, each justified by a named query in the schema file.
- The wording of error messages, which follows the old portal where one exists.
