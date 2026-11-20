/* =============================================================================
   CORETRACK - OVR SCHEMA: ALIGN THE MANUALLY CREATED TABLES
   -----------------------------------------------------------------------------
   Database   : [cas.coretrack]
   Schema     : ovr
   Prepared   : 2026-11-06
   Run on     : the database where Database/Manual/ovr.sql was run by hand.
   Target     : the same structure as Database/Sql/OVR_Schema.sql (fresh build).

   What it does (each step is guarded, so the script can be re-run after a
   failure is fixed):
     1  Rename columns         OvrId -> ReportId, CreatedDate -> CreatedAt,
                               Signatures.EmployeeId -> SignedByEmployeeId
     2  Rename PK constraints  to the OVR_Schema.sql names
     3  Flags and dates        fill NULL IsActive / RequiresExplanation / IsDeleted /
                               CreatedAt, make them NOT NULL with defaults
     4  Add new columns        DepartmentId, Status, UpdatedBy/At, name snapshots;
                               back-fill snapshots and Status from existing data
     5  Data checks            stops before step 6 if NULLs, duplicates or orphans
                               would break it - fix the listed rows and re-run
     6  Required columns       NOT NULL on codes, names, ids, signatures
     7  Relations              unique constraints, foreign keys (incl. the cascade
                               composite keys), CHECKs, indexes
     8  Check                  lists the final columns and foreign keys

   BEFORE YOU RUN: take a backup.

   Not changed: column ORDER. SQL Server appends new columns at the end, so
   the existing tables keep their original column order; only a fresh build
   from OVR_Schema.sql has the grouped order.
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
    (N'ViolationTypes',   N'CreatedDate', N'CreatedAt'),
    (N'OffenseLevels',    N'CreatedDate', N'CreatedAt'),
    (N'OffenseItems',     N'CreatedDate', N'CreatedAt'),
    (N'SanctionTypes',    N'CreatedDate', N'CreatedAt'),
    (N'ViolationReports', N'CreatedDate', N'CreatedAt'),
    (N'ViolationRecords', N'OvrId',       N'ReportId'),
    (N'ViolationRecords', N'CreatedDate', N'CreatedAt'),
    (N'OffenseRecords',   N'OvrId',       N'ReportId'),
    (N'OffenseRecords',   N'CreatedDate', N'CreatedAt'),
    (N'SanctionRecords',  N'OvrId',       N'ReportId'),
    (N'SanctionRecords',  N'CreatedDate', N'CreatedAt'),
    (N'Signatures',       N'OvrId',       N'ReportId'),
    (N'Signatures',       N'EmployeeId',  N'SignedByEmployeeId');

DECLARE @Seq INT = 1, @MaxSeq INT = (SELECT MAX(Seq) FROM @Renames),
        @Table SYSNAME, @Old SYSNAME, @New SYSNAME, @Obj NVARCHAR(400);
WHILE @Seq <= @MaxSeq
BEGIN
    SELECT @Table = TableName, @Old = OldName, @New = NewName FROM @Renames WHERE Seq = @Seq;
    IF COL_LENGTH(N'ovr.' + @Table, @Old) IS NOT NULL AND COL_LENGTH(N'ovr.' + @Table, @New) IS NULL
    BEGIN
        SET @Obj = N'ovr.' + QUOTENAME(@Table) + N'.' + QUOTENAME(@Old);
        EXEC sp_rename @objname = @Obj, @newname = @New, @objtype = N'COLUMN';
        PRINT N'Renamed ovr.' + @Table + N'.' + @Old + N' -> ' + @New;
    END
    SET @Seq += 1;
END
GO


/* =============================================================================
   2. RENAME PRIMARY KEY CONSTRAINTS  (to the OVR_Schema.sql names)
   ============================================================================= */
DECLARE @Constraints TABLE (Seq INT IDENTITY(1,1), OldName SYSNAME, NewName SYSNAME);
INSERT INTO @Constraints (OldName, NewName) VALUES
    (N'PK_ViolationTypes_ViolationTypeId',             N'PK_ViolationTypes'),
    (N'PK_OffenseLevels_OffenseLevelId',               N'PK_OffenseLevels'),
    (N'PK_ViolationOffenseLevelMap_MapId',             N'PK_ViolationOffenseLevelMap'),
    (N'PK_OffenseItems_OffenseItemId',                 N'PK_OffenseItems'),
    (N'PK_SanctionTypes_SanctionTypeId',               N'PK_SanctionTypes'),
    (N'PK_ViolationOffenseLevelSanctionMap_MapId',     N'PK_ViolationOffenseLevelSanctionMap'),
    (N'PK_Templates_TemplateId',                       N'PK_Templates'),
    (N'PK_ViolationReports_ReportId',                  N'PK_ViolationReports'),
    (N'PK_ViolationRecords_ViolationRecordId',         N'PK_ViolationRecords'),
    (N'PK_OffenseRecords_OffenseRecordId',             N'PK_OffenseRecords'),
    (N'PK_SanctionRecords_SanctionRecordId',           N'PK_SanctionRecords'),
    (N'PK_Signatures_SignatureId',                     N'PK_Signatures');

DECLARE @Seq INT = 1, @MaxSeq INT = (SELECT MAX(Seq) FROM @Constraints),
        @Old SYSNAME, @New SYSNAME, @Obj NVARCHAR(400);
