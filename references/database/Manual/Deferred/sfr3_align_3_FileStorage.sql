/* =============================================================================
   CORETRACK - SFR3 ALIGN 3: KEEP THE UPLOADED FILES                2026-11-18
   -----------------------------------------------------------------------------
   Database   : [cas.coretrack]   Schema: sfr3
   Run after  : Manual/sfr3_align.sql and Manual/sfr3_align_2_IsCurrent.sql
   Matches    : Sql/SFR3_Schema.sql (DESIGN NOTES note 1, revised 2026-11-18)

   STATUS: DEFERRED (Ralph, 2026-11-18) - kept in Manual/Deferred until the
   SFR3 upload feature is built. Do NOT run with the current migration steps.
   When it is run, add the same columns to section 2.1 of Sql/SFR3_Schema.sql.

   Why: every SFR3 Excel upload is saved on the CoreTrack server so each score
   can be traced back to the exact file.

   What it does (sfr3.ImportBatches only)
     1  Stops if ImportBatches already has rows (the new file columns are
        required; the migration leaves this table empty, so it should be).
     2  RowsUpdated -> RowsReplaced (with IsCurrent a re-upload no longer
        updates a row: the old copy is set to IsCurrent = 0 and a new row added).
     3  Adds the file columns: StoredFileName, StoragePath, ContentType,
        FileSizeBytes, FileHash (SHA-256), FilePurgedAt.
     4  Adds UQ_ImportBatches_StoredFileName, CK_ImportBatches_File and the
        index IX_ImportBatches_Type_FileHash ("this file was uploaded before").
     5  Lists the columns.

   The file itself is written by the CoreTrack import code, not by SQL:
     <SFR3 upload root from app settings>\<StoragePath>\<StoredFileName>
   Re-runnable: every step is guarded.
   ============================================================================= */

USE [cas.coretrack];
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

/* 1. Table must be empty --------------------------------------------------------- */
IF EXISTS (SELECT 1 FROM sfr3.ImportBatches)
   AND COL_LENGTH(N'sfr3.ImportBatches', N'StoredFileName') IS NULL
BEGIN
    RAISERROR (N'sfr3.ImportBatches already has rows - the new required file columns cannot be added. Ask Claude for a version that fills them.', 16, 1);
    SET NOEXEC ON;
END
GO

/* 2. RowsUpdated -> RowsReplaced -------------------------------------------------- */
IF COL_LENGTH(N'sfr3.ImportBatches', N'RowsUpdated') IS NOT NULL
BEGIN
    IF OBJECT_ID(N'sfr3.CK_ImportBatches_Counts', N'C') IS NOT NULL
        ALTER TABLE sfr3.ImportBatches DROP CONSTRAINT CK_ImportBatches_Counts;   -- re-added below with the new name

    EXEC sp_rename N'sfr3.ImportBatches.RowsUpdated', N'RowsReplaced', N'COLUMN';

    IF OBJECT_ID(N'sfr3.DF_ImportBatches_RowsUpdated', N'D') IS NOT NULL
        EXEC sp_rename N'sfr3.DF_ImportBatches_RowsUpdated', N'DF_ImportBatches_RowsReplaced', N'OBJECT';
END
GO

IF OBJECT_ID(N'sfr3.CK_ImportBatches_Counts', N'C') IS NULL
    ALTER TABLE sfr3.ImportBatches ADD CONSTRAINT CK_ImportBatches_Counts
        CHECK (RowsRead >= 0 AND RowsImported >= 0 AND RowsReplaced >= 0 AND RowsUnmatched >= 0 AND RowsRejected >= 0);
GO

/* 3. File columns (table is empty, so NOT NULL needs no default) ------------------ */
IF COL_LENGTH(N'sfr3.ImportBatches', N'StoredFileName') IS NULL
    ALTER TABLE sfr3.ImportBatches ADD StoredFileName NVARCHAR(100) NOT NULL;     -- '<guid>.<ext>' on the server
IF COL_LENGTH(N'sfr3.ImportBatches', N'StoragePath') IS NULL
    ALTER TABLE sfr3.ImportBatches ADD StoragePath    NVARCHAR(500) NOT NULL;     -- folder under the SFR3 upload root, e.g. 'sfr3\2026\11'
IF COL_LENGTH(N'sfr3.ImportBatches', N'ContentType') IS NULL
    ALTER TABLE sfr3.ImportBatches ADD ContentType    NVARCHAR(100) NULL;
IF COL_LENGTH(N'sfr3.ImportBatches', N'FileSizeBytes') IS NULL
    ALTER TABLE sfr3.ImportBatches ADD FileSizeBytes  BIGINT        NOT NULL;
IF COL_LENGTH(N'sfr3.ImportBatches', N'FileHash') IS NULL
    ALTER TABLE sfr3.ImportBatches ADD FileHash       CHAR(64)      NOT NULL;     -- SHA-256 (hex)
IF COL_LENGTH(N'sfr3.ImportBatches', N'FilePurgedAt') IS NULL
    ALTER TABLE sfr3.ImportBatches ADD FilePurgedAt   DATETIME      NULL;         -- set if a retention clean-up deleted the file
GO

/* 4. Keys and index --------------------------------------------------------------- */
IF OBJECT_ID(N'sfr3.UQ_ImportBatches_StoredFileName', N'UQ') IS NULL
    ALTER TABLE sfr3.ImportBatches ADD CONSTRAINT UQ_ImportBatches_StoredFileName UNIQUE (StoredFileName);
IF OBJECT_ID(N'sfr3.CK_ImportBatches_File', N'C') IS NULL
    ALTER TABLE sfr3.ImportBatches ADD CONSTRAINT CK_ImportBatches_File CHECK (FileSizeBytes > 0 AND LEN(FileHash) = 64);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'sfr3.ImportBatches') AND name = N'IX_ImportBatches_Type_FileHash')
    CREATE INDEX IX_ImportBatches_Type_FileHash ON sfr3.ImportBatches (ImportType, FileHash);
GO

/* 5. Check ------------------------------------------------------------------------- */
SELECT c.column_id, c.name AS ColumnName, TYPE_NAME(c.user_type_id) AS DataType, c.max_length, c.is_nullable
FROM sys.columns c
WHERE c.object_id = OBJECT_ID(N'sfr3.ImportBatches')
ORDER BY c.column_id;
GO

SET NOEXEC OFF;   -- always last
GO
