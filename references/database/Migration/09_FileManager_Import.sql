/* =============================================================================
   CORETRACK - DATA MIGRATION 09: FILE MANAGER IMPORT (fmg)
   -----------------------------------------------------------------------------
   Target     : [cas.coretrack].fmg   (structure: Sql/FileManager_Schema.sql)
   Source     : fmg.ImportStaging, filled by the GENERATED script of 09_FileManager_Import.ps1
                (the old File Manager has no tables: it is the folder tree
                 <old root>\ops_portal\file-manager\**; the walker lists and copies it)
   Prepared   : 2026-12-02   (Plan 06, Task 2, ruling R17)
   Run order  : 1 09_FileManager_Import.ps1   (copies files, writes <OutputSql>)
                2 the generated .sql           (creates fmg.ImportStaging if needed, fills it)
                3 THIS script                  (builds fmg.Folders / fmg.Files from the staging rows)
                Before Plan 11 go-live. Needs Sql/FileManager_Schema.sql (tables + the 15 seeded types).

   What it does
     - Folders become fmg.Folders (parents before children, NEW ids, tree kept).
     - Files become fmg.Files: FileName = the old name, Extension (lower case, with dot, like
       fmg.AllowedFileTypes), ContentType, SizeBytes, Checksum (SHA-256), StoragePath = 'file-manager'
       (the purpose folder), StoredFileName = the GUID name the walker copied the bytes to,
       FileTypeId from fmg.AllowedFileTypes, UploadedAt = the file's creation time on the old server.
       Files directly in the root get FolderId NULL (the schema allows it).
     - One fmg.ActivityLog row per imported folder (CREATE) and file (UPLOAD); PerformedBy = @ImportedBy.
     - A staged file whose extension is not an ACTIVE fmg.AllowedFileTypes row is NOT imported and is listed.
       (The walker already filters with its own list; this is the database's final say.)
     - fmg.FolderPermissions stays empty (no rows = everyone with the module permission, BR-SIG-009).

   Re-runnable: staging rows remember the folder / file id they produced (FolderId / FileId); only
   rows without one are loaded. A folder that already exists live under the same parent and name is
   reused; a live file with the same folder and name is reported as already present and not duplicated.
   A second run changes 0 rows. Nothing is ever deleted (the cleanup of the staging table is a
   commented-out block at the end).

   Needs QUOTED_IDENTIFIER / ANSI_NULLS ON (set below; filtered unique indexes on fmg.Files / fmg.Folders).
   Run with:   sqlcmd -I -x -f 65001 -i 09_FileManager_Import.sql
     -x        no sqlcmd variable expansion: a folder or file name holding "$(" must never be read as a sqlcmd
               variable (security audit L3). This script and the generated one use no sqlcmd variables.
     -f 65001  the generated staging script is UTF-8 with a BOM (names are Unicode); run IT with -f 65001 as well.
   Times: the old server's local time is taken as Manila time (D6).
   Names: the walker already skips (and reports) names that break the File Manager rules (R16); step 2 lists any
   staged name that still does, and such rows are not imported (they stop the run, like every other issue).
   ============================================================================= */

USE [cas.coretrack];
GO

SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

/* =============================================================================
   0. SETTINGS  (Ralph sets this before running)
   ============================================================================= */
-- HRIS EmployeeId of the person running the import: stamped as CreatedBy / UploadedBy / PerformedBy
-- (those columns are NOT NULL, ADR 0010).
DROP TABLE IF EXISTS #Settings;
CREATE TABLE #Settings (ImportedBy INT NULL, StoragePath NVARCHAR(500) NOT NULL);
INSERT INTO #Settings (ImportedBy, StoragePath) VALUES (NULL /* <-- RALPH SETS THIS: an HRIS EmployeeId */, N'file-manager');

