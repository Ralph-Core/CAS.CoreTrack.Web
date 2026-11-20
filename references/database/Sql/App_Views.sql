/* =============================================================================
   CORETRACK - APP SCHEMA: HRIS VIEWS
   -----------------------------------------------------------------------------
   Database   : [cas.coretrack]
   Schema     : app
   Prepared   : 2026-11-20
   Purpose    : Read-only views over HRIS ([core.hris]) that CoreTrack reads for employee
                names, positions, departments, teams and shift attendance. They replace the
                old portal's dbo views in [cas.ops_portal]. Column names are PascalCase
                (the old evr views used snake_case; they are aliased here).
   Applied    : NOT yet applied anywhere (re-runnable: CREATE OR ALTER).
                Ralph runs it. Nothing here changes data.
                2026-11-21: app.vw_evr_trainee_employees now LEFT JOINs Departments (it is the
                general employee directory despite its name). Ralph re-applies the view.

   Old view (dbo, [cas.ops_portal])    New view (this file)           Status
   ----------------------------------  -----------------------------  ---------------------------
   vw_evr_shift_attendance_logs        app.vw_evr_shift_attendance_logs   written
   vw_evr_trainee_employees            app.vw_evr_trainee_employees       written (011 + LEFT JOIN Departments, 2026-11-21; re-apply)
   vw_operation_employees              app.vw_operation_employees         PENDING - body not available
   vw_staffings                        app.vw_staffings                   PENDING - body not available

   Sources    : old portal scripts core-ops-portal/database/evr_attendance/
                001_views.sql (shift logs), 001 -> 005 -> 011_roster_view.sql (trainee employees;
                011 is the highest-numbered CREATE OR ALTER and is the current definition).
   Cross-DB   : HRIS is read as [core.hris].[dbo].[...], exactly as the old scripts do.
   Not moved  : the template's dbo.vw_combined_user_informations (login_credentials UNION
                HRIS) stays in dbo; its consumers are untouched.

   Run order  : after App_Schema.sql (needs the [app] schema). [core.hris] must be reachable
                from this server, with SELECT on the HRIS tables used below.
   Settings   : none special (no filtered indexes). Run with sqlcmd -I anyway for consistency.

   -----------------------------------------------------------------------------
   DESIGN NOTES
   -----------------------------------------------------------------------------
   Before : the views lived in the old portal database and were read through synonyms
            ([old].vw_*) by the migration scripts, and by core-ops-portal code.
   Use    : CoreTrack reads them as app.vw_*; the EF mappings (Domain/.../Views/Hris,
            Infrastructure/.../Configurations/CurrentApplication/Views/Hris) are read-only,
            no key, every column named explicitly.
   Improves: one place for HRIS reads in the new database; PascalCase columns that match the
            entity properties; the old [old] synonyms are no longer needed for names.
   If not needed yet: the PENDING views are only used by the Scorecard / Performance
            Evaluation snapshots (vw_staffings, vw_operation_employees) - nothing else depends
            on them in Plan 00. The mappings exist, so querying them before they are created
            fails with "Invalid object name", which is the intended signal.
   ============================================================================= */

-- CREATE OR ALTER VIEW must be the only statement in its batch, hence the GOs.

