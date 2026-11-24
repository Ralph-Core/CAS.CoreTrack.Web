/* =============================================================================
   CORETRACK - APP MENUS AND RBAC GRANTS (SEED)
   -----------------------------------------------------------------------------
   Database   : [cas.coretrack]
   Schema     : app
   Prepared   : 2026-11-20   (Plan 00, Task 5)
   Basis      : App_Schema.sql (tables, 8 access types, 61 permission codes) +
                business-rules-reference.md (BRR) section 0 role matrix, 6, 7, 8, 9 +
                prototype-reference.md section 1 (sidebar) + build design sections 8, 11 (D2), 12.

   What this script writes (and only this):
     app.SystemMenus             27 rows: 5 section rows, the module rows, the 8 Trainee Attendance pages, Scorecard My Records
     app.UserAccessTypeMenus     132 grants (access type x menu)
     app.UserAccessTypePermissions   287 grants (access type x permission code)
   It never creates tables, never touches app.Permissions or app.UserAccessTypes, and never
   deletes. Run App_Schema.sql first (and, if the migration is used, 01_App_Migration.sql -
   see the run-order note below).

   How to run (Ralph)
     1  Set @SystemUserId below (the user id stamped as CreatedBy on every inserted row).
     2  sqlcmd -S <server> -d "cas.coretrack" -I -b -i App_Menus_And_Grants.sql
        (-I = QUOTED_IDENTIFIER ON; the script also sets it. -b = stop with an error code when a
        statement fails; without it sqlcmd carries on to the next batch. In SSMS use SQLCMD mode and
        put ":on error exit" first.)
     3  Run it a SECOND time on the scratch copy. Every "changed" counter in the report must be 0.
        Everything after the SECOND GO (the DECLARE of @SystemUserId, through the DRIFT REPORT) is ONE
        batch, so the variable and the #temp tables reach every step. The QUICK CHECK is a separate batch.

   Run order : schemas -> align -> 01_App_Migration -> THIS SCRIPT (AFTER 01) -> migrations 02+.
               01_App_Migration requires app.UserAccessTypes / app.Permissions to be EMPTY, and its
               RESET block deletes them; this script's grants point at those rows, so run this one
               AFTER migration 01 (it joins by CODE, so the migrated ids do not matter).

   Keys (never ids)
     - Access type  : AccessTypeCode   (ADMIN, OPERATIONS_MANAGER, ...)
     - Permission   : PermissionCode   ('coaching.view', ...)
     - Menu         : MenuPath. app.SystemMenus has no unique key and no stable-name column, and the
                      path is what the client routes on, so it is the key. Section (parent) rows use
                      a non-route path starting '#' ('#performance'); the client must render a row
                      with IsParent = 1 as a section header, not a link (flagged for Task 7).
                      If a module plan later changes a route, change it HERE in the #Menus row AND
                      accept that the old row stays behind: the drift report lists it for Ralph.

   Routes (menu -> client route; the module plans adopt these)
   /                                         Dashboard
   /scorecards                               Scorecard
   /scorecards/my-records                    My Records (every access type, HR included)
   /performance-evaluations                  Performance Evaluation
   /coaching                                 Coaching
   /pips                                     PIP
   /violation-reports                        Violation Reports
   /policies                                 Policies
   /file-manager                             File Manager
   /sfr3-analytics                           SFR3 Analytic Dashboard
   /trainee-attendance                       Trainee Attendance
   /trainee-attendance/tracker               Attendance Tracker
   /trainee-attendance/violation-reports     Violation Reports
   /trainee-attendance/certification-summary Certification Summary
   /trainee-attendance/roster                Roster
   /trainee-attendance/team-roster           Team Roster
   /trainee-attendance/team-violation-reports Team Violation Reports
   /trainee-attendance/my-evrs               My EVRs
   /trainee-attendance/rule-settings         Rule Settings
   /announcements                            Announcements
   /system-settings                          System Settings
   /system-configuration                     System Configuration

   Behaviour on re-run (why the second run changes 0 rows)
     - Menus   : a row is inserted only if no row has that MenuPath. For rows that exist, name,
                 icon, order, parent and the two flags are UPDATEd only when they differ from this
                 file (NULL-safe EXCEPT test). IsActive is never touched, so a menu that was hidden
                 stays hidden. This file is the source of truth for the menu SHAPE; an edit made in
                 System Configuration to name/icon/order is put back on the next run (decision:
                 keep the sidebar the same in every environment).
     - Grants  : a grant is inserted only if NO row exists for (type, menu) / (type, permission),
                 whatever its IsActive. A grant that was deactivated by hand stays deactivated; a
                 re-run never widens access. Existing grants are never updated.
     - Strict sync is NOT done. Grants (or menus) in the database that are not listed here are
                 not removed or deactivated; they are printed by the DRIFT REPORT so Ralph sees
                 them. Reason: a silent revoke on a re-run is the dangerous direction, and
                 access was also set up by hand (migration 01 decision, 2026-11-18). To remove a
                 grant, deactivate it by hand (or in a separate reviewed script).
     - Everything is checked BEFORE anything is written. If a code, access type or path in the
                 tables below does not exist, a child menu is granted without its parent, or a
                 MenuPath appears twice in app.SystemMenus, the script prints the problem list and
                 stops with nothing written. Writes are in one transaction.

   Contradictions between sources (decided here; see the task report)
     - HR Personnel: BRR section 0 (L18), section 6 (L120) and section 8 (L156) give HR view access to
       every module; BR-PEV-011 (L75) and design D2 (L342) limit HR to SFR3 Performance Evaluation,
       read-only. Controller ruling 4: follow D2 until decision 2 is answered. A commented block
       below shows the rows that decision 2 would add.
     - System Settings: design section 12 #4 default gives OM and BPM "SFR3 Employee Details";
       BR-SYS-001 (L174) and the ruling make Administration Admin only. Admin only here.
       systemsettings.* also guards SystemMenusController, UserAccessTypesController and
       UserAccessController (commit 1047736): granting it to OM/BPM would let them grant themselves
       ADMIN. NEVER grant systemsettings.* beyond ADMIN. If decision 4 gives OM/BPM the SFR3 Employee
       Details page, Plan 10 must add a SEPARATE catalog code (e.g. sfr3employee.view / .edit) to
       App_Schema.sql section 6.2 and grant that here.
     - Trainee Attendance, OM and BPM: BRR L154 gives them only "Enrol, raise EVRs" and "Approve,
       issue, rosters". Notes, sign-as-head and team EVRs belong to DL/STL/TL (L155; prototype L173
       puts "Sign as Immediate Head" on Team Violation Reports). So evr.note, evr.team and the Team
       Violation Reports menu are NOT granted to OM/BPM (fail closed; this script never revokes).
       Plan 09 Task 1 (business-analyst) may add them if confirmed.
   ============================================================================= */

/* =============================================================================
   DESIGN NOTES - WHAT THIS SEED IS FOR AND WHAT IT IMPROVES
   -----------------------------------------------------------------------------
   Before : Menus and grants were typed by hand per environment (migration 01 does not copy
            them), and the old system kept one copy of each menu per access type. No file said
            who is meant to see what, so environments drifted and every endpoint answered 403
            until someone granted rows.
   Use    : One reviewed list of (access type, permission) and (access type, menu), joined by
            code and path. Run once per environment, twice to prove it is stable. Each plan's
            permission-seed task adds its rows here (Plan 14 adds the announcement code and menu).
   Improves: Same sidebar and same rights in dev, scratch, UAT and production; a typo in a code
            stops the script instead of silently skipping a grant; the DRIFT REPORT shows hand
            edits; no re-run can widen a grant.
   If not needed yet: Rows for modules not built yet (Trainee Attendance pages, SFR3, File
            Manager, Announcements) are harmless: a menu whose route does not exist is a 404, and
            the permission codes already exist in the catalog.
   ============================================================================= */

USE [cas.coretrack];
GO

