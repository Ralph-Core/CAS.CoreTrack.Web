/* =============================================================================
   CORETRACK - DATA MIGRATION 04: SFR3 (AMERICAN AVE)
   -----------------------------------------------------------------------------
   Target     : [cas.coretrack].sfr3   (structure: Database/Sql/SFR3_Schema.sql)
   Source     : old.<table> synonyms -> [cas.ops_portal].dbo on the old server
                (run 00_Migration_Setup.sql first)
   Needs      : Manual/sfr3_align_2_IsCurrent.sql run on the database (IsCurrent
                column + filtered unique indexes); the script stops otherwise.
   Prepared   : 2026-11-17   Revised: 2026-11-18 (exact copy)

   Decisions (Ralph)
     - Old IDs kept (IDENTITY_INSERT); sfr3 tables empty before this runs.
     - 2026-11-18: copy EVERY old row EXACTLY - duplicate uploads included,
       EmployeeId as it is (NULL stays NULL), text not trimmed or blanked.

   Old (cas.ops_portal.dbo)        ->  New (cas.coretrack.sfr3)
   ------------------------------      ----------------------------------------
   sfr3_performance_metrics (Id)   ->  PerformanceMetrics  (MetricId = old Id, name -> SystemName,
                                                            start_of_period DATETIME -> DATE)
   sfr3_scorecard_aggregate (Id)   ->  ScorecardAggregates (AggregateId = old Id, name -> SystemName)
   sfr3_system_details             ->  already moved to app.EmployeeRosters.EmployeeSystemName
                                       by 01_App_Migration.sql
   (no upload history)             ->  ImportBatches stays empty; migrated rows have ImportBatchId NULL

   DUPLICATE UPLOADS - the old imports only inserted, so a period uploaded
   twice is stored twice. Every copy is migrated. Per person + period +
   cadence the highest old Id (the latest upload) gets IsCurrent = 1; the
   older copies get IsCurrent = 0 (see SFR3_Schema.sql DESIGN NOTES note 3).

   The only changes made to the values:
     - start_of_period is stored as DATE. The script STOPS if any old value
       has a time part, so nothing is cut off silently.
     - CreatedAt = migration time (the old tables had no created date).
   EmployeeId is NOT re-matched; rows with no employee are counted in the
   report and can be matched later (SFR3_Schema.sql DESIGN NOTES note 2).

   Steps: 1 pre-flight  2 stage  3 transform  4 data checks  5 load  6 report
   Run the whole file in ONE query window/session. If it stops at step 1 or 4,
   nothing was written - fix the cause and run the whole file again.
   ============================================================================= */

USE [cas.coretrack];
GO

SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;      -- required for writing to tables with filtered indexes
GO


/* =============================================================================
   1. PRE-FLIGHT
   ============================================================================= */
IF OBJECT_ID(N'old.sfr3_performance_metrics', N'SN') IS NULL
BEGIN
    RAISERROR (N'Synonyms in schema [old] not found. Run 00_Migration_Setup.sql first.', 16, 1);
    SET NOEXEC ON;
END
GO

IF COL_LENGTH(N'sfr3.PerformanceMetrics', N'IsCurrent') IS NULL
   OR COL_LENGTH(N'sfr3.ScorecardAggregates', N'IsCurrent') IS NULL
   OR OBJECT_ID(N'sfr3.UQ_PerformanceMetrics_SystemName_Period_Cadence', N'UQ') IS NOT NULL
   OR OBJECT_ID(N'sfr3.UQ_ScorecardAggregates_SystemName_Month_Cadence', N'UQ') IS NOT NULL
BEGIN
    RAISERROR (N'The sfr3 tables still have the old one-row-per-period design. Run Database/Manual/sfr3_align_2_IsCurrent.sql first.', 16, 1);
    SET NOEXEC ON;
END
GO

DECLARE @NotEmpty NVARCHAR(MAX) = N'';
SELECT @NotEmpty += t.TableName + N' (' + CAST(t.RowCnt AS NVARCHAR(20)) + N' rows)  '
FROM (VALUES
        (N'sfr3.ImportBatches',       (SELECT COUNT(*) FROM sfr3.ImportBatches)),
        (N'sfr3.PerformanceMetrics',  (SELECT COUNT(*) FROM sfr3.PerformanceMetrics)),
        (N'sfr3.ScorecardAggregates', (SELECT COUNT(*) FROM sfr3.ScorecardAggregates))
     ) AS t (TableName, RowCnt)
WHERE t.RowCnt > 0;

IF @NotEmpty <> N''
BEGIN
    RAISERROR (N'These sfr3 tables already have data: %s. The migration expects empty tables (see the RESET block at the end).', 16, 1, @NotEmpty);
    SET NOEXEC ON;
END
GO


/* =============================================================================
   2. STAGE THE OLD ROWS  (linked-server reads, no transaction)
   ============================================================================= */
DROP TABLE IF EXISTS #OldMetrics, #OldAggregates;

