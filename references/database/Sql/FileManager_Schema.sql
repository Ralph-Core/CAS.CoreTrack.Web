/* =============================================================================
   CORETRACK - FILE MANAGER MODULE
   -----------------------------------------------------------------------------
   Database   : [cas.coretrack]
   Schema     : fmg
   Convention : PascalCase tables and columns; no "FileManager" prefix on table
                names because the fmg schema already says it
   Prepared   : 2026-11-06
   Basis      : core-ops-portal @ e795ed3 (FileManagerServices, PolicyController
                file_manager endpoints)

   Old DB                                       fmg (new DB)
   -------------------------------------------  -------------------------------
   (none - folders read from disk)              fmg.Folders
   (none - files read from disk)                fmg.Files
   (none - only module-level RBAC permissions)  fmg.FolderPermissions      "just in case"
   (none - no history)                          fmg.ActivityLog
   (hard-coded switch in ViewFileAsync)         fmg.AllowedFileTypes       lookup

   The files themselves stay on the file server; these tables track them.

   Run order (this file, top to bottom):
     1  Schema
     2  Lookup                 AllowedFileTypes
     3  Tree tables            Folders, Files
     4  Access                 FolderPermissions
     5  History                ActivityLog
     6  Seed data              allowed file types

   Re-runnable: every CREATE and seed INSERT is guarded.

   Cross-database note: DepartmentId, TeamId, EmployeeId and the *By columns
   point to employee/department/user data outside this schema (no FK).
   ============================================================================= */

/* =============================================================================
   DESIGN NOTES - NEW TABLES: WHAT THEY ARE FOR AND WHAT THEY IMPROVE
   -----------------------------------------------------------------------------
   Today (FileManagerServices): every action works straight on the disk under
   {BaseFileLocation}/ops_portal/file-manager/. Listing reads the folder;
   rename/move call Directory.Move / File.Move; delete is permanent (folders
   recursively). Access is only filemanager.view/create/edit/delete, the same
   for every folder.

   1) fmg.Folders + fmg.Files   (the tree, tracked in the database)
      Before : The disk was the only record. Folder/file names were the paths,
               so renaming or moving a folder physically moved everything in it.
               No uploader, no description, search by file name only.
      Use    : The app lists, searches, sorts and pages from these tables.
               A file is saved ONCE on disk under a fixed StoredFileName (a GUID)
               in StoragePath, e.g. file-manager/2026/11/3f2a...e1.pdf.
               FileName (what users see) and FolderId (where it appears) are
               database values only.
      Improves:
               - Rename and move become a single UPDATE; nothing moves on disk,
                 so they are instant and can't half-fail.
               - Uploader, upload date, size, type and Description are kept.
               - Delete is a soft delete (IsDeleted) = a Trash with Restore.
                 A scheduled clean-up can remove the disk file after N days.
               - Duplicate names in the same folder are blocked by the database
                 (today's rule, now enforced), and Checksum can flag the same
                 file uploaded twice.
               - Breadcrumbs / full path come from a recursive query:
                   WITH Tree AS (
                       SELECT FolderId, ParentFolderId, CAST(FolderName AS NVARCHAR(4000)) AS FullPath
                       FROM fmg.Folders WHERE FolderId = @FolderId
                       UNION ALL
                       SELECT p.FolderId, p.ParentFolderId, CAST(p.FolderName + N'/' + t.FullPath AS NVARCHAR(4000))
                       FROM fmg.Folders p JOIN Tree t ON t.ParentFolderId = p.FolderId
                   )
                   SELECT FullPath FROM Tree WHERE ParentFolderId IS NULL;

   2) fmg.FolderPermissions   ("just in case": per-folder access)
      Before : Anyone with filemanager.view sees every folder.
      Use    : Rows on a folder restrict it to departments / teams / employees,
               with CanView / CanUpload / CanEdit / CanDelete. Rule for the app:
                 - The module permission (filemanager.*) is still required.
                 - A folder with no rows inherits from its nearest parent that
                   has rows; if none up the chain have rows, everyone with the
                   module permission has access (today's behaviour).
      Improves: HR-only or campaign-only folders without separate modules.
      If not needed yet: leave it empty.

   3) fmg.ActivityLog   (history)
      Before : No record of who uploaded, renamed, moved or deleted anything.
      Use    : The app writes one row per action. OldValue / NewValue hold what
               changed (old/new name, old/new FolderId). VIEW and DOWNLOAD
               logging is optional - turn it on if you need "who opened this".
      Improves:
               - Answers "who deleted this and when?" and supports Restore.
               - Per-file history panel:
                   SELECT Action, OldValue, NewValue, PerformedBy, PerformedAt
                   FROM fmg.ActivityLog
                   WHERE FileId = @FileId
                   ORDER BY PerformedAt DESC;

   4) fmg.AllowedFileTypes   (lookup)
      Before : No upload validation (any extension, any size). The view
               endpoint picks the content type from a hard-coded switch, which
               also maps .doc/.xls/.ppt to the newer Office types and serves
               .html/.js/.svg inline - those can run script in the browser.
      Use    : Upload checks the extension is active and within MaxSizeMb;
               view/download use ContentType; AllowInlineView decides whether
               the browser may open it or must download it.
      Improves: Blocks risky types, sets size limits, fixes content types -
               all editable without a deploy. The seed leaves html/js/svg out.
   ============================================================================= */

