# CoreTrack Plan 10: System Settings (+ HR Access, Evaluation Notifications, Evaluation Reminders pages)

> **For agentic workers:** Execute task by task with the agents named. Checkbox steps. Close
> each task with the hand-off block (`docs/AGENT-WORKFLOW.md` §3).

**Window:** Mon Jan 4, 2027 (timeline 2.5.10). ▲ This plan absorbs the settings pages for
features 1–3; the sending and scheduling are in Plan 12. **Depends on:** Plans 00, 03
(`app.HrAccessEmails`) and 08.

**Goal:** The Administration → System Settings pages:

1. **SFR3 Employee Details:** the employee ↔ SFR3 system-name links on
   `app.EmployeeRosters.EmployeeSystemName`. It has columns, filters, refresh, an Add dialog
   and a Delete-only row menu.
2. **HR Access:** the authorized HR emails, scope and level, the can / cannot lists, and Preview
   as HR.
3. **Evaluation Notifications:** on/off, HR recipient, Cc, Applies to, attach PDF, include
   link, a live email preview, Send test email (wired in Plan 12), and the recent log.
4. **Evaluation Reminders:**
   - on/off; deadlines; schedule pills plus custom days;
   - weekly overdue toggle, day and time;
   - the overdue banner and upcoming dates;
   - the recipients preview with pending direct reports;
   - the email preview;
   - "For verification" tags.

**Architecture:** New tables in `App_Schema.sql` (database-engineer, ADR 0001), all with
`IsDeleted` and audit columns:

- `app.NotificationSettings` — one row per notification key, with `IsEnabled`, `Recipients`,
  `Cc`, `AppliesToDepartmentIds`, `AttachPdf`, `IncludeLink`;
- `app.ReminderSettings` — deadlines, schedule offsets, overdue weekday and time;
- `app.NotificationLog`, which Plan 12 writes.

All four pages are guarded by `systemsettings.*`, with the access types from decision 4.

**Spec:**
- `business-rules-reference.md` §9;
- `prototype-reference.md` §2 System Settings;
- old portal `src/features/system_settings`.

## Global constraints

Design §3. Branch `ct/10-system-settings`.

## Decisions

| # | Default if unanswered |
| --- | --- |
| 4 | SFR3 Employee Details: Admin + OM + BPM (as today). Other pages: Admin only. Implemented as grants (data). |
| 10, 11, 15 | Prototype values, shown with "For verification" tags |
| 12 | Team Roster |
| 13 | No default — see design §12 |

## Review focus

1. Deleting an SFR3 Employee Details link clears `EmployeeSystemName` (or sets it inactive per
   the schema) and never deletes the roster row. Future imports then leave the name unmatched.
2. An invalid email in HR Access or Notifications gets a 400 on that field. A duplicate
   available email gets 409.
3. The recipients preview uses the same query as the Plan 12 job, so the preview cannot drift
   from what is sent.

## Tasks

### Task 1: Rules and schema (business-analyst, database-engineer)

- [ ] Register BR-SYS-001…004. Create `docs/modules/system-settings.md`.
- [ ] Add the new tables as a section in `App_Schema.sql`, seeded with the prototype's values.
  Ralph applies it twice.
- [ ] Commit `feat(sys): settings rules and tables`.

### Task 2: Services (backend-engineer)

- [ ] SFR3 Employee Details: list, add and delete.
- [ ] HR Access: CRUD on `app.HrAccessEmails`.
- [ ] Notification and reminder settings: get and put.
- [ ] Reminders: `GET /reminders/preview` (upcoming dates for the current quarter, and the
  recipients with their pending direct reports) through `IReminderPlanner`, a pure planner that
  Plan 12 reuses.
- [ ] Tests:
  - `BR_SYS_001_delete_keeps_roster_row`;
  - `BR_SYS_002_duplicate_email_conflict`;
  - `BR_NTF_003_quarter_deadlines`;
  - `BR_NTF_004_schedule_dates` (a theory over each quarter, including Q4 → Jan 1).
- [ ] Commit `feat(sys): settings services and reminder planner`.

### Task 3: Client (frontend-engineer)

- [ ] Four pages as above, as form sections (title and explanation on the left), with the pill
  styles and the live email previews.
- [ ] HR Access has a "Preview as HR" button that uses the Plan 00 preview.
- [ ] Commit `feat(sys-client): system settings pages`.

### Task 4: Verify and hand off

- [ ] Run build, test and lint. Walk through as Admin and as OM (the decision 4 default).
- [ ] Get code-reviewer approval.

## Produces

`app.NotificationSettings`, `app.ReminderSettings`, `app.NotificationLog`, and
`IReminderPlanner` for Plan 12.
