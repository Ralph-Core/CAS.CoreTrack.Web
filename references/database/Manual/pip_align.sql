/* =============================================================================
   CORETRACK - PIP SCHEMA: ALIGN THE MANUALLY CREATED TABLES
   -----------------------------------------------------------------------------
   Database   : [cas.coretrack]
   Schema     : pip
   Prepared   : 2026-11-06
   Run on     : the database where Database/Manual/pip.sql was run by hand.
   Target     : the same structure as Database/Sql/PIP_Schema.sql (fresh build).

   What it does (each step is guarded, so the script can be re-run after a
   failure is fixed):
     1  Rename columns         PipSessionId -> SessionId, LogId -> WeeklyCheckInId,
                               Pip* prefixes dropped, CreatedDate -> CreatedAt, ...
     2  Rename constraints     PKs and the two system-named IsDeleted defaults
     3  Fix column types       ReviewObjectives.Description INT -> NVARCHAR(MAX),
                               Sessions.ReviewLength DECIMAL(18,0) -> DECIMAL(5,2)
     4  Flags and dates        fill NULL IsActive / IsDeleted / CreatedAt, make them
                               NOT NULL with defaults
     5  Add new columns        StatusCode, DisplayOrder, IsActive, DepartmentId,
                               UpdatedBy/At, ObjectiveName snapshot (+ back-fill)
     6  New table              pip.WeeklyCheckInSignatures
     7  Data checks            stops before step 8 if NULLs, duplicates or orphans
                               would break it - fix the listed rows and re-run
     8  Move check-in signatures from the inline columns into
                               WeeklyCheckInSignatures, then drop the 7 inline columns
     9  Required columns       NOT NULL on names, ids, signatures
    10  Relations              unique constraints, foreign keys (incl. the composite
                               check-in key), CHECKs, indexes
    11  Check                  lists the final columns and foreign keys

   BEFORE YOU RUN: take a backup. Step 8 drops the inline signature columns
   after copying them.

   Not changed: column ORDER. SQL Server appends new columns at the end, so
   the existing tables keep their original column order; only a fresh build
   from PIP_Schema.sql has the grouped order.
   ============================================================================= */

USE [cas.coretrack];
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
GO


/* =============================================================================
   1. RENAME COLUMNS
   ============================================================================= */
DECLARE @Renames TABLE (Seq INT IDENTITY(1,1), TableName SYSNAME, OldName SYSNAME, NewName SYSNAME);
INSERT INTO @Renames (TableName, OldName, NewName) VALUES
    (N'Statuses',               N'CreatedDate',      N'CreatedAt'),
    (N'ReviewObjectives',       N'OrderBy',          N'DisplayOrder'),
    (N'ReviewObjectives',       N'CreatedDate',      N'CreatedAt'),
    (N'Sessions',               N'Department',       N'DepartmentName'),
    (N'Sessions',               N'PipPeriodStart',   N'PeriodStart'),
    (N'Sessions',               N'PipPeriodEnd',     N'PeriodEnd'),
    (N'Sessions',               N'PipReviewLength',  N'ReviewLength'),
    (N'Sessions',               N'PipDurationStart', N'DurationStart'),
    (N'Sessions',               N'PipDurationEnd',   N'DurationEnd'),
    (N'Sessions',               N'CreatedDate',      N'CreatedAt'),
    (N'Issues',                 N'PipSessionId',     N'SessionId'),
    (N'Issues',                 N'PipIssue',         N'Issue'),
    (N'Issues',                 N'PipIssueDetails',  N'IssueDetails'),
    (N'Issues',                 N'CreatedDate',      N'CreatedAt'),
    (N'Signatures',             N'PipSessionId',     N'SessionId'),
    (N'Signatures',             N'EmployeeId',       N'SignedByEmployeeId'),
    (N'WeeklyCheckInLogs',      N'LogId',            N'WeeklyCheckInId'),
    (N'WeeklyCheckInLogs',      N'PipSessionId',     N'SessionId'),
    (N'WeeklyCheckInLogs',      N'CreatedDate',      N'CreatedAt'),
    (N'ReviewObjectiveRecords', N'PipSessionId',     N'SessionId'),
    (N'ReviewObjectiveRecords', N'CreatedDate',      N'CreatedAt');

DECLARE @Seq INT = 1, @MaxSeq INT = (SELECT MAX(Seq) FROM @Renames),
        @Table SYSNAME, @Old SYSNAME, @New SYSNAME, @Obj NVARCHAR(400);
WHILE @Seq <= @MaxSeq
BEGIN
    SELECT @Table = TableName, @Old = OldName, @New = NewName FROM @Renames WHERE Seq = @Seq;
    IF COL_LENGTH(N'pip.' + @Table, @Old) IS NOT NULL AND COL_LENGTH(N'pip.' + @Table, @New) IS NULL
    BEGIN
        SET @Obj = N'pip.' + QUOTENAME(@Table) + N'.' + QUOTENAME(@Old);
        EXEC sp_rename @objname = @Obj, @newname = @New, @objtype = N'COLUMN';
        PRINT N'Renamed pip.' + @Table + N'.' + @Old + N' -> ' + @New;
    END
    SET @Seq += 1;
END
GO


/* =============================================================================
   2. RENAME CONSTRAINTS
   ============================================================================= */

