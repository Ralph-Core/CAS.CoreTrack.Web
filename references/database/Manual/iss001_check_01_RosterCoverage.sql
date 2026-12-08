/* =============================================================================
   CORETRACK - CHECK: TEAM ROSTER COVERAGE (ISS-001, ADR 0011)
   -----------------------------------------------------------------------------
   Purpose  : Before the pickers switch from HRIS teams to the Team Roster
              (app.RosterTeams / app.EmployeeRosters), count the roster gaps
              that would make a picker show the wrong people or none.
   Database : [cas.coretrack]  (dev .4, then production .3)
   READ ONLY, re-runnable: SELECT only. No writes, no #temp tables, no
              SET NOEXEC. Only CTEs are used.
   Run      : sqlcmd -S <server> -d cas.coretrack -I -b -i <file>
              (-I = QUOTED_IDENTIFIER ON, as for the other Manual scripts)

   Seven result sets, one per check. Each has a [Check] label, then [Count]
   (the number of problems), then the rows behind it. When the count is 0
   the set shows one line with the count and NULL in the other columns.

     C1  Unrostered operations employees (active, CoreServiceId = 2 or
         DepartmentId = 15, no active roster row on an active team)
     C2  Rostered but not active in HRIS (app.TraineeEmployeeView)
     C3  Active teams with no usable department (NULL / not in DepartmentsView)
     C4  Team department <> member's HRIS department
     C5  Employees on more than one active roster row
     C6  Team Leads (TEAM_LEAD / SENIOR_TEAM_LEAD holders) who lead nobody
     C7  Active teams whose department is outside operations
         (CoreServiceId <> 2 or NULL, and id <> 15; a NULL CoreServiceId
         counts as outside operations)

   "Active roster row" everywhere = EmployeeRosters.IsActive = 1 on a
   RosterTeams row with IsActive = 1.
   ============================================================================= */

USE [cas.coretrack];
GO
SET NOCOUNT ON;
GO

/* ---- C1: unrostered operations employees ----------------------------------- */
WITH ActiveRoster AS (
    SELECT er.EmployeeId
    FROM app.EmployeeRosters er
    JOIN app.RosterTeams rt ON rt.TeamId = er.TeamId AND rt.IsActive = 1
    WHERE er.IsActive = 1
),
Problem AS (
    SELECT oe.EmployeeId, oe.FirstName, oe.LastName, oe.DepartmentId, oe.DepartmentName, oe.TeamName AS HrisTeamName
    FROM app.OperationEmployeeView oe
    WHERE oe.IsActive = 1
      AND (oe.CoreServiceId = 2 OR oe.DepartmentId = 15)
      AND NOT EXISTS (SELECT 1 FROM ActiveRoster ar WHERE ar.EmployeeId = oe.EmployeeId)
)
SELECT N'C1 Unrostered operations employees' AS [Check], c.[Count], p.*
FROM (SELECT COUNT(*) AS [Count] FROM Problem) c
LEFT JOIN Problem p ON 1 = 1
ORDER BY p.DepartmentId, p.LastName, p.FirstName;
GO

/* ---- C2: rostered but not active in HRIS ----------------------------------- */
WITH Problem AS (
    SELECT er.EmployeeRosterId, er.EmployeeId, er.EmployeeName, er.TeamId, rt.TeamName
    FROM app.EmployeeRosters er
    JOIN app.RosterTeams rt ON rt.TeamId = er.TeamId AND rt.IsActive = 1
    WHERE er.IsActive = 1
      AND NOT EXISTS (SELECT 1 FROM app.TraineeEmployeeView t
                      WHERE TRY_CONVERT(INT, t.employee_id) = er.EmployeeId AND t.is_active = 1)
)
SELECT N'C2 Rostered but inactive (or missing) in HRIS' AS [Check], c.[Count], p.*
FROM (SELECT COUNT(*) AS [Count] FROM Problem) c
LEFT JOIN Problem p ON 1 = 1
ORDER BY p.TeamName, p.EmployeeName;
GO

/* ---- C3: teams with no usable department ----------------------------------- */
WITH Problem AS (
    SELECT rt.TeamId, rt.TeamName, rt.DepartmentId
    FROM app.RosterTeams rt
    WHERE rt.IsActive = 1
      AND (rt.DepartmentId IS NULL
           OR NOT EXISTS (SELECT 1 FROM app.DepartmentsView d WHERE d.id = rt.DepartmentId))
)
SELECT N'C3 Teams with no usable department' AS [Check], c.[Count], p.*
FROM (SELECT COUNT(*) AS [Count] FROM Problem) c
LEFT JOIN Problem p ON 1 = 1
ORDER BY p.TeamName;
GO

/* ---- C4: team department differs from member's HRIS department ------------- */
/* Rows where either department is NULL are not compared here (C3 covers a
   NULL team department). */
