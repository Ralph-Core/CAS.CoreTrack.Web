# CoreTrack Plan 14: Announcements and Change Log

> **For agentic workers:** Execute task by task with the agents named. Checkbox steps. Close
> each task with the hand-off block (`docs/AGENT-WORKFLOW.md` §3).

**Window:** Thu Feb 4 – Fri Feb 5, 2027 (the timeline 3.4.5 slot). ▲ This runs only if
decision 25 keeps Repository/Wiki out. Otherwise it runs Feb 12–15 (3.6), and the Phase 3
buffer becomes zero (design §5). **Depends on:** Plans 00, 01 (`AnnouncementSlot`) and 12
(email, for "Remind the rest" if decision 20 turns it on).

**Goal:** Build the Administration → Announcements board (prototype v33–v34):

- **Composer:** audience targeting with a reach count; category, priority and pin; rich text,
  cover and attachments; a schedule; required acknowledgement; drafts.
- **Board:** filters, tiles, the viewers dialog, and the ⋯ actions.
- **Change Log tab:** one release entry per deployment, with its announcement strip.
- **Dashboard carousel** for every employee: unread or unacknowledged items for them, urgent and
  pinned first. Views and acknowledgements are tracked per user.

**Architecture:** New tables in `App_Schema.sql`, all with `IsDeleted` and audit columns,
seeded with no rows:

- `app.Announcements` — kind `Announcement|Release`, title, category, priority, pin, message
  HTML, cover, show from/until, requires acknowledgement, status `Draft|Scheduled|Active|Ended`
  (computed from the dates, with drafts stored);
- `app.AnnouncementAudiences` — type and target id;
- `app.AnnouncementAttachments` (via `IFileStore`);
- `app.ReleaseEntries` — category, module tag, text;
- `app.AnnouncementViews` — one row per (announcement, employee), with ViewedAt and
  AcknowledgedAt.

New permissions `announcement.view/create/edit/delete` are granted to Admin only (decision 16).

**Spec:** `business-rules-reference.md` §11; `prototype-reference.md` §2 Dashboard and
Announcements.

## Global constraints

Design §3. Branch `ct/14-announcements`. Routes: `/announcements`; `/change-log` and
`/whats-new` open the Change Log tab.

## Decisions

Defaults for 16–20: Admin access type only; entries written by hand; details or "Got it" both
count as a view; HR-only users see nothing; no reminder to non-viewers.

## Review focus

1. An employee sees only announcements whose audience includes them, and only inside the
   window.
2. A view is recorded once per user (unique key). Acknowledge requires "I have read and
   understood".
3. HR view-only users get no card. Agents are never redirected to the board (BR-ANN-001,
   BR-ANN-005).
4. Message HTML is sanitised on save; attachments go through the file store allow-list.

## Tasks

### Task 1: Rules and schema (business-analyst, database-engineer — Feb 4 morning)

- [ ] Register BR-ANN-001…006.
- [ ] Add the tables, the permission codes and the menu row to `App_Schema.sql` /
  `App_Menus_And_Grants.sql`. Ralph applies them twice.
- [ ] Create `docs/modules/announcements.md`.

### Task 2: Server (backend-engineer — Feb 4)

- [ ] Admin board CRUD:
  - publish now, pin/unpin, edit duration, duplicate as draft, end now, delete;
  - viewers (Viewed / Not viewed / Acknowledged / Not acknowledged);
  - reach count;
  - release entries.
- [ ] Employee endpoints:
  - `GET /api/announcements/mine` — the carousel items, urgent and pinned first, release notes
    included, at most 3 plus "show more";
  - `POST /{id}/view`;
  - `POST /{id}/acknowledge`.
- [ ] Tests:
  - `BR_ANN_001_non_admin_board_forbidden`;
  - `BR_ANN_001_hr_gets_no_items`;
  - `BR_ANN_003_window_respected`;
  - `BR_ANN_004_view_recorded_once`;
  - `BR_ANN_006_audience_targeting` (a theory over the four audience types).

### Task 3: Client (frontend-engineer — Feb 5)

- [ ] **Board and composer:** tiles, filters, cards with viewed/acknowledged bars,
  `RowActionsMenu`, viewers dialog.
- [ ] **Change Log tab:** filter pills, deployment cards, the Add release notes dialog
  (default 14 days), and the announcement strip.
- [ ] **Dashboard carousel** in Plan 01's `AnnouncementSlot`:
  - one slide at a time, with "2 of 3", arrows, dots, swipe and arrow keys;
  - a fixed height;
  - Read more, Got it, Read and acknowledge;
  - View recent.

### Task 4: Verify and hand off (Feb 5, end of day)

- [ ] Run build, test and lint. Walk through as Admin, Agent and HR.
- [ ] Get code-reviewer and security-auditor approval (HTML and attachments).
