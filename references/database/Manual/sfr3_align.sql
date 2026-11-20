/* =============================================================================
   CORETRACK - SFR3 SCHEMA: ALIGN THE MANUALLY CREATED TABLES
   -----------------------------------------------------------------------------
   Database   : [cas.coretrack]
   Schema     : sfr3
   Prepared   : 2026-11-06
   Run on     : the database where Database/Manual/sfr3.sql was run by hand.
   Target     : the same structure as Database/Sql/SFR3_Schema.sql (fresh build).

   What it does (each step is guarded, so the script can be re-run after a
   failure is fixed):
     1  Rename table           ScorecardAggregate -> ScorecardAggregates
     2  Rename columns         Name -> SystemName, CreatedDate -> CreatedAt
     3  Rename PK constraints
     4  Fix ScorecardAggregates.CreatedDate VARCHAR(50) -> CreatedAt DATETIME
     5  Dates                  fill NULL CreatedAt, make NOT NULL with defaults
     6  New table + columns    ImportBatches; ImportBatchId, UpdatedBy/At on both tables
     7  Duplicates             OPTIONAL clean-up block (commented out) - keeps the
                               newest row per person + period + cadence
     8  Data checks            stops before step 9 if NULLs, over-long values or
                               duplicates would break it - fix and re-run
     9  Required / resized     NOT NULL + SystemName 300, Cadence 100, Color 50
    10  Relations              unique keys, foreign keys, indexes
    11  Check                  lists the final columns and foreign keys

   BEFORE YOU RUN: take a backup.

   Not changed: column ORDER. SQL Server appends new columns at the end, so
   the existing tables keep their original column order; only a fresh build
   from SFR3_Schema.sql has the grouped order.
   ============================================================================= */

USE [cas.coretrack];
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
GO


/* =============================================================================
   1. RENAME TABLE
   ============================================================================= */
IF OBJECT_ID(N'sfr3.ScorecardAggregate', N'U') IS NOT NULL AND OBJECT_ID(N'sfr3.ScorecardAggregates', N'U') IS NULL
BEGIN
    EXEC sp_rename N'sfr3.ScorecardAggregate', N'ScorecardAggregates';
    PRINT N'Renamed sfr3.ScorecardAggregate -> ScorecardAggregates';
END
GO


/* =============================================================================
   2. RENAME COLUMNS
   ============================================================================= */
DECLARE @Renames TABLE (Seq INT IDENTITY(1,1), TableName SYSNAME, OldName SYSNAME, NewName SYSNAME);
INSERT INTO @Renames (TableName, OldName, NewName) VALUES
    (N'PerformanceMetrics',  N'Name',        N'SystemName'),
    (N'PerformanceMetrics',  N'CreatedDate', N'CreatedAt'),
    (N'ScorecardAggregates', N'Name',        N'SystemName');
    -- ScorecardAggregates.CreatedDate is converted in step 4 (it is VARCHAR)

DECLARE @Seq INT = 1, @MaxSeq INT = (SELECT MAX(Seq) FROM @Renames),
        @Table SYSNAME, @Old SYSNAME, @New SYSNAME, @Obj NVARCHAR(400);
WHILE @Seq <= @MaxSeq
BEGIN
    SELECT @Table = TableName, @Old = OldName, @New = NewName FROM @Renames WHERE Seq = @Seq;
    IF COL_LENGTH(N'sfr3.' + @Table, @Old) IS NOT NULL AND COL_LENGTH(N'sfr3.' + @Table, @New) IS NULL
    BEGIN
        SET @Obj = N'sfr3.' + QUOTENAME(@Table) + N'.' + QUOTENAME(@Old);
        EXEC sp_rename @objname = @Obj, @newname = @New, @objtype = N'COLUMN';
        PRINT N'Renamed sfr3.' + @Table + N'.' + @Old + N' -> ' + @New;
    END
    SET @Seq += 1;
END
GO


/* =============================================================================
   3. RENAME PRIMARY KEY CONSTRAINTS
   ============================================================================= */
IF OBJECT_ID(N'sfr3.PK_PerformanceMetrics_MetricId') IS NOT NULL AND OBJECT_ID(N'sfr3.PK_PerformanceMetrics') IS NULL
    EXEC sp_rename N'sfr3.PK_PerformanceMetrics_MetricId', N'PK_PerformanceMetrics', N'OBJECT';
