# CoreTrack prototype reference (v34, 2026-11-13)

Page-level notes from the stakeholder prototype. The prototype itself is a claude.ai artifact,
and may not be reachable from a coding session. If a screen detail is missing here, ask Ralph
for a screenshot; never guess. **Field parity rule:** fields, labels, field order, required
rules, table columns, row menus and dialogs come from the live Ops Portal client
(`core-ops-portal/cas.opsportal.web.client/src/features/<module>`, read only). This file lists
only what the prototype adds or changes.

## 1. Look and shared patterns (apply to every page)

- **Brand.**
  - The CORE spiral sits next to "CORETRACK" in Playfair Display 600, with no divider.
  - "CORE" is in brand red and "TRACK" in the text colour; a small-caps subtitle sits under it
    in Inter.
  - The mark is 34 px in the Portal sidebar, 38 px in the Executive header and 32 px on phones.
- **Theme.** The template's tokens (`src/index.css`): light and dark, Inter body text, the red
  `--primary`.
- **View switch.** Portal | Executive lives in the profile menu (avatar, top right), with
  "Preview as Agent (employee)" and "Preview as HR (view-only)". The menu header shows the
  current role.
- **Sidebar sections.** Overview (Dashboard), Performance, Compliance, Analytics & training,
  Administration (Announcements, System Settings). Administration is Admin only.
- **Selection style.** One rule everywhere: pill shape. The selected item gets a light red
  tint, red text and a faint red outline. This covers nav, filters, chips, period shortcuts,
  reminder schedule pills and duration pills.
- **Form pages.** Sections with the title and a short explanation on the left and the fields
  on the right.
- **Module dashboards.** Summary tiles; header actions (Export CSV, New record); a toolbar
  (Search, Select Department, Select Business Unit, Refresh); a table with "Showing x to y of z
  records".
- **Record pages.** An avatar header, a facts strip, content panels, and a **Signatures side
  panel with a status timeline**. A lock banner shows after acknowledgement.
- **Signing.** A dashed "Sign Here" pad; a signature dialog with Draw / Saved (up to 3 saved);
  check-tile checklists.
- **Row actions** (standard since v29).
  - The first column has no visible header ("Actions" for screen readers) and holds one ⋯
    button.
  - The menu opens with a record header (e.g. "Record #31").
  - Actions have icons; destructive actions come last, after a divider, in red.
  - Actions that don't apply to the row's status are left out.
- **Deletes.** Confirmation reads "Are you sure?" / "Yes, Delete it!" (old portal wording).
- **Deliberate differences from the live portal** (the only ones allowed):
  - inline Employee Information (not a modal);
  - PEV Summary Report and Performance Assessment as stacked sections (not tabs);
  - the rating scale as a five-band card with the live band highlighted;
  - a "Preview as employee" shortcut;
  - an "SFR3 department only" tag;
  - summary tiles, Recent activity and "New record";
  - the new Policy dashboard description;
  - the four new features and the role previews.

## 2. Portal view pages

### Dashboard (Home)

- "Hi, {first name}! 👋" and the count of documents waiting.
- Summary tiles; 7 module rows (Scorecard, Performance Evaluation, Coaching, PIP, Violation,
  Attendance EVR, Policy Documents), each with an "awaiting your signature" count linking to
  that module's "my records" dashboard.
- Recent activity.
- An Announcements carousel: one at a time, "2 of 3", arrows, dots, swipe, keys, fixed height.
  "Got it" / Acknowledge removes the slide.
- The agent preview shows only the announcement and the module rows.

### Scorecard

- **Data entry:**
  - Employee Information inline: Campaign/Department, Business Unit, Employee Name, Evaluation
    Date, Evaluation Period (presets This month / Last month / Last 3 months, as outlined pills
    with the current one highlighted).
  - Changing the department reloads the BUs and employees and picks the first employee.
  - Then Summary Report, Supervisor Comments, Supervisor Signature, Submit Scorecard.
  - Required messages show inline on submit.
- **Detail page:** Employee Information, Evaluation Summary Report, Comments, Signatures; lock
  banner.
