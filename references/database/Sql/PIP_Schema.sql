/* =============================================================================
   CORETRACK - OPS PERFORMANCE IMPROVEMENT PLAN (PIP) MODULE
   -----------------------------------------------------------------------------
   Database   : [cas.coretrack]
   Schema     : pip
   Convention : PascalCase tables and columns; no "Pip" prefix on table or
                column names because the pip schema already says it
   Prepared   : 2026-11-06
   Basis      : Database/Manual/pip.sql (tables created by hand) +
                core-ops-portal @ e795ed3 (pip_* tables, PipSessionService,
                PipSessionRepository, PipWeeklyCheckinLogRepository,
                features/pip, docs/superpowers/plans/2026-10-21-pip-read-access-and-checkin-rules.md,
                docs/superpowers/specs/2026-10-21-pip-performance-issues-rich-text-design.md)

   This is the FRESH-BUILD version. For the tables already created by hand in
   the database, run Database/Manual/pip_align.sql instead - it renames and
   reshapes them to match this file.

   Old DB (dbo)                    Manual pip.sql               pip (this file)
   ------------------------------  ---------------------------  ------------------------------
   pip_status                      pip.Statuses                 pip.Statuses
   pip_review_objectives           pip.ReviewObjectives         pip.ReviewObjectives
   pip_templates                   pip.Templates                pip.Templates
   pip_sessions                    pip.Sessions                 pip.Sessions
   pip_issues                      pip.Issues                   pip.Issues
   pip_signatures                  pip.Signatures               pip.Signatures
   pip_weekly_checkin_logs         pip.WeeklyCheckInLogs        pip.WeeklyCheckInLogs (signatures moved out)
   (signatures inline on the log)  -                            pip.WeeklyCheckInSignatures   NEW
   pip_review_objective_records    pip.ReviewObjectiveRecords   pip.ReviewObjectiveRecords

   How the tables relate (all inside pip):

     Statuses         1--* Sessions
     Sessions         1--* Issues                       performance issues (rich text)
     Sessions         1--* Signatures                   Supervisor + Employee sign the PIP
     Sessions         1--* WeeklyCheckInLogs
     WeeklyCheckInLogs 1--* WeeklyCheckInSignatures     Employee + Manager sign each check-in
     WeeklyCheckInLogs 1--* ReviewObjectiveRecords *--1 ReviewObjectives
                            (record's SessionId must match its check-in's SessionId)
     Templates                                          stands alone (Word template file)

   Relations to employees / departments / users (EmployeeId, L1ManagerId,
   L2ManagerId, ManagerId, DepartmentId, CreatedBy, SignedByEmployeeId) are
   left for the cross-schema pass, once every module schema is done.
   NOTE for that pass (from the old code): Sessions.CreatedBy holds an
   EMPLOYEE id, but WeeklyCheckInLogs.CreatedBy holds a USER id.

   Run order (this file, top to bottom):
     1  Schema
     2  Setup                  Statuses, ReviewObjectives, Templates
     3  PIP                    Sessions, Issues, Signatures
     4  Weekly check-ins       WeeklyCheckInLogs, WeeklyCheckInSignatures, ReviewObjectiveRecords

   No seed data: statuses and review objectives come from the old database /
   the manual tables.

   Re-runnable: every CREATE is guarded.
   ============================================================================= */