-- Required for the filtered unique indexes elsewhere in the schema; kept on for parity.
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

SET NOCOUNT ON;
SET XACT_ABORT ON;

/* =============================================================================
   0. SETTINGS  (Ralph sets this before running)
   ============================================================================= */
-- User id stamped as CreatedBy on inserted rows (UserAccessTypeMenus.CreatedBy is NOT NULL in the
-- hand-made table). Use the id of the person or service account that runs the script.
DECLARE @SystemUserId INT = NULL;   -- <-- RALPH SETS THIS, e.g. 1

IF @SystemUserId IS NULL
    THROW 50000, N'Set @SystemUserId at the top of App_Menus_And_Grants.sql before running it.', 1;

DROP TABLE IF EXISTS #Menus, #MenuGrants, #PermGrants, #Problems;

/* =============================================================================
   1. MENUS  (the sidebar: 5 sections in the prototype's order, then their pages)
   Columns: MenuPath (key), ParentPath, MenuName, MenuIcon, IsParent, IsSubParent, DisplayOrder
   MenuIcon: the client maps only 'tags', 'package', 'settings'; anything else (NULL) falls back
   to the dashboard icon. Real icons arrive with the sidebar work (Task 7).
   IsSubParent = 1 marks a page that itself has children (Trainee Attendance).
   ============================================================================= */
CREATE TABLE #Menus
(
    MenuPath      NVARCHAR(200) COLLATE DATABASE_DEFAULT NOT NULL PRIMARY KEY,
    ParentPath    NVARCHAR(200) COLLATE DATABASE_DEFAULT NULL,
    MenuName      NVARCHAR(100) COLLATE DATABASE_DEFAULT NOT NULL,
    MenuIcon      NVARCHAR(100) COLLATE DATABASE_DEFAULT NULL,
    IsParent      BIT           NOT NULL,
    IsSubParent   BIT           NOT NULL,
    DisplayOrder  INT           NOT NULL
);

INSERT INTO #Menus (MenuPath, ParentPath, MenuName, MenuIcon, IsParent, IsSubParent, DisplayOrder)
VALUES
    (N'#overview', NULL, N'Overview', NULL, 1, 0, 1),
    (N'/', N'#overview', N'Dashboard', NULL, 0, 0, 1),
    (N'#performance', NULL, N'Performance', NULL, 1, 0, 2),
    (N'/scorecards', N'#performance', N'Scorecard', NULL, 0, 0, 1),
    -- Home's module row links here (docs/ADDING-A-MODULE.md, My records page). Parented on the section, not on
    -- /scorecards: HR has no /scorecards grant and a child needs its parent granted (check in section 4).
    (N'/scorecards/my-records', N'#performance', N'My Records', NULL, 0, 0, 5),
    (N'/performance-evaluations', N'#performance', N'Performance Evaluation', NULL, 0, 0, 2),
    (N'/coaching', N'#performance', N'Coaching', NULL, 0, 0, 3),
    (N'/pips', N'#performance', N'PIP', NULL, 0, 0, 4),
    (N'#compliance', NULL, N'Compliance', NULL, 1, 0, 3),
    (N'/violation-reports', N'#compliance', N'Violation Reports', NULL, 0, 0, 1),
    (N'/policies', N'#compliance', N'Policies', NULL, 0, 0, 2),
    (N'/file-manager', N'#compliance', N'File Manager', NULL, 0, 0, 3),
    (N'#analytics-training', NULL, N'Analytics & training', NULL, 1, 0, 4),
    (N'/sfr3-analytics', N'#analytics-training', N'SFR3 Analytic Dashboard', NULL, 0, 0, 1),
    (N'/trainee-attendance', N'#analytics-training', N'Trainee Attendance', NULL, 0, 1, 2),
    (N'/trainee-attendance/tracker', N'/trainee-attendance', N'Attendance Tracker', NULL, 0, 0, 1),
    (N'/trainee-attendance/violation-reports', N'/trainee-attendance', N'Violation Reports', NULL, 0, 0, 2),
    (N'/trainee-attendance/certification-summary', N'/trainee-attendance', N'Certification Summary', NULL, 0, 0, 3),
    (N'/trainee-attendance/roster', N'/trainee-attendance', N'Roster', NULL, 0, 0, 4),
    (N'/trainee-attendance/team-roster', N'/trainee-attendance', N'Team Roster', NULL, 0, 0, 5),
    (N'/trainee-attendance/team-violation-reports', N'/trainee-attendance', N'Team Violation Reports', NULL, 0, 0, 6),
    (N'/trainee-attendance/my-evrs', N'/trainee-attendance', N'My EVRs', NULL, 0, 0, 7),
    (N'/trainee-attendance/rule-settings', N'/trainee-attendance', N'Rule Settings', NULL, 0, 0, 8),
    (N'#administration', NULL, N'Administration', NULL, 1, 0, 5),
    (N'/announcements', N'#administration', N'Announcements', NULL, 0, 0, 1),
    (N'/system-settings', N'#administration', N'System Settings', N'settings', 0, 0, 2),
    (N'/system-configuration', N'#administration', N'System Configuration', N'settings', 0, 0, 3);

/* =============================================================================
   2. MENU GRANTS  (access type code, menu path) - which access type sees which menu
   A child is only granted to a type that also has its parent (checked below).
   Source for each row: the rationale is in the task report; BRR = business-rules-reference.md.
   Administration (Announcements, System Settings, System Configuration) is Admin only.
   ============================================================================= */
CREATE TABLE #MenuGrants
(
    AccessTypeCode  NVARCHAR(50)  COLLATE DATABASE_DEFAULT NOT NULL,
    MenuPath        NVARCHAR(200) COLLATE DATABASE_DEFAULT NOT NULL,
    PRIMARY KEY (AccessTypeCode, MenuPath)
);

