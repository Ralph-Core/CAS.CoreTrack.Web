/* =============================================================================
   CORETRACK - COACHING MODULE (MODULAR, OVR-STYLE)
   -----------------------------------------------------------------------------
   Database   : [cas.coretrack]
   Schema     : cch
   Convention : PascalCase tables and columns
   Prepared   : 2026-11-05

   Fresh build for the new database. There are no legacy checkbox columns here;
   every ticked checkbox is a row in cch.ItemRecords.

   Mirrors the Ops Violation Report (OVR) design. Table names drop the
   'Coaching' prefix because the cch schema already says it:

     OVR (old DB)                           cch (new DB)
     -------------------------------------  -------------------------------
     ovr_violation_types       (lookup)     cch.Categories
     ovr_offense_items         (lookup)     cch.Items
     ovr_violation_reports     (header)     cch.Sessions
     ovr_offense_records       (selected)   cch.ItemRecords
     ovr_signatures                         cch.Signatures
     ovr_templates                          cch.Templates
     (new, no OVR counterpart)              cch.Attachments   (supporting PDFs, design note 7)
     ovr_violation_offense_level_map        cch.CategoryItemMap
     ovr_offense_item_sanction_map          cch.DepartmentItemMap

   Run order (this file, top to bottom):
     1  Schema
     2  Lookup tables          Categories, Items
     3  Transaction tables     Sessions, Signatures, ItemRecords, Attachments
     4  Mapping tables         CategoryItemMap, DepartmentItemMap
     5  Template table         Templates
     6  Seed data              categories + checkboxes (1:1 with the current form)

   Re-runnable: every CREATE and seed INSERT is guarded.

   Existing database (tables already built): do not rely on this file for the changes of
   2026-11-27, run Manual/cch_align_1_SessionStatus.sql, cch_align_2_SignatureRoleUnique.sql and
   cch_align_3_Attachments.sql instead (they add Sessions.Status, UX_Signatures_CoachingId_Role
   and cch.Attachments). Existing tables keep their column order; only a fresh build is grouped.

   Cross-database note: EmployeeId, DepartmentId and the *By columns point to
   employee/department data that lives outside this schema, so they have no FK.
   ============================================================================= */

