/* =============================================================================
   CORETRACK - APP SCHEMA VIEWS (AS DEPLOYED ON THE DEV SERVER)
   -----------------------------------------------------------------------------
   Database   : [cas.coretrack]
   Schema     : app (all seven views)
   Source     : the view bodies deployed on 172.16.254.4, as given by Ralph (2026-11-24).
                The bodies are unchanged; this file only adds the CREATE OR ALTER headers so
                the same views can be built on production (172.16.254.3).
   Re-runnable: CREATE OR ALTER. Ralph runs it. Nothing here changes data.

   Cross-database reads (must exist on the same SQL Server instance - they do on .3 and .4):
     [cas.super_application]   login_credentials, client_informations
     [core.hris]               EmployeeInformations, Departments, DepartmentTeams,
                               ShiftAttendanceLogs, TransactionTypes
     [system_hris]             Staffings, Tags

   EF mappings (src/CAS.CoreTrack.Infrastructure/.../Configurations/CurrentApplication/Views):
     CombinedUserInformationView  -> VwCombinedUserInformation   (snake_case + DepartmentId)
     TraineeEmployeeView          -> VwEvrTraineeEmployee        (snake_case)
     ShiftAttendanceLogsView      -> VwEvrShiftAttendanceLog     (snake_case)
     OperationEmployeeView        -> VwOperationEmployee         (PascalCase)
     StaffingLogsView             -> VwStaffing                  (PascalCase)
     DepartmentsView              -> not mapped yet (first module that needs a department list)
     DepartmentTeamsView          -> not mapped yet

   Changes applied on the dev server (2026-11-24):
     - OperationEmployeeView: created in dbo, moved to app by Ralph.
     - TraineeEmployeeView: LEFT JOIN Departments (Manual/app_views_align_1_TraineeEmployeeView.sql,
       run by Ralph), so an employee with no department stays in the directory.
   ============================================================================= */

USE [cas.coretrack];
GO

-- -----------------------------------------------------------------------------
-- app.CombinedUserInformationView
-- Logins from the super application: employees (user_type 1, user_reference_id = HRIS
-- EmployeeId) UNION clients (user_type 2, user_reference_id = client_informations id).
-- Replaces the template's dbo.vw_combined_user_informations.
-- -----------------------------------------------------------------------------
CREATE OR ALTER VIEW app.CombinedUserInformationView
AS
SELECT
lc.id AS user_id, lc.user_email, lc.user_type, lc.password, lc.is_active, lc.is_lock_out, lc.login_attemps, lc.user_reference_id, ei.FirstName AS first_name, ei.LastName AS last_name, ei.DepartmentId
FROM          [cas.super_application].dbo.login_credentials lc LEFT JOIN
                [core.hris]..EmployeeInformations ei ON ei.EmployeeId = lc.user_reference_id
WHERE        lc.user_type = 1
UNION
SELECT        u.id AS user_id, u.user_email, u.user_type, u.password, u.is_active, u.is_lock_out, u.login_attemps, u.user_reference_id, c.first_name, c.last_name, C.client_department as DepartmentId
FROM            [cas.super_application]..login_credentials U LEFT JOIN
                        [cas.super_application]..client_informations C ON c.id = u.user_reference_id
WHERE        U.user_type = 2;
GO

-- -----------------------------------------------------------------------------
-- app.DepartmentsView: active HRIS departments.
-- -----------------------------------------------------------------------------
CREATE OR ALTER VIEW app.DepartmentsView
AS
SELECT id,Name,alias,d.DepartmentStatusId, d.DepartmentGroupId, d.CoreServiceId
FROM [core.hris].dbo.Departments d WHERE d.IsActive=1;
GO

-- -----------------------------------------------------------------------------
-- app.DepartmentTeamsView: active HRIS department teams.
-- -----------------------------------------------------------------------------
CREATE OR ALTER VIEW app.DepartmentTeamsView
AS
SELECT Id,Name,alias,IsActive,DepartmentId
FROM [core.hris].dbo.DepartmentTeams WHERE IsActive ='1';
GO

-- -----------------------------------------------------------------------------
-- app.ShiftAttendanceLogsView (was vw_evr_shift_attendance_logs)
-- One ShiftAttendanceLogs row with its schedule tag's transaction group. Mnl* = Manila.
-- Used by: Trainee Attendance / EVR detection.
-- -----------------------------------------------------------------------------
CREATE OR ALTER VIEW app.ShiftAttendanceLogsView
AS
SELECT
    s.Id                  AS id,
    s.EmployeeId          AS employee_id,
    s.ShiftDate           AS shift_date,
    s.MnlShiftDate        AS mnl_shift_date,
    s.MnlScheduledStart   AS mnl_scheduled_start,
    s.MnlActualClockIn    AS mnl_actual_clock_in,
    s.MnlShiftChangeStart AS mnl_shift_change_start,
    s.ScheduleTagId       AS schedule_tag_id,
    t.TransactionType     AS schedule_tag_name,
    t.GroupId             AS schedule_tag_group_id,
    s.IsExcuse            AS is_excuse