- **Employee acknowledgement:** Agent Comments/Commitments + Sign Here + Submit.
- **SFR3 cards** (SFR3 department only, with a small tag): SFR3 Performance Metrics (switches
  between PPH/Points/Hours and Total Win Rate/Fair Sign Rate/Move In Success; rows tinted by
  tier) and SFR3 Scorecard Aggregate.

### Performance Evaluation

- **Data entry:** the same inline Employee Information, then stacked sections:
  - Summary Report;
  - Performance Assessment: the rating scale card, the three template sections (Criteria |
    Score | Note / Remarks) and the overall score;
  - Developmental Action Plan (Strengths, Areas for Improvement, Additional Remarks);
  - Evaluation Summary;
  - Submit Evaluation.
- **Detail page:** editable until acknowledged (an "Update Scorecard" bar shows when changed);
  the SFR3 Aggregate card sits after the Summary Report.
- **Employee page:** signature-only, auto-submits, and shows no Aggregate card.
- **HR mode:**
  - a blue "HR view-only" bar with "Exit HR preview";
  - the sidebar shows only Performance Evaluation → Dashboard;
  - SFR3 records only;
  - the row menu offers View Evaluation Detail and Download Evaluation Record only;
  - pages are read-only, and non-SFR3 records show "Not available";
  - other pages redirect to the dashboard.

### Coaching

- OPS Employee Coaching Form: Campaign/Department, Employee Name.
- Four checklists (Follow Through, OPS Performance, OPS House Rules Violation, OPS PIP), each
  with a conditional "Others" field.
- Concern / Issue / Incident editors; Supporting Documents (PDF only); signature; Submit Form.
- No coaching date field.
- Detail page; employee response/commitment page; template download dialog.

### PIP

- **Data entry:**
  - Employee Information (Department, Employee, L1/L2 Manager).
  - PIP Period & Review (Review Length auto-calculated in weeks).
  - 4 default Performance Issue cards (add/remove); signature; Submit PIP.
- **Detail page:** PIP Period & Review, Performance Issues, Weekly Check-in Logs, signatures.
- **Weekly Check-in modal:** the six review objectives, required notes, the Manager / Team
  Leader signature, and a discard guard.
- **Employee page:** signs the PIP and each check-in.

### OVR

- **Form:**
  - Employee Name (position auto-fills), Department, Team Lead Name (up to 2).
  - Violation → Offense Level (shown after a violation) → Policy Violation list per level →
    Sanction (shown after a level, narrowed by the map, all when unmapped).
  - Four required editors; optional signature.
- Detail page and employee comment page.

### Policies and File Manager

- **Document Policy Summary:** Card view (default, with progress bars) and Table view.
- **Upload Document dialog:** Assignment Level (Department Only / Business Unit / Specific
  Employees) with cascading pickers; Word files only.
- **Document Summary:** Management Signatures, an Acknowledged / Pending filter, Sign Copy /
  Re-sign Copy, Add Employee.
- **Table row menu:** Preview Document, View Document Summary, Download Document | Delete
  Document Policy.
- **Employee page:** "ACKNOWLEDGE AND SIGN".
- **File Manager:** folder tree, breadcrumb, New Folder, Upload Files (PDF), Rename, Move to
  Folder, Delete (to Trash).

### SFR3 Analytic Dashboard

- Tabs: Overview, Teams, Employees, Trends, Deep Dives, Guide | Performance Metrics, Scorecard
  Aggregate.
- **Reporting period:** grain (Month / Quarter / Year) and period dropdowns, short and side by
  side, right-aligned in the header; the partial-period note (e.g. "1 of 3 months") underneath.
- The data tabs have the old portal's toolbars, columns and upload dialogs.

### Trainee Attendance (EVR) — 7 pages + dialogs

- **Pages:**
  - Attendance Tracker (filters, level tiles, columns).
  - Trainee detail (progress, counters; tabs Day by day, Level events, Violation reports,
    Remarks, Certification).
  - Rule Settings (rule set v1).
  - Violation Reports (filters; selection mode via a "Select" pill toggle that becomes
    "× Done"; a floating bulk bar with Approve & issue (n), Send for signing (n), Clear, ×).
  - Certification Summary.
  - Roster.
  - Team Roster; Team Violation Reports; My EVRs; the EVR sign page.