/* =============================================================================
   DESIGN NOTES - NEW TABLES: WHAT THEY ARE FOR AND WHAT THEY IMPROVE
   -----------------------------------------------------------------------------
   1) cch.Categories + cch.Items   (replace 15 bit + 4 "others" text columns)
      Before : Every checkbox was a column on coaching_sessions. Adding one meant
               ALTER TABLE + entity + DTO + React form + Word template + the
               dashboard's hard-coded OR chain for "Coaching Actions".
      Use    : The form builds its sections and checkboxes from these tables.
               Admins add, rename, reorder (DisplayOrder) or retire (IsActive)
               items. "Others" is an item with RequiresExplanation = 1.
      Improves:
               - New checkbox = one INSERT, no deployment.
               - Retiring an item hides it from new sessions but keeps history.
               - Per-item reporting becomes possible (e.g. "Audit Error"
                 coachings per month).

   2) cch.ItemRecords   (what was ticked on a session)
      Before : Ticks lived in bit columns; "Others" text in 4 separate columns.
      Use    : One row per ticked checkbox; Specifics holds the "Others" text.
      Improves:
               - Dashboard "Coaching Actions" becomes a join, not code:
                   SELECT DISTINCT c.CategoryName
                   FROM cch.ItemRecords r
                   JOIN cch.Categories c ON c.CoachingCategoryId = r.CoachingCategoryId
                   WHERE r.CoachingId = @CoachingId;
               - "Who was coached on X" is a simple WHERE on CoachingItemId.

   3) cch.CategoryItemMap   ("just in case")
      Before : Shared items are duplicated per section ("Quality Assurance" and
               "Monthly Scorecard" exist under FTC, OPC and PIP).
      Use    : Lets one item appear under several sections.
      Improves: Rename once, report across sections.
      If not needed yet: Items.CoachingCategoryId is enough; the map is seeded
               1:1 from it and can be left as is.

   4) cch.DepartmentItemMap   ("just in case")
      Before : Every campaign sees the same checkboxes.
      Use    : An item with rows here shows only for those departments; an item
               with no rows shows for everyone:
                   SELECT i.*
                   FROM cch.Items i
                   WHERE i.IsActive = 1
                     AND (NOT EXISTS (SELECT 1 FROM cch.DepartmentItemMap m
                                      WHERE m.CoachingItemId = i.CoachingItemId)
                          OR EXISTS (SELECT 1 FROM cch.DepartmentItemMap m
                                     WHERE m.CoachingItemId = i.CoachingItemId
                                       AND m.DepartmentId   = @DepartmentId));
      Improves: Campaign-specific checkboxes without code changes.
      If not needed yet: leave it empty.

   5) cch.Sessions.Status   (Pending / Completed)
      Before : Whether a log was acknowledged was worked out from its signatures on every query.
      Use    : Pending until the coached employee acknowledges, then Completed and locked
               (BR-SIG-005, BR-CCH-004). CK_Sessions_Status lists the two values. The column is
               also the EF concurrency token, so a second acknowledgement or an edit after signing
               loses (409).
      Improves: One cheap column to filter and lock on; same shape as pev.Evaluations.Status.
      If not needed yet: it is required by the coaching service.

   6) cch.Signatures unique (CoachingId, Role)   (UX_Signatures_CoachingId_Role)
      Before : Nothing stopped two signatures for the same role on one log.
      Use    : One signature per role per log (BR-SIG-006); the index is not filtered because
               cch.Signatures has no IsDeleted. Serves "does this log already have a signature
               for this role?" and closes the double-click race.
      Improves: The database is the last line of defence, as for scr and pev.
      If not needed yet: required; migration 05 stops on duplicate (log, role) rows first.

   7) cch.Attachments   (supporting PDF files, up to 5 live per log)
      Before : One AttachmentFileName column on the log; the old portal zipped that single file
               with the merged template.
      Use    : One row per uploaded PDF: original name (display only), stored name, content type,
               size, SHA-256 checksum, soft delete (IsDeleted; the file is kept). Names follow
               fmg.Files. Sessions.AttachmentFileName stays for migrated logs whose old file is
               not in the file store.
      Improves: Several files per log, download by id after the log's scope is checked, size and
               hash kept for integrity.
      If not needed yet: leave it empty.

   Also new on cch.Sessions: DepartmentId / DepartmentName. The form's
   Campaign/Department was never saved before; it is now, which is what
   DepartmentItemMap and department reports need.
   ============================================================================= */

USE [cas.coretrack];
GO

/* =============================================================================
   1. SCHEMA
   ============================================================================= */
IF SCHEMA_ID(N'cch') IS NULL
    EXEC (N'CREATE SCHEMA cch AUTHORIZATION dbo;');
GO


/* =============================================================================
   2. LOOKUP TABLES
   ============================================================================= */