USE [cas.coretrack];
GO

-- Required for the filtered unique indexes and the persisted computed column.
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

/* =============================================================================
   1. SCHEMA
   ============================================================================= */
IF SCHEMA_ID(N'fmg') IS NULL
    EXEC (N'CREATE SCHEMA fmg AUTHORIZATION dbo;');
GO


/* =============================================================================
   2. LOOKUP
   ============================================================================= */

/* -----------------------------------------------------------------------------
   2.1 fmg.AllowedFileTypes
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'fmg.AllowedFileTypes', N'U') IS NULL
BEGIN
    CREATE TABLE fmg.AllowedFileTypes
    (
        FileTypeId       INT IDENTITY(1,1) NOT NULL,

        -- Type
        Extension        NVARCHAR(20)      NOT NULL,      -- lower case with dot, e.g. '.pdf'
        ContentType      NVARCHAR(200)     NOT NULL,
        Category         NVARCHAR(50)      NOT NULL,      -- 'Document', 'Spreadsheet', 'Presentation', 'Image', 'Video', 'Audio', 'Text'

        -- Rules
        AllowInlineView  BIT               NOT NULL CONSTRAINT DF_AllowedFileTypes_AllowInlineView DEFAULT (0),
        MaxSizeMb        INT               NULL,          -- NULL = no type-specific limit

        -- Display
        IsActive         BIT               NOT NULL CONSTRAINT DF_AllowedFileTypes_IsActive  DEFAULT (1),

        -- Audit
        CreatedBy        INT               NULL,
        CreatedAt        DATETIME          NOT NULL CONSTRAINT DF_AllowedFileTypes_CreatedAt DEFAULT (GETDATE()),
        UpdatedBy        INT               NULL,
        UpdatedAt        DATETIME          NULL,

        CONSTRAINT PK_AllowedFileTypes           PRIMARY KEY (FileTypeId),
        CONSTRAINT UQ_AllowedFileTypes_Extension UNIQUE (Extension),
        CONSTRAINT CK_AllowedFileTypes_Extension CHECK (Extension LIKE N'.%'),
        CONSTRAINT CK_AllowedFileTypes_MaxSizeMb CHECK (MaxSizeMb IS NULL OR MaxSizeMb > 0)
    );
END
GO


/* =============================================================================
   3. TREE TABLES
   ============================================================================= */