/* =============================================================================
   DESIGN NOTES - NEW TABLES / CHANGES: WHAT THEY ARE FOR AND WHAT THEY IMPROVE
   -----------------------------------------------------------------------------
   1) The tables now point at each other (foreign keys)
      Before : The manual tables had no FKs; the old system had them only as
               EF navigation properties.
      Use    : Every *Id inside pip is a real FK (see the diagram above).
      Improves: No issue, signature, check-in or objective record can point at
               a PIP, check-in, status or objective that does not exist.

   2) pip.WeeklyCheckInSignatures   (NEW: check-in signatures in their own table)
      Before : Each check-in log carried three inline signer sets (Employee,
               Supervisor, Manager - id + signature + date each). The
               Supervisor set was never written or read; the check-in PDF
               prints EmployeeSignature and ManagerSignature (in the
               supervisor slot). ManagerSignature was VARCHAR, the others
               NVARCHAR.
      Use    : One row per signer (Role 'Employee' or 'Manager'), same shape as
               pip.Signatures for the PIP itself. WeeklyCheckInLogs keeps
               EmployeeId and ManagerId - they say WHO the check-in is for and
               who added it, even before anyone signs.
               "PIP completed" (old dashboard rule) becomes:
                   employee signed the PIP AND no live check-in lacks an
                   'Employee' row in WeeklyCheckInSignatures.
      Improves: One way to store a signature across the module; no dead
               columns; adding a signer later is a new Role value, not three
               new columns.

   3) Check-in objective notes stay on the right PIP (composite foreign key)
      Before : ReviewObjectiveRecords stores both SessionId and WeeklyCheckInId;
               nothing kept them consistent.
      Use    : (WeeklyCheckInId, SessionId) references WeeklyCheckInLogs
               (WeeklyCheckInId, SessionId).
      Improves: A note can't belong to a check-in of a different PIP.

   4) Name snapshot: ReviewObjectiveRecords.ObjectiveName   (NEW)
      Before : The check-in PDF looked up today's objective name.
      Use    : Copy the objective name onto the record when the note is saved.
      Improves: Renaming or retiring an objective doesn't change printed
               check-ins.

   5) Column fixes
      - ReviewObjectives.Description was INT (old entity too) - now NVARCHAR(MAX).
      - Sessions.ReviewLength was DECIMAL(18,0), so 1.5 months was stored as 2,
        while the PDF prints it with "0.##". Now DECIMAL(5,2).
      - Pip prefix dropped from columns: PipPeriodStart/End -> PeriodStart/End,
        PipDurationStart/End -> DurationStart/End, PipReviewLength ->
        ReviewLength, PipIssue/PipIssueDetails -> Issue/IssueDetails.
      - Child tables use the parent's key names: PipSessionId -> SessionId;
        WeeklyCheckInLogs.LogId -> WeeklyCheckInId (the name the objective
        records already used); Signatures.EmployeeId -> SignedByEmployeeId.
      - Sessions.Department -> DepartmentName, plus DepartmentId (NEW).
      - ReviewObjectives.OrderBy -> DisplayOrder.
      - CreatedDate -> CreatedAt; UpdatedBy/UpdatedAt added where the app edits
        rows (Sessions, check-ins, objective notes, lookups).
      - Statuses gets StatusCode, DisplayOrder and IsActive like other lookups.

   6) Uniqueness and allowed values
      - One PIP signature per role; Role IN ('Supervisor', 'Employee').
      - One check-in signature per role; Role IN ('Employee', 'Manager').
      - One note per objective per check-in.
      - Status codes unique.
      - Period/duration end not before start; ReviewLength >= 0.

   7) pip.Sessions.Status   (Pending / Completed)   (NEW, 2026-11-27)
      Before : Pending / Completed was derived from signatures on every query;
               StatusId (the "status chosen on the form") is never sent by the
               old form.
      Use    : Status NVARCHAR(50) NOT NULL DEFAULT 'Pending' with
               CK_Sessions_Status. Completed = the PIP has an Employee
               signature AND no live (IsDeleted = 0) check-in lacks an
               'Employee' row in WeeklyCheckInSignatures (BR-PIP-004). The app
               recomputes it after acknowledge, check-in add / acknowledge /
               delete. UpdatedAt is the EF concurrency token (Plan 05 R2).
      Improves: One cheap column to filter and count; BR-SIG-005 keeps the
               state on the record. Supersedes the earlier "derived
               Pending/Completed, no extra status column" note.
               For a database that already has pip.Sessions, run
               Manual/pip_align_1_SessionStatus.sql.

   Kept as is: Sessions.StatusId and pip.Statuses stay in the schema, mapped
   read-only; the app never writes or shows them.
   ============================================================================= */

