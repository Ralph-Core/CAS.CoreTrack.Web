/* =============================================================================
   CORETRACK - PEV ALIGN 1: FREEZE THE SFR3 CARD FLAGS                2026-11-26
   -----------------------------------------------------------------------------
   Database   : [cas.coretrack]   Schema: pev
   Run after  : Manual/app_align_3_HrAccessEmails.sql and Manual/scr_align_1_Sfr3CardFlags.sql
                (needs app.OperationEmployeeView and scr.ScoreSources)
   Matches    : Sql/Performance_Evaluation_Schema.sql (DESIGN NOTES note 7)
   Same design as Manual/scr_align_1_Sfr3CardFlags.sql.

   Why: the Performance Evaluation detail would otherwise work out which SFR3 cards to show on
   every read from the live scr.DepartmentScoreSourceMap setting, so changing the setting could
   change a SIGNED evaluation (BR-PEV-010, design 6.5 "no read path recomputes"). The two flags
   are stored on the evaluation instead.

   What it does
     1  Adds pev.Evaluations.HasSfr3MetricsCard and HasSfr3AggregateCard as NULL.
     2  Backfills rows where they are NULL:
          flag = 1 when the evaluation already has a score row from that source
                 (it was shown and frozen), OR
                 the employee is in department 19 in app.OperationEmployeeView
                 (the old portal's hard-coded rule; highest DepartmentId when an employee has
                 more than one row - the same rule scr_align_1 and migration 06/07 use).
          otherwise 0. Both flags get the same department rule, because the seeded
          scr.DepartmentScoreSourceMap maps department 19 to both sources.
     3  Makes both columns BIT NOT NULL with NO default (D6: the app always sets them).
     4  Lists the result.

   Re-runnable: every step is guarded; a second run changes 0 rows.

   IMPACT ON Migration/07_PerformanceEvaluation_Migration.sql (NOT edited here; it is Ralph's WIP):
   its INSERT INTO pev.Evaluations does not list the two columns, so on a database built from the
   new Performance_Evaluation_Schema.sql it fails (NOT NULL, no default). Before it is run again
   (RESET re-runs before go-live), add to the INSERT column list and SELECT:
        HasSfr3MetricsCard, HasSfr3AggregateCard
        CASE WHEN <the staged employee's current DepartmentId> = 19 THEN 1 ELSE 0 END (both)
   (the same department rule it already uses for the score rows).
   Already-run databases are covered by this script.
   ============================================================================= */

USE [cas.coretrack];
GO

/* 1. Columns (NULL first, so existing rows can be backfilled) ------------------ */
IF COL_LENGTH(N'pev.Evaluations', N'HasSfr3MetricsCard') IS NULL
    ALTER TABLE pev.Evaluations ADD HasSfr3MetricsCard BIT NULL;
GO
IF COL_LENGTH(N'pev.Evaluations', N'HasSfr3AggregateCard') IS NULL
    ALTER TABLE pev.Evaluations ADD HasSfr3AggregateCard BIT NULL;
GO

/* 2. Backfill (only rows still NULL) ------------------------------------------- */
UPDATE v
SET    v.HasSfr3MetricsCard =
           CASE WHEN EXISTS (SELECT 1 FROM pev.ScoreRecords r
                             JOIN scr.ScoreSources x ON x.ScoreSourceId = r.ScoreSourceId
                             WHERE r.EvaluationId = v.EvaluationId AND x.SourceCode = N'SFR3_PERFORMANCE_METRIC')
                  OR ISNULL((SELECT MAX(e.DepartmentId) FROM app.OperationEmployeeView e WHERE e.EmployeeId = v.EmployeeId), 0) = 19
                THEN 1 ELSE 0 END,
       v.HasSfr3AggregateCard =
           CASE WHEN EXISTS (SELECT 1 FROM pev.ScoreRecords r
                             JOIN scr.ScoreSources x ON x.ScoreSourceId = r.ScoreSourceId
                             WHERE r.EvaluationId = v.EvaluationId AND x.SourceCode = N'SFR3_SCORECARD_AGGREGATE')
                  OR ISNULL((SELECT MAX(e.DepartmentId) FROM app.OperationEmployeeView e WHERE e.EmployeeId = v.EmployeeId), 0) = 19
                THEN 1 ELSE 0 END
FROM   pev.Evaluations v
WHERE  v.HasSfr3MetricsCard IS NULL OR v.HasSfr3AggregateCard IS NULL;
PRINT CONCAT(N'Backfilled ', @@ROWCOUNT, N' evaluation(s).');
GO

/* 3. NOT NULL, no default ------------------------------------------------------- */
IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'pev.Evaluations')
                                       AND name = N'HasSfr3MetricsCard' AND is_nullable = 1)
    ALTER TABLE pev.Evaluations ALTER COLUMN HasSfr3MetricsCard BIT NOT NULL;
GO
IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'pev.Evaluations')
                                       AND name = N'HasSfr3AggregateCard' AND is_nullable = 1)
    ALTER TABLE pev.Evaluations ALTER COLUMN HasSfr3AggregateCard BIT NOT NULL;
GO

/* 4. Check ----------------------------------------------------------------------- */
SELECT COUNT(*)                                          AS Evaluations,
       SUM(CAST(HasSfr3MetricsCard AS INT))              AS WithMetricsCard,
       SUM(CAST(HasSfr3AggregateCard AS INT))            AS WithAggregateCard
FROM pev.Evaluations;
SELECT c.name, c.is_nullable, c.default_object_id      -- expect is_nullable 0, default_object_id 0
FROM sys.columns c
WHERE c.object_id = OBJECT_ID(N'pev.Evaluations') AND c.name IN (N'HasSfr3MetricsCard', N'HasSfr3AggregateCard');
GO