/* -----------------------------------------------------------------------------
   3.1 fmg.Folders
   ParentFolderId NULL = top-level folder.
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'fmg.Folders', N'U') IS NULL
BEGIN
    CREATE TABLE fmg.Folders
    (
        FolderId        INT IDENTITY(1,1) NOT NULL,
        ParentFolderId  INT               NULL,

        -- Folder
        FolderName      NVARCHAR(255)     NOT NULL,
        Description     NVARCHAR(MAX)     NULL,

        -- Soft delete (Trash)
        IsDeleted       BIT               NOT NULL CONSTRAINT DF_Folders_IsDeleted DEFAULT (0),
        DeletedBy       INT               NULL,
        DeletedAt       DATETIME          NULL,

        -- Audit
        CreatedBy       INT               NOT NULL,
        CreatedAt       DATETIME          NOT NULL CONSTRAINT DF_Folders_CreatedAt DEFAULT (GETDATE()),
        UpdatedBy       INT               NULL,
        UpdatedAt       DATETIME          NULL,

        CONSTRAINT PK_Folders PRIMARY KEY (FolderId),
        CONSTRAINT FK_Folders_ParentFolder
            FOREIGN KEY (ParentFolderId) REFERENCES fmg.Folders (FolderId),
        CONSTRAINT CK_Folders_NotOwnParent CHECK (ParentFolderId IS NULL OR ParentFolderId <> FolderId)
    );

    -- No two active folders with the same name in the same parent (NULL parent = top level).
    CREATE UNIQUE INDEX UX_Folders_Parent_Name_Active
        ON fmg.Folders (ParentFolderId, FolderName)
        WHERE IsDeleted = 0;
END
GO

/* -----------------------------------------------------------------------------
   3.2 fmg.Files
   FolderId NULL = file sits at the top level.
   StoragePath + StoredFileName = where the bytes are on the file server,
   relative to {BaseFileLocation}/ops_portal/. They never change after upload.
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'fmg.Files', N'U') IS NULL
BEGIN
    CREATE TABLE fmg.Files
    (
        FileId          INT IDENTITY(1,1) NOT NULL,
        FolderId        INT               NULL,

        -- What users see
        FileName        NVARCHAR(255)     NOT NULL,      -- display name incl. extension
        Description     NVARCHAR(MAX)     NULL,

        -- File details
        FileTypeId      INT               NULL,          -- matched AllowedFileTypes row at upload
        Extension       NVARCHAR(20)      NOT NULL,
        ContentType     NVARCHAR(200)     NOT NULL,
        SizeBytes       BIGINT            NOT NULL,
        Checksum        CHAR(64)          NULL,          -- SHA-256 hex, optional duplicate check

        -- Where it is stored (fixed after upload)
        StoragePath     NVARCHAR(500)     NOT NULL,      -- e.g. 'file-manager/2026/11'
        StoredFileName  NVARCHAR(100)     NOT NULL,      -- e.g. '3f2a9c...e1.pdf' (GUID + extension)

        -- Upload
        UploadedBy      INT               NOT NULL,
        UploadedAt      DATETIME          NOT NULL CONSTRAINT DF_Files_UploadedAt DEFAULT (GETDATE()),

        -- Soft delete (Trash)
        IsDeleted       BIT               NOT NULL CONSTRAINT DF_Files_IsDeleted DEFAULT (0),
        DeletedBy       INT               NULL,
        DeletedAt       DATETIME          NULL,

        -- Audit (rename / move / description edits)
        UpdatedBy       INT               NULL,
        UpdatedAt       DATETIME          NULL,

        CONSTRAINT PK_Files PRIMARY KEY (FileId),
        CONSTRAINT UQ_Files_StoredFileName UNIQUE (StoredFileName),
        CONSTRAINT FK_Files_Folders
            FOREIGN KEY (FolderId)   REFERENCES fmg.Folders          (FolderId),
        CONSTRAINT FK_Files_AllowedFileTypes
            FOREIGN KEY (FileTypeId) REFERENCES fmg.AllowedFileTypes (FileTypeId),
        CONSTRAINT CK_Files_SizeBytes CHECK (SizeBytes >= 0)
    );

    -- No two active files with the same name in the same folder (today's upload rule).
    CREATE UNIQUE INDEX UX_Files_Folder_Name_Active
        ON fmg.Files (FolderId, FileName)
        WHERE IsDeleted = 0;
    CREATE INDEX IX_Files_UploadedBy ON fmg.Files (UploadedBy);
    CREATE INDEX IX_Files_Checksum   ON fmg.Files (Checksum) WHERE Checksum IS NOT NULL;
END
GO


/* =============================================================================
   4. ACCESS  ("just in case")
   ============================================================================= */