IF OBJECT_ID(N'sfr3.PK_ScorecardAggregate_AggregateId') IS NOT NULL AND OBJECT_ID(N'sfr3.PK_ScorecardAggregates') IS NULL
    EXEC sp_rename N'sfr3.PK_ScorecardAggregate_AggregateId', N'PK_ScorecardAggregates', N'OBJECT';
GO


/* =============================================================================
   4. ScorecardAggregates.CreatedDate VARCHAR(50) -> CreatedAt DATETIME
      Values that are not a valid date/time become the run time (and are counted).
   ============================================================================= */
IF COL_LENGTH(N'sfr3.ScorecardAggregates', N'CreatedDate') IS NOT NULL
   AND COL_LENGTH(N'sfr3.ScorecardAggregates', N'CreatedAt') IS NULL
BEGIN
    EXEC (N'ALTER TABLE sfr3.ScorecardAggregates ADD CreatedAt DATETIME NULL;');
    EXEC (N'
        DECLARE @Bad INT = (SELECT COUNT(*) FROM sfr3.ScorecardAggregates
                            WHERE CreatedDate IS NOT NULL AND TRY_CONVERT(DATETIME, CreatedDate) IS NULL);
        UPDATE sfr3.ScorecardAggregates
        SET    CreatedAt = COALESCE(TRY_CONVERT(DATETIME, CreatedDate), GETDATE());
        IF @Bad > 0 PRINT CONCAT(N''ScorecardAggregates: '', @Bad, N'' CreatedDate value(s) were not a date and got the run time.'');');
    EXEC (N'ALTER TABLE sfr3.ScorecardAggregates DROP COLUMN CreatedDate;');
    PRINT N'Converted sfr3.ScorecardAggregates.CreatedDate to CreatedAt DATETIME';
END
GO


/* =============================================================================
   5. DATES: fill NULL CreatedAt, make NOT NULL, add defaults
   ============================================================================= */
DECLARE @Flags TABLE (Seq INT IDENTITY(1,1), TableName SYSNAME, ConstraintName SYSNAME);
INSERT INTO @Flags (TableName, ConstraintName) VALUES
    (N'PerformanceMetrics',  N'DF_PerformanceMetrics_CreatedAt'),
    (N'ScorecardAggregates', N'DF_ScorecardAggregates_CreatedAt');

DECLARE @Seq INT = 1, @MaxSeq INT = (SELECT MAX(Seq) FROM @Flags),
        @Table SYSNAME, @Name SYSNAME, @Sql NVARCHAR(MAX);
WHILE @Seq <= @MaxSeq
BEGIN
    SELECT @Table = TableName, @Name = ConstraintName FROM @Flags WHERE Seq = @Seq;

    IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'sfr3.' + @Table) AND name = N'CreatedAt' AND is_nullable = 1)
    BEGIN
        SET @Sql = N'UPDATE sfr3.' + QUOTENAME(@Table) + N' SET CreatedAt = GETDATE() WHERE CreatedAt IS NULL;';
        EXEC (@Sql);
        SET @Sql = N'ALTER TABLE sfr3.' + QUOTENAME(@Table) + N' ALTER COLUMN CreatedAt DATETIME NOT NULL;';
        EXEC (@Sql);
        PRINT N'sfr3.' + @Table + N'.CreatedAt is now NOT NULL';
    END

    IF NOT EXISTS (SELECT 1 FROM sys.default_constraints dc
                   JOIN sys.columns c ON c.object_id = dc.parent_object_id AND c.column_id = dc.parent_column_id
                   WHERE dc.parent_object_id = OBJECT_ID(N'sfr3.' + @Table) AND c.name = N'CreatedAt')
    BEGIN
        SET @Sql = N'ALTER TABLE sfr3.' + QUOTENAME(@Table) + N' ADD CONSTRAINT ' + QUOTENAME(@Name)
                 + N' DEFAULT (GETDATE()) FOR CreatedAt;';
        EXEC (@Sql);
        PRINT N'Added ' + @Name;
    END
    SET @Seq += 1;
END
GO


/* =============================================================================
   6. NEW TABLE + NEW COLUMNS
   ============================================================================= */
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
        RowsUpdated     INT               NOT NULL CONSTRAINT DF_ImportBatches_RowsUpdated   DEFAULT (0),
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
    PRINT N'Created sfr3.ImportBatches';
END
GO