USE [cas.coretrack];
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

/* =============================================================================
   1. SCHEMA
   ============================================================================= */
IF SCHEMA_ID(N'pip') IS NULL
    EXEC (N'CREATE SCHEMA pip AUTHORIZATION dbo;');
GO


/* =============================================================================
   2. SETUP
   ============================================================================= */

/* -----------------------------------------------------------------------------
   2.1 pip.Statuses  (was pip_status)
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'pip.Statuses', N'U') IS NULL
BEGIN
    CREATE TABLE pip.Statuses
    (
        StatusId      INT IDENTITY(1,1) NOT NULL,

        -- Identity
        StatusCode    NVARCHAR(100)     NOT NULL,       -- NEW, e.g. 'IN_PROGRESS'
        StatusName    NVARCHAR(300)     NOT NULL,
        Description   NVARCHAR(500)     NULL,

        -- Display
        DisplayOrder  INT               NULL,           -- NEW
        IsActive      BIT               NOT NULL CONSTRAINT DF_Statuses_IsActive  DEFAULT (1),   -- NEW

        -- Audit
        CreatedBy     INT               NULL,
        CreatedAt     DATETIME          NOT NULL CONSTRAINT DF_Statuses_CreatedAt DEFAULT (GETDATE()),   -- was CreatedDate
        UpdatedBy     INT               NULL,           -- NEW
        UpdatedAt     DATETIME          NULL,           -- NEW

        CONSTRAINT PK_Statuses PRIMARY KEY (StatusId),
        CONSTRAINT UQ_Statuses_StatusCode UNIQUE (StatusCode)
    );
END
GO

/* -----------------------------------------------------------------------------
   2.2 pip.ReviewObjectives  (objectives reviewed at every weekly check-in)
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'pip.ReviewObjectives', N'U') IS NULL
BEGIN
    CREATE TABLE pip.ReviewObjectives
    (
        ObjectiveId    INT IDENTITY(1,1) NOT NULL,

        -- Identity
        ObjectiveName  NVARCHAR(500)     NOT NULL,
        Description    NVARCHAR(MAX)     NULL,          -- was INT

        -- Display
        DisplayOrder   INT               NULL,          -- was OrderBy
        IsActive       BIT               NOT NULL CONSTRAINT DF_ReviewObjectives_IsActive  DEFAULT (1),

        -- Audit
        CreatedBy      INT               NULL,
        CreatedAt      DATETIME          NOT NULL CONSTRAINT DF_ReviewObjectives_CreatedAt DEFAULT (GETDATE()),   -- was CreatedDate
        UpdatedBy      INT               NULL,          -- NEW
        UpdatedAt      DATETIME          NULL,          -- NEW

        CONSTRAINT PK_ReviewObjectives PRIMARY KEY (ObjectiveId)
    );
END
GO

/* -----------------------------------------------------------------------------
   2.3 pip.Templates  (Word templates for the PIP and check-in documents)
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'pip.Templates', N'U') IS NULL
BEGIN
    CREATE TABLE pip.Templates
    (
        TemplateId    INT IDENTITY(1,1) NOT NULL,
        TemplateName  NVARCHAR(500)     NOT NULL,       -- file name
        IsActive      BIT               NOT NULL CONSTRAINT DF_Templates_IsActive  DEFAULT (1),
        CreatedBy     INT               NULL,
        CreatedAt     DATETIME          NOT NULL CONSTRAINT DF_Templates_CreatedAt DEFAULT (GETDATE()),

        CONSTRAINT PK_Templates PRIMARY KEY (TemplateId)
    );
END
GO


/* =============================================================================
   3. PIP
   ============================================================================= */