WHILE @Seq <= @MaxSeq
BEGIN
    SELECT @Old = OldName, @New = NewName FROM @Constraints WHERE Seq = @Seq;
    SET @Obj = N'ovr.' + QUOTENAME(@Old);
    IF OBJECT_ID(@Obj) IS NOT NULL AND OBJECT_ID(N'ovr.' + QUOTENAME(@New)) IS NULL
    BEGIN
        EXEC sp_rename @objname = @Obj, @newname = @New, @objtype = N'OBJECT';
        PRINT N'Renamed constraint ' + @Old + N' -> ' + @New;
    END
    SET @Seq += 1;
END
GO


/* =============================================================================
   3. FLAGS AND DATES: fill NULLs, make NOT NULL, add defaults
   ============================================================================= */
DECLARE @Flags TABLE (Seq INT IDENTITY(1,1), TableName SYSNAME, ColumnName SYSNAME, DataType NVARCHAR(50),
                      FillExpr NVARCHAR(50), ConstraintName SYSNAME, DefaultExpr NVARCHAR(50));
INSERT INTO @Flags (TableName, ColumnName, DataType, FillExpr, ConstraintName, DefaultExpr) VALUES
    (N'ViolationTypes',   N'IsActive',            N'BIT',      N'1',         N'DF_ViolationTypes_IsActive',            N'(1)'),
    (N'ViolationTypes',   N'RequiresExplanation', N'BIT',      N'0',         N'DF_ViolationTypes_RequiresExplanation', N'(0)'),
    (N'ViolationTypes',   N'CreatedAt',           N'DATETIME', N'GETDATE()', N'DF_ViolationTypes_CreatedAt',           N'(GETDATE())'),
    (N'OffenseLevels',    N'IsActive',            N'BIT',      N'1',         N'DF_OffenseLevels_IsActive',             N'(1)'),
    (N'OffenseLevels',    N'CreatedAt',           N'DATETIME', N'GETDATE()', N'DF_OffenseLevels_CreatedAt',            N'(GETDATE())'),
    (N'OffenseItems',     N'IsActive',            N'BIT',      N'1',         N'DF_OffenseItems_IsActive',              N'(1)'),
    (N'OffenseItems',     N'RequiresExplanation', N'BIT',      N'0',         N'DF_OffenseItems_RequiresExplanation',   N'(0)'),
    (N'OffenseItems',     N'CreatedAt',           N'DATETIME', N'GETDATE()', N'DF_OffenseItems_CreatedAt',             N'(GETDATE())'),
    (N'SanctionTypes',    N'IsActive',            N'BIT',      N'1',         N'DF_SanctionTypes_IsActive',             N'(1)'),
    (N'SanctionTypes',    N'CreatedAt',           N'DATETIME', N'GETDATE()', N'DF_SanctionTypes_CreatedAt',            N'(GETDATE())'),
    (N'Templates',        N'IsActive',            N'BIT',      N'1',         N'DF_Templates_IsActive',                 N'(1)'),
    (N'Templates',        N'CreatedAt',           N'DATETIME', N'GETDATE()', N'DF_Templates_CreatedAt',                N'(GETDATE())'),
    (N'ViolationReports', N'IsDeleted',           N'BIT',      N'0',         N'DF_ViolationReports_IsDeleted',         N'(0)'),
    (N'ViolationReports', N'CreatedAt',           N'DATETIME', N'GETDATE()', N'DF_ViolationReports_CreatedAt',         N'(GETDATE())'),
    (N'ViolationRecords', N'CreatedAt',           N'DATETIME', N'GETDATE()', N'DF_ViolationRecords_CreatedAt',         N'(GETDATE())'),
    (N'OffenseRecords',   N'CreatedAt',           N'DATETIME', N'GETDATE()', N'DF_OffenseRecords_CreatedAt',           N'(GETDATE())'),
    (N'SanctionRecords',  N'CreatedAt',           N'DATETIME', N'GETDATE()', N'DF_SanctionRecords_CreatedAt',          N'(GETDATE())');

DECLARE @Seq INT = 1, @MaxSeq INT = (SELECT MAX(Seq) FROM @Flags),
        @Table SYSNAME, @Col SYSNAME, @Type NVARCHAR(50), @Fill NVARCHAR(50), @Name SYSNAME, @Expr NVARCHAR(50),
        @Sql NVARCHAR(MAX);
WHILE @Seq <= @MaxSeq
BEGIN
    SELECT @Table = TableName, @Col = ColumnName, @Type = DataType, @Fill = FillExpr, @Name = ConstraintName, @Expr = DefaultExpr
    FROM @Flags WHERE Seq = @Seq;

    IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'ovr.' + @Table) AND name = @Col AND is_nullable = 1)
    BEGIN
        SET @Sql = N'UPDATE ovr.' + QUOTENAME(@Table) + N' SET ' + QUOTENAME(@Col) + N' = ' + @Fill
                 + N' WHERE ' + QUOTENAME(@Col) + N' IS NULL;';
        EXEC (@Sql);
        SET @Sql = N'ALTER TABLE ovr.' + QUOTENAME(@Table) + N' ALTER COLUMN ' + QUOTENAME(@Col) + N' ' + @Type + N' NOT NULL;';
        EXEC (@Sql);
        PRINT N'ovr.' + @Table + N'.' + @Col + N' is now NOT NULL';
    END

    IF COL_LENGTH(N'ovr.' + @Table, @Col) IS NOT NULL
       AND NOT EXISTS (SELECT 1 FROM sys.default_constraints dc
                       JOIN sys.columns c ON c.object_id = dc.parent_object_id AND c.column_id = dc.parent_column_id
                       WHERE dc.parent_object_id = OBJECT_ID(N'ovr.' + @Table) AND c.name = @Col)
    BEGIN
        SET @Sql = N'ALTER TABLE ovr.' + QUOTENAME(@Table) + N' ADD CONSTRAINT ' + QUOTENAME(@Name)
                 + N' DEFAULT ' + @Expr + N' FOR ' + QUOTENAME(@Col) + N';';
        EXEC (@Sql);
        PRINT N'Added ' + @Name;
    END
    SET @Seq += 1;
