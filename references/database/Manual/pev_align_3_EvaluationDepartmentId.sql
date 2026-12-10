/* =============================================================================
   CORETRACK - PEV ALIGN 3: BACKFILL pev.Evaluations.DepartmentId      2026-11-27
   -----------------------------------------------------------------------------
   Database   : [cas.coretrack]   Schema: pev      DATA ONLY - no schema change.
   Run after  : Manual/pev_align_2_SignatureRoleUnique.sql
                (needs app.OperationEmployeeView, the same source pev_align_1 used)
   Ralph runs it. Migration/07_PerformanceEvaluation_Migration.sql now fills DepartmentId
   itself on a fresh or reset database; this script fixes databases already migrated.

   Why: migration 07 inserted NULL for pev.Evaluations.DepartmentId. HR's view-only reach
   is "the stored DepartmentId is in the SFR3 department set", so HR saw no migrated
   evaluation. Decision: the department is the employee's CURRENT department, the same
   source pev_align_1 used for the card flags.

   What it does
     1  Sets DepartmentId = MAX(DepartmentId) from app.OperationEmployeeView for the
        evaluation's EmployeeId, only on rows WHERE DepartmentId IS NULL (highest id when
        an employee has more than one row - the rule pev_align_1 and migration 06/07 use).
        Employees with no current department stay NULL.
     2  Prints how many rows were filled.
     3  Lists the rows still NULL and the employees with more than one department.

   Does NOT touch DepartmentName (the name copied from the old portal stays as it is).
   Writes no time column: UpdatedAt and UpdatedBy are left alone (a data fix, not an edit
   by a person; no GETDATE() anywhere).

   Re-runnable: only rows with DepartmentId NULL are considered; a second run fills 0 rows
   (unless the view gained new employees since).
   Rollback: none needed for correctness; the old state was all NULL (UPDATE ... SET
   DepartmentId = NULL would restore it, but only before the app writes new evaluations).
   ============================================================================= */

USE [cas.coretrack];
GO

/* 1. Backfill (only rows still NULL) ------------------------------------------- */
UPDATE v
SET    v.DepartmentId = d.DepartmentId
FROM   pev.Evaluations v
JOIN  (SELECT EmployeeId, MAX(DepartmentId) AS DepartmentId
       FROM app.OperationEmployeeView
       GROUP BY EmployeeId) d ON d.EmployeeId = v.EmployeeId
WHERE  v.DepartmentId IS NULL
  AND  d.DepartmentId IS NOT NULL;
DECLARE @Filled INT = @@ROWCOUNT;
PRINT CONCAT(N'Filled DepartmentId on ', @Filled, N' evaluation(s).');
GO

/* 2. Check ----------------------------------------------------------------------- */
DECLARE @StillNull INT = (SELECT COUNT(*) FROM pev.Evaluations WHERE DepartmentId IS NULL);
PRINT CONCAT(N'Evaluations still without DepartmentId: ', @StillNull);

-- Still NULL: the employee has no current department in the view (stays NULL, reported)
SELECT v.EvaluationId, v.EmployeeId, v.DepartmentName, v.IsDeleted
FROM   pev.Evaluations v
WHERE  v.DepartmentId IS NULL
ORDER BY v.EvaluationId;

-- Employees with more than one department (the highest DepartmentId was used)
SELECT v.EmployeeId, COUNT(DISTINCT e.DepartmentId) AS Departments, MAX(e.DepartmentId) AS Used,
       COUNT(DISTINCT v.EvaluationId) AS Evaluations
FROM   pev.Evaluations v
JOIN   app.OperationEmployeeView e ON e.EmployeeId = v.EmployeeId
GROUP BY v.EmployeeId
HAVING COUNT(DISTINCT e.DepartmentId) > 1
ORDER BY v.EmployeeId;
GO