/* -----------------------------------------------------------------------------
   3.1 pip.Sessions  (the PIP header)
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'pip.Sessions', N'U') IS NULL
BEGIN
    CREATE TABLE pip.Sessions
    (
        SessionId             INT IDENTITY(1,1) NOT NULL,   -- old: pip_session_id

        -- Employee (snapshot at submit)
        EmployeeId            INT               NOT NULL,
        PositionTitle         NVARCHAR(500)     NULL,
        DepartmentId          INT               NULL,       -- NEW
        DepartmentName        NVARCHAR(500)     NULL,       -- was Department

        -- L1 / L2 managers
        L1ManagerId           INT               NULL,
        L1PositionTitle       NVARCHAR(500)     NULL,
        L2ManagerId           INT               NULL,
        L2PositionTitle       NVARCHAR(500)     NULL,

        -- Status
        StatusId              INT               NULL,       -- legacy "status chosen on the form"; read-only, never written
        Status                NVARCHAR(50)      NOT NULL CONSTRAINT DF_Sessions_Status DEFAULT (N'Pending'),  -- NEW: Pending / Completed (pip_align_1)

        -- Period and duration
        PeriodStart           DATE              NULL,       -- was PipPeriodStart
        PeriodEnd             DATE              NULL,       -- was PipPeriodEnd
        ReviewLength          DECIMAL(5,2)      NULL,       -- was PipReviewLength DECIMAL(18,0)
        DurationStart         DATE              NULL,       -- was PipDurationStart
        DurationEnd           DATE              NULL,       -- was PipDurationEnd
        FirstMonthEndReview   DATE              NULL,
        SecondMonthEndReview  DATE              NULL,

        -- Attachment
        AttachmentFileName    NVARCHAR(MAX)     NULL,

        -- Audit (CreatedBy = creator's EMPLOYEE id)
        IsDeleted             BIT               NOT NULL CONSTRAINT DF_Sessions_IsDeleted DEFAULT (0),
        CreatedBy             INT               NOT NULL,
        CreatedAt             DATETIME          NOT NULL CONSTRAINT DF_Sessions_CreatedAt DEFAULT (GETDATE()),   -- was CreatedDate
        UpdatedBy             INT               NULL,       -- NEW
        UpdatedAt             DATETIME          NULL,       -- NEW

        CONSTRAINT PK_Sessions PRIMARY KEY (SessionId),
        CONSTRAINT FK_Sessions_Statuses
            FOREIGN KEY (StatusId) REFERENCES pip.Statuses (StatusId),
        CONSTRAINT CK_Sessions_Status       CHECK (Status = N'Completed' OR Status = N'Pending'),
        CONSTRAINT CK_Sessions_Period       CHECK (PeriodEnd   IS NULL OR PeriodStart   IS NULL OR PeriodEnd   >= PeriodStart),
        CONSTRAINT CK_Sessions_Duration     CHECK (DurationEnd IS NULL OR DurationStart IS NULL OR DurationEnd >= DurationStart),
        CONSTRAINT CK_Sessions_ReviewLength CHECK (ReviewLength IS NULL OR ReviewLength >= 0)
    );

    CREATE INDEX IX_Sessions_EmployeeId   ON pip.Sessions (EmployeeId);
    CREATE INDEX IX_Sessions_CreatedBy    ON pip.Sessions (CreatedBy);
    CREATE INDEX IX_Sessions_StatusId     ON pip.Sessions (StatusId);
    CREATE INDEX IX_Sessions_DepartmentId ON pip.Sessions (DepartmentId);
END
GO

/* -----------------------------------------------------------------------------
   3.2 pip.Issues  (performance issues; both fields hold rich-text HTML)
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'pip.Issues', N'U') IS NULL
BEGIN
    CREATE TABLE pip.Issues
    (
        IssueId       INT IDENTITY(1,1) NOT NULL,
        SessionId     INT               NOT NULL,       -- was PipSessionId

        -- Issue
        Issue         NVARCHAR(MAX)     NOT NULL,       -- was PipIssue
        IssueDetails  NVARCHAR(MAX)     NULL,           -- was PipIssueDetails

        -- Audit
        CreatedAt     DATETIME          NOT NULL CONSTRAINT DF_Issues_CreatedAt DEFAULT (GETDATE()),   -- was CreatedDate

        CONSTRAINT PK_Issues PRIMARY KEY (IssueId),
        CONSTRAINT FK_Issues_Sessions
            FOREIGN KEY (SessionId) REFERENCES pip.Sessions (SessionId)
    );

    CREATE INDEX IX_Issues_SessionId ON pip.Issues (SessionId);
END
GO

/* -----------------------------------------------------------------------------
   3.3 pip.Signatures  (Supervisor + Employee sign the PIP)
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'pip.Signatures', N'U') IS NULL
BEGIN
    CREATE TABLE pip.Signatures
    (
        SignatureId         INT IDENTITY(1,1) NOT NULL,
        SessionId           INT               NOT NULL,   -- was PipSessionId

        -- Signer
        Role                NVARCHAR(300)     NOT NULL,   -- 'Supervisor', 'Employee'
        SignedByEmployeeId  INT               NULL,       -- was EmployeeId
        Signature           NVARCHAR(MAX)     NOT NULL,
        SignedAt            DATETIME          NOT NULL CONSTRAINT DF_Signatures_SignedAt DEFAULT (GETDATE()),

        CONSTRAINT PK_Signatures PRIMARY KEY (SignatureId),
        CONSTRAINT UQ_Signatures_Session_Role UNIQUE (SessionId, Role),
        CONSTRAINT FK_Signatures_Sessions
            FOREIGN KEY (SessionId) REFERENCES pip.Sessions (SessionId),
        CONSTRAINT CK_Signatures_Role CHECK (Role IN (N'Supervisor', N'Employee'))
    );
END
GO


/* =============================================================================
   4. WEEKLY CHECK-INS
   ============================================================================= */

