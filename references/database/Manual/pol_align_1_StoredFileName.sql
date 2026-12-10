/* =============================================================================
   CORETRACK - POL ALIGN 1: STORED FILE NAME ON THE DOCUMENT          2026-12-02
   -----------------------------------------------------------------------------
   Database   : [cas.coretrack]   Schema: pol
   Run after  : Sql/Policy_Schema.sql (pol tables exist)
   Matches    : Sql/Policy_Schema.sql (DESIGN NOTES note 5), Current/pol_tables.sql
   Plan 06 ruling R7 (naming as cch.Attachments / fmg.Files).

   Why: pol.Documents has one FileName column. The new app saves the .docx through the file
   store under a GUID name (<Files:Root>/policy-documents/<32 hex>.docx), so it needs to keep
   BOTH the original upload name (FileName: display and download base) and the stored name.

   What it does
     1  Adds pol.Documents.StoredFileName NVARCHAR(100) NULL. NULL = a migrated document whose
        file has not been copied into the file store yet (08_Policy_Files_Copy.ps1 fills it);
        preview / download answer 409 "not available yet" for those.
     2  Creates the filtered unique index UX_Documents_StoredFileName (StoredFileName IS NOT
        NULL). Serves: one stored file per document, and the lookup of a document by its
        stored name. Needs QUOTED_IDENTIFIER and ANSI_NULLS ON (set below); run with sqlcmd -I.
     3  Lists the result.

   Re-runnable: every step is guarded; a second run changes nothing. Never deletes data.
   ============================================================================= */

USE [cas.coretrack];
GO

-- Required for the filtered unique index.
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

/* 1. Column ------------------------------------------------------------------------ */
IF COL_LENGTH(N'pol.Documents', N'StoredFileName') IS NULL
BEGIN
    ALTER TABLE pol.Documents ADD StoredFileName NVARCHAR(100) NULL;
    PRINT N'Added pol.Documents.StoredFileName.';
END
ELSE
    PRINT N'pol.Documents.StoredFileName already exists - nothing to do.';
GO

/* 2. Filtered unique index ----------------------------------------------------------- */
-- Dynamic SQL: on a first run the column does not exist yet when this batch is compiled.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'pol.Documents')
                                         AND name = N'UX_Documents_StoredFileName')
BEGIN
    EXEC sp_executesql N'
    CREATE UNIQUE INDEX UX_Documents_StoredFileName
        ON pol.Documents (StoredFileName)
        WHERE StoredFileName IS NOT NULL;';
    PRINT N'Created UX_Documents_StoredFileName.';
END
GO

/* 3. Check ----------------------------------------------------------------------------- */
SELECT COUNT(*)                                                    AS Documents,
       SUM(CASE WHEN StoredFileName IS NULL THEN 1 ELSE 0 END)     AS WithoutStoredFile
FROM pol.Documents;
GO