-- 2.1 Primary keys
DECLARE @Constraints TABLE (Seq INT IDENTITY(1,1), OldName SYSNAME, NewName SYSNAME);
INSERT INTO @Constraints (OldName, NewName) VALUES
    (N'PK_Statuses_StatusId',                         N'PK_Statuses'),
    (N'PK_ReviewObjectives_ObjectiveId',              N'PK_ReviewObjectives'),
    (N'PK_Templates_TemplateId',                      N'PK_Templates'),
    (N'PK_Sessions_SessionId',                        N'PK_Sessions'),
    (N'PK_Issues_IssueId',                            N'PK_Issues'),
    (N'PK_Signatures_SignatureId',                    N'PK_Signatures'),
    (N'PK_WeeklyCheckInLogs_LogId',                   N'PK_WeeklyCheckInLogs'),
    (N'PK_ReviewObjectiveRecords_ObjectiveRecordId',  N'PK_ReviewObjectiveRecords');

DECLARE @Seq INT = 1, @MaxSeq INT = (SELECT MAX(Seq) FROM @Constraints),
        @Old SYSNAME, @New SYSNAME, @Obj NVARCHAR(400);
WHILE @Seq <= @MaxSeq
BEGIN
    SELECT @Old = OldName, @New = NewName FROM @Constraints WHERE Seq = @Seq;
    SET @Obj = N'pip.' + QUOTENAME(@Old);
    IF OBJECT_ID(@Obj) IS NOT NULL AND OBJECT_ID(N'pip.' + QUOTENAME(@New)) IS NULL
    BEGIN
        EXEC sp_rename @objname = @Obj, @newname = @New, @objtype = N'OBJECT';
        PRINT N'Renamed constraint ' + @Old + N' -> ' + @New;
    END
    SET @Seq += 1;
END
GO

-- 2.2 System-named defaults (pip.sql used "DEFAULT (0)" without a name on IsDeleted)
DECLARE @Defaults TABLE (Seq INT IDENTITY(1,1), TableName SYSNAME, ColumnName SYSNAME, NewName SYSNAME);
INSERT INTO @Defaults (TableName, ColumnName, NewName) VALUES
    (N'Sessions',          N'IsDeleted', N'DF_Sessions_IsDeleted'),
    (N'WeeklyCheckInLogs', N'IsDeleted', N'DF_WeeklyCheckInLogs_IsDeleted');

DECLARE @Seq INT = 1, @MaxSeq INT = (SELECT MAX(Seq) FROM @Defaults),
        @Table SYSNAME, @Col SYSNAME, @New SYSNAME, @Current SYSNAME, @Obj NVARCHAR(400);
WHILE @Seq <= @MaxSeq
BEGIN
    SELECT @Table = TableName, @Col = ColumnName, @New = NewName FROM @Defaults WHERE Seq = @Seq;
    SET @Current = NULL;
    SELECT @Current = dc.name
    FROM sys.default_constraints dc
    JOIN sys.columns c ON c.object_id = dc.parent_object_id AND c.column_id = dc.parent_column_id
    WHERE dc.parent_object_id = OBJECT_ID(N'pip.' + @Table) AND c.name = @Col;

    IF @Current IS NOT NULL AND @Current <> @New AND OBJECT_ID(N'pip.' + QUOTENAME(@New)) IS NULL
    BEGIN
        SET @Obj = N'pip.' + QUOTENAME(@Current);
        EXEC sp_rename @objname = @Obj, @newname = @New, @objtype = N'OBJECT';
        PRINT N'Renamed constraint ' + @Current + N' -> ' + @New;
    END
    SET @Seq += 1;
END
GO


/* =============================================================================
   3. FIX COLUMN TYPES
   ============================================================================= */

-- 3.1 ReviewObjectives.Description: INT -> NVARCHAR(MAX)
IF EXISTS (SELECT 1 FROM sys.columns
           WHERE object_id = OBJECT_ID(N'pip.ReviewObjectives') AND name = N'Description'
             AND TYPE_NAME(system_type_id) = N'int')
BEGIN
    ALTER TABLE pip.ReviewObjectives ALTER COLUMN Description NVARCHAR(MAX) NULL;
    PRINT N'pip.ReviewObjectives.Description is now NVARCHAR(MAX)';
END
GO

-- 3.2 Sessions.ReviewLength: DECIMAL(18,0) -> DECIMAL(5,2)  (stops if a value would not fit)
IF EXISTS (SELECT 1 FROM sys.columns
           WHERE object_id = OBJECT_ID(N'pip.Sessions') AND name = N'ReviewLength'
             AND (precision <> 5 OR scale <> 2))
BEGIN
    IF EXISTS (SELECT 1 FROM pip.Sessions WHERE ABS(ReviewLength) > 999.99)
        RAISERROR (N'pip.Sessions.ReviewLength has values above 999.99; fix them, then re-run.', 16, 1);
    ELSE
    BEGIN
        ALTER TABLE pip.Sessions ALTER COLUMN ReviewLength DECIMAL(5,2) NULL;
        PRINT N'pip.Sessions.ReviewLength is now DECIMAL(5,2)';
    END
END
GO


/* =============================================================================
   4. FLAGS AND DATES: fill NULLs, make NOT NULL, add defaults
   ============================================================================= */