/* -----------------------------------------------------------------------------
   4.1 pip.WeeklyCheckInLogs  (one row per weekly check-in)
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'pip.WeeklyCheckInLogs', N'U') IS NULL
BEGIN
    CREATE TABLE pip.WeeklyCheckInLogs
    (
        WeeklyCheckInId     INT IDENTITY(1,1) NOT NULL,   -- was LogId
        SessionId           INT               NOT NULL,   -- was PipSessionId

        -- People (who it is for / who added it; signatures are in WeeklyCheckInSignatures)
        EmployeeId          INT               NULL,
        ManagerId           INT               NULL,       -- the caller who added it (old code ignores the posted value)

        -- Dates
        EvaluationStart     DATETIME          NULL,
        EvaluationEnd       DATETIME          NULL,
        CheckInDate         DATETIME          NULL,
        WeeklyCheckoutDate  DATETIME          NULL,

        -- Audit (CreatedBy = creator's USER id in the old code)
        IsDeleted           BIT               NOT NULL CONSTRAINT DF_WeeklyCheckInLogs_IsDeleted DEFAULT (0),
        CreatedBy           INT               NULL,
        CreatedAt           DATETIME          NOT NULL CONSTRAINT DF_WeeklyCheckInLogs_CreatedAt DEFAULT (GETDATE()),   -- was CreatedDate
        UpdatedBy           INT               NULL,       -- NEW (check-ins can be edited)
        UpdatedAt           DATETIME          NULL,       -- NEW

        CONSTRAINT PK_WeeklyCheckInLogs PRIMARY KEY (WeeklyCheckInId),
        CONSTRAINT UQ_WeeklyCheckInLogs_CheckIn_Session UNIQUE (WeeklyCheckInId, SessionId),   -- target of the composite FK in 4.3
        CONSTRAINT FK_WeeklyCheckInLogs_Sessions
            FOREIGN KEY (SessionId) REFERENCES pip.Sessions (SessionId),
        CONSTRAINT CK_WeeklyCheckInLogs_Evaluation
            CHECK (EvaluationEnd IS NULL OR EvaluationStart IS NULL OR EvaluationEnd >= EvaluationStart)
    );

    CREATE INDEX IX_WeeklyCheckInLogs_SessionId ON pip.WeeklyCheckInLogs (SessionId);
END
GO

/* -----------------------------------------------------------------------------
   4.2 pip.WeeklyCheckInSignatures  (NEW: Employee + Manager sign each check-in)
   ----------------------------------------------------------------------------- */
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

        CONSTRAINT PK_WeeklyCheckInSignatures PRIMARY KEY (WeeklyCheckInSignatureId),
        CONSTRAINT UQ_WeeklyCheckInSignatures_CheckIn_Role UNIQUE (WeeklyCheckInId, Role),
        CONSTRAINT FK_WeeklyCheckInSignatures_WeeklyCheckInLogs
            FOREIGN KEY (WeeklyCheckInId) REFERENCES pip.WeeklyCheckInLogs (WeeklyCheckInId),
        CONSTRAINT CK_WeeklyCheckInSignatures_Role CHECK (Role IN (N'Employee', N'Manager'))
    );