/* -----------------------------------------------------------------------------
   2.1 cch.Categories  (≈ ovr_violation_types)
   The grey section headers on the form.
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'cch.Categories', N'U') IS NULL
BEGIN
    CREATE TABLE cch.Categories
    (
        CoachingCategoryId   INT IDENTITY(1,1) NOT NULL,

        -- Identity
        CategoryCode         NVARCHAR(300)     NOT NULL,
        CategoryName         NVARCHAR(300)     NOT NULL,
        Description          NVARCHAR(MAX)     NULL,

        -- Display
        DisplayOrder         INT               NULL,
        IsActive             BIT               NOT NULL CONSTRAINT DF_Categories_IsActive  DEFAULT (1),

        -- Audit
        CreatedBy            INT               NULL,
        CreatedAt            DATETIME          NOT NULL CONSTRAINT DF_Categories_CreatedAt DEFAULT (GETDATE()),
        UpdatedBy            INT               NULL,
        UpdatedAt            DATETIME          NULL,

        CONSTRAINT PK_Categories              PRIMARY KEY (CoachingCategoryId),
        CONSTRAINT UQ_Categories_CategoryCode UNIQUE (CategoryCode)
    );
END
GO

/* -----------------------------------------------------------------------------
   2.2 cch.Items  (≈ ovr_offense_items)
   Every checkbox. Adding a new checkbox = INSERT a row here.
   "Others" is an item with RequiresExplanation = 1; its text is saved in
   ItemRecords.Specifics.
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'cch.Items', N'U') IS NULL
BEGIN
    CREATE TABLE cch.Items
    (
        CoachingItemId       INT IDENTITY(1,1) NOT NULL,
        CoachingCategoryId   INT               NULL,      -- owning category

        -- Identity
        ItemCode             NVARCHAR(300)     NOT NULL,
        ItemName             NVARCHAR(300)     NOT NULL,
        Description          NVARCHAR(MAX)     NULL,
        RequiresExplanation  BIT               NOT NULL CONSTRAINT DF_Items_RequiresExplanation DEFAULT (0),

        -- Display
        DisplayOrder         INT               NULL,
        IsActive             BIT               NOT NULL CONSTRAINT DF_Items_IsActive            DEFAULT (1),

        -- Audit
        CreatedBy            INT               NULL,
        CreatedAt            DATETIME          NOT NULL CONSTRAINT DF_Items_CreatedAt           DEFAULT (GETDATE()),
        UpdatedBy            INT               NULL,
        UpdatedAt            DATETIME          NULL,

        CONSTRAINT PK_Items          PRIMARY KEY (CoachingItemId),
        CONSTRAINT UQ_Items_ItemCode UNIQUE (ItemCode),
        CONSTRAINT FK_Items_Categories
            FOREIGN KEY (CoachingCategoryId) REFERENCES cch.Categories (CoachingCategoryId)
    );

    CREATE INDEX IX_Items_CoachingCategoryId ON cch.Items (CoachingCategoryId);
END
GO


/* =============================================================================
   3. TRANSACTION TABLES
   ============================================================================= */

