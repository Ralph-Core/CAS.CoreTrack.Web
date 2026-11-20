/* =============================================================================
   CORETRACK - OPS VIOLATION REPORT (OVR) MODULE
   -----------------------------------------------------------------------------
   Database   : [cas.coretrack]
   Schema     : ovr
   Convention : PascalCase tables and columns; no "Ovr" prefix on table names
                because the ovr schema already says it
   Prepared   : 2026-11-06
   Basis      : Database/Manual/ovr.sql (tables created by hand) +
                core-ops-portal @ e795ed3 (ovr_* tables, OvrViolationTypeRepository
                cascade options, OvrViolationReportService, OvrViolationReportRepository,
                features/ovr/hooks/useOvrForm.js, docs/OVR-API-REFERENCE.md)

   This is the FRESH-BUILD version. For the tables already created by hand in
   the database, run Database/Manual/ovr_align.sql instead - it renames and
   reshapes them to match this file.

   Old DB (dbo)                              Manual ovr.sql                        ovr (this file)
   ----------------------------------------  ------------------------------------  ------------------------------------
   ovr_violation_types                       ovr.ViolationTypes                    ovr.ViolationTypes
   ovr_offense_levels                        ovr.OffenseLevels                     ovr.OffenseLevels
   ovr_violation_offense_level_map           ovr.ViolationOffenseLevelMap          ovr.ViolationOffenseLevelMap
   ovr_offense_items                         ovr.OffenseItems                      ovr.OffenseItems
   ovr_sanction_type                         ovr.SanctionTypes                     ovr.SanctionTypes
   ovr_violation_offense_level_sanction_map  ovr.ViolationOffenseLevelSanctionMap  ovr.ViolationOffenseLevelSanctionMap
   ovr_offense_item_sanction_map             (not created)                         (dropped - see note 8)
   ovr_templates                             ovr.Templates                         ovr.Templates
   ovr_violation_reports                     ovr.ViolationReports                  ovr.ViolationReports
   ovr_violation_records                     ovr.ViolationRecords                  ovr.ViolationRecords
   ovr_offense_records                       ovr.OffenseRecords                    ovr.OffenseRecords
   ovr_sanction_records                      ovr.SanctionRecords                   ovr.SanctionRecords
   ovr_signatures                            ovr.Signatures                        ovr.Signatures

   How the tables relate (all inside ovr) - the form cascade:

     ViolationTypes 1--* ViolationOffenseLevelMap *--1 OffenseLevels
                              |  (ViolationTypeId, OffenseLevelId)
                              +--* OffenseItems                       items under an allowed violation + level
                              +--* ViolationOffenseLevelSanctionMap *--1 SanctionTypes
                                                                      sanctions for a violation + level

     ViolationReports 1--* ViolationRecords *--1 ViolationTypes      ticked violations
     ViolationReports 1--* OffenseRecords   *--1 OffenseItems        ticked policy violations
                                            *--1 OffenseLevels       (level snapshot)
     ViolationReports 1--* SanctionRecords  *--1 SanctionTypes       chosen sanctions
     ViolationReports 1--* Signatures                                Supervisor + Employee
     Templates                                                       stands alone (Word template file)

   Relations to employees / departments / users (EmployeeId, TeamLead1Id,
   TeamLead2Id, DepartmentId, CreatedBy, SignedByEmployeeId) are left for the
   cross-schema pass, once every module schema is done.

   Run order (this file, top to bottom):
     1  Schema
     2  Setup (cascade)        ViolationTypes, OffenseLevels, ViolationOffenseLevelMap,
                               OffenseItems, SanctionTypes, ViolationOffenseLevelSanctionMap
     3  Template               Templates
     4  Reports                ViolationReports, ViolationRecords, OffenseRecords,
                               SanctionRecords, Signatures

   No seed data: violation types, levels, items and sanctions are maintained
   in OVR settings; copy them from the old database / the manual tables.

   Re-runnable: every CREATE is guarded.
   ============================================================================= */