END
GO

-- 3.1 Default for Signatures.SignedAt (NULLs are NOT filled - a signing time is not invented; step 5 lists them)
IF COL_LENGTH(N'ovr.Signatures', N'SignedAt') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.default_constraints dc
                   JOIN sys.columns c ON c.object_id = dc.parent_object_id AND c.column_id = dc.parent_column_id
                   WHERE dc.parent_object_id = OBJECT_ID(N'ovr.Signatures') AND c.name = N'SignedAt')
    ALTER TABLE ovr.Signatures ADD CONSTRAINT DF_Signatures_SignedAt DEFAULT (GETDATE()) FOR SignedAt;
GO


/* =============================================================================
   4. ADD NEW COLUMNS + BACK-FILL
   ============================================================================= */
DECLARE @Columns TABLE (Seq INT IDENTITY(1,1), TableName SYSNAME, ColumnName SYSNAME, Definition NVARCHAR(300));
INSERT INTO @Columns (TableName, ColumnName, Definition) VALUES
    (N'ViolationTypes',   N'UpdatedBy',        N'INT NULL'),
    (N'ViolationTypes',   N'UpdatedAt',        N'DATETIME NULL'),
    (N'OffenseLevels',    N'UpdatedBy',        N'INT NULL'),
    (N'OffenseLevels',    N'UpdatedAt',        N'DATETIME NULL'),
    (N'OffenseItems',     N'UpdatedBy',        N'INT NULL'),
    (N'OffenseItems',     N'UpdatedAt',        N'DATETIME NULL'),
    (N'SanctionTypes',    N'UpdatedBy',        N'INT NULL'),
    (N'SanctionTypes',    N'UpdatedAt',        N'DATETIME NULL'),
    (N'ViolationReports', N'DepartmentId',     N'INT NULL'),
    (N'ViolationReports', N'Status',           N'NVARCHAR(50) NOT NULL CONSTRAINT DF_ViolationReports_Status DEFAULT (N''Pending'')'),
    (N'ViolationReports', N'UpdatedBy',        N'INT NULL'),
    (N'ViolationReports', N'UpdatedAt',        N'DATETIME NULL'),
    (N'ViolationRecords', N'ViolationName',    N'NVARCHAR(300) NULL'),
    (N'OffenseRecords',   N'OffenseName',      N'NVARCHAR(300) NULL'),
    (N'OffenseRecords',   N'OffenseLevelId',   N'INT NULL'),
    (N'OffenseRecords',   N'OffenseLevelName', N'NVARCHAR(300) NULL'),
    (N'SanctionRecords',  N'SanctionName',     N'NVARCHAR(300) NULL');

DECLARE @Seq INT = 1, @MaxSeq INT = (SELECT MAX(Seq) FROM @Columns),
        @Table SYSNAME, @Col SYSNAME, @Def NVARCHAR(300), @Sql NVARCHAR(MAX);
WHILE @Seq <= @MaxSeq
BEGIN
    SELECT @Table = TableName, @Col = ColumnName, @Def = Definition FROM @Columns WHERE Seq = @Seq;
    IF COL_LENGTH(N'ovr.' + @Table, @Col) IS NULL
    BEGIN
        SET @Sql = N'ALTER TABLE ovr.' + QUOTENAME(@Table) + N' ADD ' + QUOTENAME(@Col) + N' ' + @Def + N';';
        EXEC (@Sql);
        PRINT N'Added ovr.' + @Table + N'.' + @Col;
    END
    SET @Seq += 1;
END
GO

