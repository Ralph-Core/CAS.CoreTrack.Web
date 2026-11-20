/* =============================================================================
   CORETRACK - SFR3 (AMERICAN AVE) MODULE
   -----------------------------------------------------------------------------
   Database   : [cas.coretrack]
   Schema     : sfr3
   Convention : PascalCase tables and columns; no "Sfr3" prefix on table names
                because the sfr3 schema already says it
   Prepared   : 2026-11-06
   Basis      : Database/Manual/sfr3.sql (tables created by hand) +
                core-ops-portal @ e795ed3 (sfr3_* tables, Sfr3Controller and
                Sfr3ScorecardAggregateController imports, Sfr3*Repository,
                EmployeeSummaryReportRepository)

   This is the FRESH-BUILD version. For the tables already created by hand in
   the database, run Database/Manual/sfr3_align.sql and then
   Database/Manual/sfr3_align_2_IsCurrent.sql instead - they rename and
   reshape them to match this file.
   Revised    : 2026-11-18 - IsCurrent + filtered unique indexes (note 3)

   Old DB (dbo)                Manual sfr3.sql              sfr3 (this file)
   --------------------------  ---------------------------  ------------------------------
   sfr3_performance_metrics    sfr3.PerformanceMetrics      sfr3.PerformanceMetrics
   sfr3_scorecard_aggregate    sfr3.ScorecardAggregate      sfr3.ScorecardAggregates
   sfr3_system_details         (not created)                (dropped - Ralph's decision: the SFR3
                                                             system name now comes from
                                                             app.EmployeeRosters.EmployeeSystemName)
   (none - uploads not tracked) -                           sfr3.ImportBatches   NEW

   How the tables relate (all inside sfr3):

     ImportBatches 1--* PerformanceMetrics     weekly scores from the SFR3 export
     ImportBatches 1--* ScorecardAggregates    monthly scorecard from the SFR3 export

   Used by: scr.ScoreRecords / pev.ScoreRecords snapshot these rows
   (ScoreSources SFR3_PERFORMANCE_METRIC / SFR3_SCORECARD_AGGREGATE, SourceRecordId).

   Relations to other schemas are left for the cross-schema pass:
     - EmployeeId              -> the employee (matched on import, see note 2)
     - SystemName              <- app.EmployeeRosters.EmployeeSystemName (how EmployeeId is found)
     - ImportedBy / CreatedBy  -> the uploading user

   Run order (this file, top to bottom):
     1  Schema
     2  Uploads                ImportBatches
     3  Scores                 PerformanceMetrics, ScorecardAggregates

   Re-runnable: every CREATE is guarded.
   ============================================================================= */