/* -----------------------------------------------------------------------------
   3.1 cch.Sessions  (header, ≈ ovr_violation_reports)
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'cch.Sessions', N'U') IS NULL
BEGIN
    CREATE TABLE cch.Sessions
    (
        CoachingId              INT IDENTITY(1,1) NOT NULL,

        -- Coached employee + Campaign/Department
        EmployeeId              INT               NOT NULL,
        DepartmentId            INT               NULL,
        DepartmentName          NVARCHAR(300)     NULL,

        -- Coaching content (supervisor)
        PerfConcerns            NVARCHAR(MAX)     NULL,   -- "Concern / Issue / Incident"
        StartDoing              NVARCHAR(MAX)     NULL,
        StopDoing               NVARCHAR(MAX)     NULL,
        ContinueDoing           NVARCHAR(MAX)     NULL,
        SupervisorNotes         NVARCHAR(MAX)     NULL,

        -- Employee acknowledgement
        EmployeeResponse        NVARCHAR(MAX)     NULL,
        EmployeeCommitment      NVARCHAR(MAX)     NULL,

        -- Distribution
        DistributionEmployee    BIT               NOT NULL CONSTRAINT DF_Sessions_DistributionEmployee   DEFAULT (0),
        DistributionSupervisor  BIT               NOT NULL CONSTRAINT DF_Sessions_DistributionSupervisor DEFAULT (0),
        DistributionDepartment  BIT               NOT NULL CONSTRAINT DF_Sessions_DistributionDepartment DEFAULT (0),

        -- Attachment (migrated logs only; new uploads are rows in cch.Attachments)
        AttachmentFileName      NVARCHAR(500)     NULL,

        -- Workflow (RecordStatus in the code: Pending / Completed)
        Status                  NVARCHAR(50)      NOT NULL CONSTRAINT DF_Sessions_Status DEFAULT (N'Pending'),  -- NEW: was derived from signatures

        -- Audit (CreatedBy = coaching supervisor)
        IsDeleted               BIT               NOT NULL CONSTRAINT DF_Sessions_IsDeleted DEFAULT (0),
        CreatedBy               INT               NOT NULL,
        CreatedAt               DATETIME          NOT NULL CONSTRAINT DF_Sessions_CreatedAt DEFAULT (GETDATE()),
        UpdatedBy               INT               NULL,
        UpdatedAt               DATETIME          NULL,

        CONSTRAINT PK_Sessions PRIMARY KEY (CoachingId),
        CONSTRAINT CK_Sessions_Status CHECK (Status = N'Completed' OR Status = N'Pending')
    );

    CREATE INDEX IX_Sessions_EmployeeId   ON cch.Sessions (EmployeeId);
    CREATE INDEX IX_Sessions_CreatedBy    ON cch.Sessions (CreatedBy);
    CREATE INDEX IX_Sessions_DepartmentId ON cch.Sessions (DepartmentId);
END
GO

/* -----------------------------------------------------------------------------
   3.2 cch.Signatures  (≈ ovr_signatures)
   One row per signer. Signer columns are grouped: who signed, then the
   signature, then when.
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'cch.Signatures', N'U') IS NULL
BEGIN
    CREATE TABLE cch.Signatures
    (
        CoachingSignatureId  INT IDENTITY(1,1) NOT NULL,
        CoachingId           INT               NOT NULL,

        -- Signer
        Role                 NVARCHAR(100)     NOT NULL,  -- e.g. 'employee', 'supervisor'
        SignedByEmployeeId   INT               NOT NULL,
        Signature            NVARCHAR(MAX)     NOT NULL,
        SignedAt             DATETIME          NOT NULL CONSTRAINT DF_Signatures_SignedAt DEFAULT (GETDATE()),

        CONSTRAINT PK_Signatures PRIMARY KEY (CoachingSignatureId),
        CONSTRAINT FK_Signatures_Sessions
            FOREIGN KEY (CoachingId) REFERENCES cch.Sessions (CoachingId)
    );

    CREATE INDEX IX_Signatures_CoachingId ON cch.Signatures (CoachingId);
    -- Serves "does this log already have a signature for this role?" (BR-SIG-006). Not filtered: no IsDeleted.
    CREATE UNIQUE INDEX UX_Signatures_CoachingId_Role ON cch.Signatures (CoachingId, Role);
END
GO

/* -----------------------------------------------------------------------------
   3.3 cch.ItemRecords  (≈ ovr_offense_records)
   One row per ticked checkbox per session.
   CoachingCategoryId is kept on the record so it stays unambiguous if an item
   is later shared across categories through CategoryItemMap.
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'cch.ItemRecords', N'U') IS NULL
BEGIN
    CREATE TABLE cch.ItemRecords
    (
        CoachingItemRecordId  INT IDENTITY(1,1) NOT NULL,
        CoachingId            INT               NOT NULL,

        -- Selected checkbox
        CoachingCategoryId    INT               NOT NULL,
        CoachingItemId        INT               NOT NULL,
        Specifics             NVARCHAR(MAX)     NULL,     -- "Others" text / extra detail

        -- Audit
        CreatedBy             INT               NULL,
        CreatedAt             DATETIME          NOT NULL CONSTRAINT DF_ItemRecords_CreatedAt DEFAULT (GETDATE()),

        CONSTRAINT PK_ItemRecords                     PRIMARY KEY (CoachingItemRecordId),
        CONSTRAINT UQ_ItemRecords_Session_Category_Item UNIQUE (CoachingId, CoachingCategoryId, CoachingItemId),
        CONSTRAINT FK_ItemRecords_Sessions
            FOREIGN KEY (CoachingId)         REFERENCES cch.Sessions   (CoachingId),
        CONSTRAINT FK_ItemRecords_Categories
            FOREIGN KEY (CoachingCategoryId) REFERENCES cch.Categories (CoachingCategoryId),
        CONSTRAINT FK_ItemRecords_Items
            FOREIGN KEY (CoachingItemId)     REFERENCES cch.Items      (CoachingItemId)
    );

    CREATE INDEX IX_ItemRecords_CoachingCategoryId ON cch.ItemRecords (CoachingCategoryId);
    CREATE INDEX IX_ItemRecords_CoachingItemId     ON cch.ItemRecords (CoachingItemId);
END
GO


/* -----------------------------------------------------------------------------
   3.4 cch.Attachments  (supporting PDFs, up to 5 live per log; design note 7)
   Naming as fmg.Files. CreatedAt is always set by the service (ADR 0009).
   ----------------------------------------------------------------------------- */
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

    -- Serves "the attachments of a log" (detail, download, the 5-file cap) and the FK.
    CREATE INDEX IX_Attachments_CoachingId ON cch.Attachments (CoachingId);
END
GO


/* =============================================================================
   4. MAPPING TABLES  ("just in case" - not required on day one)
   ============================================================================= */