-- 4.1 Back-fill the name snapshots from today's setup names (only rows not filled yet)
EXEC (N'
UPDATE r SET r.ViolationName = v.ViolationName
FROM ovr.ViolationRecords r
JOIN ovr.ViolationTypes v ON v.ViolationTypeId = r.ViolationTypeId
WHERE r.ViolationName IS NULL;

UPDATE r SET r.OffenseName = i.OffenseName, r.OffenseLevelId = i.OffenseLevelId
FROM ovr.OffenseRecords r
JOIN ovr.OffenseItems i ON i.OffenseItemId = r.OffenseItemId
WHERE r.OffenseName IS NULL;

UPDATE r SET r.OffenseLevelName = l.OffenseLevelName
FROM ovr.OffenseRecords r
JOIN ovr.OffenseLevels l ON l.OffenseLevelId = r.OffenseLevelId
WHERE r.OffenseLevelName IS NULL;

UPDATE r SET r.SanctionName = s.SanctionName
FROM ovr.SanctionRecords r
JOIN ovr.SanctionTypes s ON s.SanctionTypeId = r.SanctionTypeId
WHERE r.SanctionName IS NULL;');
GO

-- 4.2 Back-fill Status: Completed = signed by both Employee and Supervisor (same rule as the old dashboard)
EXEC (N'
UPDATE vr SET vr.Status = N''Completed''
FROM ovr.ViolationReports vr
WHERE vr.Status <> N''Completed''
  AND EXISTS (SELECT 1 FROM ovr.Signatures s WHERE s.ReportId = vr.ReportId AND s.Role = N''Employee'')
  AND EXISTS (SELECT 1 FROM ovr.Signatures s WHERE s.ReportId = vr.ReportId AND s.Role = N''Supervisor'');');
GO


/* =============================================================================
   5. DATA CHECKS  (anything listed here would make steps 6-7 fail - fix and re-run)
   ============================================================================= */
DECLARE @Issues TABLE (Issue NVARCHAR(200), Detail NVARCHAR(400));

-- 5.1 Setup tables: required values and duplicates
INSERT INTO @Issues SELECT N'ViolationTypes: code or name missing', CONCAT(N'ViolationTypeId ', ViolationTypeId)
FROM ovr.ViolationTypes WHERE ViolationTypeCode IS NULL OR ViolationName IS NULL;
INSERT INTO @Issues SELECT N'ViolationTypes: duplicate code', ViolationTypeCode
FROM ovr.ViolationTypes WHERE ViolationTypeCode IS NOT NULL GROUP BY ViolationTypeCode HAVING COUNT(*) > 1;

INSERT INTO @Issues SELECT N'OffenseLevels: code or name missing', CONCAT(N'OffenseLevelId ', OffenseLevelId)
FROM ovr.OffenseLevels WHERE OffenseLevelCode IS NULL OR OffenseLevelName IS NULL;
INSERT INTO @Issues SELECT N'OffenseLevels: duplicate code', OffenseLevelCode
FROM ovr.OffenseLevels WHERE OffenseLevelCode IS NOT NULL GROUP BY OffenseLevelCode HAVING COUNT(*) > 1;

INSERT INTO @Issues SELECT N'OffenseItems: code or name missing', CONCAT(N'OffenseItemId ', OffenseItemId)
FROM ovr.OffenseItems WHERE OffenseCode IS NULL OR OffenseName IS NULL;
INSERT INTO @Issues SELECT N'OffenseItems: duplicate code within violation + level',
       CONCAT(N'violation ', ViolationTypeId, N', level ', OffenseLevelId, N', code ', OffenseCode)
FROM ovr.OffenseItems WHERE OffenseCode IS NOT NULL
GROUP BY ViolationTypeId, OffenseLevelId, OffenseCode HAVING COUNT(*) > 1;

INSERT INTO @Issues SELECT N'SanctionTypes: code or name missing', CONCAT(N'SanctionTypeId ', SanctionTypeId)
FROM ovr.SanctionTypes WHERE SanctionCode IS NULL OR SanctionName IS NULL;
INSERT INTO @Issues SELECT N'SanctionTypes: duplicate code', SanctionCode
FROM ovr.SanctionTypes WHERE SanctionCode IS NOT NULL GROUP BY SanctionCode HAVING COUNT(*) > 1;

INSERT INTO @Issues SELECT N'Templates: name missing', CONCAT(N'TemplateId ', TemplateId)
FROM ovr.Templates WHERE TemplateName IS NULL;

-- 5.2 Cascade maps
INSERT INTO @Issues SELECT N'ViolationOffenseLevelMap: duplicate pair', CONCAT(N'violation ', ViolationTypeId, N', level ', OffenseLevelId)
FROM ovr.ViolationOffenseLevelMap GROUP BY ViolationTypeId, OffenseLevelId HAVING COUNT(*) > 1;
INSERT INTO @Issues SELECT N'ViolationOffenseLevelMap: unknown violation or level', CONCAT(N'MapId ', m.MapId)
FROM ovr.ViolationOffenseLevelMap m
WHERE NOT EXISTS (SELECT 1 FROM ovr.ViolationTypes v WHERE v.ViolationTypeId = m.ViolationTypeId)
   OR NOT EXISTS (SELECT 1 FROM ovr.OffenseLevels  l WHERE l.OffenseLevelId  = m.OffenseLevelId);

INSERT INTO @Issues SELECT N'ViolationOffenseLevelSanctionMap: duplicate rule',
       CONCAT(N'violation ', ViolationTypeId, N', level ', OffenseLevelId, N', sanction ', SanctionTypeId)
FROM ovr.ViolationOffenseLevelSanctionMap GROUP BY ViolationTypeId, OffenseLevelId, SanctionTypeId HAVING COUNT(*) > 1;
INSERT INTO @Issues SELECT N'ViolationOffenseLevelSanctionMap: violation + level not in ViolationOffenseLevelMap (add the pair first)',
       CONCAT(N'MapId ', s.MapId, N': violation ', s.ViolationTypeId, N', level ', s.OffenseLevelId)
FROM ovr.ViolationOffenseLevelSanctionMap s
WHERE NOT EXISTS (SELECT 1 FROM ovr.ViolationOffenseLevelMap m
                  WHERE m.ViolationTypeId = s.ViolationTypeId AND m.OffenseLevelId = s.OffenseLevelId);
INSERT INTO @Issues SELECT N'ViolationOffenseLevelSanctionMap: unknown sanction', CONCAT(N'MapId ', s.MapId)
FROM ovr.ViolationOffenseLevelSanctionMap s
WHERE NOT EXISTS (SELECT 1 FROM ovr.SanctionTypes t WHERE t.SanctionTypeId = s.SanctionTypeId);

INSERT INTO @Issues SELECT N'OffenseItems: unknown violation or level', CONCAT(N'OffenseItemId ', i.OffenseItemId)
FROM ovr.OffenseItems i
WHERE (i.ViolationTypeId IS NOT NULL AND NOT EXISTS (SELECT 1 FROM ovr.ViolationTypes v WHERE v.ViolationTypeId = i.ViolationTypeId))
   OR (i.OffenseLevelId  IS NOT NULL AND NOT EXISTS (SELECT 1 FROM ovr.OffenseLevels  l WHERE l.OffenseLevelId  = i.OffenseLevelId));
INSERT INTO @Issues SELECT N'OffenseItems: violation + level not in ViolationOffenseLevelMap (add the pair first)',
       CONCAT(N'OffenseItemId ', i.OffenseItemId, N': violation ', i.ViolationTypeId, N', level ', i.OffenseLevelId)
FROM ovr.OffenseItems i
WHERE i.ViolationTypeId IS NOT NULL AND i.OffenseLevelId IS NOT NULL
  AND NOT EXISTS (SELECT 1 FROM ovr.ViolationOffenseLevelMap m
                  WHERE m.ViolationTypeId = i.ViolationTypeId AND m.OffenseLevelId = i.OffenseLevelId);

-- 5.3 Reports
INSERT INTO @Issues SELECT N'ViolationReports: EmployeeId or CreatedBy missing', CONCAT(N'ReportId ', ReportId)
FROM ovr.ViolationReports WHERE EmployeeId IS NULL OR CreatedBy IS NULL;

-- 5.4 Records
INSERT INTO @Issues SELECT N'ViolationRecords: report or violation missing / unknown', CONCAT(N'ViolationRecordId ', r.ViolationRecordId)
FROM ovr.ViolationRecords r
WHERE r.ReportId IS NULL OR r.ViolationTypeId IS NULL
   OR NOT EXISTS (SELECT 1 FROM ovr.ViolationReports h WHERE h.ReportId = r.ReportId)
   OR NOT EXISTS (SELECT 1 FROM ovr.ViolationTypes   v WHERE v.ViolationTypeId = r.ViolationTypeId);
INSERT INTO @Issues SELECT N'ViolationRecords: same violation twice on a report', CONCAT(N'ReportId ', ReportId, N', violation ', ViolationTypeId)
FROM ovr.ViolationRecords GROUP BY ReportId, ViolationTypeId HAVING COUNT(*) > 1;

INSERT INTO @Issues SELECT N'OffenseRecords: report or offense item missing / unknown', CONCAT(N'OffenseRecordId ', r.OffenseRecordId)
FROM ovr.OffenseRecords r
WHERE r.ReportId IS NULL OR r.OffenseItemId IS NULL
   OR NOT EXISTS (SELECT 1 FROM ovr.ViolationReports h WHERE h.ReportId = r.ReportId)
   OR NOT EXISTS (SELECT 1 FROM ovr.OffenseItems     i WHERE i.OffenseItemId = r.OffenseItemId);
INSERT INTO @Issues SELECT N'OffenseRecords: same offense item twice on a report', CONCAT(N'ReportId ', ReportId, N', item ', OffenseItemId)
FROM ovr.OffenseRecords GROUP BY ReportId, OffenseItemId HAVING COUNT(*) > 1;

INSERT INTO @Issues SELECT N'SanctionRecords: report or sanction missing / unknown', CONCAT(N'SanctionRecordId ', r.SanctionRecordId)
FROM ovr.SanctionRecords r
WHERE r.ReportId IS NULL OR r.SanctionTypeId IS NULL
   OR NOT EXISTS (SELECT 1 FROM ovr.ViolationReports h WHERE h.ReportId = r.ReportId)
   OR NOT EXISTS (SELECT 1 FROM ovr.SanctionTypes    s WHERE s.SanctionTypeId = r.SanctionTypeId);
INSERT INTO @Issues SELECT N'SanctionRecords: same sanction twice on a report', CONCAT(N'ReportId ', ReportId, N', sanction ', SanctionTypeId)
FROM ovr.SanctionRecords GROUP BY ReportId, SanctionTypeId HAVING COUNT(*) > 1;

-- 5.5 Signatures
INSERT INTO @Issues SELECT N'Signatures: report missing / unknown', CONCAT(N'SignatureId ', s.SignatureId)
FROM ovr.Signatures s
WHERE s.ReportId IS NULL OR NOT EXISTS (SELECT 1 FROM ovr.ViolationReports h WHERE h.ReportId = s.ReportId);
INSERT INTO @Issues SELECT N'Signatures: role / signature / signed date missing', CONCAT(N'SignatureId ', SignatureId)
FROM ovr.Signatures WHERE Role IS NULL OR Signature IS NULL OR SignedAt IS NULL;
INSERT INTO @Issues SELECT N'Signatures: role is not Supervisor or Employee', CONCAT(N'SignatureId ', SignatureId, N': ', Role)
FROM ovr.Signatures WHERE Role IS NOT NULL AND Role NOT IN (N'Supervisor', N'Employee');
INSERT INTO @Issues SELECT N'Signatures: same role twice on a report', CONCAT(N'ReportId ', ReportId, N', role ', Role)
FROM ovr.Signatures WHERE Role IS NOT NULL GROUP BY ReportId, Role HAVING COUNT(*) > 1;

IF EXISTS (SELECT 1 FROM @Issues)
BEGIN
    SELECT * FROM @Issues ORDER BY Issue, Detail;
    RAISERROR (N'Data checks failed - see the list above. Fix the rows and re-run this script.', 16, 1);
    SET NOEXEC ON;   -- skip steps 6-8
END
GO


/* =============================================================================
   6. REQUIRED COLUMNS (NOT NULL)
   ============================================================================= */
DECLARE @Required TABLE (Seq INT IDENTITY(1,1), TableName SYSNAME, ColumnName SYSNAME, DataType NVARCHAR(50));
INSERT INTO @Required (TableName, ColumnName, DataType) VALUES
    (N'ViolationTypes',   N'ViolationTypeCode', N'NVARCHAR(300)'),
    (N'ViolationTypes',   N'ViolationName',     N'NVARCHAR(300)'),
    (N'OffenseLevels',    N'OffenseLevelCode',  N'NVARCHAR(300)'),
    (N'OffenseLevels',    N'OffenseLevelName',  N'NVARCHAR(300)'),
    (N'OffenseItems',     N'OffenseCode',       N'NVARCHAR(300)'),
    (N'OffenseItems',     N'OffenseName',       N'NVARCHAR(300)'),
    (N'SanctionTypes',    N'SanctionCode',      N'NVARCHAR(300)'),
    (N'SanctionTypes',    N'SanctionName',      N'NVARCHAR(300)'),
    (N'Templates',        N'TemplateName',      N'NVARCHAR(300)'),
    (N'ViolationReports', N'EmployeeId',        N'INT'),
    (N'ViolationReports', N'CreatedBy',         N'INT'),
    (N'ViolationRecords', N'ReportId',          N'INT'),
    (N'ViolationRecords', N'ViolationTypeId',   N'INT'),
    (N'OffenseRecords',   N'ReportId',          N'INT'),
    (N'OffenseRecords',   N'OffenseItemId',     N'INT'),
    (N'SanctionRecords',  N'ReportId',          N'INT'),
    (N'SanctionRecords',  N'SanctionTypeId',    N'INT'),
    (N'Signatures',       N'ReportId',          N'INT'),
    (N'Signatures',       N'Role',              N'NVARCHAR(300)'),
    (N'Signatures',       N'Signature',         N'NVARCHAR(MAX)'),
    (N'Signatures',       N'SignedAt',          N'DATETIME');

DECLARE @Seq INT = 1, @MaxSeq INT = (SELECT MAX(Seq) FROM @Required),
        @Table SYSNAME, @Col SYSNAME, @Type NVARCHAR(50), @Sql NVARCHAR(MAX);
WHILE @Seq <= @MaxSeq
BEGIN
    SELECT @Table = TableName, @Col = ColumnName, @Type = DataType FROM @Required WHERE Seq = @Seq;
    IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'ovr.' + @Table) AND name = @Col AND is_nullable = 1)
    BEGIN
        SET @Sql = N'ALTER TABLE ovr.' + QUOTENAME(@Table) + N' ALTER COLUMN ' + QUOTENAME(@Col) + N' ' + @Type + N' NOT NULL;';
        EXEC (@Sql);
        PRINT N'ovr.' + @Table + N'.' + @Col + N' is now NOT NULL';
    END
    SET @Seq += 1;
