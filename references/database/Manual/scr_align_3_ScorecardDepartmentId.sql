/* =============================================================================
   CORETRACK - SCR ALIGN 3: BACKFILL scr.Scorecards.DepartmentId       2026-11-27
   -----------------------------------------------------------------------------
   Database   : [cas.coretrack]   Schema: scr      DATA ONLY - no schema change.
   Run after  : Manual/scr_align_2_SignatureRoleUnique.sql
                (needs app.OperationEmployeeView, the same source scr_align_1 used)
   Ralph runs it. Migration/06_Scorecard_Migration.sql now fills DepartmentId itself on a
   fresh or reset database; this script fixes databases already migrated.

   Why: migration 06 inserted NULL for scr.Scorecards.DepartmentId. Editing a migrated
   Pending scorecard rebuilds the Summary Report with the stored DepartmentId
   (ScorecardService, SummaryReportBuilder.Sfr3CardsAsync); with NULL it returns no SFR3
   cards, so the edit set both HasSfr3 flags to false and dropped the SFR3 rows.
   Decision: the department is the employee's CURRENT department, the same source
   scr_align_1 used for the card flags.

   What it does
     1  Sets DepartmentId = MAX(DepartmentId) from app.OperationEmployeeView for the
        scorecard's EmployeeId, only on rows WHERE DepartmentId IS NULL (highest id when
        an employee has more than one row - the rule scr_align_1 and migration 06 use).
        Employees with no current department stay NULL.
     2  Prints how many rows were filled.
     3  Lists the rows still NULL and the employees with more than one department.

   Does NOT touch DepartmentName (the name copied from the old portal stays as it is).
   Writes no time column: UpdatedAt and UpdatedBy are left alone (a data fix, not an edit
   by a person; no GETDATE() anywhere). Does not change the HasSfr3 flags (already frozen
   by scr_align_1).

   Re-runnable: only rows with DepartmentId NULL are considered; a second run fills 0 rows
   (unless the view gained new employees since).
   Rollback: none needed for correctness; the old state was all NULL (UPDATE ... SET
   DepartmentId = NULL would restore it, but only before the app writes new scorecards).
   ============================================================================= */

USE [cas.coretrack];
GO

/* 1. Backfill (only rows still NULL) ------------------------------------------- */
UPDATE s
SET    s.DepartmentId = d.DepartmentId
FROM   scr.Scorecards s
JOIN  (SELECT EmployeeId, MAX(DepartmentId) AS DepartmentId
       FROM app.OperationEmployeeView
       GROUP BY EmployeeId) d ON d.EmployeeId = s.EmployeeId
WHERE  s.DepartmentId IS NULL
  AND  d.DepartmentId IS NOT NULL;
DECLARE @Filled INT = @@ROWCOUNT;
PRINT CONCAT(N'Filled DepartmentId on ', @Filled, N' scorecard(s).');
GO

/* 2. Check ----------------------------------------------------------------------- */
DECLARE @StillNull INT = (SELECT COUNT(*) FROM scr.Scorecards WHERE DepartmentId IS NULL);
PRINT CONCAT(N'Scorecards still without DepartmentId: ', @StillNull);

-- Still NULL: the employee has no current department in the view (stays NULL, reported)
SELECT s.ScorecardId, s.EmployeeId, s.DepartmentName, s.IsDeleted
FROM   scr.Scorecards s
WHERE  s.DepartmentId IS NULL
ORDER BY s.ScorecardId;

-- Employees with more than one department (the highest DepartmentId was used)
SELECT s.EmployeeId, COUNT(DISTINCT e.DepartmentId) AS Departments, MAX(e.DepartmentId) AS Used,
       COUNT(DISTINCT s.ScorecardId) AS Scorecards
FROM   scr.Scorecards s
JOIN   app.OperationEmployeeView e ON e.EmployeeId = s.EmployeeId
GROUP BY s.EmployeeId
HAVING COUNT(DISTINCT e.DepartmentId) > 1
ORDER BY s.EmployeeId;
GO