/* =============================================================================
   DESIGN NOTES - NEW TABLES / CHANGES: WHAT THEY ARE FOR AND WHAT THEY IMPROVE
   -----------------------------------------------------------------------------
   1) sfr3.ImportBatches   (NEW: one row per Excel upload)
      Before : An upload was not recorded anywhere. Rows with problems (bad
               date, missing TEAM) were collected in an "errors" list that the
               import endpoints never returned, so they were dropped silently.
      Use    : Create the batch first, stamp ImportBatchId on every row it
               writes, then save the counts and the errors:
                 RowsRead, RowsImported, RowsUpdated (re-uploaded periods: the
                 old current copy set to IsCurrent = 0, see note 3),
                 RowsUnmatched (no employee found for the system name),
                 RowsRejected + ErrorsJson.
      Improves:
               - "Who uploaded the March scorecard, and from which file?"
               - A bad upload can be found and reversed by its ImportBatchId.
               - Rejected rows are visible instead of silently lost.
      Later  : (deferred by Ralph, 2026-11-18) keep the uploaded file itself on
               the CoreTrack server - StoredFileName, StoragePath, FileHash
               (same file uploaded twice), FilePurgedAt; RowsUpdated ->
               RowsReplaced. Ready to run when needed:
               Database/Manual/Deferred/sfr3_align_3_FileStorage.sql
               (copy its columns into section 2.1 of this file at the same time).

   2) System name -> employee now comes from app.EmployeeRosters
      Before : sfr3_system_details (EmployeeId, SystemName) mapped the NAME in
               the SFR3 file to an employee; a name with no match was saved with
               EmployeeId NULL; duplicates silently took the first match.
      Use    : On import, match SystemName (case-insensitive, trimmed) to the
               ACTIVE roster row's EmployeeSystemName. Rows saved before an
               employee's system name was added can be matched later:
                   UPDATE m SET m.EmployeeId = r.EmployeeId
                   FROM sfr3.PerformanceMetrics m
                   JOIN app.EmployeeRosters r
                     ON r.IsActive = 1
                    AND UPPER(LTRIM(RTRIM(r.EmployeeSystemName))) = UPPER(m.SystemName)
                   WHERE m.EmployeeId IS NULL;
      Improves: One place to maintain team, team lead AND SFR3 name per
               employee. (Recommended in app, not done here: a filtered unique
               index on app.EmployeeRosters (EmployeeSystemName) WHERE
               IsActive = 1, so one system name can't match two employees.)

   3) Re-uploads are kept, but only one copy is CURRENT   (IsCurrent + filtered
      unique indexes)   - revised 2026-11-18 (Ralph: keep every old row exactly)
      Before : Both imports only inserted (AddRange). Uploading the same week or
               month twice doubled every row, and the Scorecard / Performance
               Evaluation summaries then listed each score twice.
      Use    : IsCurrent = 1 marks the copy in use for a person + period +
               cadence; older uploads stay with IsCurrent = 0. Filtered unique
               indexes allow only ONE current copy:
                 PerformanceMetrics  (SystemName, StartOfPeriod, Cadence)    WHERE IsCurrent = 1
                 ScorecardAggregates (SystemName, Month, ScorecardCadence)   WHERE IsCurrent = 1
               On re-upload the import, in one transaction, sets IsCurrent = 0
               on the matching current row and INSERTs the new row (IsCurrent = 1,
               new ImportBatchId). Summaries read WHERE IsCurrent = 1.
               The migration copies every old row (old ids kept); per person +
               period + cadence the highest old id is current.
      Improves: Each person has one score in use per period and cadence, while
               every upload stays on record (who changed a score, and when, via
               ImportBatchId) - nothing from the old system is dropped.
      If not needed: older copies can be removed with
                 DELETE FROM sfr3.PerformanceMetrics WHERE IsCurrent = 0;

   4) Column fixes
      - Name -> SystemName (it is the name in the SFR3 system, not the HR name).
      - ScorecardAggregate -> ScorecardAggregates (plural, like other tables).
      - ScorecardAggregates.CreatedDate was VARCHAR(50) -> CreatedAt DATETIME.
      - CreatedDate -> CreatedAt; UpdatedBy / UpdatedAt added (set when a
        re-upload marks the copy IsCurrent = 0).
      - Required by the import, now NOT NULL: SystemName, Team, the period
        (StartOfPeriod / Month) and the cadence.
      - SystemName NVARCHAR(300), Cadence NVARCHAR(100), Color NVARCHAR(50):
        sized so the unique indexes fit (the old NVARCHAR(500)s did not).

   Possible later: a Cadences lookup (e.g. Weekly / Monthly) if the export's
   cadence values need to be controlled.
   ============================================================================= */

USE [cas.coretrack];
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

/* =============================================================================
   1. SCHEMA
   ============================================================================= */
IF SCHEMA_ID(N'sfr3') IS NULL
    EXEC (N'CREATE SCHEMA sfr3 AUTHORIZATION dbo;');
GO


/* =============================================================================
   2. UPLOADS
   ============================================================================= */

