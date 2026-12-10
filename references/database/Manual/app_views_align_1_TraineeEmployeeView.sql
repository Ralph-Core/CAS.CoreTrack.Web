/* =============================================================================
   CORETRACK - APP VIEWS ALIGN 1: TraineeEmployeeView keeps employees without a department
   -----------------------------------------------------------------------------
   Database   : [cas.coretrack]   Schema: app
   Prepared   : 2026-11-24
   Run after  : Current/app_views.sql (the view exists).
   Ralph runs it. Nothing here changes data. Re-runnable (CREATE OR ALTER).

   Why
     app.TraineeEmployeeView is CoreTrack's general employee directory. As deployed it
     INNER JOINs [core.hris].dbo.Departments, so an employee whose DepartmentId is NULL or
     points at a missing department disappears from the view. For that employee CoreTrack
     then loses:
       - self-reach (they cannot see their own records),
       - the Agent fallback (a login with no access type is treated as Agent only if it is
         found in the directory),
       - their name on records other people open.
     This is the fix from commit 189f540 ("directory view keeps employees without a
     department"), which the dev-server definition does not have yet.

   What changes
     JOIN -> LEFT JOIN on Departments. Nothing else: same columns, same names, same order.
     The department columns become NULL for such an employee; the EF mapping is already
     nullable (VwEvrTraineeEmployee.DepartmentId / DepartmentName / DepartmentGroupId /
     CoreServiceId), and that employee simply reaches nobody through Department reach.

   After running: update Current/app_views.sql (TraineeEmployeeView body + header note).
   ============================================================================= */

USE [cas.coretrack];
GO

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

-- Check: employees the old INNER JOIN dropped (they are now in the view, with NULL department).
SELECT COUNT(*) AS EmployeesWithoutDepartment
FROM app.TraineeEmployeeView
WHERE department_name IS NULL;
GO