END
GO


/* =============================================================================
   7. RELATIONS: UNIQUE CONSTRAINTS, FOREIGN KEYS, CHECKS, INDEXES
   ============================================================================= */

-- 7.1 Unique constraints (the map pair must exist before the composite FKs in 7.2)
IF OBJECT_ID(N'ovr.UQ_ViolationTypes_ViolationTypeCode', N'UQ') IS NULL
    ALTER TABLE ovr.ViolationTypes ADD CONSTRAINT UQ_ViolationTypes_ViolationTypeCode UNIQUE (ViolationTypeCode);
IF OBJECT_ID(N'ovr.UQ_OffenseLevels_OffenseLevelCode', N'UQ') IS NULL
    ALTER TABLE ovr.OffenseLevels ADD CONSTRAINT UQ_OffenseLevels_OffenseLevelCode UNIQUE (OffenseLevelCode);
IF OBJECT_ID(N'ovr.UQ_ViolationOffenseLevelMap_Violation_Level', N'UQ') IS NULL
    ALTER TABLE ovr.ViolationOffenseLevelMap ADD CONSTRAINT UQ_ViolationOffenseLevelMap_Violation_Level UNIQUE (ViolationTypeId, OffenseLevelId);
IF OBJECT_ID(N'ovr.UQ_OffenseItems_Violation_Level_Code', N'UQ') IS NULL
    ALTER TABLE ovr.OffenseItems ADD CONSTRAINT UQ_OffenseItems_Violation_Level_Code UNIQUE (ViolationTypeId, OffenseLevelId, OffenseCode);