/* =============================================================================
   DESIGN NOTES - CHANGES: WHAT THEY ARE FOR AND WHAT THEY IMPROVE
   -----------------------------------------------------------------------------
   1) The tables now point at each other (foreign keys)
      Before : The manual tables had no FKs; the old system had them only as
               EF navigation properties (docs/OVR-API-REFERENCE.md notes that
               deleting a report does not touch its child rows).
      Use    : Every *Id column inside ovr is a real FK (see the diagram above).
      Improves: No record can point at a report, violation, item, level or
               sanction that does not exist.

   2) The cascade is enforced (composite foreign keys)
      Before : Nothing stopped an offense item, or a sanction rule, from sitting
               on a violation + level combination that is not in
               ViolationOffenseLevelMap - the form would never show it.
      Use    : OffenseItems (ViolationTypeId, OffenseLevelId) and
               ViolationOffenseLevelSanctionMap (ViolationTypeId, OffenseLevelId)
               both reference ViolationOffenseLevelMap (ViolationTypeId,
               OffenseLevelId). Add the violation + level pair first, then its
               items and sanctions.
      Improves: Settings screens can't create items or sanctions the form can't
               reach. (An item with either id NULL is not checked.)

   3) One report key name everywhere
      Before : The header's key is ReportId, but the child tables called it
               OvrId (old system: ovr_id).
      Use    : ViolationRecords, OffenseRecords, SanctionRecords and Signatures
               use ReportId.
      Improves: Joins read the same on both sides.

   4) Name snapshots on the records   (NEW columns)
      Before : A report only stored ids; the PDF looked up today's violation,
               level, item and sanction names. OVR settings can rename them, so
               an old, signed OVR would print the new wording.
      Use    : When a report is saved, copy the names onto the records:
               ViolationRecords.ViolationName, OffenseRecords.OffenseName +
               OffenseLevelId + OffenseLevelName, SanctionRecords.SanctionName.
               The PDF ({SelectedViolations}, {SelectedOffenseLevels},
               {SelectedOffenseItems}, {SelectedSanctions}) reads the snapshots.
      Improves: A signed OVR always prints what was signed.

   5) ViolationReports additions
      - DepartmentId: the form's Department dropdown id (only the name was kept).
      - Status ('Pending' / 'Completed'): was worked out on every dashboard query
        from "Employee AND Supervisor signed"; now stored, like scr and pev.
      - UpdatedBy / UpdatedAt: reports are editable until the employee signs
        (RBAC spec), but who edited them was not recorded.

   6) Uniqueness the code relied on, now enforced
      - Codes are unique: ViolationTypeCode, OffenseLevelCode, SanctionCode,
        and OffenseCode within its violation + level.
      - Each violation + level pair is mapped once; each sanction once per pair.
      - A report lists each violation, offense item and sanction once.
      - One signature per role per report.

   7) Allowed values (CHECK constraints)
      - Signatures.Role IN ('Supervisor', 'Employee') - the values the
        repository compares against.
      - ViolationReports.Status IN ('Pending', 'Completed').

   8) ovr_offense_item_sanction_map is not carried over
      The old API still returns it (OffenseItemSanctionMap), but the form only
      uses ViolationOffenseLevelSanctionMap (violation + level -> sanction).
      Your manual script also left it out. If item-level sanctions are needed
      later, add an OffenseItemSanctionMap (OffenseItemId, SanctionTypeId).

   Kept as is: TeamLead1Id / TeamLead2Id. The form allows "up to 2 team leads",
   so two columns are simpler than a child table. If that limit ever grows,
   move them to a ReportTeamLeads table.
   ============================================================================= */

USE [cas.coretrack];
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

/* =============================================================================
   1. SCHEMA
   ============================================================================= */
IF SCHEMA_ID(N'ovr') IS NULL
    EXEC (N'CREATE SCHEMA ovr AUTHORIZATION dbo;');
GO


/* =============================================================================
   2. SETUP (THE FORM CASCADE)
   ============================================================================= */