/* -----------------------------------------------------------------------------
   4.1 cch.CategoryItemMap  (≈ ovr_violation_offense_level_map)
   Many-to-many Category <-> Item, for when one item should appear under more
   than one section without duplicating the item row.
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'cch.CategoryItemMap', N'U') IS NULL
BEGIN
    CREATE TABLE cch.CategoryItemMap
    (
        MapId               INT IDENTITY(1,1) NOT NULL,
        CoachingCategoryId  INT               NOT NULL,
        CoachingItemId      INT               NOT NULL,
        DisplayOrder        INT               NULL,       -- order of the item inside that category

        CONSTRAINT PK_CategoryItemMap               PRIMARY KEY (MapId),
        CONSTRAINT UQ_CategoryItemMap_Category_Item UNIQUE (CoachingCategoryId, CoachingItemId),
        CONSTRAINT FK_CategoryItemMap_Categories
            FOREIGN KEY (CoachingCategoryId) REFERENCES cch.Categories (CoachingCategoryId),
        CONSTRAINT FK_CategoryItemMap_Items
            FOREIGN KEY (CoachingItemId)     REFERENCES cch.Items      (CoachingItemId)
    );

    CREATE INDEX IX_CategoryItemMap_CoachingItemId ON cch.CategoryItemMap (CoachingItemId);
END
GO

/* -----------------------------------------------------------------------------
   4.2 cch.DepartmentItemMap  (≈ ovr_offense_item_sanction_map)
   Campaign/Department-specific checkboxes:
     - item has NO rows here  -> shown for every department
     - item HAS rows here     -> shown only for the mapped departments
   DepartmentId points to department data outside this schema (no FK).
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'cch.DepartmentItemMap', N'U') IS NULL
BEGIN
    CREATE TABLE cch.DepartmentItemMap
    (
        MapId           INT IDENTITY(1,1) NOT NULL,
        DepartmentId    INT               NOT NULL,
        CoachingItemId  INT               NOT NULL,

        CONSTRAINT PK_DepartmentItemMap                 PRIMARY KEY (MapId),
        CONSTRAINT UQ_DepartmentItemMap_Department_Item UNIQUE (DepartmentId, CoachingItemId),
        CONSTRAINT FK_DepartmentItemMap_Items
            FOREIGN KEY (CoachingItemId) REFERENCES cch.Items (CoachingItemId)
    );

    CREATE INDEX IX_DepartmentItemMap_CoachingItemId ON cch.DepartmentItemMap (CoachingItemId);
END
GO


/* =============================================================================
   5. TEMPLATE TABLE  (≈ ovr_templates)
   ============================================================================= */
IF OBJECT_ID(N'cch.Templates', N'U') IS NULL
BEGIN
    CREATE TABLE cch.Templates
    (
        TemplateId  INT IDENTITY(1,1) NOT NULL,
        FileName    NVARCHAR(500)     NOT NULL,
        IsActive    BIT               NOT NULL CONSTRAINT DF_Templates_IsActive  DEFAULT (1),
        CreatedBy   INT               NULL,
        CreatedAt   DATETIME          NOT NULL CONSTRAINT DF_Templates_CreatedAt DEFAULT (GETDATE()),

        CONSTRAINT PK_Templates PRIMARY KEY (TemplateId)
    );
END
GO


/* =============================================================================
   6. SEED DATA  (1:1 with the current form)
   ItemCode matches the legacy column it replaces in the old database, which
   keeps a future data migration and the Word template mapping explicit.
   ============================================================================= */

-- 6.1 Categories
INSERT INTO cch.Categories (CategoryCode, CategoryName, DisplayOrder)
SELECT v.CategoryCode, v.CategoryName, v.DisplayOrder
FROM (VALUES
    (N'FTC', N'Follow Through Coaching',            1),
    (N'OPC', N'Ops Performance Coaching',           2),
    (N'HRV', N'Ops House Rules Violation Coaching', 3),
    (N'PIP', N'Ops PIP Coaching',                   4)
) AS v (CategoryCode, CategoryName, DisplayOrder)
WHERE NOT EXISTS (SELECT 1 FROM cch.Categories c WHERE c.CategoryCode = v.CategoryCode);
GO