DECLARE @Flags TABLE (Seq INT IDENTITY(1,1), TableName SYSNAME, ColumnName SYSNAME, DataType NVARCHAR(50),
                      FillExpr NVARCHAR(50), ConstraintName SYSNAME, DefaultExpr NVARCHAR(50));
INSERT INTO @Flags (TableName, ColumnName, DataType, FillExpr, ConstraintName, DefaultExpr) VALUES
    (N'Statuses',               N'CreatedAt', N'DATETIME', N'GETDATE()', N'DF_Statuses_CreatedAt',               N'(GETDATE())'),
    (N'ReviewObjectives',       N'IsActive',  N'BIT',      N'1',         N'DF_ReviewObjectives_IsActive',        N'(1)'),
    (N'ReviewObjectives',       N'CreatedAt', N'DATETIME', N'GETDATE()', N'DF_ReviewObjectives_CreatedAt',       N'(GETDATE())'),
    (N'Templates',              N'IsActive',  N'BIT',      N'1',         N'DF_Templates_IsActive',               N'(1)'),
    (N'Templates',              N'CreatedAt', N'DATETIME', N'GETDATE()', N'DF_Templates_CreatedAt',              N'(GETDATE())'),
    (N'Sessions',               N'IsDeleted', N'BIT',      N'0',         N'DF_Sessions_IsDeleted',               N'(0)'),
    (N'Sessions',               N'CreatedAt', N'DATETIME', N'GETDATE()', N'DF_Sessions_CreatedAt',               N'(GETDATE())'),
    (N'Issues',                 N'CreatedAt', N'DATETIME', N'GETDATE()', N'DF_Issues_CreatedAt',                 N'(GETDATE())'),
    (N'WeeklyCheckInLogs',      N'IsDeleted', N'BIT',      N'0',         N'DF_WeeklyCheckInLogs_IsDeleted',      N'(0)'),
    (N'WeeklyCheckInLogs',      N'CreatedAt', N'DATETIME', N'GETDATE()', N'DF_WeeklyCheckInLogs_CreatedAt',      N'(GETDATE())'),
    (N'ReviewObjectiveRecords', N'CreatedAt', N'DATETIME', N'GETDATE()', N'DF_ReviewObjectiveRecords_CreatedAt', N'(GETDATE())');

DECLARE @Seq INT = 1, @MaxSeq INT = (SELECT MAX(Seq) FROM @Flags),
        @Table SYSNAME, @Col SYSNAME, @Type NVARCHAR(50), @Fill NVARCHAR(50), @Name SYSNAME, @Expr NVARCHAR(50),
        @Sql NVARCHAR(MAX);
WHILE @Seq <= @MaxSeq
BEGIN
    SELECT @Table = TableName, @Col = ColumnName, @Type = DataType, @Fill = FillExpr, @Name = ConstraintName, @Expr = DefaultExpr
    FROM @Flags WHERE Seq = @Seq;

    IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'pip.' + @Table) AND name = @Col AND is_nullable = 1)
    BEGIN
        SET @Sql = N'UPDATE pip.' + QUOTENAME(@Table) + N' SET ' + QUOTENAME(@Col) + N' = ' + @Fill
                 + N' WHERE ' + QUOTENAME(@Col) + N' IS NULL;';
        EXEC (@Sql);
        SET @Sql = N'ALTER TABLE pip.' + QUOTENAME(@Table) + N' ALTER COLUMN ' + QUOTENAME(@Col) + N' ' + @Type + N' NOT NULL;';
        EXEC (@Sql);
        PRINT N'pip.' + @Table + N'.' + @Col + N' is now NOT NULL';
    END

    IF COL_LENGTH(N'pip.' + @Table, @Col) IS NOT NULL
       AND NOT EXISTS (SELECT 1 FROM sys.default_constraints dc
                       JOIN sys.columns c ON c.object_id = dc.parent_object_id AND c.column_id = dc.parent_column_id
                       WHERE dc.parent_object_id = OBJECT_ID(N'pip.' + @Table) AND c.name = @Col)
    BEGIN
        SET @Sql = N'ALTER TABLE pip.' + QUOTENAME(@Table) + N' ADD CONSTRAINT ' + QUOTENAME(@Name)
                 + N' DEFAULT ' + @Expr + N' FOR ' + QUOTENAME(@Col) + N';';
        EXEC (@Sql);
        PRINT N'Added ' + @Name;
    END
    SET @Seq += 1;
END
GO

-- 4.1 Default for Signatures.SignedAt (NULLs are NOT filled - a signing time is not invented; step 7 lists them)
IF COL_LENGTH(N'pip.Signatures', N'SignedAt') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.default_constraints dc
                   JOIN sys.columns c ON c.object_id = dc.parent_object_id AND c.column_id = dc.parent_column_id
                   WHERE dc.parent_object_id = OBJECT_ID(N'pip.Signatures') AND c.name = N'SignedAt')
    ALTER TABLE pip.Signatures ADD CONSTRAINT DF_Signatures_SignedAt DEFAULT (GETDATE()) FOR SignedAt;
GO


/* =============================================================================
   5. ADD NEW COLUMNS + BACK-FILL
   ============================================================================= */
