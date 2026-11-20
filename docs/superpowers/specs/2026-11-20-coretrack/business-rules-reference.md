# CoreTrack business rules reference (proposed IDs)

Source: the stakeholder deck *Coretrack Business Rules, Decisions and Logic* (v2, 35 slides),
`references/business rules/`. The slide number is in brackets. Every module plan's Task 1
copies its rows into `docs/BUSINESS-RULES.md`, with status `Proposed` or `Open — decision #n`.
Once a rule is `Confirmed` there, the register is the authority, not this file.

Labels: **C** = carried over from the Ops Portal · **N** = new in CoreTrack · **D#** = depends
on stakeholder decision #.

## 0. Across all modules

### Role matrix for the employee-record modules (Scorecard, PEV, Coaching, PIP, OVR) [3, 7]

| Access type (code) | View | Create | Edit | Delete |
| --- | --- | --- | --- | --- |
| Admin (`ADMIN`), OM (`OPERATIONS_MANAGER`), BPM (`BUSINESS_PROCESS_MANAGER`) | All records | Yes | Any, until signed | Any, even signed |
| HR Personnel (`HR_PERSONNEL`) | All, view only (D2 may narrow this to SFR3 PEV) | No | No | No |
| Department Lead (`DEPARTMENT_LEAD`) | Own department | Yes | Own, until signed | Own, unsigned only |
| Senior Team Lead (`SENIOR_TEAM_LEAD`) | Own team and sub-team (deck slide 3) / own department (module slides) — **resolve in Plan 00 Task 1** | Yes | Own, until signed | Own, unsigned only |
| Team Lead (`TEAM_LEAD`) | Own team | Yes | Own, until signed | Own, unsigned only |
| Agent (`AGENT`) | Own records | No | No | No |

"Own" in the edit and delete columns means records the caller created. "Signed" means the
employee has signed.

| ID | Rule | Label |
| --- | --- | --- |
| BR-ACC-001 | Each access type reaches records as in the matrix above, checked on every view, list, edit, delete and download. | C, N (enforced on every action) |
| BR-ACC-002 | Everyone can open, comment on and sign records about themselves, whatever their access type. | C |
| BR-ACC-003 | Records about an OM, BPM or Senior Team Lead are visible only to higher ranks, Admin and HR. | C |
| BR-ACC-004 | Nobody can create a record about themselves. | C |
| BR-ACC-005 | A record outside the caller's scope answers 404, exactly as a missing one (ADR 0006). | N |
| BR-ACC-006 | Admin may create records about anyone, including OMs. | D3 (assumed yes) |

### Signature lifecycle [4, 5]

| ID | Rule | Label |
| --- | --- | --- |
| BR-SIG-001 | The supervisor fills in and signs, and the record is **Pending**. The employee comments and signs, and the record is **Completed** and locked. | C |
| BR-SIG-002 | Edit: Admin/OM/BPM may edit any record and DL/STL/TL their own, only until the employee signs. Delete: Admin/OM/BPM any, even signed; DL/STL/TL their own, unsigned only. | C (delete rule N for PIP and OVR) |
| BR-SIG-003 | Each person keeps at most 3 active saved signatures. | C |
| BR-SIG-004 | Every delete asks for confirmation first. | C |
| BR-SIG-005 | Pending / Completed is stored on the record, not derived. | N |
| BR-SIG-006 | No record is signed twice by the same role (one signature per role, DB-enforced). | N |
| BR-SIG-007 | Deleted records are kept as history (`IsDeleted = 1`, ADR 0002), never erased. | N |
| BR-SIG-008 | Scores, names and attendance captured at submit are frozen when the employee signs; a re-upload never changes a signed record. | N |
| BR-SIG-009 | Settings, not code: checklist items, signers, templates and metric sources live in settings, and empty settings behave as today. | N |

## 1. Scorecard [7, 8]

