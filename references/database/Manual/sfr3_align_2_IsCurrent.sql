/* =============================================================================
   CORETRACK - SFR3 ALIGN 2: KEEP EVERY UPLOAD (IsCurrent)          2026-11-18
   -----------------------------------------------------------------------------
   Database   : [cas.coretrack]   Schema: sfr3
   Run after  : Manual/sfr3_align.sql (already run)
   Matches    : Sql/SFR3_Schema.sql (DESIGN NOTES note 3, revised 2026-11-18)

   Why (Ralph's decision, 2026-11-18): the migration must copy EVERY old SFR3
   row exactly, including the duplicate copies that re-uploads created. The
   tables therefore can no longer be unique on person + period + cadence.

   What it does
     1  Adds IsCurrent BIT NOT NULL DEFAULT 1 to PerformanceMetrics and
        ScorecardAggregates (1 = the copy in use for that person + period +
        cadence; 0 = an older upload kept for history).
     2  Replaces the unique constraints
          UQ_PerformanceMetrics_SystemName_Period_Cadence
          UQ_ScorecardAggregates_SystemName_Month_Cadence
        with FILTERED unique indexes (WHERE IsCurrent = 1): any number of
        older copies, but only one current copy per person + period + cadence.
     3  Lists the result.

   Re-runnable: every step is guarded. Existing rows get IsCurrent = 1.
   ============================================================================= */

USE [cas.coretrack];
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;      -- these SET options are required for filtered indexes
GO

/* 1. IsCurrent ---------------------------------------------------------------- */
IF COL_LENGTH(N'sfr3.PerformanceMetrics', N'IsCurrent') IS NULL
    ALTER TABLE sfr3.PerformanceMetrics
        ADD IsCurrent BIT NOT NULL CONSTRAINT DF_PerformanceMetrics_IsCurrent DEFAULT (1);
GO
IF COL_LENGTH(N'sfr3.ScorecardAggregates', N'IsCurrent') IS NULL
    ALTER TABLE sfr3.ScorecardAggregates
        ADD IsCurrent BIT NOT NULL CONSTRAINT DF_ScorecardAggregates_IsCurrent DEFAULT (1);
GO

/* 2. Unique only among CURRENT rows -------------------------------------------- */
IF OBJECT_ID(N'sfr3.UQ_PerformanceMetrics_SystemName_Period_Cadence', N'UQ') IS NOT NULL
    ALTER TABLE sfr3.PerformanceMetrics DROP CONSTRAINT UQ_PerformanceMetrics_SystemName_Period_Cadence;
GO
IF OBJECT_ID(N'sfr3.UQ_ScorecardAggregates_SystemName_Month_Cadence', N'UQ') IS NOT NULL
    ALTER TABLE sfr3.ScorecardAggregates DROP CONSTRAINT UQ_ScorecardAggregates_SystemName_Month_Cadence;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'sfr3.PerformanceMetrics')
                                         AND name = N'UX_PerformanceMetrics_Current_SystemName_Period_Cadence')
    CREATE UNIQUE INDEX UX_PerformanceMetrics_Current_SystemName_Period_Cadence
        ON sfr3.PerformanceMetrics (SystemName, StartOfPeriod, Cadence)
        WHERE IsCurrent = 1;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'sfr3.ScorecardAggregates')
                                         AND name = N'UX_ScorecardAggregates_Current_SystemName_Month_Cadence')
    CREATE UNIQUE INDEX UX_ScorecardAggregates_Current_SystemName_Month_Cadence
        ON sfr3.ScorecardAggregates (SystemName, Month, ScorecardCadence)
        WHERE IsCurrent = 1;
GO

/* 3. Check --------------------------------------------------------------------- */
SELECT OBJECT_NAME(i.object_id) AS TableName, i.name AS IndexName, i.is_unique, i.filter_definition
FROM sys.indexes i
WHERE i.object_id IN (OBJECT_ID(N'sfr3.PerformanceMetrics'), OBJECT_ID(N'sfr3.ScorecardAggregates'))
  AND i.name LIKE N'UX[_]%'
UNION ALL
SELECT OBJECT_NAME(c.parent_object_id), c.name, 1, N'(old unique constraint - should NOT be listed)'
FROM sys.key_constraints c
WHERE c.type = N'UQ'
  AND c.parent_object_id IN (OBJECT_ID(N'sfr3.PerformanceMetrics'), OBJECT_ID(N'sfr3.ScorecardAggregates'));
GO