IF OBJECT_ID(N'ovr.UQ_SanctionTypes_SanctionCode', N'UQ') IS NULL
    ALTER TABLE ovr.SanctionTypes ADD CONSTRAINT UQ_SanctionTypes_SanctionCode UNIQUE (SanctionCode);
IF OBJECT_ID(N'ovr.UQ_ViolationOffenseLevelSanctionMap_Violation_Level_Sanction', N'UQ') IS NULL
    ALTER TABLE ovr.ViolationOffenseLevelSanctionMap ADD CONSTRAINT UQ_ViolationOffenseLevelSanctionMap_Violation_Level_Sanction
        UNIQUE (ViolationTypeId, OffenseLevelId, SanctionTypeId);
IF OBJECT_ID(N'ovr.UQ_ViolationRecords_Report_Violation', N'UQ') IS NULL
    ALTER TABLE ovr.ViolationRecords ADD CONSTRAINT UQ_ViolationRecords_Report_Violation UNIQUE (ReportId, ViolationTypeId);
IF OBJECT_ID(N'ovr.UQ_OffenseRecords_Report_OffenseItem', N'UQ') IS NULL
    ALTER TABLE ovr.OffenseRecords ADD CONSTRAINT UQ_OffenseRecords_Report_OffenseItem UNIQUE (ReportId, OffenseItemId);