| ID | Rule | Label |
| --- | --- | --- |
| BR-SCR-001 | Required: department, employee, evaluation date, period (presets This month / Last month / Last 3 months), supervisor comments and signature. | C |
| BR-SCR-002 | The Summary Report lists absences, lates and undertime for the period, from `vw_staffings` (Tag ABSENT/LATE/UNDERTIME; shift date within the period at both ends; a LATE under 1 minute is dropped). | C |
| BR-SCR-003 | SFR3 metric cards show only for departments in the SFR3-metrics setting; with nothing set, only department 19. | C, N (setting) |
| BR-SCR-004 | The employee adds comments/commitments and signs; the signed PDF is emailed. | C |
| BR-SCR-005 | The Summary Report is saved at submit and frozen when the employee signs. | N |
| BR-SCR-006 | No scored criteria (lean scorecard). | C |

## 2. Performance Evaluation [9–14]

| ID | Rule | Label |
| --- | --- | --- |
| BR-PEV-001 | Template: Skills and Knowledge 30%, Quantity and Quality of Work 35%, Approach to Work 35%; each criterion is scored 0–5. | C |
| BR-PEV-002 | Section rating = average criterion score × section weight; overall = the sum of the section ratings. | C |
| BR-PEV-003 | Scores keep 3 decimals; a score exactly on a band boundary gets the higher band. | C |
| BR-PEV-004 | Bands: Outstanding ≥ 4.90 · Exceeds ≥ 4.00 · Meets ≥ 3.00 · Needs Improvement/Marginal ≥ 2.00 · Unsatisfactory below 2.00. | C |
| BR-PEV-005 | The employee's acknowledgement is signature-only and submits automatically. | C |
| BR-PEV-006 | Strengths and Areas for Improvement are required; Additional Remarks is optional. | C |
| BR-PEV-007 | After the employee signs, the PDF is emailed to the evaluator and the employee. | C |
| BR-PEV-008 | Section weights and the rating label are saved with each evaluation, so template edits never change a past result. | N |
| BR-PEV-009 | Each department can have its own template (`pev.DepartmentTemplateMap`); unmapped departments use the current one. | N |
| BR-PEV-010 | The Summary Report (incl. SFR3 cards, as BR-SCR-003) is frozen when the employee signs. | N |
| BR-PEV-011 | HR view-only: authorized HR emails see the PEV dashboard (SFR3 records only), read-only details and download. They cannot edit, send or delete, other departments show "Not available", there are no other modules, and a blue "HR view-only" bar shows. | N, D2 D5 D6 |

## 3. Coaching [15, 16]

| ID | Rule | Label |
| --- | --- | --- |
| BR-CCH-001 | Four checklists: Follow Through, OPS Performance, OPS House Rules Violation, OPS PIP. | C |
| BR-CCH-002 | Ticking "Others" requires an explanation. | C |
| BR-CCH-003 | Supporting documents are PDF only; the coaching date is the date it is saved (server date). | C |
| BR-CCH-004 | The log locks once the employee responds and signs. | C |
| BR-CCH-005 | Checklist items are managed in settings; a retired item is hidden on new logs and kept on old ones. | N |
| BR-CCH-006 | Campaign/Department is saved on each log. | N |
| BR-CCH-007 | A signed log cannot be deleted by its creator; only Admin, OM and BPM can delete it. | N |

## 4. PIP [17, 18]

| ID | Rule | Label |
| --- | --- | --- |
| BR-PIP-001 | Review length is calculated in weeks from the PIP period and keeps decimals (1.5 stays 1.5). | C, N (decimals) |
| BR-PIP-002 | A new PIP starts with 4 performance issues; issues can be added or removed. | C |
| BR-PIP-003 | Each weekly check-in needs a note for every one of the six review objectives and the manager's signature. | C |
| BR-PIP-004 | Completed = the employee signed the PIP **and** every live check-in. | C |
| BR-PIP-005 | Check-ins are added by Admin, OM, BPM or the PIP's creator, even after the PIP is signed; each check-in locks when the employee signs it. | C |
| BR-PIP-006 | Each check-in stores separate employee and manager signatures. | N |
| BR-PIP-007 | Department is saved on each PIP. | N |
| BR-PIP-008 | Delete follows the role table (before: anyone could delete). | N |

## 5. Ops Violation Report [19, 20]