DECLARE @Columns TABLE (Seq INT IDENTITY(1,1), TableName SYSNAME, ColumnName SYSNAME, Definition NVARCHAR(300));
INSERT INTO @Columns (TableName, ColumnName, Definition) VALUES
    (N'PerformanceMetrics',  N'ImportBatchId', N'INT NULL'),
    (N'PerformanceMetrics',  N'UpdatedBy',     N'INT NULL'),
    (N'PerformanceMetrics',  N'UpdatedAt',     N'DATETIME NULL'),
    (N'ScorecardAggregates', N'ImportBatchId', N'INT NULL'),
    (N'ScorecardAggregates', N'UpdatedBy',     N'INT NULL'),
    (N'ScorecardAggregates', N'UpdatedAt',     N'DATETIME NULL');

DECLARE @Seq INT = 1, @MaxSeq INT = (SELECT MAX(Seq) FROM @Columns),
        @Table SYSNAME, @Col SYSNAME, @Def NVARCHAR(300), @Sql NVARCHAR(MAX);
WHILE @Seq <= @MaxSeq
BEGIN
    SELECT @Table = TableName, @Col = ColumnName, @Def = Definition FROM @Columns WHERE Seq = @Seq;
    IF COL_LENGTH(N'sfr3.' + @Table, @Col) IS NULL
    BEGIN
        SET @Sql = N'ALTER TABLE sfr3.' + QUOTENAME(@Table) + N' ADD ' + QUOTENAME(@Col) + N' ' + @Def + N';';
        EXEC (@Sql);
        PRINT N'Added sfr3.' + @Table + N'.' + @Col;
    END
    SET @Seq += 1;
END
GO


/* =============================================================================
   7. DUPLICATES - OPTIONAL CLEAN-UP
   The old imports only inserted, so a period uploaded twice exists twice. Step 8
   lists those duplicates and stops. To keep the NEWEST row (highest id) per
   person + period + cadence and delete the older copies, uncomment this block
   and run the script again.
   ============================================================================= */
/*
BEGIN TRAN;

    WITH d AS (
        SELECT MetricId,
               ROW_NUMBER() OVER (PARTITION BY UPPER(LTRIM(RTRIM(SystemName))), StartOfPeriod, LTRIM(RTRIM(Cadence))
                                  ORDER BY MetricId DESC) AS rn
        FROM sfr3.PerformanceMetrics
    )
    DELETE FROM d WHERE rn > 1;
    PRINT CONCAT(N'PerformanceMetrics: removed ', @@ROWCOUNT, N' older duplicate row(s).');

    WITH d AS (
        SELECT AggregateId,
               ROW_NUMBER() OVER (PARTITION BY UPPER(LTRIM(RTRIM(SystemName))), Month, LTRIM(RTRIM(ScorecardCadence))
                                  ORDER BY AggregateId DESC) AS rn
        FROM sfr3.ScorecardAggregates
    )
    DELETE FROM d WHERE rn > 1;
    PRINT CONCAT(N'ScorecardAggregates: removed ', @@ROWCOUNT, N' older duplicate row(s).');

COMMIT;
GO
*/


/* =============================================================================
   8. DATA CHECKS  (anything listed here would make steps 9-10 fail - fix and re-run)
   ============================================================================= */
DECLARE @Issues TABLE (Issue NVARCHAR(200), Detail NVARCHAR(400));

-- 8.1 Required values
INSERT INTO @Issues SELECT N'PerformanceMetrics: system name, team, start of period or cadence missing', CONCAT(N'MetricId ', MetricId)
FROM sfr3.PerformanceMetrics
WHERE NULLIF(LTRIM(RTRIM(SystemName)), N'') IS NULL OR NULLIF(LTRIM(RTRIM(Team)), N'') IS NULL
   OR StartOfPeriod IS NULL OR NULLIF(LTRIM(RTRIM(Cadence)), N'') IS NULL;

INSERT INTO @Issues SELECT N'ScorecardAggregates: system name, team, month or cadence missing', CONCAT(N'AggregateId ', AggregateId)
FROM sfr3.ScorecardAggregates
WHERE NULLIF(LTRIM(RTRIM(SystemName)), N'') IS NULL OR NULLIF(LTRIM(RTRIM(Team)), N'') IS NULL
   OR Month IS NULL OR NULLIF(LTRIM(RTRIM(ScorecardCadence)), N'') IS NULL;

-- 8.2 Values longer than the new sizes
INSERT INTO @Issues SELECT N'PerformanceMetrics: system name > 300 or cadence > 100 characters', CONCAT(N'MetricId ', MetricId)
FROM sfr3.PerformanceMetrics WHERE LEN(SystemName) > 300 OR LEN(Cadence) > 100;