DECLARE @Columns TABLE (Seq INT IDENTITY(1,1), TableName SYSNAME, ColumnName SYSNAME, Definition NVARCHAR(300));
INSERT INTO @Columns (TableName, ColumnName, Definition) VALUES
    (N'Statuses',               N'StatusCode',    N'NVARCHAR(100) NULL'),      -- filled below; NOT NULL in step 9
    (N'Statuses',               N'DisplayOrder',  N'INT NULL'),
    (N'Statuses',               N'IsActive',      N'BIT NOT NULL CONSTRAINT DF_Statuses_IsActive DEFAULT (1)'),
    (N'Statuses',               N'UpdatedBy',     N'INT NULL'),
    (N'Statuses',               N'UpdatedAt',     N'DATETIME NULL'),
    (N'ReviewObjectives',       N'UpdatedBy',     N'INT NULL'),
    (N'ReviewObjectives',       N'UpdatedAt',     N'DATETIME NULL'),
    (N'Sessions',               N'DepartmentId',  N'INT NULL'),
    (N'Sessions',               N'UpdatedBy',     N'INT NULL'),
    (N'Sessions',               N'UpdatedAt',     N'DATETIME NULL'),
    (N'WeeklyCheckInLogs',      N'UpdatedBy',     N'INT NULL'),
    (N'WeeklyCheckInLogs',      N'UpdatedAt',     N'DATETIME NULL'),
    (N'ReviewObjectiveRecords', N'ObjectiveName', N'NVARCHAR(500) NULL'),
    (N'ReviewObjectiveRecords', N'UpdatedBy',     N'INT NULL'),
    (N'ReviewObjectiveRecords', N'UpdatedAt',     N'DATETIME NULL');

DECLARE @Seq INT = 1, @MaxSeq INT = (SELECT MAX(Seq) FROM @Columns),
        @Table SYSNAME, @Col SYSNAME, @Def NVARCHAR(300), @Sql NVARCHAR(MAX);
WHILE @Seq <= @MaxSeq
BEGIN
    SELECT @Table = TableName, @Col = ColumnName, @Def = Definition FROM @Columns WHERE Seq = @Seq;
    IF COL_LENGTH(N'pip.' + @Table, @Col) IS NULL
    BEGIN
        SET @Sql = N'ALTER TABLE pip.' + QUOTENAME(@Table) + N' ADD ' + QUOTENAME(@Col) + N' ' + @Def + N';';
        EXEC (@Sql);
        PRINT N'Added pip.' + @Table + N'.' + @Col;
    END
    SET @Seq += 1;
END
GO