-- -----------------------------------------------------------------------------
-- app.vw_evr_shift_attendance_logs
-- One ShiftAttendanceLogs row with its schedule tag's transaction group.
-- Times are the Mnl* (Manila) mirrors; ShiftDate is department-local.
-- Used by: EVR attendance detection (the old portal's EvrAttendance helpers).
-- -----------------------------------------------------------------------------
CREATE OR ALTER VIEW app.vw_evr_shift_attendance_logs
AS
SELECT
    s.Id                  AS Id,
    s.EmployeeId          AS EmployeeId,
    s.ShiftDate           AS ShiftDate,
    s.MnlShiftDate        AS MnlShiftDate,
    s.MnlScheduledStart   AS MnlScheduledStart,
    s.MnlActualClockIn    AS MnlActualClockIn,
    s.MnlShiftChangeStart AS MnlShiftChangeStart,
    s.ScheduleTagId       AS ScheduleTagId,
    t.TransactionType     AS ScheduleTagName,
    t.GroupId             AS ScheduleTagGroupId,
    s.IsExcuse            AS IsExcuse
FROM [core.hris].[dbo].[ShiftAttendanceLogs] s
LEFT JOIN [core.hris].[dbo].[TransactionTypes] t ON t.Id = s.ScheduleTagId
WHERE s.EmployeeId IS NOT NULL
  AND COALESCE(s.MnlShiftDate, s.ShiftDate) IS NOT NULL;
GO

-- -----------------------------------------------------------------------------
-- app.vw_evr_trainee_employees
-- THE GENERAL EMPLOYEE DIRECTORY, despite the name: every HRIS employee (active or not)
-- with department and team: name, position, department id/name, team. Used by the
-- employee directory (identity, self-reach, the Agent fallback, department reach)
-- and for HR names, not only by Trainee Attendance. The name is kept because renaming
-- it is a migration-wide change.
-- Changed 2026-11-21 (review Minor 4): LEFT JOIN to Departments (the old
-- 011_roster_view.sql used an inner JOIN). An employee whose department is missing in
-- HRIS used to vanish from the directory, losing self-reach and the Agent fallback;
-- now the row stays with NULL DepartmentId/DepartmentName/DepartmentGroupId/
-- CoreServiceId (the EF mapping is nullable to match), and that employee simply
-- reaches nobody through Department reach.
-- RE-APPLY: Ralph re-runs this CREATE OR ALTER on [cas.coretrack] for the change to
-- take effect; nothing else depends on the old inner-join behaviour.
-- -----------------------------------------------------------------------------
CREATE OR ALTER VIEW app.vw_evr_trainee_employees
AS
SELECT
    e.EmployeeId AS EmployeeId,
    -- Same format as HRIS EmployeeIdFormatter: YearId-#### (wider ids print in full).
    COALESCE(e.YearId + '-', '') +
        CASE WHEN e.EmployeeId < 10000
             THEN RIGHT('0000' + CAST(e.EmployeeId AS varchar(10)), 4)
             ELSE CAST(e.EmployeeId AS varchar(10)) END AS Eid,
    e.FirstName                        AS FirstName,
    e.LastName                         AS LastName,
    LTRIM(RTRIM(e.EmploymentStatus))   AS EmploymentStatus,
    e.DateHired                        AS DateHired,
    e.DepartmentId                     AS DepartmentId,
    d.Name                             AS DepartmentName,
    d.DepartmentGroupId                AS DepartmentGroupId,
    d.CoreServiceId                    AS CoreServiceId,
    e.TeamId                           AS TeamId,
    dt.Name                            AS TeamName,
    e.ImmediateSuperior                AS ImmediateSuperiorId,
    e.CompanyEmail                     AS CompanyEmail,
    CAST(ISNULL(e.IsActive, 0) AS bit) AS IsActive,
    e.Position                         AS Position,
    e.RegularizationDate               AS RegularizationDate
FROM [core.hris].[dbo].[EmployeeInformations] e
-- LEFT, not inner: an employee without a (valid) department stays in the directory.
LEFT JOIN [core.hris].[dbo].[Departments] d ON d.Id = e.DepartmentId
LEFT JOIN [core.hris].[dbo].[DepartmentTeams] dt ON dt.Id = e.TeamId;
GO

/* -----------------------------------------------------------------------------
   PENDING - paste sp_helptext output from [cas.ops_portal]: vw_operation_employees
   -----------------------------------------------------------------------------
   No SQL body is available (old repo has no script; the local copy is restoring).
   Run:  USE [cas.ops_portal]; EXEC sp_helptext N'dbo.vw_operation_employees';
   Paste the body below, change the name to app.vw_operation_employees, make sure the
   columns are named exactly as listed, then un-comment. Keep the [core.hris] prefixes.

   Expected output columns (from the old portal's VwOperationEmployee model):
     IsActive          bit
     EmployeeId        int
     FirstName         nvarchar (max 500)
     LastName          nvarchar (max 500)
     DepartmentId      int
     DepartmentGroupId int
     CoreServiceId     int
     TeamId            int NULL
     DepartmentName    nvarchar
     TeamName          nvarchar NULL
     Position          nvarchar NULL
     CompanyEmail      nvarchar NULL
   Note: migrations 06/07 warn that one employee can have more than one row here.

   -- CREATE OR ALTER VIEW app.vw_operation_employees
   -- AS
   --     <pasted body>
   -- GO
   ----------------------------------------------------------------------------- */

/* -----------------------------------------------------------------------------
   PENDING - paste sp_helptext output from [cas.ops_portal]: vw_staffings
   -----------------------------------------------------------------------------
   No SQL body is available (old repo has no script; the local copy is restoring).
   Run:  USE [cas.ops_portal]; EXEC sp_helptext N'dbo.vw_staffings';
   Paste the body below, change the name to app.vw_staffings, make sure the columns are
   named exactly as listed, then un-comment.

   Expected output columns (from the old portal's VwStaffing model; the Scorecard and
   Performance Evaluation migrations select all of these):
     Id          int
     EmployeeId  int NULL
     ShiftDate   datetime
     ShiftStart  datetime NULL
     ShiftEnd    datetime NULL
     ClockIn     datetime NULL
     ClockOut    datetime NULL
     Late        time NULL      (mapped as TimeSpan?)
     Undertime   time NULL      (mapped as TimeSpan?)
     Tag         nvarchar (max 500) NULL   (values include ABSENT, LATE, UNDERTIME)

   -- CREATE OR ALTER VIEW app.vw_staffings
   -- AS
   --     <pasted body>
   -- GO
   ----------------------------------------------------------------------------- */

PRINT N'App_Views.sql finished: vw_evr_shift_attendance_logs, vw_evr_trainee_employees created; vw_operation_employees and vw_staffings are PENDING.';
GO