| ID | Rule | Label |
| --- | --- | --- |
| BR-OVR-001 | Violation → Offense level → Policy violation → Sanction: each choice narrows the next. With no mapping, the sanction list falls back to all sanctions. | C |
| BR-OVR-002 | Up to 2 team leads; the employee's position fills in automatically. | C |
| BR-OVR-003 | Four write-ups are required; the supervisor signature is optional. | C |
| BR-OVR-004 | Completed = the employee **and** the supervisor have both signed; one signature per role. | N |
| BR-OVR-005 | Violation, offense and sanction names are saved on the report. | N |
| BR-OVR-006 | Violation types, offense levels, offense items and sanctions are maintained by Admin only (`ovrsettings.*`). | N |
| BR-OVR-007 | Delete follows the role table. | N |
| BR-OVR-008 | The live sanction list and the violation × level → sanction map come from data; the stand-in is the OPS General Standards of Conduct. | D26 |

## 6. Policies and File Manager [21, 22]

| Access type | View | Publish | Edit, sign | Delete |
| --- | --- | --- | --- | --- |
| Admin | All documents + File Manager | Yes | Yes | Yes |
| OM, BPM, HR Personnel | All documents | Yes | Yes | Yes |
| Department Lead | Own department | Yes | Yes | Yes |
| STL, TL, Agent | Documents assigned to them | No | No | No |

| ID | Rule | Label |
| --- | --- | --- |
| BR-POL-001 | Access as in the table above; everyone signs the documents assigned to them. | C |
| BR-POL-002 | A policy is assigned at exactly one level: department, business unit or specific employees. | C |
| BR-POL-003 | Policy uploads are Word files. | C |
| BR-POL-004 | Status per employee is Acknowledged or Pending; employees can be added later. | C |
| BR-POL-005 | One acknowledgment per employee per document (DB-enforced). | N |
| BR-POL-006 | Signer roles (e.g. HR Manager) are maintained in settings; each document names its required signers. | N |
| BR-FMG-001 | File Manager is Admin only. | C |
| BR-FMG-002 | File Manager uploads are PDFs; folder tree, New Folder, Rename, Move, Delete. | C |
| BR-FMG-003 | Deleted files go to Trash and can be restored; purging removes the disk file later. | N |
| BR-FMG-004 | Web-page and script files (html, js, css, svg) never open inline; types come from `fmg.AllowedFileTypes`. | N |

## 7. SFR3 Analytics [23, 24]

| ID | Rule | Label |
| --- | --- | --- |
| BR-SFR3-001 | Admin, OM and BPM view the dashboard and import; everyone else sees SFR3 data only inside records they can view. | C |
| BR-SFR3-002 | Health bands: Green ≥ 80, Yellow 60–79, Red below 60, Grey = no score. | C |
| BR-SFR3-003 | At-risk watchlist: Red now, 2 or more Red periods in a row, or a drop of 10 points or more. | C |
| BR-SFR3-004 | Each imported name is matched to the active `app.EmployeeRosters.EmployeeSystemName`; unmatched rows are kept and can be linked later. | C, N |
| BR-SFR3-005 | Re-uploading sets `IsCurrent = 0` on the matching current row and inserts the new row, in one transaction; summaries read `IsCurrent = 1`. | N |
| BR-SFR3-006 | Rows that fail to import are listed in the import batch for review. | N |
| BR-SFR3-007 | Imported rows are never edited or deleted by hand; to correct one, re-import it. | C |

## 8. Trainee Attendance (EVR) [25, 26]

| Access type | View | Create | Edit | Cancel |
| --- | --- | --- | --- | --- |
| Admin | Everything | Yes | Yes, incl. rules | Yes |
| OM, BPM | Tracker, EVRs, rosters | Enrol, raise EVRs | Approve, issue, rosters | Yes |
| DL, STL, TL | Tracker, team EVRs | Notes | Sign as head | Team EVRs |
| HR Personnel | View only | No | No | No |
| Agent (trainee) | Own EVRs | No | No | No |