- **Dialogs:** Add trainee, Remove, Extend training, Raise EVR, Run detection, approve with
  signature, reason dialogs, Send for signing, New rule set version.
- **Row menus:**
  - Tracker: View Trainee Detail | Remove from Tracker.
  - Violation Reports: View EVR Detail, Approve & Issue, Open / Regenerate Memo, Issue EVR,
    Revert to Draft, Send / Resend / Void Signing Request, Mark Reviewed | Cancel EVR.
  - Certification: View Trainee Detail, Recompute Summary.
  - Team Roster: Employees — Edit Assignment | Remove from Team, or Assign to Team; Teams —
    Edit Team | Delete Team.
  - Team Violation Reports: View EVR Detail, Sign as Immediate Head, Open Memo | Cancel EVR.

### System Settings

- **SFR3 Employee Details:** columns, filters, refresh, Add dialog, Delete-only row menu.
- **HR Access:** authorized HR emails (default HR1@onecoredevit.com); scope SFR3; level
  View-only; can / cannot lists; a Preview as HR button.
- **Evaluation Notifications:**
  - on/off, HR recipient, Cc, Applies to, attach PDF, include link;
  - a live email preview with a "View evaluation in Coretrack" button and the PDF attachment;
  - Send test email; Recent notifications log.
- **Evaluation Reminders ("Editable by Managers"):**
  - on/off and the recipients rule;
  - four quarter deadlines;
  - schedule pills (1 week / 3 days / 1 day before, on the deadline, custom days);
  - weekly overdue toggle with day and send time;
  - overdue banner; upcoming dates;
  - recipients preview with pending direct reports;
  - email preview;
  - "For verification" tags.

### Announcements (Administration)

- **Tabs:** Announcements and Change Log. Routes: `/announcements`; `/change-log` and
  `/whats-new` open the Change Log tab.
- **Composer:** title, category (General, HR, Policy, System maintenance, Event), priority
  (Normal / Important / Urgent, shown as amber / red edges), pin, rich-text message, cover
  (presets or upload), attachments, audience (Everyone / Departments / Business Units /
  Specific Employees, with a live "Reaches N employees" count), show from/until (1 week /
  2 weeks / 30 days), require acknowledgement, Save as draft / Publish.
- **Board:**
  - status filter (All / Active / Scheduled / Ended / Drafts), category filter, search;
  - tiles: on Dashboards now, scheduled, average viewed, awaiting acknowledgement;
  - cards with viewed and acknowledged bars;
  - a Viewers dialog with Remind the rest;
  - a ⋯ menu: View as employees see it, Edit, Publish now, Pin/Unpin, Viewers, Edit duration,
    Duplicate as draft, End now | Delete.
- **Change Log tab:**
  - tiles; filter pills (All / New features / New modules / Enhancements and changes / Bug
    fixes); a module filter; search;
  - one card per deployment (date and time PHT, environment, release, deployed by, entries by
    category with module tags, a "Latest" badge);
  - an announcement strip per card (Active / Scheduled / Ended, dates, viewed bar, Viewers,
    Edit duration);
  - an "Add release notes" dialog (default period 14 days).

## 3. Executive view

Built from `Documents\Coretrack\References`:

| Reference file | Page |
| --- | --- |
| `coretrack.html` + `ops_portal_dashboard_redesign.html` | Overview: full-width title band; greeting card with signature queue; KPI cards; TRACK lens cards; project cards with 5 module links |
| `sfr3_aapm_reporting_analytics.html` | Reporting & analytics (period toggle) |
| `sfr3_aapm_performance_management.html` → `sfr3_aapm_scorecard_a_reyes.html` | Performance management and the individual scorecard |
| `sfr3_aapm_policies_signoffs.html` → `sfr3_aapm_signoff_confidentiality.html` | Policies & sign-offs |

- Repository and Wiki are concept pages only (decision 25).
- The top nav fits on one row from 1280 px and wraps below that.
- A fixed, subtle page background: dot grid, concentric rings top-right, a red glow
  bottom-left.
- Records clicked here open in the Portal view.