-- 5.1 StatusCode from the name (e.g. 'In Progress' -> 'IN_PROGRESS')
EXEC (N'
UPDATE pip.Statuses
SET    StatusCode = UPPER(REPLACE(REPLACE(REPLACE(LTRIM(RTRIM(StatusName)), N''  '', N'' ''), N''  '', N'' ''), N'' '', N''_''))
WHERE  StatusCode IS NULL AND StatusName IS NOT NULL;');
GO

-- 5.2 ObjectiveName snapshot from today's objective names
EXEC (N'
UPDATE r SET r.ObjectiveName = o.ObjectiveName
FROM pip.ReviewObjectiveRecords r
JOIN pip.ReviewObjectives o ON o.ObjectiveId = r.ObjectiveId
WHERE r.ObjectiveName IS NULL;');
GO


/* =============================================================================
   6. NEW TABLE: pip.WeeklyCheckInSignatures  (constraints are added in step 10)
   ============================================================================= */
IF OBJECT_ID(N'pip.WeeklyCheckInSignatures', N'U') IS NULL
BEGIN
    CREATE TABLE pip.WeeklyCheckInSignatures
    (
        WeeklyCheckInSignatureId  INT IDENTITY(1,1) NOT NULL,
        WeeklyCheckInId           INT               NOT NULL,

        -- Signer
        Role                      NVARCHAR(50)      NOT NULL,   -- 'Employee', 'Manager'
        SignedByEmployeeId        INT               NULL,
        Signature                 NVARCHAR(MAX)     NOT NULL,
        SignedAt                  DATETIME          NOT NULL CONSTRAINT DF_WeeklyCheckInSignatures_SignedAt DEFAULT (GETDATE()),

        CONSTRAINT PK_WeeklyCheckInSignatures PRIMARY KEY (WeeklyCheckInSignatureId)
    );
    PRINT N'Created pip.WeeklyCheckInSignatures';
END
GO


/* =============================================================================
   7. DATA CHECKS  (anything listed here would make steps 8-10 fail - fix and re-run)
   ============================================================================= */
IF OBJECT_ID(N'tempdb..#Issues') IS NOT NULL DROP TABLE #Issues;
CREATE TABLE #Issues (Issue NVARCHAR(200), Detail NVARCHAR(400));

-- 7.1 Setup tables
INSERT INTO #Issues SELECT N'Statuses: name missing', CONCAT(N'StatusId ', StatusId)
FROM pip.Statuses WHERE StatusName IS NULL;
INSERT INTO #Issues SELECT N'Statuses: duplicate code (from the name)', StatusCode
FROM pip.Statuses WHERE StatusCode IS NOT NULL GROUP BY StatusCode HAVING COUNT(*) > 1;
INSERT INTO #Issues SELECT N'ReviewObjectives: name missing', CONCAT(N'ObjectiveId ', ObjectiveId)
FROM pip.ReviewObjectives WHERE ObjectiveName IS NULL;
INSERT INTO #Issues SELECT N'Templates: name missing', CONCAT(N'TemplateId ', TemplateId)
FROM pip.Templates WHERE TemplateName IS NULL;

-- 7.2 Sessions
INSERT INTO #Issues SELECT N'Sessions: EmployeeId or CreatedBy missing', CONCAT(N'SessionId ', SessionId)
FROM pip.Sessions WHERE EmployeeId IS NULL OR CreatedBy IS NULL;
INSERT INTO #Issues SELECT N'Sessions: unknown status', CONCAT(N'SessionId ', s.SessionId, N', status ', s.StatusId)
FROM pip.Sessions s
WHERE s.StatusId IS NOT NULL AND NOT EXISTS (SELECT 1 FROM pip.Statuses t WHERE t.StatusId = s.StatusId);
INSERT INTO #Issues SELECT N'Sessions: period or duration ends before it starts', CONCAT(N'SessionId ', SessionId)
FROM pip.Sessions WHERE PeriodEnd < PeriodStart OR DurationEnd < DurationStart;
INSERT INTO #Issues SELECT N'Sessions: negative review length', CONCAT(N'SessionId ', SessionId)
FROM pip.Sessions WHERE ReviewLength < 0;

-- 7.3 Issues and PIP signatures
INSERT INTO #Issues SELECT N'Issues: PIP missing / unknown, or issue text empty', CONCAT(N'IssueId ', i.IssueId)
FROM pip.Issues i
WHERE i.SessionId IS NULL OR i.Issue IS NULL
   OR NOT EXISTS (SELECT 1 FROM pip.Sessions s WHERE s.SessionId = i.SessionId);

INSERT INTO #Issues SELECT N'Signatures: PIP missing / unknown', CONCAT(N'SignatureId ', g.SignatureId)
FROM pip.Signatures g
WHERE g.SessionId IS NULL OR NOT EXISTS (SELECT 1 FROM pip.Sessions s WHERE s.SessionId = g.SessionId);
INSERT INTO #Issues SELECT N'Signatures: role / signature / signed date missing', CONCAT(N'SignatureId ', SignatureId)
FROM pip.Signatures WHERE Role IS NULL OR Signature IS NULL OR SignedAt IS NULL;
INSERT INTO #Issues SELECT N'Signatures: role is not Supervisor or Employee', CONCAT(N'SignatureId ', SignatureId, N': ', Role)
FROM pip.Signatures WHERE Role IS NOT NULL AND Role NOT IN (N'Supervisor', N'Employee');
INSERT INTO #Issues SELECT N'Signatures: same role twice on a PIP', CONCAT(N'SessionId ', SessionId, N', role ', Role)
FROM pip.Signatures WHERE Role IS NOT NULL GROUP BY SessionId, Role HAVING COUNT(*) > 1;

-- 7.4 Weekly check-ins
INSERT INTO #Issues SELECT N'WeeklyCheckInLogs: PIP missing / unknown', CONCAT(N'WeeklyCheckInId ', l.WeeklyCheckInId)
FROM pip.WeeklyCheckInLogs l
WHERE l.SessionId IS NULL OR NOT EXISTS (SELECT 1 FROM pip.Sessions s WHERE s.SessionId = l.SessionId);
INSERT INTO #Issues SELECT N'WeeklyCheckInLogs: evaluation ends before it starts', CONCAT(N'WeeklyCheckInId ', WeeklyCheckInId)
FROM pip.WeeklyCheckInLogs WHERE EvaluationEnd < EvaluationStart;

-- 7.5 Inline check-in signatures that step 8 will move (only while the inline columns still exist)
IF COL_LENGTH(N'pip.WeeklyCheckInLogs', N'EmployeeSignature') IS NOT NULL
    EXEC (N'
    INSERT INTO #Issues SELECT N''WeeklyCheckInLogs: employee signature without a date'', CONCAT(N''WeeklyCheckInId '', WeeklyCheckInId)
    FROM pip.WeeklyCheckInLogs
    WHERE NULLIF(LTRIM(RTRIM(EmployeeSignature)), N'''') IS NOT NULL AND EmployeeSignatureDate IS NULL;

    INSERT INTO #Issues SELECT N''WeeklyCheckInLogs: manager signature without a date'', CONCAT(N''WeeklyCheckInId '', WeeklyCheckInId)
    FROM pip.WeeklyCheckInLogs
    WHERE NULLIF(LTRIM(RTRIM(ManagerSignature)), '''') IS NOT NULL AND ManagerSignatureDate IS NULL;

    INSERT INTO #Issues SELECT N''WeeklyCheckInLogs: supervisor signature present (the app never uses it; move it to Manager or clear it)'',
           CONCAT(N''WeeklyCheckInId '', WeeklyCheckInId)
    FROM pip.WeeklyCheckInLogs
    WHERE NULLIF(LTRIM(RTRIM(SupervisorSignature)), N'''') IS NOT NULL;');

INSERT INTO #Issues SELECT N'WeeklyCheckInSignatures: same role twice on a check-in', CONCAT(N'WeeklyCheckInId ', WeeklyCheckInId, N', role ', Role)
FROM pip.WeeklyCheckInSignatures GROUP BY WeeklyCheckInId, Role HAVING COUNT(*) > 1;

-- 7.6 Objective notes
INSERT INTO #Issues SELECT N'ReviewObjectiveRecords: PIP, check-in or objective missing / unknown', CONCAT(N'ObjectiveRecordId ', r.ObjectiveRecordId)
FROM pip.ReviewObjectiveRecords r
WHERE r.SessionId IS NULL OR r.WeeklyCheckInId IS NULL OR r.ObjectiveId IS NULL
   OR NOT EXISTS (SELECT 1 FROM pip.Sessions          s WHERE s.SessionId = r.SessionId)
   OR NOT EXISTS (SELECT 1 FROM pip.WeeklyCheckInLogs l WHERE l.WeeklyCheckInId = r.WeeklyCheckInId)
   OR NOT EXISTS (SELECT 1 FROM pip.ReviewObjectives  o WHERE o.ObjectiveId = r.ObjectiveId);
INSERT INTO #Issues SELECT N'ReviewObjectiveRecords: PIP differs from its check-in''s PIP',
       CONCAT(N'ObjectiveRecordId ', r.ObjectiveRecordId, N': record PIP ', r.SessionId, N', check-in PIP ', l.SessionId)
FROM pip.ReviewObjectiveRecords r
JOIN pip.WeeklyCheckInLogs l ON l.WeeklyCheckInId = r.WeeklyCheckInId
WHERE r.SessionId <> l.SessionId;
INSERT INTO #Issues SELECT N'ReviewObjectiveRecords: same objective twice on a check-in', CONCAT(N'WeeklyCheckInId ', WeeklyCheckInId, N', objective ', ObjectiveId)
FROM pip.ReviewObjectiveRecords GROUP BY WeeklyCheckInId, ObjectiveId HAVING COUNT(*) > 1;

IF EXISTS (SELECT 1 FROM #Issues)
BEGIN
    SELECT * FROM #Issues ORDER BY Issue, Detail;
    RAISERROR (N'Data checks failed - see the list above. Fix the rows and re-run this script.', 16, 1);
    SET NOEXEC ON;   -- skip steps 8-11
END
GO


/* =============================================================================
   8. MOVE CHECK-IN SIGNATURES INTO pip.WeeklyCheckInSignatures, DROP THE INLINE COLUMNS
   ============================================================================= */
IF COL_LENGTH(N'pip.WeeklyCheckInLogs', N'EmployeeSignature') IS NOT NULL
BEGIN
    EXEC (N'
    SET XACT_ABORT ON;
    BEGIN TRY
        BEGIN TRAN;

        INSERT INTO pip.WeeklyCheckInSignatures (WeeklyCheckInId, Role, SignedByEmployeeId, Signature, SignedAt)
        SELECT l.WeeklyCheckInId, N''Employee'', l.EmployeeId, l.EmployeeSignature, l.EmployeeSignatureDate
        FROM   pip.WeeklyCheckInLogs l
        WHERE  NULLIF(LTRIM(RTRIM(l.EmployeeSignature)), N'''') IS NOT NULL
          AND  NOT EXISTS (SELECT 1 FROM pip.WeeklyCheckInSignatures s
                           WHERE s.WeeklyCheckInId = l.WeeklyCheckInId AND s.Role = N''Employee'');

        INSERT INTO pip.WeeklyCheckInSignatures (WeeklyCheckInId, Role, SignedByEmployeeId, Signature, SignedAt)
        SELECT l.WeeklyCheckInId, N''Manager'', l.ManagerId, CAST(l.ManagerSignature AS NVARCHAR(MAX)), l.ManagerSignatureDate
        FROM   pip.WeeklyCheckInLogs l
        WHERE  NULLIF(LTRIM(RTRIM(l.ManagerSignature)), '''') IS NOT NULL
          AND  NOT EXISTS (SELECT 1 FROM pip.WeeklyCheckInSignatures s
                           WHERE s.WeeklyCheckInId = l.WeeklyCheckInId AND s.Role = N''Manager'');

        ALTER TABLE pip.WeeklyCheckInLogs DROP COLUMN
            EmployeeSignature, EmployeeSignatureDate,
            SupervisorId, SupervisorSignature, SupervisorSignatureDate,
            ManagerSignature, ManagerSignatureDate;

        COMMIT;
        PRINT N''Check-in signatures moved to pip.WeeklyCheckInSignatures; inline columns dropped.'';
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK;
        THROW;
    END CATCH;');
END
GO


/* =============================================================================
   9. REQUIRED COLUMNS (NOT NULL)
   ============================================================================= */
DECLARE @Required TABLE (Seq INT IDENTITY(1,1), TableName SYSNAME, ColumnName SYSNAME, DataType NVARCHAR(50));
INSERT INTO @Required (TableName, ColumnName, DataType) VALUES
    (N'Statuses',               N'StatusCode',      N'NVARCHAR(100)'),
    (N'Statuses',               N'StatusName',      N'NVARCHAR(300)'),
    (N'ReviewObjectives',       N'ObjectiveName',   N'NVARCHAR(500)'),
    (N'Templates',              N'TemplateName',    N'NVARCHAR(500)'),
    (N'Sessions',               N'EmployeeId',      N'INT'),
    (N'Sessions',               N'CreatedBy',       N'INT'),
    (N'Issues',                 N'SessionId',       N'INT'),
    (N'Issues',                 N'Issue',           N'NVARCHAR(MAX)'),
    (N'Signatures',             N'SessionId',       N'INT'),
    (N'Signatures',             N'Role',            N'NVARCHAR(300)'),
    (N'Signatures',             N'Signature',       N'NVARCHAR(MAX)'),
    (N'Signatures',             N'SignedAt',        N'DATETIME'),
    (N'WeeklyCheckInLogs',      N'SessionId',       N'INT'),
    (N'ReviewObjectiveRecords', N'SessionId',       N'INT'),
    (N'ReviewObjectiveRecords', N'WeeklyCheckInId', N'INT'),
    (N'ReviewObjectiveRecords', N'ObjectiveId',     N'INT');

DECLARE @Seq INT = 1, @MaxSeq INT = (SELECT MAX(Seq) FROM @Required),
        @Table SYSNAME, @Col SYSNAME, @Type NVARCHAR(50), @Sql NVARCHAR(MAX);
WHILE @Seq <= @MaxSeq
BEGIN
    SELECT @Table = TableName, @Col = ColumnName, @Type = DataType FROM @Required WHERE Seq = @Seq;
    IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'pip.' + @Table) AND name = @Col AND is_nullable = 1)
    BEGIN
        SET @Sql = N'ALTER TABLE pip.' + QUOTENAME(@Table) + N' ALTER COLUMN ' + QUOTENAME(@Col) + N' ' + @Type + N' NOT NULL;';
        EXEC (@Sql);
        PRINT N'pip.' + @Table + N'.' + @Col + N' is now NOT NULL';
    END
    SET @Seq += 1;
END
GO


/* =============================================================================
   10. RELATIONS: UNIQUE CONSTRAINTS, FOREIGN KEYS, CHECKS, INDEXES
   ============================================================================= */

-- 10.1 Unique constraints (the check-in + PIP pair must exist before the composite FK in 10.2)
IF OBJECT_ID(N'pip.UQ_Statuses_StatusCode', N'UQ') IS NULL
    ALTER TABLE pip.Statuses ADD CONSTRAINT UQ_Statuses_StatusCode UNIQUE (StatusCode);
IF OBJECT_ID(N'pip.UQ_Signatures_Session_Role', N'UQ') IS NULL
    ALTER TABLE pip.Signatures ADD CONSTRAINT UQ_Signatures_Session_Role UNIQUE (SessionId, Role);
IF OBJECT_ID(N'pip.UQ_WeeklyCheckInLogs_CheckIn_Session', N'UQ') IS NULL
    ALTER TABLE pip.WeeklyCheckInLogs ADD CONSTRAINT UQ_WeeklyCheckInLogs_CheckIn_Session UNIQUE (WeeklyCheckInId, SessionId);
IF OBJECT_ID(N'pip.UQ_WeeklyCheckInSignatures_CheckIn_Role', N'UQ') IS NULL
    ALTER TABLE pip.WeeklyCheckInSignatures ADD CONSTRAINT UQ_WeeklyCheckInSignatures_CheckIn_Role UNIQUE (WeeklyCheckInId, Role);
IF OBJECT_ID(N'pip.UQ_ReviewObjectiveRecords_CheckIn_Objective', N'UQ') IS NULL
    ALTER TABLE pip.ReviewObjectiveRecords ADD CONSTRAINT UQ_ReviewObjectiveRecords_CheckIn_Objective UNIQUE (WeeklyCheckInId, ObjectiveId);
GO

-- 10.2 Foreign keys
IF OBJECT_ID(N'pip.FK_Sessions_Statuses', N'F') IS NULL
    ALTER TABLE pip.Sessions ADD CONSTRAINT FK_Sessions_Statuses
        FOREIGN KEY (StatusId) REFERENCES pip.Statuses (StatusId);
IF OBJECT_ID(N'pip.FK_Issues_Sessions', N'F') IS NULL
    ALTER TABLE pip.Issues ADD CONSTRAINT FK_Issues_Sessions
        FOREIGN KEY (SessionId) REFERENCES pip.Sessions (SessionId);
IF OBJECT_ID(N'pip.FK_Signatures_Sessions', N'F') IS NULL
    ALTER TABLE pip.Signatures ADD CONSTRAINT FK_Signatures_Sessions
        FOREIGN KEY (SessionId) REFERENCES pip.Sessions (SessionId);
IF OBJECT_ID(N'pip.FK_WeeklyCheckInLogs_Sessions', N'F') IS NULL
    ALTER TABLE pip.WeeklyCheckInLogs ADD CONSTRAINT FK_WeeklyCheckInLogs_Sessions
        FOREIGN KEY (SessionId) REFERENCES pip.Sessions (SessionId);
IF OBJECT_ID(N'pip.FK_WeeklyCheckInSignatures_WeeklyCheckInLogs', N'F') IS NULL
    ALTER TABLE pip.WeeklyCheckInSignatures ADD CONSTRAINT FK_WeeklyCheckInSignatures_WeeklyCheckInLogs
        FOREIGN KEY (WeeklyCheckInId) REFERENCES pip.WeeklyCheckInLogs (WeeklyCheckInId);
IF OBJECT_ID(N'pip.FK_ReviewObjectiveRecords_Sessions', N'F') IS NULL
    ALTER TABLE pip.ReviewObjectiveRecords ADD CONSTRAINT FK_ReviewObjectiveRecords_Sessions
        FOREIGN KEY (SessionId) REFERENCES pip.Sessions (SessionId);
IF OBJECT_ID(N'pip.FK_ReviewObjectiveRecords_WeeklyCheckInLogs', N'F') IS NULL
    ALTER TABLE pip.ReviewObjectiveRecords ADD CONSTRAINT FK_ReviewObjectiveRecords_WeeklyCheckInLogs
        FOREIGN KEY (WeeklyCheckInId, SessionId) REFERENCES pip.WeeklyCheckInLogs (WeeklyCheckInId, SessionId);
IF OBJECT_ID(N'pip.FK_ReviewObjectiveRecords_ReviewObjectives', N'F') IS NULL
    ALTER TABLE pip.ReviewObjectiveRecords ADD CONSTRAINT FK_ReviewObjectiveRecords_ReviewObjectives
        FOREIGN KEY (ObjectiveId) REFERENCES pip.ReviewObjectives (ObjectiveId);
GO

-- 10.3 Allowed values
IF OBJECT_ID(N'pip.CK_Sessions_Period', N'C') IS NULL
    ALTER TABLE pip.Sessions ADD CONSTRAINT CK_Sessions_Period
        CHECK (PeriodEnd IS NULL OR PeriodStart IS NULL OR PeriodEnd >= PeriodStart);
IF OBJECT_ID(N'pip.CK_Sessions_Duration', N'C') IS NULL
    ALTER TABLE pip.Sessions ADD CONSTRAINT CK_Sessions_Duration
        CHECK (DurationEnd IS NULL OR DurationStart IS NULL OR DurationEnd >= DurationStart);
IF OBJECT_ID(N'pip.CK_Sessions_ReviewLength', N'C') IS NULL
    ALTER TABLE pip.Sessions ADD CONSTRAINT CK_Sessions_ReviewLength
        CHECK (ReviewLength IS NULL OR ReviewLength >= 0);
IF OBJECT_ID(N'pip.CK_Signatures_Role', N'C') IS NULL
    ALTER TABLE pip.Signatures ADD CONSTRAINT CK_Signatures_Role
        CHECK (Role IN (N'Supervisor', N'Employee'));
IF OBJECT_ID(N'pip.CK_WeeklyCheckInLogs_Evaluation', N'C') IS NULL
    ALTER TABLE pip.WeeklyCheckInLogs ADD CONSTRAINT CK_WeeklyCheckInLogs_Evaluation
        CHECK (EvaluationEnd IS NULL OR EvaluationStart IS NULL OR EvaluationEnd >= EvaluationStart);
IF OBJECT_ID(N'pip.CK_WeeklyCheckInSignatures_Role', N'C') IS NULL
    ALTER TABLE pip.WeeklyCheckInSignatures ADD CONSTRAINT CK_WeeklyCheckInSignatures_Role
        CHECK (Role IN (N'Employee', N'Manager'));
GO

-- 10.4 Indexes (same as PIP_Schema.sql)
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Sessions_EmployeeId' AND object_id = OBJECT_ID(N'pip.Sessions'))
    CREATE INDEX IX_Sessions_EmployeeId ON pip.Sessions (EmployeeId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Sessions_CreatedBy' AND object_id = OBJECT_ID(N'pip.Sessions'))
    CREATE INDEX IX_Sessions_CreatedBy ON pip.Sessions (CreatedBy);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Sessions_StatusId' AND object_id = OBJECT_ID(N'pip.Sessions'))
    CREATE INDEX IX_Sessions_StatusId ON pip.Sessions (StatusId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Sessions_DepartmentId' AND object_id = OBJECT_ID(N'pip.Sessions'))
    CREATE INDEX IX_Sessions_DepartmentId ON pip.Sessions (DepartmentId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Issues_SessionId' AND object_id = OBJECT_ID(N'pip.Issues'))
    CREATE INDEX IX_Issues_SessionId ON pip.Issues (SessionId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_WeeklyCheckInLogs_SessionId' AND object_id = OBJECT_ID(N'pip.WeeklyCheckInLogs'))
    CREATE INDEX IX_WeeklyCheckInLogs_SessionId ON pip.WeeklyCheckInLogs (SessionId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ReviewObjectiveRecords_SessionId' AND object_id = OBJECT_ID(N'pip.ReviewObjectiveRecords'))
    CREATE INDEX IX_ReviewObjectiveRecords_SessionId ON pip.ReviewObjectiveRecords (SessionId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ReviewObjectiveRecords_ObjectiveId' AND object_id = OBJECT_ID(N'pip.ReviewObjectiveRecords'))
    CREATE INDEX IX_ReviewObjectiveRecords_ObjectiveId ON pip.ReviewObjectiveRecords (ObjectiveId);
GO


SET NOEXEC OFF;
GO

/* =============================================================================
   11. CHECK  (compare with PIP_Schema.sql; column order will differ - see header)
   ============================================================================= */
SELECT t.name AS TableName, c.column_id, c.name AS ColumnName,
       TYPE_NAME(c.user_type_id) AS DataType, c.max_length, c.precision, c.scale, c.is_nullable
FROM sys.tables t
JOIN sys.columns c ON c.object_id = t.object_id
WHERE t.schema_id = SCHEMA_ID(N'pip')
ORDER BY t.name, c.column_id;

SELECT OBJECT_NAME(f.parent_object_id) AS TableName, f.name AS ForeignKeyName,
       OBJECT_NAME(f.referenced_object_id) AS ReferencedTable
FROM sys.foreign_keys f
WHERE f.schema_id = SCHEMA_ID(N'pip')
ORDER BY TableName, ForeignKeyName;
GO