INSERT INTO #MenuGrants (AccessTypeCode, MenuPath)
VALUES
    -- ADMIN
    (N'ADMIN', N'#overview'),   -- Overview
    (N'ADMIN', N'/'),   -- Dashboard
    (N'ADMIN', N'#performance'),   -- Performance
    (N'ADMIN', N'/scorecards'),   -- Scorecard
    (N'ADMIN', N'/scorecards/my-records'),   -- My Records
    (N'ADMIN', N'/performance-evaluations'),   -- Performance Evaluation
    (N'ADMIN', N'/coaching'),   -- Coaching
    (N'ADMIN', N'/pips'),   -- PIP
    (N'ADMIN', N'#compliance'),   -- Compliance
    (N'ADMIN', N'/violation-reports'),   -- Violation Reports
    (N'ADMIN', N'/policies'),   -- Policies
    (N'ADMIN', N'/file-manager'),   -- File Manager
    (N'ADMIN', N'#analytics-training'),   -- Analytics & training
    (N'ADMIN', N'/sfr3-analytics'),   -- SFR3 Analytic Dashboard
    (N'ADMIN', N'/trainee-attendance'),   -- Trainee Attendance
    (N'ADMIN', N'/trainee-attendance/tracker'),   -- Attendance Tracker
    (N'ADMIN', N'/trainee-attendance/violation-reports'),   -- Violation Reports
    (N'ADMIN', N'/trainee-attendance/certification-summary'),   -- Certification Summary
    (N'ADMIN', N'/trainee-attendance/roster'),   -- Roster
    (N'ADMIN', N'/trainee-attendance/team-roster'),   -- Team Roster
    (N'ADMIN', N'/trainee-attendance/team-violation-reports'),   -- Team Violation Reports
    (N'ADMIN', N'/trainee-attendance/my-evrs'),   -- My EVRs
    (N'ADMIN', N'/trainee-attendance/rule-settings'),   -- Rule Settings
    (N'ADMIN', N'#administration'),   -- Administration
    (N'ADMIN', N'/announcements'),   -- Announcements
    (N'ADMIN', N'/system-settings'),   -- System Settings
    (N'ADMIN', N'/system-configuration'),   -- System Configuration
    -- OPERATIONS_MANAGER
    (N'OPERATIONS_MANAGER', N'#overview'),   -- Overview
    (N'OPERATIONS_MANAGER', N'/'),   -- Dashboard
    (N'OPERATIONS_MANAGER', N'#performance'),   -- Performance
    (N'OPERATIONS_MANAGER', N'/scorecards'),   -- Scorecard
    (N'OPERATIONS_MANAGER', N'/scorecards/my-records'),   -- My Records
    (N'OPERATIONS_MANAGER', N'/performance-evaluations'),   -- Performance Evaluation
    (N'OPERATIONS_MANAGER', N'/coaching'),   -- Coaching
    (N'OPERATIONS_MANAGER', N'/pips'),   -- PIP
    (N'OPERATIONS_MANAGER', N'#compliance'),   -- Compliance
    (N'OPERATIONS_MANAGER', N'/violation-reports'),   -- Violation Reports
    (N'OPERATIONS_MANAGER', N'/policies'),   -- Policies
    (N'OPERATIONS_MANAGER', N'#analytics-training'),   -- Analytics & training
    (N'OPERATIONS_MANAGER', N'/sfr3-analytics'),   -- SFR3 Analytic Dashboard
    (N'OPERATIONS_MANAGER', N'/trainee-attendance'),   -- Trainee Attendance
    (N'OPERATIONS_MANAGER', N'/trainee-attendance/tracker'),   -- Attendance Tracker
    (N'OPERATIONS_MANAGER', N'/trainee-attendance/violation-reports'),   -- Violation Reports
    (N'OPERATIONS_MANAGER', N'/trainee-attendance/certification-summary'),   -- Certification Summary
    (N'OPERATIONS_MANAGER', N'/trainee-attendance/roster'),   -- Roster
    (N'OPERATIONS_MANAGER', N'/trainee-attendance/team-roster'),   -- Team Roster
    (N'OPERATIONS_MANAGER', N'/trainee-attendance/my-evrs'),   -- My EVRs
    -- BUSINESS_PROCESS_MANAGER
    (N'BUSINESS_PROCESS_MANAGER', N'#overview'),   -- Overview
    (N'BUSINESS_PROCESS_MANAGER', N'/'),   -- Dashboard
    (N'BUSINESS_PROCESS_MANAGER', N'#performance'),   -- Performance
    (N'BUSINESS_PROCESS_MANAGER', N'/scorecards'),   -- Scorecard
    (N'BUSINESS_PROCESS_MANAGER', N'/scorecards/my-records'),   -- My Records
    (N'BUSINESS_PROCESS_MANAGER', N'/performance-evaluations'),   -- Performance Evaluation
    (N'BUSINESS_PROCESS_MANAGER', N'/coaching'),   -- Coaching
    (N'BUSINESS_PROCESS_MANAGER', N'/pips'),   -- PIP
    (N'BUSINESS_PROCESS_MANAGER', N'#compliance'),   -- Compliance
    (N'BUSINESS_PROCESS_MANAGER', N'/violation-reports'),   -- Violation Reports
    (N'BUSINESS_PROCESS_MANAGER', N'/policies'),   -- Policies
    (N'BUSINESS_PROCESS_MANAGER', N'#analytics-training'),   -- Analytics & training
    (N'BUSINESS_PROCESS_MANAGER', N'/sfr3-analytics'),   -- SFR3 Analytic Dashboard
    (N'BUSINESS_PROCESS_MANAGER', N'/trainee-attendance'),   -- Trainee Attendance
    (N'BUSINESS_PROCESS_MANAGER', N'/trainee-attendance/tracker'),   -- Attendance Tracker
    (N'BUSINESS_PROCESS_MANAGER', N'/trainee-attendance/violation-reports'),   -- Violation Reports
    (N'BUSINESS_PROCESS_MANAGER', N'/trainee-attendance/certification-summary'),   -- Certification Summary
    (N'BUSINESS_PROCESS_MANAGER', N'/trainee-attendance/roster'),   -- Roster
    (N'BUSINESS_PROCESS_MANAGER', N'/trainee-attendance/team-roster'),   -- Team Roster
    (N'BUSINESS_PROCESS_MANAGER', N'/trainee-attendance/my-evrs'),   -- My EVRs
    -- HR_PERSONNEL
    (N'HR_PERSONNEL', N'#performance'),   -- Performance
    (N'HR_PERSONNEL', N'/performance-evaluations'),   -- Performance Evaluation
    (N'HR_PERSONNEL', N'/scorecards/my-records'),   -- My Records (own scorecards only, BR-ACC-002)
    -- DEPARTMENT_LEAD
    (N'DEPARTMENT_LEAD', N'#overview'),   -- Overview
    (N'DEPARTMENT_LEAD', N'/'),   -- Dashboard
    (N'DEPARTMENT_LEAD', N'#performance'),   -- Performance
    (N'DEPARTMENT_LEAD', N'/scorecards'),   -- Scorecard
    (N'DEPARTMENT_LEAD', N'/scorecards/my-records'),   -- My Records
    (N'DEPARTMENT_LEAD', N'/performance-evaluations'),   -- Performance Evaluation
    (N'DEPARTMENT_LEAD', N'/coaching'),   -- Coaching
    (N'DEPARTMENT_LEAD', N'/pips'),   -- PIP
    (N'DEPARTMENT_LEAD', N'#compliance'),   -- Compliance
    (N'DEPARTMENT_LEAD', N'/violation-reports'),   -- Violation Reports
    (N'DEPARTMENT_LEAD', N'/policies'),   -- Policies
    (N'DEPARTMENT_LEAD', N'#analytics-training'),   -- Analytics & training
    (N'DEPARTMENT_LEAD', N'/trainee-attendance'),   -- Trainee Attendance
    (N'DEPARTMENT_LEAD', N'/trainee-attendance/tracker'),   -- Attendance Tracker
    (N'DEPARTMENT_LEAD', N'/trainee-attendance/team-violation-reports'),   -- Team Violation Reports
    (N'DEPARTMENT_LEAD', N'/trainee-attendance/my-evrs'),   -- My EVRs
    -- SENIOR_TEAM_LEAD
    (N'SENIOR_TEAM_LEAD', N'#overview'),   -- Overview
    (N'SENIOR_TEAM_LEAD', N'/'),   -- Dashboard
    (N'SENIOR_TEAM_LEAD', N'#performance'),   -- Performance
    (N'SENIOR_TEAM_LEAD', N'/scorecards'),   -- Scorecard
    (N'SENIOR_TEAM_LEAD', N'/scorecards/my-records'),   -- My Records
    (N'SENIOR_TEAM_LEAD', N'/performance-evaluations'),   -- Performance Evaluation
    (N'SENIOR_TEAM_LEAD', N'/coaching'),   -- Coaching
    (N'SENIOR_TEAM_LEAD', N'/pips'),   -- PIP
    (N'SENIOR_TEAM_LEAD', N'#compliance'),   -- Compliance
    (N'SENIOR_TEAM_LEAD', N'/violation-reports'),   -- Violation Reports
    (N'SENIOR_TEAM_LEAD', N'/policies'),   -- Policies
    (N'SENIOR_TEAM_LEAD', N'#analytics-training'),   -- Analytics & training
    (N'SENIOR_TEAM_LEAD', N'/trainee-attendance'),   -- Trainee Attendance
    (N'SENIOR_TEAM_LEAD', N'/trainee-attendance/tracker'),   -- Attendance Tracker
    (N'SENIOR_TEAM_LEAD', N'/trainee-attendance/team-violation-reports'),   -- Team Violation Reports
    (N'SENIOR_TEAM_LEAD', N'/trainee-attendance/my-evrs'),   -- My EVRs
    -- TEAM_LEAD
    (N'TEAM_LEAD', N'#overview'),   -- Overview
    (N'TEAM_LEAD', N'/'),   -- Dashboard
    (N'TEAM_LEAD', N'#performance'),   -- Performance
    (N'TEAM_LEAD', N'/scorecards'),   -- Scorecard
    (N'TEAM_LEAD', N'/scorecards/my-records'),   -- My Records
    (N'TEAM_LEAD', N'/performance-evaluations'),   -- Performance Evaluation
    (N'TEAM_LEAD', N'/coaching'),   -- Coaching
    (N'TEAM_LEAD', N'/pips'),   -- PIP
    (N'TEAM_LEAD', N'#compliance'),   -- Compliance
    (N'TEAM_LEAD', N'/violation-reports'),   -- Violation Reports
    (N'TEAM_LEAD', N'/policies'),   -- Policies
    (N'TEAM_LEAD', N'#analytics-training'),   -- Analytics & training
    (N'TEAM_LEAD', N'/trainee-attendance'),   -- Trainee Attendance
    (N'TEAM_LEAD', N'/trainee-attendance/tracker'),   -- Attendance Tracker
    (N'TEAM_LEAD', N'/trainee-attendance/team-violation-reports'),   -- Team Violation Reports
    (N'TEAM_LEAD', N'/trainee-attendance/my-evrs'),   -- My EVRs
    -- AGENT
    (N'AGENT', N'#overview'),   -- Overview
    (N'AGENT', N'/'),   -- Dashboard
    (N'AGENT', N'#performance'),   -- Performance
    (N'AGENT', N'/scorecards'),   -- Scorecard
    (N'AGENT', N'/scorecards/my-records'),   -- My Records
    (N'AGENT', N'/performance-evaluations'),   -- Performance Evaluation
    (N'AGENT', N'/coaching'),   -- Coaching
    (N'AGENT', N'/pips'),   -- PIP
    (N'AGENT', N'#compliance'),   -- Compliance
    (N'AGENT', N'/violation-reports'),   -- Violation Reports
    (N'AGENT', N'/policies'),   -- Policies
    (N'AGENT', N'#analytics-training'),   -- Analytics & training
    (N'AGENT', N'/trainee-attendance'),   -- Trainee Attendance
    (N'AGENT', N'/trainee-attendance/my-evrs');   -- My EVRs