/* -----------------------------------------------------------------------------
   4.1 fmg.FolderPermissions
   Same audience pattern as pol.DocumentPermissions:
     Department-level : DepartmentId only
     Team-level       : DepartmentId + TeamId
     Employee-level   : DepartmentId + TeamId + EmployeeId
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'fmg.FolderPermissions', N'U') IS NULL
BEGIN
    CREATE TABLE fmg.FolderPermissions
    (
        PermissionId    INT IDENTITY(1,1) NOT NULL,
        FolderId        INT               NOT NULL,

        -- Audience scope
        DepartmentId    INT               NOT NULL,
        TeamId          INT               NULL,
        EmployeeId      INT               NULL,
        ScopeLevel      AS (CASE WHEN EmployeeId IS NOT NULL THEN N'EMPLOYEE'
                                 WHEN TeamId     IS NOT NULL THEN N'TEAM'
                                 ELSE N'DEPARTMENT' END) PERSISTED,

        -- What they can do in this folder
        CanView         BIT               NOT NULL CONSTRAINT DF_FolderPermissions_CanView   DEFAULT (1),
        CanUpload       BIT               NOT NULL CONSTRAINT DF_FolderPermissions_CanUpload DEFAULT (0),
        CanEdit         BIT               NOT NULL CONSTRAINT DF_FolderPermissions_CanEdit   DEFAULT (0),
        CanDelete       BIT               NOT NULL CONSTRAINT DF_FolderPermissions_CanDelete DEFAULT (0),

        -- Audit
        CreatedBy       INT               NOT NULL,
        CreatedAt       DATETIME          NOT NULL CONSTRAINT DF_FolderPermissions_CreatedAt DEFAULT (GETDATE()),
        UpdatedBy       INT               NULL,
        UpdatedAt       DATETIME          NULL,

        CONSTRAINT PK_FolderPermissions PRIMARY KEY (PermissionId),
        CONSTRAINT UQ_FolderPermissions_Folder_Scope UNIQUE (FolderId, DepartmentId, TeamId, EmployeeId),
        CONSTRAINT FK_FolderPermissions_Folders
            FOREIGN KEY (FolderId) REFERENCES fmg.Folders (FolderId)
    );

    CREATE INDEX IX_FolderPermissions_DepartmentId_TeamId ON fmg.FolderPermissions (DepartmentId, TeamId);
    CREATE INDEX IX_FolderPermissions_EmployeeId          ON fmg.FolderPermissions (EmployeeId);
END
GO


/* =============================================================================
   5. HISTORY
   ============================================================================= */