/* -----------------------------------------------------------------------------
   2.1 sfr3.ImportBatches  (NEW)
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'sfr3.ImportBatches', N'U') IS NULL
BEGIN
    CREATE TABLE sfr3.ImportBatches
    (
        ImportBatchId   INT IDENTITY(1,1) NOT NULL,

        -- Upload
        ImportType      NVARCHAR(50)      NOT NULL,      -- 'PERFORMANCE_METRICS', 'SCORECARD_AGGREGATES'
        FileName        NVARCHAR(500)     NOT NULL,

        -- Result
        RowsRead        INT               NOT NULL CONSTRAINT DF_ImportBatches_RowsRead      DEFAULT (0),
        RowsImported    INT               NOT NULL CONSTRAINT DF_ImportBatches_RowsImported  DEFAULT (0),
        RowsUpdated     INT               NOT NULL CONSTRAINT DF_ImportBatches_RowsUpdated   DEFAULT (0),   -- re-uploaded periods (old copy -> IsCurrent = 0)
        RowsUnmatched   INT               NOT NULL CONSTRAINT DF_ImportBatches_RowsUnmatched DEFAULT (0),
        RowsRejected    INT               NOT NULL CONSTRAINT DF_ImportBatches_RowsRejected  DEFAULT (0),
        ErrorsJson      NVARCHAR(MAX)     NULL,

        -- Who / when
        ImportedBy      INT               NOT NULL,
        ImportedAt      DATETIME          NOT NULL CONSTRAINT DF_ImportBatches_ImportedAt    DEFAULT (GETDATE()),

        CONSTRAINT PK_ImportBatches PRIMARY KEY (ImportBatchId),
        CONSTRAINT CK_ImportBatches_ImportType
            CHECK (ImportType IN (N'PERFORMANCE_METRICS', N'SCORECARD_AGGREGATES')),
        CONSTRAINT CK_ImportBatches_Counts
            CHECK (RowsRead >= 0 AND RowsImported >= 0 AND RowsUpdated >= 0 AND RowsUnmatched >= 0 AND RowsRejected >= 0)
    );

    CREATE INDEX IX_ImportBatches_Type_ImportedAt ON sfr3.ImportBatches (ImportType, ImportedAt DESC);
END
GO


/* =============================================================================
   3. SCORES
   ============================================================================= */