/* =============================================================================
   3. PERMISSION GRANTS  (access type code, permission code) - ONE table
   Joined to app.UserAccessTypes / app.Permissions by code, never by id.
   Per-record scope (own / team / department, own-until-signed) is NOT a permission: it is the
   record-scope service (ADR 0006). A permission only opens the door.
   Not granted to anyone (and why): none - every one of the 61 codes has at least one holder.
   Codes that do not exist and are NOT invented: announcement.* (Plan 14), executive.view (Plan 13).

   OM / BPM do NOT hold evr.note or evr.team (BRR L154 vs L155; see the header). Plan 09 Task 1 may add
       ('OPERATIONS_MANAGER', 'evr.note'), ('OPERATIONS_MANAGER', 'evr.team'),
       ('BUSINESS_PROCESS_MANAGER', 'evr.note'), ('BUSINESS_PROCESS_MANAGER', 'evr.team')
   and the menu rows ('OPERATIONS_MANAGER' / 'BUSINESS_PROCESS_MANAGER', '/trainee-attendance/team-violation-reports')
   if the business analyst confirms them.

   HR_PERSONNEL has only performanceevaluation.view (decision D2). If decision 2 widens HR to
   "all records, view only" (BRR L18, L120, L156), add these rows and the matching menu rows:
       ('HR_PERSONNEL', 'scorecard.view'), ('HR_PERSONNEL', 'coaching.view'), ('HR_PERSONNEL', 'pip.view'),
       ('HR_PERSONNEL', 'ovr.view'), ('HR_PERSONNEL', 'evr.view'), ('HR_PERSONNEL', 'global.view'),
       ('HR_PERSONNEL', 'policy.view'), ('HR_PERSONNEL', 'policy.create'), ('HR_PERSONNEL', 'policy.edit'),
       ('HR_PERSONNEL', 'policy.sign'), ('HR_PERSONNEL', 'policy.delete')    -- BRR L120 (section 6)
   ============================================================================= */
CREATE TABLE #PermGrants
(
    AccessTypeCode  NVARCHAR(50)  COLLATE DATABASE_DEFAULT NOT NULL,
    PermissionCode  NVARCHAR(100) COLLATE DATABASE_DEFAULT NOT NULL,
    PRIMARY KEY (AccessTypeCode, PermissionCode)
);