INSERT INTO @Issues SELECT N'ScorecardAggregates: system name > 300, cadence > 100 or color > 50 characters', CONCAT(N'AggregateId ', AggregateId)
FROM sfr3.ScorecardAggregates WHERE LEN(SystemName) > 300 OR LEN(ScorecardCadence) > 100 OR LEN(Color) > 50;

-- 8.3 Duplicates (see step 7 for the optional clean-up)
INSERT INTO @Issues SELECT N'PerformanceMetrics: same person + start of period + cadence more than once (re-upload?)',
       CONCAT(SystemName, N' | ', StartOfPeriod, N' | ', Cadence, N' | ', COUNT(*), N' rows')
FROM sfr3.PerformanceMetrics
GROUP BY SystemName, StartOfPeriod, Cadence HAVING COUNT(*) > 1;

INSERT INTO @Issues SELECT N'ScorecardAggregates: same person + month + cadence more than once (re-upload?)',
       CONCAT(SystemName, N' | ', Month, N' | ', ScorecardCadence, N' | ', COUNT(*), N' rows')
FROM sfr3.ScorecardAggregates
GROUP BY SystemName, Month, ScorecardCadence HAVING COUNT(*) > 1;

IF EXISTS (SELECT 1 FROM @Issues)
BEGIN
    SELECT * FROM @Issues ORDER BY Issue, Detail;
    RAISERROR (N'Data checks failed - see the list above. Fix the rows (or use step 7 for duplicates) and re-run this script.', 16, 1);
    SET NOEXEC ON;   -- skip steps 9-11
END
GO


/* =============================================================================
   9. REQUIRED / RESIZED COLUMNS
   ============================================================================= */
-- MaxLength is in bytes as sys.columns stores it (NVARCHAR(300) = 600); NULL = not checked (DATE).
DECLARE @Required TABLE (Seq INT IDENTITY(1,1), TableName SYSNAME, ColumnName SYSNAME, DataType NVARCHAR(50),
                         BaseType SYSNAME, MaxLength SMALLINT, IsNullable BIT);
INSERT INTO @Required (TableName, ColumnName, DataType, BaseType, MaxLength, IsNullable) VALUES
    (N'PerformanceMetrics',  N'SystemName',       N'NVARCHAR(300)', N'nvarchar', 600,  0),
    (N'PerformanceMetrics',  N'Team',             N'NVARCHAR(500)', N'nvarchar', 1000, 0),
    (N'PerformanceMetrics',  N'StartOfPeriod',    N'DATE',          N'date',     NULL, 0),
    (N'PerformanceMetrics',  N'Cadence',          N'NVARCHAR(100)', N'nvarchar', 200,  0),
    (N'ScorecardAggregates', N'SystemName',       N'NVARCHAR(300)', N'nvarchar', 600,  0),
    (N'ScorecardAggregates', N'Team',             N'NVARCHAR(500)', N'nvarchar', 1000, 0),
    (N'ScorecardAggregates', N'Month',            N'DATE',          N'date',     NULL, 0),
    (N'ScorecardAggregates', N'ScorecardCadence', N'NVARCHAR(100)', N'nvarchar', 200,  0),
    (N'ScorecardAggregates', N'Color',            N'NVARCHAR(50)',  N'nvarchar', 100,  1);

DECLARE @Seq INT = 1, @MaxSeq INT = (SELECT MAX(Seq) FROM @Required),
        @Table SYSNAME, @Col SYSNAME, @Type NVARCHAR(50), @Base SYSNAME, @Len SMALLINT, @Nullable BIT, @Sql NVARCHAR(MAX);