END
GO

/* -----------------------------------------------------------------------------
   4.3 pip.ReviewObjectiveRecords  (notes per objective per check-in; rich text)
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'pip.ReviewObjectiveRecords', N'U') IS NULL
BEGIN
    CREATE TABLE pip.ReviewObjectiveRecords
    (
        ObjectiveRecordId  INT IDENTITY(1,1) NOT NULL,
        SessionId          INT               NOT NULL,      -- was PipSessionId
        WeeklyCheckInId    INT               NOT NULL,

        -- Objective (+ name snapshot)
        ObjectiveId        INT               NOT NULL,
        ObjectiveName      NVARCHAR(500)     NULL,          -- NEW snapshot
        Notes              NVARCHAR(MAX)     NULL,

        -- Audit
        CreatedBy          INT               NULL,
        CreatedAt          DATETIME          NOT NULL CONSTRAINT DF_ReviewObjectiveRecords_CreatedAt DEFAULT (GETDATE()),   -- was CreatedDate
        UpdatedBy          INT               NULL,          -- NEW
        UpdatedAt          DATETIME          NULL,          -- NEW

        CONSTRAINT PK_ReviewObjectiveRecords PRIMARY KEY (ObjectiveRecordId),
        CONSTRAINT UQ_ReviewObjectiveRecords_CheckIn_Objective UNIQUE (WeeklyCheckInId, ObjectiveId),
        CONSTRAINT FK_ReviewObjectiveRecords_Sessions
            FOREIGN KEY (SessionId)   REFERENCES pip.Sessions         (SessionId),
        CONSTRAINT FK_ReviewObjectiveRecords_WeeklyCheckInLogs
            FOREIGN KEY (WeeklyCheckInId, SessionId) REFERENCES pip.WeeklyCheckInLogs (WeeklyCheckInId, SessionId),
        CONSTRAINT FK_ReviewObjectiveRecords_ReviewObjectives
            FOREIGN KEY (ObjectiveId) REFERENCES pip.ReviewObjectives (ObjectiveId)
    );

    CREATE INDEX IX_ReviewObjectiveRecords_SessionId   ON pip.ReviewObjectiveRecords (SessionId);
    CREATE INDEX IX_ReviewObjectiveRecords_ObjectiveId ON pip.ReviewObjectiveRecords (ObjectiveId);
END
GO


/* =============================================================================
   QUICK CHECK  (expect 9 tables)
   ============================================================================= */
SELECT t.name AS TableName
FROM sys.tables t
WHERE t.schema_id = SCHEMA_ID(N'pip')
ORDER BY t.name;
GO
