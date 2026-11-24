/* =============================================================================
   CORETRACK - SCR ALIGN 1: FREEZE THE SFR3 CARD FLAGS                2026-11-24
   -----------------------------------------------------------------------------
   Database   : [cas.coretrack]   Schema: scr
   Run after  : Sql/Scorecard_Schema.sql (and migration 06 if it has run - it has, on dev)
   Matches    : Sql/Scorecard_Schema.sql (DESIGN NOTES note 4)

   Why: the Scorecard detail worked out which SFR3 cards to show on every read from the
   live scr.DepartmentScoreSourceMap setting, so changing the setting could change a SIGNED
   scorecard (BR-SCR-005, design 6.5). The two flags are now stored on the scorecard.

   What it does
     1  Adds scr.Scorecards.HasSfr3MetricsCard and HasSfr3AggregateCard as NULL.
     2  Backfills rows where they are NULL:
          flag = 1 when the scorecard already has a score row from that source
                 (it was shown and frozen), OR
                 the employee is in department 19 in app.OperationEmployeeView
                 (the old portal's hard-coded rule; same employee/department source as
                 SummaryReportBuilder.Sfr3CardsAsync, and the same rule migration 06 used
                 to decide which scorecards got SFR3 scores: highest DepartmentId when an
                 employee has more than one row).
          otherwise 0. Both flags get the same department rule, because the seeded
          scr.DepartmentScoreSourceMap maps department 19 to both sources.
     3  Makes both columns BIT NOT NULL with NO default (D6: the app always sets them).
     4  Lists the result.

   Re-runnable: every step is guarded; a second run changes 0 rows.

   IMPACT ON Migration/06_Scorecard_Migration.sql (NOT edited here): its INSERT INTO
   scr.Scorecards does not list the two columns, so on a database built from the new
   Scorecard_Schema.sql it fails (NOT NULL, no default). Before it is run again (RESET
   re-runs before go-live), add to the INSERT column list and SELECT:
        HasSfr3MetricsCard, HasSfr3AggregateCard
        CASE WHEN CurrentDepartmentId = 19 THEN 1 ELSE 0 END (both)
   (the same `sc.CurrentDepartmentId = 19` rule it already uses for the score rows).
   Already-run databases are covered by this script.
   ============================================================================= */

USE [cas.coretrack];
GO

/* 1. Columns (NULL first, so existing rows can be backfilled) ------------------ */
IF COL_LENGTH(N'scr.Scorecards', N'HasSfr3MetricsCard') IS NULL
    ALTER TABLE scr.Scorecards ADD HasSfr3MetricsCard BIT NULL;
GO
IF COL_LENGTH(N'scr.Scorecards', N'HasSfr3AggregateCard') IS NULL
    ALTER TABLE scr.Scorecards ADD HasSfr3AggregateCard BIT NULL;
GO

/* 2. Backfill (only rows still NULL) ------------------------------------------- */
UPDATE s
SET    s.HasSfr3MetricsCard =
           CASE WHEN EXISTS (SELECT 1 FROM scr.ScoreRecords r
                             JOIN scr.ScoreSources x ON x.ScoreSourceId = r.ScoreSourceId
                             WHERE r.ScorecardId = s.ScorecardId AND x.SourceCode = N'SFR3_PERFORMANCE_METRIC')
                  OR ISNULL((SELECT MAX(e.DepartmentId) FROM app.OperationEmployeeView e WHERE e.EmployeeId = s.EmployeeId), 0) = 19
                THEN 1 ELSE 0 END,
       s.HasSfr3AggregateCard =
           CASE WHEN EXISTS (SELECT 1 FROM scr.ScoreRecords r
                             JOIN scr.ScoreSources x ON x.ScoreSourceId = r.ScoreSourceId
                             WHERE r.ScorecardId = s.ScorecardId AND x.SourceCode = N'SFR3_SCORECARD_AGGREGATE')
                  OR ISNULL((SELECT MAX(e.DepartmentId) FROM app.OperationEmployeeView e WHERE e.EmployeeId = s.EmployeeId), 0) = 19
                THEN 1 ELSE 0 END
FROM   scr.Scorecards s
WHERE  s.HasSfr3MetricsCard IS NULL OR s.HasSfr3AggregateCard IS NULL;
PRINT CONCAT(N'Backfilled ', @@ROWCOUNT, N' scorecard(s).');
GO

/* 3. NOT NULL, no default ------------------------------------------------------- */
IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'scr.Scorecards')
                                       AND name = N'HasSfr3MetricsCard' AND is_nullable = 1)
    ALTER TABLE scr.Scorecards ALTER COLUMN HasSfr3MetricsCard BIT NOT NULL;
GO
IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'scr.Scorecards')
                                       AND name = N'HasSfr3AggregateCard' AND is_nullable = 1)
    ALTER TABLE scr.Scorecards ALTER COLUMN HasSfr3AggregateCard BIT NOT NULL;
GO

/* 4. Check ----------------------------------------------------------------------- */
SELECT COUNT(*)                                          AS Scorecards,
       SUM(CAST(HasSfr3MetricsCard AS INT))              AS WithMetricsCard,
       SUM(CAST(HasSfr3AggregateCard AS INT))            AS WithAggregateCard
FROM scr.Scorecards;
SELECT c.name, c.is_nullable, c.default_object_id      -- expect is_nullable 0, default_object_id 0
FROM sys.columns c
WHERE c.object_id = OBJECT_ID(N'scr.Scorecards') AND c.name IN (N'HasSfr3MetricsCard', N'HasSfr3AggregateCard');
GO