INSERT INTO #PermGrants (AccessTypeCode, PermissionCode)
VALUES
    -- ADMIN
    (N'ADMIN', N'coaching.acknowledge'),
    (N'ADMIN', N'coaching.create'),
    (N'ADMIN', N'coaching.delete'),
    (N'ADMIN', N'coaching.edit'),
    (N'ADMIN', N'coaching.view'),
    (N'ADMIN', N'evr.acknowledge'),
    (N'ADMIN', N'evr.approve'),
    (N'ADMIN', N'evr.detect'),
    (N'ADMIN', N'evr.edit'),
    (N'ADMIN', N'evr.enrol'),
    (N'ADMIN', N'evr.note'),
    (N'ADMIN', N'evr.roster'),
    (N'ADMIN', N'evr.settings'),
    (N'ADMIN', N'evr.team'),
    (N'ADMIN', N'evr.view'),
    (N'ADMIN', N'filemanager.create'),
    (N'ADMIN', N'filemanager.delete'),
    (N'ADMIN', N'filemanager.edit'),
    (N'ADMIN', N'filemanager.view'),
    (N'ADMIN', N'global.view'),
    (N'ADMIN', N'ovr.acknowledge'),
    (N'ADMIN', N'ovr.create'),
    (N'ADMIN', N'ovr.delete'),
    (N'ADMIN', N'ovr.edit'),
    (N'ADMIN', N'ovr.view'),
    (N'ADMIN', N'ovrsettings.create'),
    (N'ADMIN', N'ovrsettings.delete'),
    (N'ADMIN', N'ovrsettings.edit'),
    (N'ADMIN', N'ovrsettings.view'),
    (N'ADMIN', N'performanceevaluation.acknowledge'),
    (N'ADMIN', N'performanceevaluation.create'),
    (N'ADMIN', N'performanceevaluation.delete'),
    (N'ADMIN', N'performanceevaluation.edit'),
    (N'ADMIN', N'performanceevaluation.email'),
    (N'ADMIN', N'performanceevaluation.view'),
    (N'ADMIN', N'pip.acknowledge'),
    (N'ADMIN', N'pip.create'),
    (N'ADMIN', N'pip.delete'),
    (N'ADMIN', N'pip.edit'),
    (N'ADMIN', N'pip.view'),
    (N'ADMIN', N'policy.acknowledge'),
    (N'ADMIN', N'policy.create'),
    (N'ADMIN', N'policy.delete'),
    (N'ADMIN', N'policy.edit'),
    (N'ADMIN', N'policy.sign'),
    (N'ADMIN', N'policy.view'),
    (N'ADMIN', N'savedsignature.create'),
    (N'ADMIN', N'savedsignature.delete'),
    (N'ADMIN', N'savedsignature.view'),
    (N'ADMIN', N'scorecard.acknowledge'),
    (N'ADMIN', N'scorecard.create'),
    (N'ADMIN', N'scorecard.delete'),
    (N'ADMIN', N'scorecard.edit'),
    (N'ADMIN', N'scorecard.email'),
    (N'ADMIN', N'scorecard.view'),
    (N'ADMIN', N'sfr3.create'),
    (N'ADMIN', N'sfr3.view'),
    (N'ADMIN', N'systemsettings.create'),
    (N'ADMIN', N'systemsettings.delete'),
    (N'ADMIN', N'systemsettings.edit'),
    (N'ADMIN', N'systemsettings.view'),
    -- OPERATIONS_MANAGER
    (N'OPERATIONS_MANAGER', N'coaching.acknowledge'),
    (N'OPERATIONS_MANAGER', N'coaching.create'),
    (N'OPERATIONS_MANAGER', N'coaching.delete'),
    (N'OPERATIONS_MANAGER', N'coaching.edit'),
    (N'OPERATIONS_MANAGER', N'coaching.view'),
    (N'OPERATIONS_MANAGER', N'evr.acknowledge'),
    (N'OPERATIONS_MANAGER', N'evr.approve'),
    (N'OPERATIONS_MANAGER', N'evr.detect'),
    (N'OPERATIONS_MANAGER', N'evr.edit'),
    (N'OPERATIONS_MANAGER', N'evr.enrol'),
    (N'OPERATIONS_MANAGER', N'evr.roster'),
    (N'OPERATIONS_MANAGER', N'evr.view'),
    (N'OPERATIONS_MANAGER', N'global.view'),
    (N'OPERATIONS_MANAGER', N'ovr.acknowledge'),
    (N'OPERATIONS_MANAGER', N'ovr.create'),
    (N'OPERATIONS_MANAGER', N'ovr.delete'),
    (N'OPERATIONS_MANAGER', N'ovr.edit'),
    (N'OPERATIONS_MANAGER', N'ovr.view'),
    (N'OPERATIONS_MANAGER', N'performanceevaluation.acknowledge'),
    (N'OPERATIONS_MANAGER', N'performanceevaluation.create'),
    (N'OPERATIONS_MANAGER', N'performanceevaluation.delete'),
    (N'OPERATIONS_MANAGER', N'performanceevaluation.edit'),
    (N'OPERATIONS_MANAGER', N'performanceevaluation.email'),
    (N'OPERATIONS_MANAGER', N'performanceevaluation.view'),
    (N'OPERATIONS_MANAGER', N'pip.acknowledge'),
    (N'OPERATIONS_MANAGER', N'pip.create'),
    (N'OPERATIONS_MANAGER', N'pip.delete'),
    (N'OPERATIONS_MANAGER', N'pip.edit'),
    (N'OPERATIONS_MANAGER', N'pip.view'),
    (N'OPERATIONS_MANAGER', N'policy.acknowledge'),
    (N'OPERATIONS_MANAGER', N'policy.create'),
    (N'OPERATIONS_MANAGER', N'policy.delete'),
    (N'OPERATIONS_MANAGER', N'policy.edit'),
    (N'OPERATIONS_MANAGER', N'policy.sign'),
    (N'OPERATIONS_MANAGER', N'policy.view'),
    (N'OPERATIONS_MANAGER', N'savedsignature.create'),
    (N'OPERATIONS_MANAGER', N'savedsignature.delete'),
    (N'OPERATIONS_MANAGER', N'savedsignature.view'),
    (N'OPERATIONS_MANAGER', N'scorecard.acknowledge'),
    (N'OPERATIONS_MANAGER', N'scorecard.create'),
    (N'OPERATIONS_MANAGER', N'scorecard.delete'),
    (N'OPERATIONS_MANAGER', N'scorecard.edit'),
    (N'OPERATIONS_MANAGER', N'scorecard.email'),
    (N'OPERATIONS_MANAGER', N'scorecard.view'),
    (N'OPERATIONS_MANAGER', N'sfr3.create'),
    (N'OPERATIONS_MANAGER', N'sfr3.view'),
    -- BUSINESS_PROCESS_MANAGER
    (N'BUSINESS_PROCESS_MANAGER', N'coaching.acknowledge'),
    (N'BUSINESS_PROCESS_MANAGER', N'coaching.create'),
    (N'BUSINESS_PROCESS_MANAGER', N'coaching.delete'),
    (N'BUSINESS_PROCESS_MANAGER', N'coaching.edit'),
    (N'BUSINESS_PROCESS_MANAGER', N'coaching.view'),
    (N'BUSINESS_PROCESS_MANAGER', N'evr.acknowledge'),
    (N'BUSINESS_PROCESS_MANAGER', N'evr.approve'),
    (N'BUSINESS_PROCESS_MANAGER', N'evr.detect'),
    (N'BUSINESS_PROCESS_MANAGER', N'evr.edit'),
    (N'BUSINESS_PROCESS_MANAGER', N'evr.enrol'),
    (N'BUSINESS_PROCESS_MANAGER', N'evr.roster'),
    (N'BUSINESS_PROCESS_MANAGER', N'evr.view'),
    (N'BUSINESS_PROCESS_MANAGER', N'global.view'),
    (N'BUSINESS_PROCESS_MANAGER', N'ovr.acknowledge'),
    (N'BUSINESS_PROCESS_MANAGER', N'ovr.create'),
    (N'BUSINESS_PROCESS_MANAGER', N'ovr.delete'),
    (N'BUSINESS_PROCESS_MANAGER', N'ovr.edit'),
    (N'BUSINESS_PROCESS_MANAGER', N'ovr.view'),
    (N'BUSINESS_PROCESS_MANAGER', N'performanceevaluation.acknowledge'),
    (N'BUSINESS_PROCESS_MANAGER', N'performanceevaluation.create'),
    (N'BUSINESS_PROCESS_MANAGER', N'performanceevaluation.delete'),
    (N'BUSINESS_PROCESS_MANAGER', N'performanceevaluation.edit'),
    (N'BUSINESS_PROCESS_MANAGER', N'performanceevaluation.email'),
    (N'BUSINESS_PROCESS_MANAGER', N'performanceevaluation.view'),
    (N'BUSINESS_PROCESS_MANAGER', N'pip.acknowledge'),
    (N'BUSINESS_PROCESS_MANAGER', N'pip.create'),
    (N'BUSINESS_PROCESS_MANAGER', N'pip.delete'),
    (N'BUSINESS_PROCESS_MANAGER', N'pip.edit'),
    (N'BUSINESS_PROCESS_MANAGER', N'pip.view'),
    (N'BUSINESS_PROCESS_MANAGER', N'policy.acknowledge'),
    (N'BUSINESS_PROCESS_MANAGER', N'policy.create'),
    (N'BUSINESS_PROCESS_MANAGER', N'policy.delete'),
    (N'BUSINESS_PROCESS_MANAGER', N'policy.edit'),
    (N'BUSINESS_PROCESS_MANAGER', N'policy.sign'),
    (N'BUSINESS_PROCESS_MANAGER', N'policy.view'),
    (N'BUSINESS_PROCESS_MANAGER', N'savedsignature.create'),
    (N'BUSINESS_PROCESS_MANAGER', N'savedsignature.delete'),
    (N'BUSINESS_PROCESS_MANAGER', N'savedsignature.view'),
    (N'BUSINESS_PROCESS_MANAGER', N'scorecard.acknowledge'),
    (N'BUSINESS_PROCESS_MANAGER', N'scorecard.create'),
    (N'BUSINESS_PROCESS_MANAGER', N'scorecard.delete'),
    (N'BUSINESS_PROCESS_MANAGER', N'scorecard.edit'),
    (N'BUSINESS_PROCESS_MANAGER', N'scorecard.email'),
    (N'BUSINESS_PROCESS_MANAGER', N'scorecard.view'),
    (N'BUSINESS_PROCESS_MANAGER', N'sfr3.create'),
    (N'BUSINESS_PROCESS_MANAGER', N'sfr3.view'),
    -- HR_PERSONNEL
    (N'HR_PERSONNEL', N'performanceevaluation.view'),
    -- DEPARTMENT_LEAD
    (N'DEPARTMENT_LEAD', N'coaching.acknowledge'),
    (N'DEPARTMENT_LEAD', N'coaching.create'),
    (N'DEPARTMENT_LEAD', N'coaching.delete'),
    (N'DEPARTMENT_LEAD', N'coaching.edit'),
    (N'DEPARTMENT_LEAD', N'coaching.view'),
    (N'DEPARTMENT_LEAD', N'evr.acknowledge'),
    (N'DEPARTMENT_LEAD', N'evr.note'),
    (N'DEPARTMENT_LEAD', N'evr.team'),
    (N'DEPARTMENT_LEAD', N'evr.view'),
    (N'DEPARTMENT_LEAD', N'global.view'),
    (N'DEPARTMENT_LEAD', N'ovr.acknowledge'),
    (N'DEPARTMENT_LEAD', N'ovr.create'),
    (N'DEPARTMENT_LEAD', N'ovr.delete'),
    (N'DEPARTMENT_LEAD', N'ovr.edit'),
    (N'DEPARTMENT_LEAD', N'ovr.view'),
    (N'DEPARTMENT_LEAD', N'performanceevaluation.acknowledge'),
    (N'DEPARTMENT_LEAD', N'performanceevaluation.create'),
    (N'DEPARTMENT_LEAD', N'performanceevaluation.delete'),
    (N'DEPARTMENT_LEAD', N'performanceevaluation.edit'),
    (N'DEPARTMENT_LEAD', N'performanceevaluation.email'),
    (N'DEPARTMENT_LEAD', N'performanceevaluation.view'),
    (N'DEPARTMENT_LEAD', N'pip.acknowledge'),
    (N'DEPARTMENT_LEAD', N'pip.create'),
    (N'DEPARTMENT_LEAD', N'pip.delete'),
    (N'DEPARTMENT_LEAD', N'pip.edit'),
    (N'DEPARTMENT_LEAD', N'pip.view'),
    (N'DEPARTMENT_LEAD', N'policy.acknowledge'),
    (N'DEPARTMENT_LEAD', N'policy.create'),
    (N'DEPARTMENT_LEAD', N'policy.delete'),
    (N'DEPARTMENT_LEAD', N'policy.edit'),
    (N'DEPARTMENT_LEAD', N'policy.sign'),
    (N'DEPARTMENT_LEAD', N'policy.view'),
    (N'DEPARTMENT_LEAD', N'savedsignature.create'),
    (N'DEPARTMENT_LEAD', N'savedsignature.delete'),
    (N'DEPARTMENT_LEAD', N'savedsignature.view'),
    (N'DEPARTMENT_LEAD', N'scorecard.acknowledge'),
    (N'DEPARTMENT_LEAD', N'scorecard.create'),
    (N'DEPARTMENT_LEAD', N'scorecard.delete'),
    (N'DEPARTMENT_LEAD', N'scorecard.edit'),
    (N'DEPARTMENT_LEAD', N'scorecard.email'),
    (N'DEPARTMENT_LEAD', N'scorecard.view'),
    -- SENIOR_TEAM_LEAD
    (N'SENIOR_TEAM_LEAD', N'coaching.acknowledge'),
    (N'SENIOR_TEAM_LEAD', N'coaching.create'),
    (N'SENIOR_TEAM_LEAD', N'coaching.delete'),
    (N'SENIOR_TEAM_LEAD', N'coaching.edit'),
    (N'SENIOR_TEAM_LEAD', N'coaching.view'),
    (N'SENIOR_TEAM_LEAD', N'evr.acknowledge'),
    (N'SENIOR_TEAM_LEAD', N'evr.note'),
    (N'SENIOR_TEAM_LEAD', N'evr.team'),
    (N'SENIOR_TEAM_LEAD', N'evr.view'),
    (N'SENIOR_TEAM_LEAD', N'global.view'),
    (N'SENIOR_TEAM_LEAD', N'ovr.acknowledge'),
    (N'SENIOR_TEAM_LEAD', N'ovr.create'),
    (N'SENIOR_TEAM_LEAD', N'ovr.delete'),
    (N'SENIOR_TEAM_LEAD', N'ovr.edit'),
    (N'SENIOR_TEAM_LEAD', N'ovr.view'),
    (N'SENIOR_TEAM_LEAD', N'performanceevaluation.acknowledge'),
    (N'SENIOR_TEAM_LEAD', N'performanceevaluation.create'),
    (N'SENIOR_TEAM_LEAD', N'performanceevaluation.delete'),
    (N'SENIOR_TEAM_LEAD', N'performanceevaluation.edit'),
    (N'SENIOR_TEAM_LEAD', N'performanceevaluation.email'),
    (N'SENIOR_TEAM_LEAD', N'performanceevaluation.view'),
    (N'SENIOR_TEAM_LEAD', N'pip.acknowledge'),
    (N'SENIOR_TEAM_LEAD', N'pip.create'),
    (N'SENIOR_TEAM_LEAD', N'pip.delete'),
    (N'SENIOR_TEAM_LEAD', N'pip.edit'),
    (N'SENIOR_TEAM_LEAD', N'pip.view'),
    (N'SENIOR_TEAM_LEAD', N'policy.acknowledge'),
    (N'SENIOR_TEAM_LEAD', N'policy.view'),
    (N'SENIOR_TEAM_LEAD', N'savedsignature.create'),
    (N'SENIOR_TEAM_LEAD', N'savedsignature.delete'),
    (N'SENIOR_TEAM_LEAD', N'savedsignature.view'),
    (N'SENIOR_TEAM_LEAD', N'scorecard.acknowledge'),
    (N'SENIOR_TEAM_LEAD', N'scorecard.create'),
    (N'SENIOR_TEAM_LEAD', N'scorecard.delete'),
    (N'SENIOR_TEAM_LEAD', N'scorecard.edit'),
    (N'SENIOR_TEAM_LEAD', N'scorecard.email'),
    (N'SENIOR_TEAM_LEAD', N'scorecard.view'),
    -- TEAM_LEAD
    (N'TEAM_LEAD', N'coaching.acknowledge'),
    (N'TEAM_LEAD', N'coaching.create'),
    (N'TEAM_LEAD', N'coaching.delete'),
    (N'TEAM_LEAD', N'coaching.edit'),
    (N'TEAM_LEAD', N'coaching.view'),
    (N'TEAM_LEAD', N'evr.acknowledge'),
    (N'TEAM_LEAD', N'evr.note'),
    (N'TEAM_LEAD', N'evr.team'),
    (N'TEAM_LEAD', N'evr.view'),
    (N'TEAM_LEAD', N'global.view'),
    (N'TEAM_LEAD', N'ovr.acknowledge'),
    (N'TEAM_LEAD', N'ovr.create'),
    (N'TEAM_LEAD', N'ovr.delete'),
    (N'TEAM_LEAD', N'ovr.edit'),
    (N'TEAM_LEAD', N'ovr.view'),
    (N'TEAM_LEAD', N'performanceevaluation.acknowledge'),
    (N'TEAM_LEAD', N'performanceevaluation.create'),
    (N'TEAM_LEAD', N'performanceevaluation.delete'),
    (N'TEAM_LEAD', N'performanceevaluation.edit'),
    (N'TEAM_LEAD', N'performanceevaluation.email'),
    (N'TEAM_LEAD', N'performanceevaluation.view'),
    (N'TEAM_LEAD', N'pip.acknowledge'),
    (N'TEAM_LEAD', N'pip.create'),
    (N'TEAM_LEAD', N'pip.delete'),
    (N'TEAM_LEAD', N'pip.edit'),
    (N'TEAM_LEAD', N'pip.view'),
    (N'TEAM_LEAD', N'policy.acknowledge'),
    (N'TEAM_LEAD', N'policy.view'),
    (N'TEAM_LEAD', N'savedsignature.create'),
    (N'TEAM_LEAD', N'savedsignature.delete'),
    (N'TEAM_LEAD', N'savedsignature.view'),
    (N'TEAM_LEAD', N'scorecard.acknowledge'),
    (N'TEAM_LEAD', N'scorecard.create'),
    (N'TEAM_LEAD', N'scorecard.delete'),
    (N'TEAM_LEAD', N'scorecard.edit'),
    (N'TEAM_LEAD', N'scorecard.email'),
    (N'TEAM_LEAD', N'scorecard.view'),
    -- AGENT
    (N'AGENT', N'coaching.acknowledge'),
    (N'AGENT', N'coaching.view'),
    (N'AGENT', N'evr.acknowledge'),
    (N'AGENT', N'evr.view'),
    (N'AGENT', N'global.view'),
    (N'AGENT', N'ovr.acknowledge'),
    (N'AGENT', N'ovr.view'),
    (N'AGENT', N'performanceevaluation.acknowledge'),
    (N'AGENT', N'performanceevaluation.view'),
    (N'AGENT', N'pip.acknowledge'),
    (N'AGENT', N'pip.view'),
    (N'AGENT', N'policy.acknowledge'),
    (N'AGENT', N'policy.view'),
    (N'AGENT', N'savedsignature.create'),
    (N'AGENT', N'savedsignature.delete'),
    (N'AGENT', N'savedsignature.view'),
    (N'AGENT', N'scorecard.acknowledge'),
    (N'AGENT', N'scorecard.view');