| ID | Rule | Label |
| --- | --- | --- |
| BR-EVR-001 | Access as in the table above. | C |
| BR-EVR-002 | EVR states: Draft → Ready → Approved → Issued → Signed. An EVR can be cancelled at any step; Approved or Issued can go back to Draft. | C |
| BR-EVR-003 | A new EVR is drafted only when a trainee reaches a higher level; further occurrences in the same level are logged only. | C |
| BR-EVR-004 | Approval needs a signature and assigns a permanent EVR number. | C |
| BR-EVR-005 | Level 4 sends an alert to the configured HR recipients. | C |
| BR-EVR-006 | A campaign can have its own rule set (`evr.DepartmentRuleSetMap`); others use the global set. | N |
| BR-EVR-007 | Rosters are the shared `app.RosterTeams` / `app.EmployeeRosters`. | N |
| BR-EVR-008 | EVRs are cancelled, never deleted. | C |

## 9. System Settings [27]

| ID | Rule | Label |
| --- | --- | --- |
| BR-SYS-001 | SFR3 Employee Details: view, add and delete the employee ↔ SFR3 system-name links (Admin; OM and BPM pending decision 4). | C, D4 |
| BR-SYS-002 | HR Access: maintain the authorized HR emails, scope (SFR3 PEV) and level (view-only); Admin. | N, D2 D6 |
| BR-SYS-003 | Evaluation Notifications: on/off, HR recipient, Cc, Applies to, attach PDF, include link, test email, recent log; Admin. | N, D7–D9 |
| BR-SYS-004 | Evaluation Reminders: on/off, deadlines, schedule, weekly overdue day and time, recipients preview; Admin (managers pending decision 4). | N, D4 D10–D15 |

## 10. Notifications [13, 14]

| ID | Rule | Label |
| --- | --- | --- |
| BR-NTF-001 | When an SFR3 evaluation becomes Completed (the employee signs), HR recipients (+ Cc) are emailed the PDF and a "View evaluation in Coretrack" link, if notifications are on. | N, D7 D8 D9 |
| BR-NTF-002 | The evaluation's Signatures panel shows "Emailed to HR · PDF attached"; every send is logged. | N |
| BR-NTF-003 | Quarter deadlines: Q1 Apr 1, Q2 Jul 1, Q3 Oct 1, Q4 Jan 1 (kept despite the holiday). | N, D10 D15 |
| BR-NTF-004 | Reminders go 7, 3 and 1 days before, on the deadline, then weekly while overdue, until the required evaluations are done. | N, D11 D13 |
| BR-NTF-005 | Recipients are SFR3 leads and managers with direct reports (Team Roster); each email lists their direct reports with pending evaluations. | N, D12 D14 |

## 11. Announcements and Change Log [28, 29; prototype v33–v34]

| ID | Rule | Label |
| --- | --- | --- |
| BR-ANN-001 | Only Admin opens Announcements and the Change Log; others see Dashboard cards; HR view-only users see neither. | N, D16 D19 |
| BR-ANN-002 | One Change Log entry per deployment: date and time (PHT), environment, release name, deployed by; changes grouped as New features, New modules, Enhancements and changes, Bug fixes. | N, D17 |
| BR-ANN-003 | Each release or announcement shows on the Dashboard for its period (14 days by default); the period can be edited or ended early. | N |
| BR-ANN-004 | Opening the details or clicking "Got it" records the view; admins see "Viewed by X of Y", with who and when. | N, D18 |
| BR-ANN-005 | Employees see a "What's new" card or carousel that never redirects. It collapses to "You've seen the latest update" once viewed and disappears after the end date. | N |
| BR-ANN-006 | Announcements have audience (Everyone / Departments / Business Units / Employees), category, priority, pin, cover, attachments, schedule, optional required acknowledgement and drafts. | N |

## 12. Executive view [34]

| ID | Rule | Label |
| --- | --- | --- |
| BR-EXE-001 | Records opened from the Executive view open in the Portal view, under the same scope rules. | N |
| BR-EXE-002 | KPI sources, weighting, the "pending sign-off" definition, access and Repository/Wiki scope are set by decisions 21–25 before their pages are built. | D21–D25 |
