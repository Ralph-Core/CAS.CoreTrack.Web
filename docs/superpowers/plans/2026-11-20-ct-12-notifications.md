# CoreTrack Plan 12: Notifications (completed-evaluation email and reminders)

> **For agentic workers:** Execute task by task with the agents named. Checkbox steps. Close
> each task with the hand-off block (`docs/AGENT-WORKFLOW.md` §3).

**Window:** Mon Jan 11 – Tue Jan 12, 2027 (timeline 2.7, the Phase 2 allowance). ▲ This
absorbs features 2 and 3.

**Fallback (design §5):** If Phase 2 overruns, the completion email ships here first, and the
reminder job moves to the Phase 3 buffer (Feb 12–15).

**Depends on:** Plans 02 (`IPdfRenderer`, `SmtpEmailSender`), 03
(`IEvaluationCompletedHandler`) and 10 (settings, `IReminderPlanner`).

**Goal:**

- **Completion email (feature 2):** when an SFR3 evaluation becomes Completed, email the HR
  recipients (+ Cc) with the evaluation PDF attached and a "View evaluation in Coretrack" link.
  Record it in `app.NotificationLog`, and show "Emailed to HR · PDF attached" on the
  evaluation. Add a test email.
- **Reminders (feature 3):** a hosted daily job in Manila time sends reminders on the
  schedule, then weekly while overdue.

**Architecture:**

- `IEmailQueue`: a background hosted queue, with retries and the log.
- `EvaluationCompletedNotifier` implements `IEvaluationCompletedHandler` and enqueues after the
  acknowledge transaction commits, so it never sends for a rolled-back sign.
- `ReminderJob` (`BackgroundService`) wakes at the configured send time, Manila. It uses
  `IReminderPlanner` to decide whether today is a send day. Idempotence: one log row per
  (quarter, offset, recipient), so a restart never sends twice.
- The link goes to `/performance-evaluations/{id}` and requires login plus scope. It carries
  no token.

**Spec:** `business-rules-reference.md` §10 (BR-NTF-001…005); `prototype-reference.md` §2
System Settings.

## Global constraints

Design §3. Branch `ct/12-notifications`. SMTP settings come only from server configuration;
nothing is committed. Email copy is stakeholder-facing, so it contains no AI mention.

## Decisions

| # | Default if unanswered |
| --- | --- |
| 7, 8 | Completed = employee signed; SFR3 only |
| 9 | The sender is a configuration value. With it empty, nothing is sent and a warning is logged — this blocks go-live, not development. |
| 10–15 | Prototype values. #13 has no default (design §12): the required set is flagged to Ralph before the job is enabled. |

## Review focus

1. A sign that fails and rolls back sends nothing.
2. A restart on a reminder day sends no duplicates.
3. Notifications off means no sends and no log rows marked sent.
4. Email bodies list only the recipient's own direct reports. The PDF goes only to the
   configured HR recipients.
5. The link opened by a non-HR user outside scope shows the not-found page.

## Tasks

### Task 1: Rules (business-analyst)

- [ ] Register BR-NTF-001…005, citing decisions 7–15. Add a "Notifications" section to
  `docs/modules/performance-evaluation.md`.

### Task 2: Queue and log (backend-engineer)

- [ ] `IEmailQueue` with a hosted sender: 3 retries with back-off; failures logged to
  `app.NotificationLog` with the error text (never the credentials).
- [ ] Wire the test email from the Plan 10 page: `POST /api/settings/notifications/test`.
- [ ] Commit `feat(ntf): email queue and notification log`.

### Task 3: Completion email (backend-engineer)

- [ ] `EvaluationCompletedNotifier` checks: the department is in Applies-to and
  `IsEnabled = 1`. It then renders the PDF, uses the email template (subject and body from the
  prototype preview), enqueues, and marks the evaluation's Signatures panel field.
- [ ] Tests:
  - `BR_NTF_001_sends_on_completed_sfr3`;
  - `BR_NTF_001_skips_non_sfr3`;
  - `BR_NTF_001_skips_when_disabled`;
  - `BR_NTF_002_logged_and_flagged`;
  - `no_send_on_rollback`.
- [ ] Commit `feat(ntf): completed-evaluation email to HR`.

### Task 4: Reminder job (backend-engineer)

- [ ] `ReminderJob` + `IReminderPlanner` (from Plan 10). The recipients are SFR3 leads and
  managers with direct reports on the Team Roster (BR-NTF-005). The body lists the pending
  direct reports.
- [ ] Tests:
  - `BR_NTF_004_sends_on_offsets_only`;
  - `BR_NTF_004_weekly_while_overdue`;
  - `BR_NTF_005_lists_only_own_reports`;
  - `restart_does_not_duplicate`.
- [ ] Commit `feat(ntf): quarterly evaluation reminders`.

### Task 5: Verify and hand off

- [ ] On a test SMTP sink: sign an SFR3 evaluation and check the email, PDF, link and log.
- [ ] Run the job with a fake clock set to each offset day.
- [ ] Get security-auditor approval (recipients, link, PII).
