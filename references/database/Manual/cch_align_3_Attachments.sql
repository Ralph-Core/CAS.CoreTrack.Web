/* =============================================================================
   CORETRACK - CCH ALIGN 3: SUPPORTING DOCUMENTS TABLE                2026-11-27
   -----------------------------------------------------------------------------
   Database   : [cas.coretrack]   Schema: cch
   Run after  : Manual/cch_align_2_SignatureRoleUnique.sql
   Matches    : Sql/Coaching_Schema.sql (DESIGN NOTES note 7), Current/cch_tables.sql
   Plan 04 ruling R3 (naming as fmg.Files).

   Why: a coaching log can carry several PDF supporting files (at most 5 live ones; each up
   to the CoachingAttachment purpose limit, 10 MB). The single cch.Sessions.AttachmentFileName
   column cannot hold the stored name, size, hash and content type IFileStore keeps on the
   owner. That column stays (migration 05 fills it from the old single upload; those old files
   are NOT in the IFileStore root, ruling R4).

   What it does
     1  Creates cch.Attachments (guarded) with PK_Attachments, UQ_Attachments_StoredFileName,
        CK_Attachments_SizeBytes (>= 0) and FK_Attachments_Sessions.
     2  Creates IX_Attachments_CoachingId.
        Serves: "the attachments of a log" (detail, download, the 5-file cap) and the FK.
     3  Lists the result.
   CreatedAt has a GETDATE() default for parity with the other tables only; the service always
   sets it from IDateTimeProvider (ADR 0009). Soft delete: IsDeleted (the file is kept).

   Re-runnable: every object is guarded. Never deletes data.
   ============================================================================= */

USE [cas.coretrack];
GO

IF OBJECT_ID(N'cch.Attachments', N'U') IS NULL
BEGIN
    CREATE TABLE cch.Attachments
    (
        CoachingAttachmentId  INT IDENTITY(1,1) NOT NULL,
        CoachingId            INT               NOT NULL,

        -- File
        FileName              NVARCHAR(255)     NOT NULL,   -- original name, display only
        StoredFileName        NVARCHAR(100)     NOT NULL,   -- name in the file store
        ContentType           NVARCHAR(200)     NOT NULL,
        SizeBytes             BIGINT            NOT NULL,
        Checksum              CHAR(64)          NULL,

        -- Audit
        IsDeleted             BIT               NOT NULL CONSTRAINT DF_Attachments_IsDeleted DEFAULT (0),
        CreatedBy             INT               NOT NULL,
        CreatedAt             DATETIME          NOT NULL CONSTRAINT DF_Attachments_CreatedAt DEFAULT (GETDATE()),
        UpdatedBy             INT               NULL,
        UpdatedAt             DATETIME          NULL,

        CONSTRAINT PK_Attachments PRIMARY KEY (CoachingAttachmentId),
        CONSTRAINT UQ_Attachments_StoredFileName UNIQUE (StoredFileName),
        CONSTRAINT CK_Attachments_SizeBytes CHECK (SizeBytes >= 0),
        CONSTRAINT FK_Attachments_Sessions
            FOREIGN KEY (CoachingId) REFERENCES cch.Sessions (CoachingId)
    );
    PRINT N'Created cch.Attachments.';
END
ELSE
    PRINT N'cch.Attachments already exists - nothing to do.';
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'cch.Attachments')
                                         AND name = N'IX_Attachments_CoachingId')
BEGIN
    CREATE INDEX IX_Attachments_CoachingId ON cch.Attachments (CoachingId);
    PRINT N'Created IX_Attachments_CoachingId.';
END
GO

/* Check ------------------------------------------------------------------------- */
SELECT COUNT(*) AS Attachments FROM cch.Attachments;
GO