SELECT [Id], employee_id, name, team, sub_team, start_of_period, cadence, performance_score, notes
INTO   #OldMetrics FROM old.sfr3_performance_metrics;

SELECT [Id], employee_id, name, team, sub_team, [month], scorecard_cadence, performance_score, color
INTO   #OldAggregates FROM old.sfr3_scorecard_aggregate;

PRINT N'Old rows staged.';
GO


/* =============================================================================
   3. TRANSFORM  (values as they are; latest upload per person + period + cadence = current)
   ============================================================================= */
DROP TABLE IF EXISTS #Metrics, #Aggregates;

SELECT  x.*,
        IsCurrent = CASE WHEN ROW_NUMBER() OVER (PARTITION BY UPPER(x.SystemName), x.StartOfPeriod, UPPER(x.Cadence)
                                                 ORDER BY x.MetricId DESC) = 1 THEN 1 ELSE 0 END
INTO    #Metrics
FROM (
    SELECT  [Id]                          AS MetricId,
            employee_id                   AS EmployeeId,
            name                          AS SystemName,
            team                          AS Team,
            sub_team                      AS SubTeam,
            start_of_period               AS OldStartOfPeriod,
            CAST(start_of_period AS DATE) AS StartOfPeriod,
            cadence                       AS Cadence,
            performance_score             AS PerformanceScore,
            notes                         AS Notes
    FROM #OldMetrics
) AS x;

SELECT  x.*,
        IsCurrent = CASE WHEN ROW_NUMBER() OVER (PARTITION BY UPPER(x.SystemName), x.[Month], UPPER(x.ScorecardCadence)
                                                 ORDER BY x.AggregateId DESC) = 1 THEN 1 ELSE 0 END
INTO    #Aggregates
FROM (
    SELECT  [Id]                  AS AggregateId,
            employee_id           AS EmployeeId,
            name                  AS SystemName,
            team                  AS Team,
            sub_team              AS SubTeam,
            CAST([month] AS DATE) AS [Month],
            scorecard_cadence     AS ScorecardCadence,
            performance_score     AS PerformanceScore,
            color                 AS Color
    FROM #OldAggregates
) AS x;
GO


/* =============================================================================
   4. DATA CHECKS  (stop before loading)
   ============================================================================= */
DROP TABLE IF EXISTS #Issues;
CREATE TABLE #Issues (Issue NVARCHAR(200), Detail NVARCHAR(400));

-- 4.1 Required values (NOT NULL in the new tables)
INSERT INTO #Issues SELECT N'sfr3_performance_metrics: name, team, start_of_period or cadence is NULL', CONCAT(N'Id ', MetricId)
FROM #Metrics WHERE SystemName IS NULL OR Team IS NULL OR StartOfPeriod IS NULL OR Cadence IS NULL;
INSERT INTO #Issues SELECT N'sfr3_scorecard_aggregate: name, team, month or scorecard_cadence is NULL', CONCAT(N'Id ', AggregateId)
FROM #Aggregates WHERE SystemName IS NULL OR Team IS NULL OR [Month] IS NULL OR ScorecardCadence IS NULL;

-- 4.2 Lengths of the new columns
INSERT INTO #Issues SELECT N'sfr3_performance_metrics: name > 300 or cadence > 100 characters', CONCAT(N'Id ', MetricId)
FROM #Metrics WHERE LEN(SystemName) > 300 OR LEN(Cadence) > 100;
INSERT INTO #Issues SELECT N'sfr3_scorecard_aggregate: name > 300, cadence > 100 or color > 50 characters', CONCAT(N'Id ', AggregateId)
FROM #Aggregates WHERE LEN(SystemName) > 300 OR LEN(ScorecardCadence) > 100 OR LEN(Color) > 50;

-- 4.3 start_of_period has a time part (it would be cut off by the DATE column)
INSERT INTO #Issues SELECT N'sfr3_performance_metrics: start_of_period has a time part', CONCAT(N'Id ', MetricId, N': ', CONVERT(NVARCHAR(30), OldStartOfPeriod, 121))
FROM #Metrics WHERE CAST(OldStartOfPeriod AS DATETIME2) <> CAST(StartOfPeriod AS DATETIME2);