WHILE @Seq <= @MaxSeq
BEGIN
    SELECT @Table = TableName, @Col = ColumnName, @Type = DataType, @Base = BaseType, @Len = MaxLength, @Nullable = IsNullable
    FROM @Required WHERE Seq = @Seq;

    -- Only when the column is not already in its target shape (an ALTER would fail once step 10's keys exist)
    IF EXISTS (SELECT 1 FROM sys.columns
               WHERE object_id = OBJECT_ID(N'sfr3.' + @Table) AND name = @Col
                 AND (TYPE_NAME(system_type_id) <> @Base
                      OR (@Len IS NOT NULL AND max_length <> @Len)
                      OR is_nullable <> @Nullable))
    BEGIN
        SET @Sql = N'ALTER TABLE sfr3.' + QUOTENAME(@Table) + N' ALTER COLUMN ' + QUOTENAME(@Col) + N' ' + @Type
                 + CASE WHEN @Nullable = 1 THEN N' NULL;' ELSE N' NOT NULL;' END;
        EXEC (@Sql);
        PRINT N'sfr3.' + @Table + N'.' + @Col + N' is now ' + @Type + CASE WHEN @Nullable = 1 THEN N' NULL' ELSE N' NOT NULL' END;
    END
    SET @Seq += 1;
END
GO


/* =============================================================================
   10. RELATIONS: UNIQUE KEYS, FOREIGN KEYS, INDEXES
   ============================================================================= */
IF OBJECT_ID(N'sfr3.UQ_PerformanceMetrics_SystemName_Period_Cadence', N'UQ') IS NULL
    ALTER TABLE sfr3.PerformanceMetrics ADD CONSTRAINT UQ_PerformanceMetrics_SystemName_Period_Cadence
        UNIQUE (SystemName, StartOfPeriod, Cadence);
IF OBJECT_ID(N'sfr3.UQ_ScorecardAggregates_SystemName_Month_Cadence', N'UQ') IS NULL
    ALTER TABLE sfr3.ScorecardAggregates ADD CONSTRAINT UQ_ScorecardAggregates_SystemName_Month_Cadence
        UNIQUE (SystemName, Month, ScorecardCadence);
GO

IF OBJECT_ID(N'sfr3.FK_PerformanceMetrics_ImportBatches', N'F') IS NULL
    ALTER TABLE sfr3.PerformanceMetrics ADD CONSTRAINT FK_PerformanceMetrics_ImportBatches
        FOREIGN KEY (ImportBatchId) REFERENCES sfr3.ImportBatches (ImportBatchId);
IF OBJECT_ID(N'sfr3.FK_ScorecardAggregates_ImportBatches', N'F') IS NULL
    ALTER TABLE sfr3.ScorecardAggregates ADD CONSTRAINT FK_ScorecardAggregates_ImportBatches
        FOREIGN KEY (ImportBatchId) REFERENCES sfr3.ImportBatches (ImportBatchId);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_PerformanceMetrics_EmployeeId_Period' AND object_id = OBJECT_ID(N'sfr3.PerformanceMetrics'))
    CREATE INDEX IX_PerformanceMetrics_EmployeeId_Period ON sfr3.PerformanceMetrics (EmployeeId, StartOfPeriod);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_PerformanceMetrics_Period_Cadence' AND object_id = OBJECT_ID(N'sfr3.PerformanceMetrics'))
    CREATE INDEX IX_PerformanceMetrics_Period_Cadence ON sfr3.PerformanceMetrics (StartOfPeriod, Cadence);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_PerformanceMetrics_ImportBatchId' AND object_id = OBJECT_ID(N'sfr3.PerformanceMetrics'))
    CREATE INDEX IX_PerformanceMetrics_ImportBatchId ON sfr3.PerformanceMetrics (ImportBatchId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ScorecardAggregates_EmployeeId_Month' AND object_id = OBJECT_ID(N'sfr3.ScorecardAggregates'))
    CREATE INDEX IX_ScorecardAggregates_EmployeeId_Month ON sfr3.ScorecardAggregates (EmployeeId, Month);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ScorecardAggregates_Month_Cadence' AND object_id = OBJECT_ID(N'sfr3.ScorecardAggregates'))
    CREATE INDEX IX_ScorecardAggregates_Month_Cadence ON sfr3.ScorecardAggregates (Month, ScorecardCadence);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ScorecardAggregates_ImportBatchId' AND object_id = OBJECT_ID(N'sfr3.ScorecardAggregates'))
    CREATE INDEX IX_ScorecardAggregates_ImportBatchId ON sfr3.ScorecardAggregates (ImportBatchId);
GO


SET NOEXEC OFF;
GO

/* =============================================================================
   11. CHECK  (compare with SFR3_Schema.sql; column order will differ - see header)
   ============================================================================= */
SELECT t.name AS TableName, c.column_id, c.name AS ColumnName,
       TYPE_NAME(c.user_type_id) AS DataType, c.max_length, c.is_nullable
FROM sys.tables t
JOIN sys.columns c ON c.object_id = t.object_id
WHERE t.schema_id = SCHEMA_ID(N'sfr3')
ORDER BY t.name, c.column_id;

SELECT OBJECT_NAME(f.parent_object_id) AS TableName, f.name AS ForeignKeyName,
       OBJECT_NAME(f.referenced_object_id) AS ReferencedTable
FROM sys.foreign_keys f
WHERE f.schema_id = SCHEMA_ID(N'sfr3')
ORDER BY TableName, ForeignKeyName;
GO