-- 6.2 Checkboxes
INSERT INTO cch.Items (CoachingCategoryId, ItemCode, ItemName, RequiresExplanation, DisplayOrder)
SELECT c.CoachingCategoryId, v.ItemCode, v.ItemName, v.RequiresExplanation, v.DisplayOrder
FROM (VALUES
    -- Category, ItemCode,                       ItemName,                        ReqExpl, Order    -- old column
    (N'FTC', N'FTC_QUALITY_ASSURANCE',          N'Quality Assurance',             0, 1),     -- ftc_quality_assurance
    (N'FTC', N'FTC_PEER_COACHING',              N'Peer Coaching',                 0, 2),     -- ftc_peer_coaching
    (N'FTC', N'FTC_SIDE_BY_SIDE_COACHING',      N'Side-by-Side Coaching',         0, 3),     -- ftc_side_by_side_coaching
    (N'FTC', N'FTC_CLIENT_REQUEST_COACHING',    N'Client Request Coaching',       0, 4),     -- ftc_client_request_coaching
    (N'FTC', N'FTC_OTHERS',                     N'Others',                        1, 99),    -- ftc_others_text

    (N'OPC', N'OPC_MONTHLY_SCORECARD',          N'Monthly Scorecard',             0, 1),     -- opc_monthly_scorecard
    (N'OPC', N'OPC_MISHANDLED_CASES',           N'Mishandled Cases',              0, 2),     -- opc_mishandled_cases
    (N'OPC', N'OPC_AUDIT_ERROR',                N'Audit Error',                   0, 3),     -- opc_audit_error
    (N'OPC', N'OPC_CLIENT_ESCALATIONS',         N'Client Escalations/Concerns',   0, 4),     -- opc_client_escalations
    (N'OPC', N'OPC_OTHERS',                     N'Others',                        1, 99),    -- opc_others_text

    (N'HRV', N'HRV_OPS_HOUSE_RULES',            N'OPS House Rules',               0, 1),     -- hrv_ops_house_rules
    (N'HRV', N'HRV_PROGRAM_SPECIFIC_RULES',     N'Program Specific House Rules',  0, 2),     -- hrv_program_specific_rules
    (N'HRV', N'HRV_TRAINING_COC',               N'Training COC',                  0, 3),     -- hrv_training_coc
    (N'HRV', N'HRV_CORE_COC_ATTENDANCE',        N'CORE COC on Attendance',        0, 4),     -- hrv_core_coc_attendance
    (N'HRV', N'HRV_OTHERS',                     N'Others',                        1, 99),    -- hrv_others_text

    (N'PIP', N'PIP_QUALITY_ASSURANCE',          N'Quality Assurance',             0, 1),     -- pip_quality_assurance
    (N'PIP', N'PIP_MONTHLY_SCORECARD',          N'Monthly Scorecard',             0, 2),     -- pip_monthly_scorecard
    (N'PIP', N'PIP_OVERALL_PERFORMANCE',        N'Overall Performance',           0, 3),     -- pip_overall_performance
    (N'PIP', N'PIP_OTHERS',                     N'Others',                        1, 99)     -- pip_others_text
) AS v (CategoryCode, ItemCode, ItemName, RequiresExplanation, DisplayOrder)
JOIN cch.Categories c ON c.CategoryCode = v.CategoryCode
WHERE NOT EXISTS (SELECT 1 FROM cch.Items i WHERE i.ItemCode = v.ItemCode);
GO

-- 6.3 Optional: mirror the FK into the many-to-many map so it is "ready"
INSERT INTO cch.CategoryItemMap (CoachingCategoryId, CoachingItemId, DisplayOrder)
SELECT i.CoachingCategoryId, i.CoachingItemId, i.DisplayOrder
FROM cch.Items i
WHERE i.CoachingCategoryId IS NOT NULL
  AND NOT EXISTS (SELECT 1 FROM cch.CategoryItemMap m
                  WHERE m.CoachingCategoryId = i.CoachingCategoryId
                    AND m.CoachingItemId     = i.CoachingItemId);
GO


/* =============================================================================
   QUICK CHECK  (expect 4 categories, 19 items, 19 map rows)
   ============================================================================= */
SELECT
    (SELECT COUNT(*) FROM cch.Categories)      AS Categories,
    (SELECT COUNT(*) FROM cch.Items)           AS Items,
    (SELECT COUNT(*) FROM cch.CategoryItemMap) AS CategoryItemMaps;
GO