IF (SELECT ImportedBy FROM #Settings) IS NULL
BEGIN
    RAISERROR (N'Set ImportedBy (an HRIS EmployeeId) in section 0 of 09_FileManager_Import.sql before running it.', 16, 1);
    SET NOEXEC ON;
END
GO

/* =============================================================================
   1. PRE-FLIGHT
   ============================================================================= */
IF OBJECT_ID(N'fmg.Folders', N'U') IS NULL OR OBJECT_ID(N'fmg.Files', N'U') IS NULL
   OR OBJECT_ID(N'fmg.AllowedFileTypes', N'U') IS NULL OR OBJECT_ID(N'fmg.ActivityLog', N'U') IS NULL
BEGIN
    RAISERROR (N'The fmg tables are missing. Run Sql/FileManager_Schema.sql first.', 16, 1);
    SET NOEXEC ON;
END
GO

IF OBJECT_ID(N'fmg.ImportStaging', N'U') IS NULL OR NOT EXISTS (SELECT 1 FROM fmg.ImportStaging)
BEGIN
    RAISERROR (N'fmg.ImportStaging is missing or empty. Run 09_FileManager_Import.ps1 and then the .sql file it generates first.', 16, 1);
    SET NOEXEC ON;
END
GO

IF NOT EXISTS (SELECT 1 FROM fmg.AllowedFileTypes WHERE IsActive = 1)
BEGIN
    RAISERROR (N'fmg.AllowedFileTypes has no active rows (the seed is part of Sql/FileManager_Schema.sql).', 16, 1);
    SET NOEXEC ON;
END
GO


/* =============================================================================
   2. DATA CHECKS  (stop before loading)
   ============================================================================= */
DROP TABLE IF EXISTS #Issues, #Skipped;
CREATE TABLE #Issues  (Issue NVARCHAR(200), Detail NVARCHAR(900));
CREATE TABLE #Skipped (ImportStagingId INT, RelativePath NVARCHAR(800), Extension NVARCHAR(20), Reason NVARCHAR(200));

-- A staged item whose parent folder is not staged (the tree must be complete).
INSERT INTO #Issues
SELECT N'staging: parent folder not staged', s.RelativePath
FROM fmg.ImportStaging s
WHERE s.ParentPath IS NOT NULL
  AND NOT EXISTS (SELECT 1 FROM fmg.ImportStaging p WHERE p.ItemType = N'FOLDER' AND p.RelativePath = s.ParentPath);

INSERT INTO #Issues
SELECT N'staging: file without a stored file name, checksum or size', RelativePath
FROM fmg.ImportStaging
WHERE ItemType = N'FILE' AND (StoredFileName IS NULL OR Checksum IS NULL OR SizeBytes IS NULL OR SizeBytes < 0 OR Extension IS NULL);

INSERT INTO #Issues
SELECT N'staging: stored file name used twice or already in fmg.Files', s.StoredFileName
FROM fmg.ImportStaging s
WHERE s.ItemType = N'FILE' AND s.StoredFileName IS NOT NULL AND s.FileId IS NULL
  AND (EXISTS (SELECT 1 FROM fmg.Files f WHERE f.StoredFileName = s.StoredFileName)
       OR (SELECT COUNT(*) FROM fmg.ImportStaging x WHERE x.ItemType = N'FILE' AND x.StoredFileName = s.StoredFileName) > 1);

INSERT INTO #Issues
SELECT N'staging: item name empty or over 255 characters', RelativePath
FROM fmg.ImportStaging WHERE NULLIF(LTRIM(RTRIM(ItemName)), N'') IS NULL OR LEN(ItemName) > 255;

-- Security audit L3 / ruling R16: the File Manager's name rules (none of \ / : * ? " < > |, no control characters,
-- not . or .., no leading / trailing spaces) and no "$(" (sqlcmd variable syntax). The walker skips these already;
-- this is the database's final say for staging rows written some other way.
INSERT INTO #Issues
SELECT N'staging: item name breaks the File Manager name rules', RelativePath
FROM fmg.ImportStaging
WHERE ItemName COLLATE Latin1_General_BIN LIKE N'%[\/:*?"<>|]%'
   OR PATINDEX(N'%[' + NCHAR(1) + N'-' + NCHAR(31) + NCHAR(127) + N']%', ItemName COLLATE Latin1_General_BIN) > 0
   OR ItemName IN (N'.', N'..')
   OR ItemName <> LTRIM(RTRIM(ItemName)) OR DATALENGTH(ItemName) <> DATALENGTH(LTRIM(RTRIM(ItemName)))
   OR CHARINDEX(N'$(', ItemName) > 0;