/* -----------------------------------------------------------------------------
   2.1 ovr.ViolationTypes  (VIOLATION checkboxes: Ops House Rules, Training COC, ...)
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'ovr.ViolationTypes', N'U') IS NULL
BEGIN
    CREATE TABLE ovr.ViolationTypes
    (
        ViolationTypeId      INT IDENTITY(1,1) NOT NULL,

        -- Identity
        ViolationTypeCode    NVARCHAR(300)     NOT NULL,
        ViolationName        NVARCHAR(300)     NOT NULL,
        Description          NVARCHAR(MAX)     NULL,
        RequiresExplanation  BIT               NOT NULL CONSTRAINT DF_ViolationTypes_RequiresExplanation DEFAULT (0),   -- "Others (pls specify)"

        -- Display
        DisplayOrder         INT               NULL,
        IsActive             BIT               NOT NULL CONSTRAINT DF_ViolationTypes_IsActive  DEFAULT (1),

        -- Audit
        CreatedBy            INT               NULL,
        CreatedAt            DATETIME          NOT NULL CONSTRAINT DF_ViolationTypes_CreatedAt DEFAULT (GETDATE()),   -- was CreatedDate
        UpdatedBy            INT               NULL,      -- NEW
        UpdatedAt            DATETIME          NULL,      -- NEW

        CONSTRAINT PK_ViolationTypes PRIMARY KEY (ViolationTypeId),
        CONSTRAINT UQ_ViolationTypes_ViolationTypeCode UNIQUE (ViolationTypeCode)
    );
END
GO

/* -----------------------------------------------------------------------------
   2.2 ovr.OffenseLevels  (OFFENSE LEVEL checkboxes: Moderate, Serious, ZTP)
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'ovr.OffenseLevels', N'U') IS NULL
BEGIN
    CREATE TABLE ovr.OffenseLevels
    (
        OffenseLevelId    INT IDENTITY(1,1) NOT NULL,

        -- Identity
        OffenseLevelCode  NVARCHAR(300)     NOT NULL,
        OffenseLevelName  NVARCHAR(300)     NOT NULL,

        -- Display
        DisplayOrder      INT               NULL,
        IsActive          BIT               NOT NULL CONSTRAINT DF_OffenseLevels_IsActive  DEFAULT (1),

        -- Audit
        CreatedBy         INT               NULL,
        CreatedAt         DATETIME          NOT NULL CONSTRAINT DF_OffenseLevels_CreatedAt DEFAULT (GETDATE()),   -- was CreatedDate
        UpdatedBy         INT               NULL,         -- NEW
        UpdatedAt         DATETIME          NULL,         -- NEW

        CONSTRAINT PK_OffenseLevels PRIMARY KEY (OffenseLevelId),
        CONSTRAINT UQ_OffenseLevels_OffenseLevelCode UNIQUE (OffenseLevelCode)
    );
END
GO

/* -----------------------------------------------------------------------------
   2.3 ovr.ViolationOffenseLevelMap  (which levels a violation offers)
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'ovr.ViolationOffenseLevelMap', N'U') IS NULL
BEGIN
    CREATE TABLE ovr.ViolationOffenseLevelMap
    (
        MapId            INT IDENTITY(1,1) NOT NULL,
        ViolationTypeId  INT               NOT NULL,
        OffenseLevelId   INT               NOT NULL,

        CONSTRAINT PK_ViolationOffenseLevelMap PRIMARY KEY (MapId),
        CONSTRAINT UQ_ViolationOffenseLevelMap_Violation_Level UNIQUE (ViolationTypeId, OffenseLevelId),
        CONSTRAINT FK_ViolationOffenseLevelMap_ViolationTypes
            FOREIGN KEY (ViolationTypeId) REFERENCES ovr.ViolationTypes (ViolationTypeId),
        CONSTRAINT FK_ViolationOffenseLevelMap_OffenseLevels
            FOREIGN KEY (OffenseLevelId)  REFERENCES ovr.OffenseLevels  (OffenseLevelId)
    );

    CREATE INDEX IX_ViolationOffenseLevelMap_OffenseLevelId ON ovr.ViolationOffenseLevelMap (OffenseLevelId);
END
GO

/* -----------------------------------------------------------------------------
   2.4 ovr.OffenseItems  (POLICY VIOLATION: <LEVEL> checkboxes, e.g. Sleeping on Duty)
   Sits on an allowed violation + level pair (composite FK to the map).
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'ovr.OffenseItems', N'U') IS NULL
BEGIN
    CREATE TABLE ovr.OffenseItems
    (
        OffenseItemId        INT IDENTITY(1,1) NOT NULL,

        -- Where it appears
        ViolationTypeId      INT               NULL,
        OffenseLevelId       INT               NULL,

        -- Identity
        OffenseCode          NVARCHAR(300)     NOT NULL,
        OffenseName          NVARCHAR(300)     NOT NULL,
        Description          NVARCHAR(MAX)     NULL,
        RequiresExplanation  BIT               NOT NULL CONSTRAINT DF_OffenseItems_RequiresExplanation DEFAULT (0),   -- "Others (pls specify)"

        -- Display
        DisplayOrder         INT               NULL,
        IsActive             BIT               NOT NULL CONSTRAINT DF_OffenseItems_IsActive  DEFAULT (1),

        -- Audit
        CreatedBy            INT               NULL,
        CreatedAt            DATETIME          NOT NULL CONSTRAINT DF_OffenseItems_CreatedAt DEFAULT (GETDATE()),   -- was CreatedDate
        UpdatedBy            INT               NULL,      -- NEW
        UpdatedAt            DATETIME          NULL,      -- NEW

        CONSTRAINT PK_OffenseItems PRIMARY KEY (OffenseItemId),
        CONSTRAINT UQ_OffenseItems_Violation_Level_Code UNIQUE (ViolationTypeId, OffenseLevelId, OffenseCode),
        CONSTRAINT FK_OffenseItems_ViolationTypes
            FOREIGN KEY (ViolationTypeId) REFERENCES ovr.ViolationTypes (ViolationTypeId),
        CONSTRAINT FK_OffenseItems_OffenseLevels
            FOREIGN KEY (OffenseLevelId)  REFERENCES ovr.OffenseLevels  (OffenseLevelId),
        CONSTRAINT FK_OffenseItems_ViolationOffenseLevelMap
            FOREIGN KEY (ViolationTypeId, OffenseLevelId)
            REFERENCES ovr.ViolationOffenseLevelMap (ViolationTypeId, OffenseLevelId)
    );

    CREATE INDEX IX_OffenseItems_OffenseLevelId ON ovr.OffenseItems (OffenseLevelId);
END
GO

/* -----------------------------------------------------------------------------
   2.5 ovr.SanctionTypes  (SANCTION options: Verbal Warning, Written Warning, ...)
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'ovr.SanctionTypes', N'U') IS NULL
BEGIN
    CREATE TABLE ovr.SanctionTypes
    (
        SanctionTypeId  INT IDENTITY(1,1) NOT NULL,

        -- Identity
        SanctionCode    NVARCHAR(300)     NOT NULL,
        SanctionName    NVARCHAR(300)     NOT NULL,
        Description     NVARCHAR(500)     NULL,

        -- Display
        DisplayOrder    INT               NULL,
        IsActive        BIT               NOT NULL CONSTRAINT DF_SanctionTypes_IsActive  DEFAULT (1),

        -- Audit
        CreatedBy       INT               NULL,
        CreatedAt       DATETIME          NOT NULL CONSTRAINT DF_SanctionTypes_CreatedAt DEFAULT (GETDATE()),   -- was CreatedDate
        UpdatedBy       INT               NULL,           -- NEW
        UpdatedAt       DATETIME          NULL,           -- NEW

        CONSTRAINT PK_SanctionTypes PRIMARY KEY (SanctionTypeId),
        CONSTRAINT UQ_SanctionTypes_SanctionCode UNIQUE (SanctionCode)
    );
END
GO

/* -----------------------------------------------------------------------------
   2.6 ovr.ViolationOffenseLevelSanctionMap  (sanctions offered for a violation + level)
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'ovr.ViolationOffenseLevelSanctionMap', N'U') IS NULL
BEGIN
    CREATE TABLE ovr.ViolationOffenseLevelSanctionMap
    (
        MapId            INT IDENTITY(1,1) NOT NULL,
        ViolationTypeId  INT               NOT NULL,
        OffenseLevelId   INT               NOT NULL,
        SanctionTypeId   INT               NOT NULL,

        CONSTRAINT PK_ViolationOffenseLevelSanctionMap PRIMARY KEY (MapId),
        CONSTRAINT UQ_ViolationOffenseLevelSanctionMap_Violation_Level_Sanction
            UNIQUE (ViolationTypeId, OffenseLevelId, SanctionTypeId),
        CONSTRAINT FK_ViolationOffenseLevelSanctionMap_ViolationOffenseLevelMap
            FOREIGN KEY (ViolationTypeId, OffenseLevelId)
            REFERENCES ovr.ViolationOffenseLevelMap (ViolationTypeId, OffenseLevelId),
        CONSTRAINT FK_ViolationOffenseLevelSanctionMap_SanctionTypes
            FOREIGN KEY (SanctionTypeId) REFERENCES ovr.SanctionTypes (SanctionTypeId)
    );

    CREATE INDEX IX_ViolationOffenseLevelSanctionMap_SanctionTypeId ON ovr.ViolationOffenseLevelSanctionMap (SanctionTypeId);
END
GO


/* =============================================================================
   3. TEMPLATE
   ============================================================================= */