WITH Problem AS (
    SELECT er.EmployeeRosterId, er.EmployeeId, er.EmployeeName, rt.TeamId, rt.TeamName,
           rt.DepartmentId AS TeamDepartmentId, t.department_id AS HrisDepartmentId, t.department_name AS HrisDepartmentName
    FROM app.EmployeeRosters er
    JOIN app.RosterTeams rt ON rt.TeamId = er.TeamId AND rt.IsActive = 1
    JOIN app.TraineeEmployeeView t ON TRY_CONVERT(INT, t.employee_id) = er.EmployeeId
    WHERE er.IsActive = 1
      AND rt.DepartmentId <> t.department_id
)
SELECT N'C4 Team department <> member HRIS department' AS [Check], c.[Count], p.*
FROM (SELECT COUNT(*) AS [Count] FROM Problem) c
LEFT JOIN Problem p ON 1 = 1
ORDER BY p.TeamName, p.EmployeeName;
GO

/* ---- C5: employees on more than one active roster row ---------------------- */
/* Count = number of employees; RosterRows = how many rows each has. */
WITH Problem AS (
    SELECT er.EmployeeId, MAX(er.EmployeeName) AS EmployeeName, COUNT(*) AS RosterRows,
           STRING_AGG(CAST(rt.TeamName AS NVARCHAR(MAX)), N' | ') AS Teams
    FROM app.EmployeeRosters er
    JOIN app.RosterTeams rt ON rt.TeamId = er.TeamId AND rt.IsActive = 1
    WHERE er.IsActive = 1
    GROUP BY er.EmployeeId
    HAVING COUNT(*) > 1
)
SELECT N'C5 Employees on more than one active roster row' AS [Check], c.[Count], p.*
FROM (SELECT COUNT(*) AS [Count] FROM Problem) c
LEFT JOIN Problem p ON 1 = 1
ORDER BY p.EmployeeName;
GO

/* ---- C6: Team Leads who lead nobody ---------------------------------------- */
/* Holder = active app.UserAccess on an active app.UserAccessTypes row coded
   TEAM_LEAD / SENIOR_TEAM_LEAD, for an active user_type = 1 login. The HRIS
   EmployeeId is user_reference_id. Effective lead of a roster row =
   ISNULL(EmployeeRosters.TeamLeadId, RosterTeams.DefaultTeamLeadId). */
WITH Holder AS (
    SELECT cu.user_id, TRY_CONVERT(INT, cu.user_reference_id) AS EmployeeId,
           MAX(cu.first_name) AS first_name, MAX(cu.last_name) AS last_name,
           STRING_AGG(uat.AccessTypeCode, N', ') AS AccessTypeCodes
    FROM app.UserAccess ua
    JOIN app.UserAccessTypes uat ON uat.UserAccessTypeId = ua.UserAccessTypeId AND uat.IsActive = 1
    JOIN app.CombinedUserInformationView cu ON cu.user_id = ua.UserId AND cu.user_type = 1 AND cu.is_active = 1
    WHERE ua.IsActive = 1
      AND uat.AccessTypeCode IN (N'TEAM_LEAD', N'SENIOR_TEAM_LEAD')
    GROUP BY cu.user_id, TRY_CONVERT(INT, cu.user_reference_id)
),
EffectiveLead AS (
    SELECT DISTINCT ISNULL(er.TeamLeadId, rt.DefaultTeamLeadId) AS LeadId
    FROM app.EmployeeRosters er
    JOIN app.RosterTeams rt ON rt.TeamId = er.TeamId AND rt.IsActive = 1
    WHERE er.IsActive = 1
      AND ISNULL(er.TeamLeadId, rt.DefaultTeamLeadId) IS NOT NULL
),
Problem AS (
    SELECT h.user_id, h.EmployeeId, h.first_name, h.last_name, h.AccessTypeCodes
    FROM Holder h
    WHERE NOT EXISTS (SELECT 1 FROM EffectiveLead el WHERE el.LeadId = h.EmployeeId)
)
SELECT N'C6 Team Leads who lead nobody' AS [Check], c.[Count], p.*
FROM (SELECT COUNT(*) AS [Count] FROM Problem) c
LEFT JOIN Problem p ON 1 = 1
ORDER BY p.last_name, p.first_name;
GO

/* ---- C7: roster teams outside operations ----------------------------------- */
/* Teams with a NULL / unknown department are C3, not here. A department with a
   NULL CoreServiceId counts as outside operations (unless its id is 15). */
WITH Problem AS (
    SELECT rt.TeamId, rt.TeamName, rt.DepartmentId, d.Name AS DepartmentName, d.CoreServiceId
    FROM app.RosterTeams rt
    JOIN app.DepartmentsView d ON d.id = rt.DepartmentId
    WHERE rt.IsActive = 1
      AND (d.CoreServiceId IS NULL OR d.CoreServiceId <> 2)
      AND d.id <> 15
)
SELECT N'C7 Roster teams outside operations' AS [Check], c.[Count], p.*
FROM (SELECT COUNT(*) AS [Count] FROM Problem) c
LEFT JOIN Problem p ON 1 = 1
ORDER BY p.TeamName;
GO