/* -----------------------------------------------------------------------------
   3.1 sfr3.PerformanceMetrics  (rows of the performance-metrics export)
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'sfr3.PerformanceMetrics', N'U') IS NULL
BEGIN
    CREATE TABLE sfr3.PerformanceMetrics
    (
        MetricId          INT IDENTITY(1,1) NOT NULL,
        ImportBatchId     INT               NULL,        -- NEW (NULL = loaded before batches existed)

        -- Person (as named in SFR3, + matched employee)
        SystemName        NVARCHAR(300)     NOT NULL,    -- was Name
        EmployeeId        INT               NULL,        -- NULL = no roster match yet
        Team              NVARCHAR(500)     NOT NULL,
        SubTeam           NVARCHAR(500)     NULL,

        -- Period
        StartOfPeriod     DATE              NOT NULL,
        Cadence           NVARCHAR(100)     NOT NULL,

        -- Score
        PerformanceScore  DECIMAL(6,3)      NULL,
        Notes             NVARCHAR(MAX)     NULL,
        IsCurrent         BIT               NOT NULL CONSTRAINT DF_PerformanceMetrics_IsCurrent DEFAULT (1),   -- NEW: 0 = older upload kept for history (note 3)

        -- Audit
        CreatedBy         INT               NULL,
        CreatedAt         DATETIME          NOT NULL CONSTRAINT DF_PerformanceMetrics_CreatedAt DEFAULT (GETDATE()),   -- was CreatedDate
        UpdatedBy         INT               NULL,        -- NEW (re-upload)
        UpdatedAt         DATETIME          NULL,        -- NEW

        CONSTRAINT PK_PerformanceMetrics PRIMARY KEY (MetricId),
        CONSTRAINT FK_PerformanceMetrics_ImportBatches
            FOREIGN KEY (ImportBatchId) REFERENCES sfr3.ImportBatches (ImportBatchId)
    );

    CREATE INDEX IX_PerformanceMetrics_EmployeeId_Period ON sfr3.PerformanceMetrics (EmployeeId, StartOfPeriod);   -- scr / pev summaries
    CREATE INDEX IX_PerformanceMetrics_Period_Cadence    ON sfr3.PerformanceMetrics (StartOfPeriod, Cadence);      -- dashboard filters
    CREATE INDEX IX_PerformanceMetrics_ImportBatchId     ON sfr3.PerformanceMetrics (ImportBatchId);
    CREATE UNIQUE INDEX UX_PerformanceMetrics_Current_SystemName_Period_Cadence                                     -- one CURRENT copy (note 3)
        ON sfr3.PerformanceMetrics (SystemName, StartOfPeriod, Cadence) WHERE IsCurrent = 1;
END
GO

/* -----------------------------------------------------------------------------
   3.2 sfr3.ScorecardAggregates  (rows of the monthly scorecard export)
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'sfr3.ScorecardAggregates', N'U') IS NULL
BEGIN
    CREATE TABLE sfr3.ScorecardAggregates
    (
        AggregateId       INT IDENTITY(1,1) NOT NULL,
        ImportBatchId     INT               NULL,        -- NEW

        -- Person (as named in SFR3, + matched employee)
        SystemName        NVARCHAR(300)     NOT NULL,    -- was Name
        EmployeeId        INT               NULL,        -- NULL = no roster match yet
        Team              NVARCHAR(500)     NOT NULL,
        SubTeam           NVARCHAR(500)     NULL,

        -- Period
        Month             DATE              NOT NULL,
        ScorecardCadence  NVARCHAR(100)     NOT NULL,

        -- Score
        PerformanceScore  DECIMAL(6,3)      NULL,
        Color             NVARCHAR(50)      NULL,
        IsCurrent         BIT               NOT NULL CONSTRAINT DF_ScorecardAggregates_IsCurrent DEFAULT (1),  -- NEW: 0 = older upload kept for history (note 3)

        -- Audit
        CreatedBy         INT               NULL,
        CreatedAt         DATETIME          NOT NULL CONSTRAINT DF_ScorecardAggregates_CreatedAt DEFAULT (GETDATE()),   -- was CreatedDate VARCHAR(50)
        UpdatedBy         INT               NULL,        -- NEW
        UpdatedAt         DATETIME          NULL,        -- NEW

        CONSTRAINT PK_ScorecardAggregates PRIMARY KEY (AggregateId),
        CONSTRAINT FK_ScorecardAggregates_ImportBatches
            FOREIGN KEY (ImportBatchId) REFERENCES sfr3.ImportBatches (ImportBatchId)
    );

    CREATE INDEX IX_ScorecardAggregates_EmployeeId_Month ON sfr3.ScorecardAggregates (EmployeeId, Month);         -- scr / pev summaries
    CREATE INDEX IX_ScorecardAggregates_Month_Cadence    ON sfr3.ScorecardAggregates (Month, ScorecardCadence);   -- dashboard filters
    CREATE INDEX IX_ScorecardAggregates_ImportBatchId    ON sfr3.ScorecardAggregates (ImportBatchId);
    CREATE UNIQUE INDEX UX_ScorecardAggregates_Current_SystemName_Month_Cadence                                     -- one CURRENT copy (note 3)
        ON sfr3.ScorecardAggregates (SystemName, Month, ScorecardCadence) WHERE IsCurrent = 1;
END
GO


/* =============================================================================
   QUICK CHECK  (expect 3 tables)
   ============================================================================= */
SELECT t.name AS TableName
FROM sys.tables t
WHERE t.schema_id = SCHEMA_ID(N'sfr3')
ORDER BY t.name;
GO