/* -----------------------------------------------------------------------------
   3.1 ovr.Templates  (the Word template used for the OVR document)
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'ovr.Templates', N'U') IS NULL
BEGIN
    CREATE TABLE ovr.Templates
    (
        TemplateId    INT IDENTITY(1,1) NOT NULL,
        TemplateName  NVARCHAR(300)     NOT NULL,     -- file name
        IsActive      BIT               NOT NULL CONSTRAINT DF_Templates_IsActive  DEFAULT (1),
        CreatedBy     INT               NULL,
        CreatedAt     DATETIME          NOT NULL CONSTRAINT DF_Templates_CreatedAt DEFAULT (GETDATE()),

        CONSTRAINT PK_Templates PRIMARY KEY (TemplateId)
    );
END
GO


/* =============================================================================
   4. REPORTS
   ============================================================================= */

/* -----------------------------------------------------------------------------
   4.1 ovr.ViolationReports  (header)
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'ovr.ViolationReports', N'U') IS NULL
BEGIN
    CREATE TABLE ovr.ViolationReports
    (
        ReportId                       INT IDENTITY(1,1) NOT NULL,   -- old: ovr_id

        -- Employee (snapshot at submit)
        EmployeeId                     INT               NOT NULL,
        EmployeeFullName               NVARCHAR(500)     NULL,
        PositionTitle                  NVARCHAR(200)     NULL,
        DepartmentId                   INT               NULL,       -- NEW
        DepartmentName                 NVARCHAR(300)     NULL,

        -- Team leads (form allows up to 2)
        TeamLead1Id                    INT               NULL,
        TeamLead2Id                    INT               NULL,

        -- Discussion
        DiscussionSummary              NVARCHAR(MAX)     NULL,
        ViolationSummary               NVARCHAR(MAX)     NULL,
        EmployeeCommentsCommitments    NVARCHAR(MAX)     NULL,
        SupervisorCommentsCommitments  NVARCHAR(MAX)     NULL,
        AdditionalNotes                NVARCHAR(MAX)     NULL,

        -- Workflow
        Status                         NVARCHAR(50)      NOT NULL CONSTRAINT DF_ViolationReports_Status DEFAULT (N'Pending'),   -- NEW

        -- Audit
        IsDeleted                      BIT               NOT NULL CONSTRAINT DF_ViolationReports_IsDeleted DEFAULT (0),
        CreatedBy                      INT               NOT NULL,
        CreatedAt                      DATETIME          NOT NULL CONSTRAINT DF_ViolationReports_CreatedAt DEFAULT (GETDATE()),   -- was CreatedDate
        UpdatedBy                      INT               NULL,       -- NEW
        UpdatedAt                      DATETIME          NULL,       -- NEW

        CONSTRAINT PK_ViolationReports PRIMARY KEY (ReportId),
        CONSTRAINT CK_ViolationReports_Status CHECK (Status IN (N'Pending', N'Completed'))
    );

    CREATE INDEX IX_ViolationReports_EmployeeId   ON ovr.ViolationReports (EmployeeId);
    CREATE INDEX IX_ViolationReports_CreatedBy    ON ovr.ViolationReports (CreatedBy);
    CREATE INDEX IX_ViolationReports_DepartmentId ON ovr.ViolationReports (DepartmentId);
END
GO

/* -----------------------------------------------------------------------------
   4.2 ovr.ViolationRecords  (ticked VIOLATION checkboxes)
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'ovr.ViolationRecords', N'U') IS NULL
BEGIN
    CREATE TABLE ovr.ViolationRecords
    (
        ViolationRecordId  INT IDENTITY(1,1) NOT NULL,
        ReportId           INT               NOT NULL,    -- was OvrId

        -- Violation (+ name snapshot)
        ViolationTypeId    INT               NOT NULL,
        ViolationName      NVARCHAR(300)     NULL,        -- NEW snapshot
        Specifics          NVARCHAR(500)     NULL,        -- "Others (pls specify and explain)"

        -- Audit
        CreatedBy          INT               NOT NULL,
        CreatedAt          DATETIME          NOT NULL CONSTRAINT DF_ViolationRecords_CreatedAt DEFAULT (GETDATE()),   -- was CreatedDate

        CONSTRAINT PK_ViolationRecords PRIMARY KEY (ViolationRecordId),
        CONSTRAINT UQ_ViolationRecords_Report_Violation UNIQUE (ReportId, ViolationTypeId),
        CONSTRAINT FK_ViolationRecords_ViolationReports
            FOREIGN KEY (ReportId)        REFERENCES ovr.ViolationReports (ReportId),
        CONSTRAINT FK_ViolationRecords_ViolationTypes
            FOREIGN KEY (ViolationTypeId) REFERENCES ovr.ViolationTypes   (ViolationTypeId)
    );

    CREATE INDEX IX_ViolationRecords_ViolationTypeId ON ovr.ViolationRecords (ViolationTypeId);
END
GO

/* -----------------------------------------------------------------------------
   4.3 ovr.OffenseRecords  (ticked POLICY VIOLATION items)
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'ovr.OffenseRecords', N'U') IS NULL
BEGIN
    CREATE TABLE ovr.OffenseRecords
    (
        OffenseRecordId   INT IDENTITY(1,1) NOT NULL,
        ReportId          INT               NOT NULL,     -- was OvrId

        -- Offense item (+ snapshots)
        OffenseItemId     INT               NOT NULL,
        OffenseName       NVARCHAR(300)     NULL,         -- NEW snapshot
        OffenseLevelId    INT               NULL,         -- NEW snapshot of the item's level
        OffenseLevelName  NVARCHAR(300)     NULL,         -- NEW snapshot
        Specifics         NVARCHAR(300)     NULL,         -- "Others (pls specify and explain)"

        -- Audit
        CreatedBy         INT               NULL,
        CreatedAt         DATETIME          NOT NULL CONSTRAINT DF_OffenseRecords_CreatedAt DEFAULT (GETDATE()),   -- was CreatedDate

        CONSTRAINT PK_OffenseRecords PRIMARY KEY (OffenseRecordId),
        CONSTRAINT UQ_OffenseRecords_Report_OffenseItem UNIQUE (ReportId, OffenseItemId),
        CONSTRAINT FK_OffenseRecords_ViolationReports
            FOREIGN KEY (ReportId)       REFERENCES ovr.ViolationReports (ReportId),
        CONSTRAINT FK_OffenseRecords_OffenseItems
            FOREIGN KEY (OffenseItemId)  REFERENCES ovr.OffenseItems     (OffenseItemId),
        CONSTRAINT FK_OffenseRecords_OffenseLevels
            FOREIGN KEY (OffenseLevelId) REFERENCES ovr.OffenseLevels    (OffenseLevelId)
    );

    CREATE INDEX IX_OffenseRecords_OffenseItemId  ON ovr.OffenseRecords (OffenseItemId);
    CREATE INDEX IX_OffenseRecords_OffenseLevelId ON ovr.OffenseRecords (OffenseLevelId);
END
GO

/* -----------------------------------------------------------------------------
   4.4 ovr.SanctionRecords  (chosen SANCTION)
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'ovr.SanctionRecords', N'U') IS NULL
BEGIN
    CREATE TABLE ovr.SanctionRecords
    (
        SanctionRecordId  INT IDENTITY(1,1) NOT NULL,
        ReportId          INT               NOT NULL,     -- was OvrId

        -- Sanction (+ name snapshot)
        SanctionTypeId    INT               NOT NULL,
        SanctionName      NVARCHAR(300)     NULL,         -- NEW snapshot

        -- Audit
        CreatedBy         INT               NULL,
        CreatedAt         DATETIME          NOT NULL CONSTRAINT DF_SanctionRecords_CreatedAt DEFAULT (GETDATE()),   -- was CreatedDate

        CONSTRAINT PK_SanctionRecords PRIMARY KEY (SanctionRecordId),
        CONSTRAINT UQ_SanctionRecords_Report_Sanction UNIQUE (ReportId, SanctionTypeId),
        CONSTRAINT FK_SanctionRecords_ViolationReports
            FOREIGN KEY (ReportId)       REFERENCES ovr.ViolationReports (ReportId),
        CONSTRAINT FK_SanctionRecords_SanctionTypes
            FOREIGN KEY (SanctionTypeId) REFERENCES ovr.SanctionTypes    (SanctionTypeId)
    );

    CREATE INDEX IX_SanctionRecords_SanctionTypeId ON ovr.SanctionRecords (SanctionTypeId);
END
GO

/* -----------------------------------------------------------------------------
   4.5 ovr.Signatures  (Supervisor + Employee)
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'ovr.Signatures', N'U') IS NULL
BEGIN
    CREATE TABLE ovr.Signatures
    (
        SignatureId         INT IDENTITY(1,1) NOT NULL,
        ReportId            INT               NOT NULL,   -- was OvrId

        -- Signer
        Role                NVARCHAR(300)     NOT NULL,   -- 'Supervisor', 'Employee'
        SignedByEmployeeId  INT               NULL,       -- was EmployeeId
        Signature           NVARCHAR(MAX)     NOT NULL,
        SignedAt            DATETIME          NOT NULL CONSTRAINT DF_Signatures_SignedAt DEFAULT (GETDATE()),

        CONSTRAINT PK_Signatures PRIMARY KEY (SignatureId),
        CONSTRAINT UQ_Signatures_Report_Role UNIQUE (ReportId, Role),
        CONSTRAINT FK_Signatures_ViolationReports
            FOREIGN KEY (ReportId) REFERENCES ovr.ViolationReports (ReportId),
        CONSTRAINT CK_Signatures_Role CHECK (Role IN (N'Supervisor', N'Employee'))
    );
END
GO


/* =============================================================================
   QUICK CHECK  (expect 12 tables)
   ============================================================================= */
SELECT t.name AS TableName
FROM sys.tables t
WHERE t.schema_id = SCHEMA_ID(N'ovr')
ORDER BY t.name;
GO