FROM [core.hris].[dbo].[ShiftAttendanceLogs] s
LEFT JOIN [core.hris].[dbo].[TransactionTypes] t ON t.Id = s.ScheduleTagId
WHERE s.EmployeeId IS NOT NULL
  AND COALESCE(s.MnlShiftDate, s.ShiftDate) IS NOT NULL;
GO

-- -----------------------------------------------------------------------------
-- app.StaffingLogsView (was vw_staffings)
-- One shift per row with clock times; Tag = LATE / UNDERTIME when set, else the tag name.
-- Used by: Scorecard and Performance Evaluation attendance snapshots.
-- -----------------------------------------------------------------------------
CREATE OR ALTER VIEW app.StaffingLogsView
AS
SELECT
  s.Id, TRY_CONVERT(INT, s.EmployeeId) AS EmployeeId, s.ShiftDate, s.ShiftStart, s.ShiftEnd, s.ClockIn, s.ClockOut, s.Late, s.Undertime,

 CASE  WHEN s.Late IS not NULL THEN 'LATE'
 WHEN s.Undertime is NOT NULL THEN 'UNDERTIME'
 ELSE
 t.Name
 END AS Tag
FROM
  system_hris.dbo.Staffings s
Left Outer Join system_hris.dbo.Tags t ON
  s.TagId = t.Id
WHERE TRY_CONVERT(INT, s.EmployeeId) IS NOT NULL;
GO

-- -----------------------------------------------------------------------------
-- app.TraineeEmployeeView (was vw_evr_trainee_employees)
-- THE GENERAL EMPLOYEE DIRECTORY despite the name: identity, self-reach, the Agent fallback,
-- department reach and HR names all read it.
-- LEFT JOIN Departments since Manual/app_views_align_1_TraineeEmployeeView.sql (2026-11-24): an
-- employee with no (valid) department stays, with NULL department columns.
-- -----------------------------------------------------------------------------
CREATE OR ALTER VIEW app.TraineeEmployeeView
AS
SELECT
    e.EmployeeId AS employee_id,
    COALESCE(e.YearId + '-', '') +
        CASE WHEN e.EmployeeId < 10000
             THEN RIGHT('0000' + CAST(e.EmployeeId AS varchar(10)), 4)
             ELSE CAST(e.EmployeeId AS varchar(10)) END AS eid,
    e.FirstName                        AS first_name,
    e.LastName                         AS last_name,
    LTRIM(RTRIM(e.EmploymentStatus))   AS employment_status,
    e.DateHired                        AS date_hired,
    e.DepartmentId                     AS department_id,
    d.Name                             AS department_name,
    d.DepartmentGroupId                AS department_group_id,
    d.CoreServiceId                    AS core_service_id,
    e.TeamId                           AS team_id,
    dt.Name                            AS team_name,
    e.ImmediateSuperior                AS immediate_superior_id,
    e.CompanyEmail                     AS company_email,
    CAST(ISNULL(e.IsActive, 0) AS bit) AS is_active,
    e.Position                         AS position,
    e.RegularizationDate               AS regularization_date
FROM [core.hris].[dbo].[EmployeeInformations] e
-- LEFT, not inner: an employee without a (valid) department stays in the directory.
LEFT JOIN [core.hris].[dbo].[Departments] d ON d.Id = e.DepartmentId
LEFT JOIN [core.hris].[dbo].[DepartmentTeams] dt ON dt.Id = e.TeamId;
GO

-- -----------------------------------------------------------------------------
-- app.OperationEmployeeView (was vw_operation_employees)
-- HRIS employees with department and team (LEFT JOINs: no department -> NULL columns).
-- First created in dbo on the dev server; moved to app (Ralph, 2026-11-24).
-- -----------------------------------------------------------------------------
CREATE OR ALTER VIEW app.OperationEmployeeView
AS
SELECT
    ei.IsActive,
    TRY_CONVERT(INT, ei.EmployeeId) AS EmployeeId,
    ei.FirstName,
    ei.LastName,
    ei.Position,
    TRY_CONVERT(INT, ei.ImmediateSuperior) AS ImmediateSuperior,
    ei.DepartmentId,
    ei.TeamId,
    d.DepartmentGroupId,
    d.Name AS DepartmentName,
    dt.Name AS TeamName,
    ei.CompanyEmail,
    d.CoreServiceId
FROM [core.hris].dbo.EmployeeInformations AS ei
LEFT OUTER JOIN [core.hris].dbo.Departments AS d
    ON ei.DepartmentId = d.Id
LEFT OUTER JOIN [core.hris].dbo.DepartmentTeams dt
    ON ei.TeamId = dt.Id
WHERE TRY_CONVERT(INT, ei.EmployeeId) IS NOT NULL;
GO

-- Quick check: expect 7 views in app, none left in dbo.
SELECT s.name AS SchemaName, v.name AS ViewName
FROM sys.views v JOIN sys.schemas s ON s.schema_id = v.schema_id
WHERE v.name LIKE N'%View'
ORDER BY s.name, v.name;
GO