IF EXISTS (SELECT 1 FROM #Issues)
BEGIN
    SELECT * FROM #Issues ORDER BY Issue, Detail;
    RAISERROR (N'Data checks failed - nothing was written. See the list above.', 16, 1);
    SET NOEXEC ON;
END
GO


/* =============================================================================
   5. LOAD  (one transaction; old ids kept; EVERY row)
   ============================================================================= */
SET XACT_ABORT ON;
BEGIN TRY
    BEGIN TRAN;

    SET IDENTITY_INSERT sfr3.PerformanceMetrics ON;
    INSERT INTO sfr3.PerformanceMetrics (MetricId, SystemName, EmployeeId, Team, SubTeam, StartOfPeriod, Cadence,
                                         PerformanceScore, Notes, IsCurrent)
    SELECT MetricId, SystemName, EmployeeId, Team, SubTeam, StartOfPeriod, Cadence, PerformanceScore, Notes, IsCurrent
    FROM #Metrics;
    SET IDENTITY_INSERT sfr3.PerformanceMetrics OFF;

    SET IDENTITY_INSERT sfr3.ScorecardAggregates ON;
    INSERT INTO sfr3.ScorecardAggregates (AggregateId, SystemName, EmployeeId, Team, SubTeam, [Month], ScorecardCadence,
                                          PerformanceScore, Color, IsCurrent)
    SELECT AggregateId, SystemName, EmployeeId, Team, SubTeam, [Month], ScorecardCadence, PerformanceScore, Color, IsCurrent
    FROM #Aggregates;
    SET IDENTITY_INSERT sfr3.ScorecardAggregates OFF;

    COMMIT;
    PRINT N'SFR3 data loaded - every old row (CreatedAt = migration time: the old tables had no created date).';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK;
    SET NOEXEC ON;   -- nothing was written; skip the report
    THROW;
END CATCH;
GO


/* =============================================================================
   6. REPORT
   ============================================================================= */
SELECT N'sfr3_performance_metrics -> PerformanceMetrics' AS Mapping,
       (SELECT COUNT(*) FROM #Metrics)                                              AS OldRows,
       (SELECT COUNT(*) FROM sfr3.PerformanceMetrics)                               AS NewRows,
       (SELECT COUNT(*) FROM sfr3.PerformanceMetrics WHERE IsCurrent = 1)           AS CurrentRows,
       (SELECT COUNT(*) FROM sfr3.PerformanceMetrics WHERE IsCurrent = 0)           AS OlderUploadCopies,
       (SELECT COUNT(*) FROM sfr3.PerformanceMetrics WHERE ISNULL(EmployeeId, 0) = 0) AS NoEmployee
UNION ALL
SELECT N'sfr3_scorecard_aggregate -> ScorecardAggregates',
       (SELECT COUNT(*) FROM #Aggregates),
       (SELECT COUNT(*) FROM sfr3.ScorecardAggregates),
       (SELECT COUNT(*) FROM sfr3.ScorecardAggregates WHERE IsCurrent = 1),
       (SELECT COUNT(*) FROM sfr3.ScorecardAggregates WHERE IsCurrent = 0),
       (SELECT COUNT(*) FROM sfr3.ScorecardAggregates WHERE ISNULL(EmployeeId, 0) = 0);

-- Exact-copy check: every old row is in the new table with the same values (expect 0 rows)
SELECT N'PerformanceMetrics' AS TableName, o.[Id] AS OldId, N'missing or different' AS Problem
FROM #OldMetrics o
LEFT JOIN sfr3.PerformanceMetrics n ON n.MetricId = o.[Id]
WHERE n.MetricId IS NULL
   OR EXISTS (SELECT o.employee_id, o.name, o.team, o.sub_team, CAST(o.start_of_period AS DATE), o.cadence, o.performance_score, o.notes
              EXCEPT
              SELECT n.EmployeeId, n.SystemName, n.Team, n.SubTeam, n.StartOfPeriod, n.Cadence, n.PerformanceScore, n.Notes)
UNION ALL
SELECT N'ScorecardAggregates', o.[Id], N'missing or different'
FROM #OldAggregates o
LEFT JOIN sfr3.ScorecardAggregates n ON n.AggregateId = o.[Id]
WHERE n.AggregateId IS NULL
   OR EXISTS (SELECT o.employee_id, o.name, o.team, o.sub_team, CAST(o.[month] AS DATE), o.scorecard_cadence, o.performance_score, o.color
              EXCEPT
              SELECT n.EmployeeId, n.SystemName, n.Team, n.SubTeam, n.[Month], n.ScorecardCadence, n.PerformanceScore, n.Color);

-- System names with no employee (as in the old data) - match later via the roster
-- (SFR3_Schema.sql DESIGN NOTES note 2)
SELECT SystemName AS NoEmployeeSystemName, COUNT(*) AS RowsCnt
FROM (SELECT SystemName FROM sfr3.PerformanceMetrics WHERE ISNULL(EmployeeId, 0) = 0
      UNION ALL SELECT SystemName FROM sfr3.ScorecardAggregates WHERE ISNULL(EmployeeId, 0) = 0) u
GROUP BY SystemName
ORDER BY SystemName;
GO

SET NOEXEC OFF;   -- always last
GO


/* =============================================================================
   RESET  (commented out) - empties the sfr3 tables to run again. Before go-live only.
   ============================================================================= */
/*
BEGIN TRAN;
    DELETE FROM sfr3.PerformanceMetrics;
    DELETE FROM sfr3.ScorecardAggregates;
    DELETE FROM sfr3.ImportBatches;
COMMIT;
GO
*/