IF OBJECT_ID(N'ovr.UQ_SanctionRecords_Report_Sanction', N'UQ') IS NULL
    ALTER TABLE ovr.SanctionRecords ADD CONSTRAINT UQ_SanctionRecords_Report_Sanction UNIQUE (ReportId, SanctionTypeId);
IF OBJECT_ID(N'ovr.UQ_Signatures_Report_Role', N'UQ') IS NULL
    ALTER TABLE ovr.Signatures ADD CONSTRAINT UQ_Signatures_Report_Role UNIQUE (ReportId, Role);
GO

-- 7.2 Foreign keys
IF OBJECT_ID(N'ovr.FK_ViolationOffenseLevelMap_ViolationTypes', N'F') IS NULL
    ALTER TABLE ovr.ViolationOffenseLevelMap ADD CONSTRAINT FK_ViolationOffenseLevelMap_ViolationTypes
        FOREIGN KEY (ViolationTypeId) REFERENCES ovr.ViolationTypes (ViolationTypeId);
IF OBJECT_ID(N'ovr.FK_ViolationOffenseLevelMap_OffenseLevels', N'F') IS NULL
    ALTER TABLE ovr.ViolationOffenseLevelMap ADD CONSTRAINT FK_ViolationOffenseLevelMap_OffenseLevels
        FOREIGN KEY (OffenseLevelId) REFERENCES ovr.OffenseLevels (OffenseLevelId);
IF OBJECT_ID(N'ovr.FK_OffenseItems_ViolationTypes', N'F') IS NULL
    ALTER TABLE ovr.OffenseItems ADD CONSTRAINT FK_OffenseItems_ViolationTypes
        FOREIGN KEY (ViolationTypeId) REFERENCES ovr.ViolationTypes (ViolationTypeId);
IF OBJECT_ID(N'ovr.FK_OffenseItems_OffenseLevels', N'F') IS NULL
    ALTER TABLE ovr.OffenseItems ADD CONSTRAINT FK_OffenseItems_OffenseLevels
        FOREIGN KEY (OffenseLevelId) REFERENCES ovr.OffenseLevels (OffenseLevelId);
IF OBJECT_ID(N'ovr.FK_OffenseItems_ViolationOffenseLevelMap', N'F') IS NULL
    ALTER TABLE ovr.OffenseItems ADD CONSTRAINT FK_OffenseItems_ViolationOffenseLevelMap
        FOREIGN KEY (ViolationTypeId, OffenseLevelId) REFERENCES ovr.ViolationOffenseLevelMap (ViolationTypeId, OffenseLevelId);
IF OBJECT_ID(N'ovr.FK_ViolationOffenseLevelSanctionMap_ViolationOffenseLevelMap', N'F') IS NULL
    ALTER TABLE ovr.ViolationOffenseLevelSanctionMap ADD CONSTRAINT FK_ViolationOffenseLevelSanctionMap_ViolationOffenseLevelMap
        FOREIGN KEY (ViolationTypeId, OffenseLevelId) REFERENCES ovr.ViolationOffenseLevelMap (ViolationTypeId, OffenseLevelId);
IF OBJECT_ID(N'ovr.FK_ViolationOffenseLevelSanctionMap_SanctionTypes', N'F') IS NULL
    ALTER TABLE ovr.ViolationOffenseLevelSanctionMap ADD CONSTRAINT FK_ViolationOffenseLevelSanctionMap_SanctionTypes
        FOREIGN KEY (SanctionTypeId) REFERENCES ovr.SanctionTypes (SanctionTypeId);
IF OBJECT_ID(N'ovr.FK_ViolationRecords_ViolationReports', N'F') IS NULL
    ALTER TABLE ovr.ViolationRecords ADD CONSTRAINT FK_ViolationRecords_ViolationReports
        FOREIGN KEY (ReportId) REFERENCES ovr.ViolationReports (ReportId);
IF OBJECT_ID(N'ovr.FK_ViolationRecords_ViolationTypes', N'F') IS NULL
    ALTER TABLE ovr.ViolationRecords ADD CONSTRAINT FK_ViolationRecords_ViolationTypes
        FOREIGN KEY (ViolationTypeId) REFERENCES ovr.ViolationTypes (ViolationTypeId);
IF OBJECT_ID(N'ovr.FK_OffenseRecords_ViolationReports', N'F') IS NULL
    ALTER TABLE ovr.OffenseRecords ADD CONSTRAINT FK_OffenseRecords_ViolationReports
        FOREIGN KEY (ReportId) REFERENCES ovr.ViolationReports (ReportId);
IF OBJECT_ID(N'ovr.FK_OffenseRecords_OffenseItems', N'F') IS NULL
    ALTER TABLE ovr.OffenseRecords ADD CONSTRAINT FK_OffenseRecords_OffenseItems
        FOREIGN KEY (OffenseItemId) REFERENCES ovr.OffenseItems (OffenseItemId);