/* -----------------------------------------------------------------------------
   5.1 fmg.ActivityLog
   One row per action. Exactly one of FileId / FolderId is set.
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'fmg.ActivityLog', N'U') IS NULL
BEGIN
    CREATE TABLE fmg.ActivityLog
    (
        ActivityId    BIGINT IDENTITY(1,1) NOT NULL,

        -- Target
        FileId        INT               NULL,
        FolderId      INT               NULL,

        -- Action
        Action        NVARCHAR(30)      NOT NULL,
        OldValue      NVARCHAR(1000)    NULL,            -- e.g. old name / old FolderId
        NewValue      NVARCHAR(1000)    NULL,            -- e.g. new name / new FolderId

        -- Who / when
        PerformedBy   INT               NOT NULL,
        PerformedAt   DATETIME          NOT NULL CONSTRAINT DF_ActivityLog_PerformedAt DEFAULT (GETDATE()),

        CONSTRAINT PK_ActivityLog PRIMARY KEY (ActivityId),
        CONSTRAINT FK_ActivityLog_Files
            FOREIGN KEY (FileId)   REFERENCES fmg.Files   (FileId),
        CONSTRAINT FK_ActivityLog_Folders
            FOREIGN KEY (FolderId) REFERENCES fmg.Folders (FolderId),
        CONSTRAINT CK_ActivityLog_OneTarget
            CHECK ((FileId IS NOT NULL AND FolderId IS NULL) OR (FileId IS NULL AND FolderId IS NOT NULL)),
        CONSTRAINT CK_ActivityLog_Action
            CHECK (Action IN (N'CREATE', N'UPLOAD', N'RENAME', N'MOVE', N'EDIT',
                              N'DELETE', N'RESTORE', N'PURGE', N'VIEW', N'DOWNLOAD',
                              N'PERMISSION_CHANGE'))
    );

    CREATE INDEX IX_ActivityLog_FileId      ON fmg.ActivityLog (FileId, PerformedAt)   WHERE FileId   IS NOT NULL;
    CREATE INDEX IX_ActivityLog_FolderId    ON fmg.ActivityLog (FolderId, PerformedAt) WHERE FolderId IS NOT NULL;
    CREATE INDEX IX_ActivityLog_PerformedBy ON fmg.ActivityLog (PerformedBy, PerformedAt);
END
GO


/* =============================================================================
   6. SEED DATA
   Common business file types, with correct content types. html / htm / js /
   css / svg are left out on purpose (they can run script when viewed inline).
   MaxSizeMb values are starting points - adjust to your file server limits.
   ============================================================================= */
INSERT INTO fmg.AllowedFileTypes (Extension, ContentType, Category, AllowInlineView, MaxSizeMb)
SELECT v.Extension, v.ContentType, v.Category, v.AllowInlineView, v.MaxSizeMb
FROM (VALUES
    (N'.pdf',  N'application/pdf',                                                           N'Document',     1, 50),
    (N'.doc',  N'application/msword',                                                        N'Document',     0, 50),
    (N'.docx', N'application/vnd.openxmlformats-officedocument.wordprocessingml.document',   N'Document',     0, 50),
    (N'.xls',  N'application/vnd.ms-excel',                                                  N'Spreadsheet',  0, 50),
    (N'.xlsx', N'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet',         N'Spreadsheet',  0, 50),
    (N'.csv',  N'text/csv',                                                                  N'Spreadsheet',  0, 50),
    (N'.ppt',  N'application/vnd.ms-powerpoint',                                             N'Presentation', 0, 100),
    (N'.pptx', N'application/vnd.openxmlformats-officedocument.presentationml.presentation', N'Presentation', 0, 100),
    (N'.txt',  N'text/plain',                                                                N'Text',         1, 10),
    (N'.jpg',  N'image/jpeg',                                                                N'Image',        1, 20),
    (N'.jpeg', N'image/jpeg',                                                                N'Image',        1, 20),
    (N'.png',  N'image/png',                                                                 N'Image',        1, 20),
    (N'.gif',  N'image/gif',                                                                 N'Image',        1, 20),
    (N'.mp4',  N'video/mp4',                                                                 N'Video',        1, 500),
    (N'.mp3',  N'audio/mpeg',                                                                N'Audio',        1, 100)
) AS v (Extension, ContentType, Category, AllowInlineView, MaxSizeMb)
WHERE NOT EXISTS (SELECT 1 FROM fmg.AllowedFileTypes t WHERE t.Extension = v.Extension);
GO


/* =============================================================================
   QUICK CHECK  (expect 5 tables, 15 file types)
   ============================================================================= */
SELECT t.name AS TableName
FROM sys.tables t
WHERE t.schema_id = SCHEMA_ID(N'fmg')
ORDER BY t.name;

SELECT COUNT(*) AS AllowedFileTypes FROM fmg.AllowedFileTypes;
GO