-- Not an issue: files whose extension is not an active allowed type are skipped and listed (step 6).
INSERT INTO #Skipped (ImportStagingId, RelativePath, Extension, Reason)
SELECT s.ImportStagingId, s.RelativePath, s.Extension, N'extension is not an active fmg.AllowedFileTypes row'
FROM fmg.ImportStaging s
WHERE s.ItemType = N'FILE' AND s.FileId IS NULL
  AND NOT EXISTS (SELECT 1 FROM fmg.AllowedFileTypes t WHERE t.IsActive = 1 AND t.Extension = s.Extension);

IF EXISTS (SELECT 1 FROM #Issues)
BEGIN
    SELECT * FROM #Issues ORDER BY Issue, Detail;
    RAISERROR (N'Data checks failed - nothing was written. See the list above.', 16, 1);
    SET NOEXEC ON;
END
GO


/* =============================================================================
   3. LOAD  (one transaction; folders level by level so parents come first)
   ============================================================================= */
SET XACT_ABORT ON;
DROP TABLE IF EXISTS #NewFolders, #NewFiles, #Counts;
CREATE TABLE #NewFolders (FolderId INT, ParentFolderId INT NULL, FolderName NVARCHAR(255), CreatedAt DATETIME);
CREATE TABLE #NewFiles   (FileId INT, FolderId INT NULL, FileName NVARCHAR(255), UploadedAt DATETIME);
CREATE TABLE #Counts     (FoldersReused INT NOT NULL DEFAULT 0, FilesAlreadyPresent INT NOT NULL DEFAULT 0);
INSERT INTO #Counts DEFAULT VALUES;

BEGIN TRY
    BEGIN TRAN;

    DECLARE @By INT = (SELECT ImportedBy FROM #Settings), @Path NVARCHAR(500) = (SELECT StoragePath FROM #Settings);
    DECLARE @Now DATETIME = CAST(SYSDATETIMEOFFSET() AT TIME ZONE N'Singapore Standard Time' AS DATETIME);
    DECLARE @Depth INT = 0, @MaxDepth INT = ISNULL((SELECT MAX(Depth) FROM fmg.ImportStaging WHERE ItemType = N'FOLDER'), -1);

    WHILE @Depth <= @MaxDepth
    BEGIN
        -- Reuse a live folder with the same parent and name (a re-run, or a folder made by hand).
        UPDATE s SET s.FolderId = f.FolderId
        FROM fmg.ImportStaging s
        LEFT JOIN fmg.ImportStaging p ON p.ItemType = N'FOLDER' AND p.RelativePath = s.ParentPath
        JOIN fmg.Folders f ON f.IsDeleted = 0 AND f.FolderName = s.ItemName
                          AND ((s.ParentPath IS NULL AND f.ParentFolderId IS NULL) OR f.ParentFolderId = p.FolderId)
        WHERE s.ItemType = N'FOLDER' AND s.Depth = @Depth AND s.FolderId IS NULL;
        UPDATE #Counts SET FoldersReused += @@ROWCOUNT;

        INSERT INTO fmg.Folders (ParentFolderId, FolderName, Description, IsDeleted, CreatedBy, CreatedAt)
        OUTPUT inserted.FolderId, inserted.ParentFolderId, inserted.FolderName, inserted.CreatedAt INTO #NewFolders
        SELECT p.FolderId, s.ItemName, NULL, 0, @By, ISNULL(s.CreatedAtFs, @Now)
        FROM fmg.ImportStaging s
        LEFT JOIN fmg.ImportStaging p ON p.ItemType = N'FOLDER' AND p.RelativePath = s.ParentPath
        WHERE s.ItemType = N'FOLDER' AND s.Depth = @Depth AND s.FolderId IS NULL
        ORDER BY s.RelativePath;

        UPDATE s SET s.FolderId = f.FolderId
        FROM fmg.ImportStaging s
        LEFT JOIN fmg.ImportStaging p ON p.ItemType = N'FOLDER' AND p.RelativePath = s.ParentPath
        JOIN fmg.Folders f ON f.IsDeleted = 0 AND f.FolderName = s.ItemName
                          AND ((s.ParentPath IS NULL AND f.ParentFolderId IS NULL) OR f.ParentFolderId = p.FolderId)
        WHERE s.ItemType = N'FOLDER' AND s.Depth = @Depth AND s.FolderId IS NULL;

        SET @Depth += 1;
    END

    -- Files: FolderId NULL for files in the root. Skipped (not allowed) and already-present files are left out.
    INSERT INTO fmg.Files (FolderId, FileName, Description, FileTypeId, Extension, ContentType, SizeBytes, Checksum,
                           StoragePath, StoredFileName, UploadedBy, UploadedAt, IsDeleted)
    OUTPUT inserted.FileId, inserted.FolderId, inserted.FileName, inserted.UploadedAt INTO #NewFiles
    SELECT p.FolderId, s.ItemName, NULL, t.FileTypeId, s.Extension, ISNULL(s.ContentType, t.ContentType), s.SizeBytes, s.Checksum,
           @Path, s.StoredFileName, @By, ISNULL(s.CreatedAtFs, @Now), 0
    FROM fmg.ImportStaging s
    LEFT JOIN fmg.ImportStaging p ON p.ItemType = N'FOLDER' AND p.RelativePath = s.ParentPath
    JOIN fmg.AllowedFileTypes t ON t.IsActive = 1 AND t.Extension = s.Extension
    WHERE s.ItemType = N'FILE' AND s.FileId IS NULL
      AND NOT EXISTS (SELECT 1 FROM fmg.Files f
                      WHERE f.IsDeleted = 0 AND f.FileName = s.ItemName
                        AND ((p.FolderId IS NULL AND f.FolderId IS NULL) OR f.FolderId = p.FolderId))
    ORDER BY s.RelativePath;

    UPDATE s SET s.FileId = f.FileId
    FROM fmg.ImportStaging s
    JOIN fmg.Files f ON f.StoredFileName = s.StoredFileName
    WHERE s.ItemType = N'FILE' AND s.FileId IS NULL;

    -- Live file with the same folder and name that this import did not create: reported, not duplicated.
    UPDATE #Counts SET FilesAlreadyPresent =
        (SELECT COUNT(*) FROM fmg.ImportStaging s
         WHERE s.ItemType = N'FILE' AND s.FileId IS NULL
           AND NOT EXISTS (SELECT 1 FROM #Skipped k WHERE k.ImportStagingId = s.ImportStagingId));

    -- Extras: the history (R16: one row per CREATE / UPLOAD; PerformedBy = who ran the import).
    INSERT INTO fmg.ActivityLog (FileId, FolderId, Action, OldValue, NewValue, PerformedBy, PerformedAt)
    SELECT NULL, n.FolderId, N'CREATE', NULL, CAST(n.FolderName AS NVARCHAR(1000)), @By, n.CreatedAt FROM #NewFolders n
    UNION ALL
    SELECT n.FileId, NULL, N'UPLOAD', NULL, CAST(n.FileName AS NVARCHAR(1000)), @By, n.UploadedAt FROM #NewFiles n;

    COMMIT;
    PRINT N'File Manager data imported.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK;
    SET NOEXEC ON;   -- nothing was written; skip the report
    THROW;
END CATCH;
GO


/* =============================================================================
   4. REPORT
   ============================================================================= */
SELECT N'folders staged -> imported now / reused (already existed)' AS Mapping,
       (SELECT COUNT(*) FROM fmg.ImportStaging WHERE ItemType = N'FOLDER') AS Staged,
       (SELECT COUNT(*) FROM #NewFolders) AS ImportedNow, (SELECT FoldersReused FROM #Counts) AS Reused
UNION ALL
SELECT N'files staged -> imported now / already present (same folder and name)',
       (SELECT COUNT(*) FROM fmg.ImportStaging WHERE ItemType = N'FILE'),
       (SELECT COUNT(*) FROM #NewFiles), (SELECT FilesAlreadyPresent FROM #Counts);

SELECT N'Totals in the database' AS Totals, (SELECT COUNT(*) FROM fmg.Folders) AS Folders, (SELECT COUNT(*) FROM fmg.Files) AS Files,
       (SELECT SUM(SizeBytes) FROM fmg.Files) AS FileBytes, (SELECT COUNT(*) FROM fmg.ActivityLog) AS ActivityRows;

-- Files NOT imported: the extension is not an active allowed type.
DECLARE @SkippedCount INT = (SELECT COUNT(*) FROM #Skipped);
PRINT CONCAT(N'Files not imported (extension not active in fmg.AllowedFileTypes): ', @SkippedCount);
SELECT N'File NOT imported' AS Skipped, RelativePath, Extension, Reason FROM #Skipped ORDER BY RelativePath;

-- Staged files whose copy the walker made but that were not imported: their bytes sit in the file store unreferenced.
SELECT N'Copied bytes with no fmg.Files row (unreferenced; harmless, remove by hand if wanted)' AS Warning, s.RelativePath, s.StoredFileName
FROM fmg.ImportStaging s
WHERE s.ItemType = N'FILE' AND s.FileId IS NULL
ORDER BY s.RelativePath;
GO

SET NOEXEC OFF;   -- always last
GO


/* =============================================================================
   CLEAN-UP  (commented out) - after the import is checked, the staging table can go.
   RESET (before go-live only): empties what this import created. Imported rows are the ones whose
   StoredFileName is in the staging table; ActivityLog rows point at them, so they go first.
   ============================================================================= */
/*
BEGIN TRAN;
    DELETE a FROM fmg.ActivityLog a
      WHERE a.FileId   IN (SELECT FileId   FROM fmg.ImportStaging WHERE FileId   IS NOT NULL)
         OR a.FolderId IN (SELECT FolderId FROM fmg.ImportStaging WHERE FolderId IS NOT NULL);
    DELETE FROM fmg.Files   WHERE FileId   IN (SELECT FileId   FROM fmg.ImportStaging WHERE FileId   IS NOT NULL);
    -- folders deepest first (self-referencing FK)
    DECLARE @n INT = 1;
    WHILE @n > 0
    BEGIN
        DELETE f FROM fmg.Folders f
        WHERE f.FolderId IN (SELECT FolderId FROM fmg.ImportStaging WHERE FolderId IS NOT NULL)
          AND NOT EXISTS (SELECT 1 FROM fmg.Folders c WHERE c.ParentFolderId = f.FolderId)
          AND NOT EXISTS (SELECT 1 FROM fmg.Files x WHERE x.FolderId = f.FolderId)
          AND NOT EXISTS (SELECT 1 FROM fmg.ActivityLog a WHERE a.FolderId = f.FolderId);
        SET @n = @@ROWCOUNT;
    END
    UPDATE fmg.ImportStaging SET FolderId = NULL, FileId = NULL;
COMMIT;
-- DROP TABLE fmg.ImportStaging;   -- when the import is done and verified
GO
*/