IF OBJECT_ID(N'ovr.FK_OffenseRecords_OffenseLevels', N'F') IS NULL
    ALTER TABLE ovr.OffenseRecords ADD CONSTRAINT FK_OffenseRecords_OffenseLevels
        FOREIGN KEY (OffenseLevelId) REFERENCES ovr.OffenseLevels (OffenseLevelId);
IF OBJECT_ID(N'ovr.FK_SanctionRecords_ViolationReports', N'F') IS NULL
    ALTER TABLE ovr.SanctionRecords ADD CONSTRAINT FK_SanctionRecords_ViolationReports
        FOREIGN KEY (ReportId) REFERENCES ovr.ViolationReports (ReportId);
IF OBJECT_ID(N'ovr.FK_SanctionRecords_SanctionTypes', N'F') IS NULL
    ALTER TABLE ovr.SanctionRecords ADD CONSTRAINT FK_SanctionRecords_SanctionTypes
        FOREIGN KEY (SanctionTypeId) REFERENCES ovr.SanctionTypes (SanctionTypeId);
IF OBJECT_ID(N'ovr.FK_Signatures_ViolationReports', N'F') IS NULL
    ALTER TABLE ovr.Signatures ADD CONSTRAINT FK_Signatures_ViolationReports
        FOREIGN KEY (ReportId) REFERENCES ovr.ViolationReports (ReportId);
GO

-- 7.3 Allowed values
IF OBJECT_ID(N'ovr.CK_ViolationReports_Status', N'C') IS NULL
    ALTER TABLE ovr.ViolationReports ADD CONSTRAINT CK_ViolationReports_Status CHECK (Status IN (N'Pending', N'Completed'));
IF OBJECT_ID(N'ovr.CK_Signatures_Role', N'C') IS NULL
    ALTER TABLE ovr.Signatures ADD CONSTRAINT CK_Signatures_Role CHECK (Role IN (N'Supervisor', N'Employee'));
GO

-- 7.4 Indexes (same as OVR_Schema.sql)
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ViolationOffenseLevelMap_OffenseLevelId' AND object_id = OBJECT_ID(N'ovr.ViolationOffenseLevelMap'))
    CREATE INDEX IX_ViolationOffenseLevelMap_OffenseLevelId ON ovr.ViolationOffenseLevelMap (OffenseLevelId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_OffenseItems_OffenseLevelId' AND object_id = OBJECT_ID(N'ovr.OffenseItems'))
    CREATE INDEX IX_OffenseItems_OffenseLevelId ON ovr.OffenseItems (OffenseLevelId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ViolationOffenseLevelSanctionMap_SanctionTypeId' AND object_id = OBJECT_ID(N'ovr.ViolationOffenseLevelSanctionMap'))
    CREATE INDEX IX_ViolationOffenseLevelSanctionMap_SanctionTypeId ON ovr.ViolationOffenseLevelSanctionMap (SanctionTypeId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ViolationReports_EmployeeId' AND object_id = OBJECT_ID(N'ovr.ViolationReports'))
    CREATE INDEX IX_ViolationReports_EmployeeId ON ovr.ViolationReports (EmployeeId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ViolationReports_CreatedBy' AND object_id = OBJECT_ID(N'ovr.ViolationReports'))
    CREATE INDEX IX_ViolationReports_CreatedBy ON ovr.ViolationReports (CreatedBy);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ViolationReports_DepartmentId' AND object_id = OBJECT_ID(N'ovr.ViolationReports'))
    CREATE INDEX IX_ViolationReports_DepartmentId ON ovr.ViolationReports (DepartmentId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ViolationRecords_ViolationTypeId' AND object_id = OBJECT_ID(N'ovr.ViolationRecords'))
    CREATE INDEX IX_ViolationRecords_ViolationTypeId ON ovr.ViolationRecords (ViolationTypeId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_OffenseRecords_OffenseItemId' AND object_id = OBJECT_ID(N'ovr.OffenseRecords'))
    CREATE INDEX IX_OffenseRecords_OffenseItemId ON ovr.OffenseRecords (OffenseItemId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_OffenseRecords_OffenseLevelId' AND object_id = OBJECT_ID(N'ovr.OffenseRecords'))
    CREATE INDEX IX_OffenseRecords_OffenseLevelId ON ovr.OffenseRecords (OffenseLevelId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_SanctionRecords_SanctionTypeId' AND object_id = OBJECT_ID(N'ovr.SanctionRecords'))
    CREATE INDEX IX_SanctionRecords_SanctionTypeId ON ovr.SanctionRecords (SanctionTypeId);
GO


SET NOEXEC OFF;
GO

/* =============================================================================
   8. CHECK  (compare with OVR_Schema.sql; column order will differ - see header)
   ============================================================================= */
SELECT t.name AS TableName, c.column_id, c.name AS ColumnName,
       TYPE_NAME(c.user_type_id) AS DataType, c.max_length, c.is_nullable
FROM sys.tables t
JOIN sys.columns c ON c.object_id = t.object_id
WHERE t.schema_id = SCHEMA_ID(N'ovr')
ORDER BY t.name, c.column_id;

SELECT OBJECT_NAME(f.parent_object_id) AS TableName, f.name AS ForeignKeyName,
       OBJECT_NAME(f.referenced_object_id) AS ReferencedTable
FROM sys.foreign_keys f
WHERE f.schema_id = SCHEMA_ID(N'ovr')
ORDER BY TableName, ForeignKeyName;
GO