/* =============================================================================
   4. CHECKS  (nothing is written if any of these finds a problem)
   ============================================================================= */
CREATE TABLE #Problems (Problem NVARCHAR(500) COLLATE DATABASE_DEFAULT NOT NULL);

INSERT INTO #Problems
SELECT DISTINCT N'access type code not in app.UserAccessTypes: ' + a.AccessTypeCode
FROM (SELECT AccessTypeCode FROM #MenuGrants UNION SELECT AccessTypeCode FROM #PermGrants) AS a
WHERE NOT EXISTS (SELECT 1 FROM app.UserAccessTypes t WHERE t.AccessTypeCode = a.AccessTypeCode);

INSERT INTO #Problems
SELECT DISTINCT N'permission code not in app.Permissions: ' + g.PermissionCode
FROM #PermGrants g
WHERE NOT EXISTS (SELECT 1 FROM app.Permissions p WHERE p.PermissionCode = g.PermissionCode);

INSERT INTO #Problems
SELECT DISTINCT N'menu grant for a path that is not in #Menus: ' + g.MenuPath
FROM #MenuGrants g
WHERE NOT EXISTS (SELECT 1 FROM #Menus m WHERE m.MenuPath = g.MenuPath);

INSERT INTO #Problems
SELECT DISTINCT N'parent path not in #Menus: ' + m.ParentPath
FROM #Menus m
WHERE m.ParentPath IS NOT NULL AND NOT EXISTS (SELECT 1 FROM #Menus p WHERE p.MenuPath = m.ParentPath);

-- A child menu needs its parent granted to the same type, or the tree builder drops it.
INSERT INTO #Problems
SELECT DISTINCT N'child granted without its parent: ' + g.AccessTypeCode + N' / ' + g.MenuPath
FROM #MenuGrants g
JOIN #Menus m ON m.MenuPath = g.MenuPath AND m.ParentPath IS NOT NULL
WHERE NOT EXISTS (SELECT 1 FROM #MenuGrants pg WHERE pg.AccessTypeCode = g.AccessTypeCode AND pg.MenuPath = m.ParentPath);

-- app.SystemMenus has no unique key on MenuPath; the script needs one row per path.
INSERT INTO #Problems
SELECT N'MenuPath appears ' + CAST(COUNT(*) AS NVARCHAR(10)) + N' times in app.SystemMenus (ids '
       + STRING_AGG(CAST(s.MenuId AS NVARCHAR(20)), N', ') + N'): ' + s.MenuPath
FROM app.SystemMenus s
WHERE s.MenuPath IN (SELECT MenuPath FROM #Menus)
GROUP BY s.MenuPath
HAVING COUNT(*) > 1;

IF EXISTS (SELECT 1 FROM #Problems)
BEGIN
    SELECT Problem FROM #Problems ORDER BY Problem;     -- second result set: the problem list
    THROW 50001, N'Checks failed - nothing was written. See the problem list above.', 1;
END

/* =============================================================================
   5. WRITE  (one transaction; parents are inserted with the rest, then linked)
   ============================================================================= */
DECLARE @MenusInserted INT = 0, @MenusUpdated INT = 0, @MenuGrantsInserted INT = 0, @PermGrantsInserted INT = 0;

BEGIN TRANSACTION;

-- 5.1 Menu rows that do not exist yet (ParentMenuId is set in 5.2, once every row has an id).
INSERT INTO app.SystemMenus (ParentMenuId, MenuName, MenuPath, MenuIcon, IsParent, IsSubParent, DisplayOrder, IsActive, CreatedBy)
SELECT NULL, v.MenuName, v.MenuPath, v.MenuIcon, v.IsParent, v.IsSubParent, v.DisplayOrder, 1, @SystemUserId
FROM #Menus v
WHERE NOT EXISTS (SELECT 1 FROM app.SystemMenus s WHERE s.MenuPath = v.MenuPath);
SET @MenusInserted = @@ROWCOUNT;

-- 5.2 Link parents and bring existing rows to this file's shape - only rows that differ.
-- ParentMenuId is NULL-safe compared through EXCEPT, so a correct row is not touched.
UPDATE s
SET    s.ParentMenuId = p.MenuId,
       s.MenuName     = v.MenuName,
       s.MenuIcon     = v.MenuIcon,
       s.IsParent     = v.IsParent,
       s.IsSubParent  = v.IsSubParent,
       s.DisplayOrder = v.DisplayOrder,
       s.UpdatedBy    = @SystemUserId,
       s.UpdatedAt    = GETDATE()
FROM app.SystemMenus s
JOIN #Menus v            ON v.MenuPath = s.MenuPath
LEFT JOIN app.SystemMenus p ON p.MenuPath = v.ParentPath
WHERE EXISTS (SELECT s.ParentMenuId, s.MenuName, s.MenuIcon, s.IsParent, s.IsSubParent, s.DisplayOrder
              EXCEPT
              SELECT p.MenuId, v.MenuName, v.MenuIcon, v.IsParent, v.IsSubParent, v.DisplayOrder);
SET @MenusUpdated = @@ROWCOUNT;

-- 5.3 Menu grants that do not exist yet (any IsActive counts as existing: never re-enable a revoked grant).
INSERT INTO app.UserAccessTypeMenus (UserAccessTypeId, MenuId, IsActive, CreatedBy)
SELECT t.UserAccessTypeId, s.MenuId, 1, @SystemUserId
FROM #MenuGrants g
JOIN app.UserAccessTypes t ON t.AccessTypeCode = g.AccessTypeCode
JOIN app.SystemMenus s     ON s.MenuPath = g.MenuPath
WHERE NOT EXISTS (SELECT 1 FROM app.UserAccessTypeMenus x
                  WHERE x.UserAccessTypeId = t.UserAccessTypeId AND x.MenuId = s.MenuId);
SET @MenuGrantsInserted = @@ROWCOUNT;

-- 5.4 Permission grants that do not exist yet (same rule).
INSERT INTO app.UserAccessTypePermissions (UserAccessTypeId, PermissionId, IsActive, CreatedBy)
SELECT t.UserAccessTypeId, p.PermissionId, 1, @SystemUserId
FROM #PermGrants g
JOIN app.UserAccessTypes t ON t.AccessTypeCode = g.AccessTypeCode
JOIN app.Permissions p     ON p.PermissionCode = g.PermissionCode
WHERE NOT EXISTS (SELECT 1 FROM app.UserAccessTypePermissions x
                  WHERE x.UserAccessTypeId = t.UserAccessTypeId AND x.PermissionId = p.PermissionId);
SET @PermGrantsInserted = @@ROWCOUNT;

COMMIT TRANSACTION;

/* =============================================================================
   6. REPORT  (a second run must show 0 in every "changed" column)
   ============================================================================= */
SELECT @MenusInserted        AS MenusInserted,
       @MenusUpdated         AS MenusUpdated,
       @MenuGrantsInserted   AS MenuGrantsInserted,
       @PermGrantsInserted   AS PermGrantsInserted,
       (SELECT COUNT(*) FROM #Menus)       AS MenusInScript,
       (SELECT COUNT(*) FROM #MenuGrants)  AS MenuGrantsInScript,
       (SELECT COUNT(*) FROM #PermGrants)  AS PermGrantsInScript;

/* =============================================================================
   7. DRIFT REPORT  (read-only: what is in the database but not in this file)
   Nothing here is changed by the script. Review each list; deactivate by hand if it is wrong.
   ============================================================================= */
-- 7.1 Active menu rows this file does not know (e.g. a row added by hand in System Configuration, or a route a module plan has since renamed).
SELECT N'menu not in script' AS Drift, s.MenuId, s.MenuPath, s.MenuName
FROM app.SystemMenus s
WHERE s.IsActive = 1 AND NOT EXISTS (SELECT 1 FROM #Menus v WHERE v.MenuPath = s.MenuPath)
ORDER BY s.MenuId;

-- 7.2 Active menu grants not in this file (extra access somebody added by hand).
SELECT N'menu grant not in script' AS Drift, t.AccessTypeCode, s.MenuPath, s.MenuName
FROM app.UserAccessTypeMenus x
JOIN app.UserAccessTypes t ON t.UserAccessTypeId = x.UserAccessTypeId
JOIN app.SystemMenus s     ON s.MenuId = x.MenuId
WHERE x.IsActive = 1
  AND NOT EXISTS (SELECT 1 FROM #MenuGrants g WHERE g.AccessTypeCode = t.AccessTypeCode AND g.MenuPath = s.MenuPath)
ORDER BY t.AccessTypeCode, s.MenuPath;

-- 7.3 Active permission grants not in this file.
SELECT N'permission grant not in script' AS Drift, t.AccessTypeCode, p.PermissionCode
FROM app.UserAccessTypePermissions x
JOIN app.UserAccessTypes t ON t.UserAccessTypeId = x.UserAccessTypeId
JOIN app.Permissions p     ON p.PermissionId = x.PermissionId
WHERE x.IsActive = 1
  AND NOT EXISTS (SELECT 1 FROM #PermGrants g WHERE g.AccessTypeCode = t.AccessTypeCode AND g.PermissionCode = p.PermissionCode)
ORDER BY t.AccessTypeCode, p.PermissionCode;

-- 7.4 Grants listed in this file that are switched OFF in the database (revoked by hand; the script leaves them off).
SELECT N'script grant is inactive in DB' AS Drift, t.AccessTypeCode, s.MenuPath AS Item
FROM app.UserAccessTypeMenus x
JOIN app.UserAccessTypes t ON t.UserAccessTypeId = x.UserAccessTypeId
JOIN app.SystemMenus s     ON s.MenuId = x.MenuId
JOIN #MenuGrants g         ON g.AccessTypeCode = t.AccessTypeCode AND g.MenuPath = s.MenuPath
WHERE x.IsActive = 0
UNION ALL
SELECT N'script grant is inactive in DB', t.AccessTypeCode, p.PermissionCode
FROM app.UserAccessTypePermissions x
JOIN app.UserAccessTypes t ON t.UserAccessTypeId = x.UserAccessTypeId
JOIN app.Permissions p     ON p.PermissionId = x.PermissionId
JOIN #PermGrants g         ON g.AccessTypeCode = t.AccessTypeCode AND g.PermissionCode = p.PermissionCode
WHERE x.IsActive = 0;

DROP TABLE IF EXISTS #Menus, #MenuGrants, #PermGrants, #Problems;
GO


/* =============================================================================
   QUICK CHECK  (expected counts when nothing was edited by hand:
                 menus 27 rows; menu grants 132; permission grants 287)
   ============================================================================= */
-- Menus and permissions granted per access type (active grants only).
SELECT t.AccessTypeCode,
       (SELECT COUNT(*) FROM app.UserAccessTypeMenus m
         WHERE m.UserAccessTypeId = t.UserAccessTypeId AND m.IsActive = 1)        AS Menus,
       (SELECT COUNT(*) FROM app.UserAccessTypePermissions p
         WHERE p.UserAccessTypeId = t.UserAccessTypeId AND p.IsActive = 1)        AS Permissions
FROM app.UserAccessTypes t
ORDER BY t.DisplayOrder;

-- Permission matrix: X = granted. Columns follow the access type order.
SELECT p.PermissionCode,
       MAX(CASE WHEN t.AccessTypeCode = N'ADMIN'                    THEN 'X' ELSE '' END) AS [ADMIN],
       MAX(CASE WHEN t.AccessTypeCode = N'OPERATIONS_MANAGER'       THEN 'X' ELSE '' END) AS [OM],
       MAX(CASE WHEN t.AccessTypeCode = N'BUSINESS_PROCESS_MANAGER' THEN 'X' ELSE '' END) AS [BPM],
       MAX(CASE WHEN t.AccessTypeCode = N'HR_PERSONNEL'             THEN 'X' ELSE '' END) AS [HR],
       MAX(CASE WHEN t.AccessTypeCode = N'DEPARTMENT_LEAD'          THEN 'X' ELSE '' END) AS [DL],
       MAX(CASE WHEN t.AccessTypeCode = N'SENIOR_TEAM_LEAD'         THEN 'X' ELSE '' END) AS [STL],
       MAX(CASE WHEN t.AccessTypeCode = N'TEAM_LEAD'                THEN 'X' ELSE '' END) AS [TL],
       MAX(CASE WHEN t.AccessTypeCode = N'AGENT'                    THEN 'X' ELSE '' END) AS [AGENT]
FROM app.Permissions p
LEFT JOIN app.UserAccessTypePermissions x ON x.PermissionId = p.PermissionId AND x.IsActive = 1
LEFT JOIN app.UserAccessTypes t           ON t.UserAccessTypeId = x.UserAccessTypeId
GROUP BY p.PermissionCode
ORDER BY p.PermissionCode;

-- Menu matrix: the sidebar per access type (parents first, then pages in order).
SELECT COALESCE(pm.MenuName + N' > ', N'') + s.MenuName AS Menu,
       s.MenuPath,
       MAX(CASE WHEN t.AccessTypeCode = N'ADMIN'                    THEN 'X' ELSE '' END) AS [ADMIN],
       MAX(CASE WHEN t.AccessTypeCode = N'OPERATIONS_MANAGER'       THEN 'X' ELSE '' END) AS [OM],
       MAX(CASE WHEN t.AccessTypeCode = N'BUSINESS_PROCESS_MANAGER' THEN 'X' ELSE '' END) AS [BPM],
       MAX(CASE WHEN t.AccessTypeCode = N'HR_PERSONNEL'             THEN 'X' ELSE '' END) AS [HR],
       MAX(CASE WHEN t.AccessTypeCode = N'DEPARTMENT_LEAD'          THEN 'X' ELSE '' END) AS [DL],
       MAX(CASE WHEN t.AccessTypeCode = N'SENIOR_TEAM_LEAD'         THEN 'X' ELSE '' END) AS [STL],
       MAX(CASE WHEN t.AccessTypeCode = N'TEAM_LEAD'                THEN 'X' ELSE '' END) AS [TL],
       MAX(CASE WHEN t.AccessTypeCode = N'AGENT'                    THEN 'X' ELSE '' END) AS [AGENT]
FROM app.SystemMenus s
LEFT JOIN app.SystemMenus pm              ON pm.MenuId = s.ParentMenuId
LEFT JOIN app.UserAccessTypeMenus x       ON x.MenuId = s.MenuId AND x.IsActive = 1
LEFT JOIN app.UserAccessTypes t           ON t.UserAccessTypeId = x.UserAccessTypeId
GROUP BY s.MenuId, s.MenuName, s.MenuPath, pm.MenuName
ORDER BY s.MenuId;     -- insertion order = sidebar tree order on a fresh build
GO
