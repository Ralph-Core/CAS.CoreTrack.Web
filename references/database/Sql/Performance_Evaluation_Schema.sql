/* =============================================================================
   CORETRACK - PERFORMANCE EVALUATION MODULE
   -----------------------------------------------------------------------------
   Database   : [cas.coretrack]
   Schema     : pev
   Convention : PascalCase tables and columns; no "PerformanceEvaluation" prefix
                on table names because the pev schema already says it
   Prepared   : 2026-11-05
   Basis      : core-ops-portal @ e795ed3 (performance_evaluation_* tables,
                EvaluationScoring, PerformanceEvaluationTemplateRepository,
                EmployeeSummaryReportRepository)

   Old DB                                   pev (new DB)
   ---------------------------------------  -------------------------------
   performance_evaluation_templates         pev.Templates
   performance_evaluation_sections          pev.Sections
   performance_evaluation_criteria          pev.Criteria
   performance_evaluation_rating_scales     pev.RatingScales
   (hard-coded: TemplateId == 1)            pev.DepartmentTemplateMap   NEW map
   performance_evaluations                  pev.Evaluations
   performance_evaluation_response          pev.Responses
   performance_evaluation_signature         pev.Signatures
   (none - read live from vw_staffings)     pev.AttendanceRecords       NEW snapshot
   (none - read live from sfr3_* tables)    pev.ScoreRecords            NEW snapshot

   DEPENDENCY: run Scorecard_Schema.sql first. pev.ScoreRecords reuses
   scr.ScoreSources, and which departments get SFR3 scores is decided by
   scr.DepartmentScoreSourceMap (no duplicate lookup in pev).

   Run order (this file, top to bottom):
     0  Dependency check
     1  Schema
     2  Setup tables           Templates, Sections, Criteria, RatingScales
     3  Mapping                DepartmentTemplateMap
     4  Transaction tables     Evaluations, Signatures, Responses
     5  Snapshot tables        AttendanceRecords, ScoreRecords

   No seed data: the template 1 sections/criteria and the rating bands live in
   the old database; copy them over as part of the data migration.

   Re-runnable: every CREATE is guarded.

   Cross-database note: EmployeeId, EvaluatorId, DepartmentId and the *By
   columns point to employee/department data outside this schema (no FK).
   ============================================================================= */

/* =============================================================================
   DESIGN NOTES - NEW TABLES / COLUMNS: WHAT THEY ARE FOR AND WHAT THEY IMPROVE
   -----------------------------------------------------------------------------
   1) pev.DepartmentTemplateMap   ("just in case")
      Before : `TemplateId == 1` hard-coded in PerformanceEvaluationTemplateRepository;
               every campaign gets the same form.
      Use    : The app picks the template mapped to the employee's department,
               falling back to the default template when there is no row:
                   SELECT TOP 1 t.*
                   FROM pev.DepartmentTemplateMap m
                   JOIN pev.Templates t ON t.TemplateId = m.TemplateId
                   WHERE m.DepartmentId = @DepartmentId AND t.IsActive = 1;
      Improves:
               - Different campaigns can use different evaluation forms.
               - A revised template can roll out one department at a time.
      If not needed yet: leave it empty and keep using the default template.

   2) pev.Responses.SectionId + SectionPercentage   (weight snapshot)
      Before : The update path re-read section weights from the template, so
               editing a template's weights changed past evaluations' scores.
      Use    : Copy the section and its weight onto each response when scored;
               EvaluationScoring reads the weight from the response.
      Improves: A past evaluation's OverallScore never moves.

   3) pev.Evaluations.RatingId + RatingLabel   (rating snapshot)
      Before : The rating label was looked up from the bands on every dashboard
               query and document generation.
      Use    : Save the matched band when OverallScore is saved.
      Improves: The label on the signed document can't change if bands are
               edited later, and dashboards skip the band lookup.

   4) pev.RatingScales.TemplateId + DECIMAL(6,3) bands
      Before : One global set of bands at 2 decimals, which left gaps
               (e.g. 2.99 -> 3.00) that a 3-decimal score could fall into.
      Use    : TemplateId NULL = band for all templates; set it for
               template-specific bands.
      Improves: Gaps can be closed in the data; templates can have own bands.

   5) pev.AttendanceRecords + pev.ScoreRecords   (snapshots)
      Same design and reasons as scr (see Scorecard_Schema.sql): the attendance
      and SFR3 summary are copied on submit / edit-while-Pending, then frozen
      once the employee signs. ScoreSourceId reuses scr.ScoreSources, and which
      departments get SFR3 scores comes from scr.DepartmentScoreSourceMap.

   6) Smaller additions
      - pev.Evaluations.Status: was worked out from signatures on every query.
      - pev.Sections.DisplayOrder: the old table had no section order.
      - DepartmentId, SnapshotAt, CreatedBy, UpdatedBy on pev.Evaluations,
        matching scr.Scorecards.

   7) pev.Evaluations.HasSfr3MetricsCard + HasSfr3AggregateCard   (frozen SFR3 card flags)
      Before : The detail worked out which SFR3 cards to show on every read from the live
               scr.DepartmentScoreSourceMap setting, so changing the setting could change a
               signed evaluation.
      Use    : The service sets both flags when the evaluation is submitted (and while it is
               still Pending); every read uses the stored flags. BIT NOT NULL, no default.
               Existing databases: Manual/pev_align_1_Sfr3CardFlags.sql.
      Improves: A signed evaluation (and its PDF) never changes after an SFR3 setting or
               upload changes (BR-PEV-010).
      If not needed yet: n/a - the column is required by the code.

   8) pev.Signatures: one signature per role per evaluation
      Before : Only IX_Signatures_EvaluationId; the DB allowed two signatures for the same
               role (BR-SIG-006 promises a DB unique).
      Use    : UX_Signatures_EvaluationId_Role ON (EvaluationId, Role). Not filtered: this table
               has no IsDeleted, every row is live. Role is compared case-insensitively (column
               collation); the app stores lower-case 'supervisor' / 'employee'.
               Existing databases: Manual/pev_align_2_SignatureRoleUnique.sql (stops and lists
               duplicates first).
      Improves: A double-click or race cannot save two employee signatures.
      If not needed yet: n/a - the code relies on it as the last line of defence.
   ============================================================================= */

USE [cas.coretrack];
GO

/* =============================================================================
   0. DEPENDENCY CHECK
   ============================================================================= */
IF OBJECT_ID(N'scr.ScoreSources', N'U') IS NULL
BEGIN
    RAISERROR (N'scr.ScoreSources not found. Run Scorecard_Schema.sql first.', 16, 1);
    SET NOEXEC ON;   -- skip the rest of the script
END
GO


/* =============================================================================
   1. SCHEMA
   ============================================================================= */
IF SCHEMA_ID(N'pev') IS NULL
    EXEC (N'CREATE SCHEMA pev AUTHORIZATION dbo;');
GO


/* =============================================================================
   2. SETUP TABLES  (the evaluation form definition)
   Rule for the app: once a template has been used by an evaluation, do not
   edit its sections/criteria in place - copy it to a new template and
   deactivate the old one. Responses also snapshot the section weight (4.3).
   ============================================================================= */

/* -----------------------------------------------------------------------------
   2.1 pev.Templates  (was performance_evaluation_templates)
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'pev.Templates', N'U') IS NULL
BEGIN
    CREATE TABLE pev.Templates
    (
        TemplateId      INT IDENTITY(1,1) NOT NULL,

        -- Identity
        TemplateName    NVARCHAR(500)     NOT NULL,      -- was name
        Description     NVARCHAR(MAX)     NULL,

        -- Display
        IsActive        BIT               NOT NULL CONSTRAINT DF_Templates_IsActive  DEFAULT (1),

        -- Audit
        CreatedBy       INT               NULL,
        CreatedAt       DATETIME          NOT NULL CONSTRAINT DF_Templates_CreatedAt DEFAULT (GETDATE()),
        UpdatedBy       INT               NULL,
        UpdatedAt       DATETIME          NULL,

        CONSTRAINT PK_Templates PRIMARY KEY (TemplateId)
    );
END
GO

/* -----------------------------------------------------------------------------
   2.2 pev.Sections  (was performance_evaluation_sections)
   Percentage is the section weight as a whole-number percent (30, 35, 35),
   which is what EvaluationScoring divides by 100. DECIMAL(5,2) instead of the
   old decimal(18,0) so a weight like 33.33 is possible later.
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'pev.Sections', N'U') IS NULL
BEGIN
    CREATE TABLE pev.Sections
    (
        SectionId       INT IDENTITY(1,1) NOT NULL,
        TemplateId      INT               NOT NULL,

        -- Identity
        Title           NVARCHAR(500)     NOT NULL,
        Description     NVARCHAR(MAX)     NULL,

        -- Weight
        Percentage      DECIMAL(5,2)      NOT NULL CONSTRAINT DF_Sections_Percentage DEFAULT (0),

        -- Display
        DisplayOrder    INT               NULL,          -- NEW: old table had no section order
        IsActive        BIT               NOT NULL CONSTRAINT DF_Sections_IsActive   DEFAULT (1),

        -- Audit
        CreatedBy       INT               NULL,
        CreatedAt       DATETIME          NOT NULL CONSTRAINT DF_Sections_CreatedAt  DEFAULT (GETDATE()),
        UpdatedBy       INT               NULL,
        UpdatedAt       DATETIME          NULL,

        CONSTRAINT PK_Sections PRIMARY KEY (SectionId),
        CONSTRAINT FK_Sections_Templates
            FOREIGN KEY (TemplateId) REFERENCES pev.Templates (TemplateId),
        CONSTRAINT CK_Sections_Percentage CHECK (Percentage BETWEEN 0 AND 100)
    );

    CREATE INDEX IX_Sections_TemplateId ON pev.Sections (TemplateId);
END
GO

/* -----------------------------------------------------------------------------
   2.3 pev.Criteria  (was performance_evaluation_criteria)
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'pev.Criteria', N'U') IS NULL
BEGIN
    CREATE TABLE pev.Criteria
    (
        CriterionId     INT IDENTITY(1,1) NOT NULL,
        SectionId       INT               NOT NULL,      -- was scorecard_section_id

        -- Identity
        CriterionName   NVARCHAR(500)     NOT NULL,      -- was name
        Description     NVARCHAR(MAX)     NULL,

        -- Display
        DisplayOrder    INT               NOT NULL CONSTRAINT DF_Criteria_DisplayOrder DEFAULT (0),
        IsActive        BIT               NOT NULL CONSTRAINT DF_Criteria_IsActive     DEFAULT (1),

        -- Audit
        CreatedBy       INT               NULL,
        CreatedAt       DATETIME          NOT NULL CONSTRAINT DF_Criteria_CreatedAt    DEFAULT (GETDATE()),
        UpdatedBy       INT               NULL,
        UpdatedAt       DATETIME          NULL,

        CONSTRAINT PK_Criteria PRIMARY KEY (CriterionId),
        CONSTRAINT FK_Criteria_Sections
            FOREIGN KEY (SectionId) REFERENCES pev.Sections (SectionId)
    );

    CREATE INDEX IX_Criteria_SectionId ON pev.Criteria (SectionId);
END
GO

/* -----------------------------------------------------------------------------
   2.4 pev.RatingScales  (was performance_evaluation_rating_scales)
   The app picks the highest band whose MinScoreInclusive the overall score
   clears (floor lookup). Min/Max are now DECIMAL(6,3) to match OverallScore,
   so the old 2-decimal gaps (e.g. 2.99 -> 3.00) can be closed in the data.
   TemplateId NULL = band applies to every template.
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'pev.RatingScales', N'U') IS NULL
BEGIN
    CREATE TABLE pev.RatingScales
    (
        RatingId            INT IDENTITY(1,1) NOT NULL,
        TemplateId          INT               NULL,      -- NEW: optional per-template bands

        -- Band
        Label               NVARCHAR(100)     NOT NULL,
        MinScoreInclusive   DECIMAL(6,3)      NOT NULL,
        MaxScoreInclusive   DECIMAL(6,3)      NULL,      -- display only; lookup uses the floor

        -- Display
        DisplayOrder        INT               NULL,
        IsActive            BIT               NOT NULL CONSTRAINT DF_RatingScales_IsActive  DEFAULT (1),

        -- Audit
        CreatedBy           INT               NULL,
        CreatedAt           DATETIME          NOT NULL CONSTRAINT DF_RatingScales_CreatedAt DEFAULT (GETDATE()),
        UpdatedBy           INT               NULL,
        UpdatedAt           DATETIME          NULL,

        CONSTRAINT PK_RatingScales PRIMARY KEY (RatingId),
        CONSTRAINT FK_RatingScales_Templates
            FOREIGN KEY (TemplateId) REFERENCES pev.Templates (TemplateId),
        CONSTRAINT CK_RatingScales_Range
            CHECK (MaxScoreInclusive IS NULL OR MaxScoreInclusive >= MinScoreInclusive)
    );

    CREATE INDEX IX_RatingScales_TemplateId_Min ON pev.RatingScales (TemplateId, MinScoreInclusive);
END
GO


/* =============================================================================
   3. MAPPING  ("just in case")
   ============================================================================= */

/* -----------------------------------------------------------------------------
   3.1 pev.DepartmentTemplateMap
   Which template a department/campaign uses. Replaces the hard-coded
   `TemplateId == 1` in PerformanceEvaluationTemplateRepository.
   No rows for a department -> app falls back to its default template.
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'pev.DepartmentTemplateMap', N'U') IS NULL
BEGIN
    CREATE TABLE pev.DepartmentTemplateMap
    (
        MapId           INT IDENTITY(1,1) NOT NULL,
        DepartmentId    INT               NOT NULL,      -- no FK: department data lives outside pev
        TemplateId      INT               NOT NULL,

        CONSTRAINT PK_DepartmentTemplateMap                     PRIMARY KEY (MapId),
        CONSTRAINT UQ_DepartmentTemplateMap_Department_Template UNIQUE (DepartmentId, TemplateId),
        CONSTRAINT FK_DepartmentTemplateMap_Templates
            FOREIGN KEY (TemplateId) REFERENCES pev.Templates (TemplateId)
    );

    CREATE INDEX IX_DepartmentTemplateMap_TemplateId ON pev.DepartmentTemplateMap (TemplateId);
END
GO


/* =============================================================================
   4. TRANSACTION TABLES
   ============================================================================= */

/* -----------------------------------------------------------------------------
   4.1 pev.Evaluations  (header, was performance_evaluations)
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'pev.Evaluations', N'U') IS NULL
BEGIN
    CREATE TABLE pev.Evaluations
    (
        EvaluationId          INT IDENTITY(1,1) NOT NULL,
        TemplateId            INT               NOT NULL,

        -- Evaluated employee (position/department snapshotted at submit)
        EmployeeId            INT               NOT NULL,
        EmployeePosition      NVARCHAR(300)     NULL,
        DepartmentId          INT               NULL,    -- NEW: drives DepartmentTemplateMap / score sources
        DepartmentName        NVARCHAR(300)     NULL,    -- was employee_department

        -- Evaluator (supervisor)
        EvaluatorId           INT               NOT NULL,

        -- Evaluation period
        PeriodStartDate       DATE              NOT NULL,
        PeriodEndDate         DATE              NOT NULL,
        EvaluationDate        DATE              NOT NULL,

        -- Result (frozen when saved)
        OverallScore          DECIMAL(6,3)      NULL,
        RatingId              INT               NULL,    -- NEW: band matched at save time
        RatingLabel           NVARCHAR(100)     NULL,    -- NEW: label snapshot, e.g. for the signed DOCX

        -- Comments
        Strengths             NVARCHAR(MAX)     NULL,
        AreasForImprovement   NVARCHAR(MAX)     NULL,
        AdditionalRemarks     NVARCHAR(MAX)     NULL,

        -- Workflow
        Status                NVARCHAR(50)      NOT NULL CONSTRAINT DF_Evaluations_Status DEFAULT (N'Pending'),  -- NEW: was derived from signatures
        SnapshotAt            DATETIME          NULL,    -- NEW: when attendance/scores were last frozen
        HasSfr3MetricsCard    BIT               NOT NULL,  -- NEW: SFR3 Performance Metrics card applies; frozen at submit, the app sets it (no default)
        HasSfr3AggregateCard  BIT               NOT NULL,  -- NEW: SFR3 Scorecard Aggregate card applies; frozen at submit, the app sets it (no default)

        -- Audit
        IsDeleted             BIT               NOT NULL CONSTRAINT DF_Evaluations_IsDeleted DEFAULT (0),
        CreatedBy             INT               NOT NULL,
        CreatedAt             DATETIME          NOT NULL CONSTRAINT DF_Evaluations_CreatedAt DEFAULT (GETDATE()),
        UpdatedBy             INT               NULL,
        UpdatedAt             DATETIME          NULL,

        CONSTRAINT PK_Evaluations PRIMARY KEY (EvaluationId),
        CONSTRAINT FK_Evaluations_Templates
            FOREIGN KEY (TemplateId) REFERENCES pev.Templates    (TemplateId),
        CONSTRAINT FK_Evaluations_RatingScales
            FOREIGN KEY (RatingId)   REFERENCES pev.RatingScales (RatingId),
        CONSTRAINT CK_Evaluations_Status CHECK (Status IN (N'Pending', N'Completed')),
        CONSTRAINT CK_Evaluations_Period CHECK (PeriodEndDate >= PeriodStartDate)
    );

    CREATE INDEX IX_Evaluations_EmployeeId   ON pev.Evaluations (EmployeeId);
    CREATE INDEX IX_Evaluations_EvaluatorId  ON pev.Evaluations (EvaluatorId);
    CREATE INDEX IX_Evaluations_DepartmentId ON pev.Evaluations (DepartmentId);
    CREATE INDEX IX_Evaluations_TemplateId   ON pev.Evaluations (TemplateId);
END
GO

/* -----------------------------------------------------------------------------
   4.2 pev.Signatures  (was performance_evaluation_signature)
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'pev.Signatures', N'U') IS NULL
BEGIN
    CREATE TABLE pev.Signatures
    (
        EvaluationSignatureId  INT IDENTITY(1,1) NOT NULL,
        EvaluationId           INT               NOT NULL,

        -- Signer
        Role                   NVARCHAR(100)     NOT NULL,  -- 'supervisor', 'employee'
        SignedByEmployeeId     INT               NOT NULL,
        Signature              NVARCHAR(MAX)     NOT NULL,
        SignedAt               DATETIME          NOT NULL CONSTRAINT DF_Signatures_SignedAt DEFAULT (GETDATE()),

        CONSTRAINT PK_Signatures PRIMARY KEY (EvaluationSignatureId),
        CONSTRAINT FK_Signatures_Evaluations
            FOREIGN KEY (EvaluationId) REFERENCES pev.Evaluations (EvaluationId)
    );

    CREATE INDEX IX_Signatures_EvaluationId ON pev.Signatures (EvaluationId);
    -- One signature per role per evaluation (BR-SIG-006). Serves "has this role already signed?" on sign.
    -- Not filtered: pev.Signatures has no IsDeleted. Role compares case-insensitively (column collation).
    CREATE UNIQUE INDEX UX_Signatures_EvaluationId_Role ON pev.Signatures (EvaluationId, Role);
END
GO

/* -----------------------------------------------------------------------------
   4.3 pev.Responses  (was performance_evaluation_response)
   One score per criterion per evaluation.
   SectionId + SectionPercentage are copied from the template when the score is
   saved, so editing a template's weights later never changes a past
   evaluation's OverallScore (EvaluationScoring can read the weight from here).
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'pev.Responses', N'U') IS NULL
BEGIN
    CREATE TABLE pev.Responses
    (
        EvaluationResponseId  INT IDENTITY(1,1) NOT NULL,
        EvaluationId          INT               NOT NULL,

        -- Criterion (and its section weight at the time of scoring)
        SectionId             INT               NOT NULL,   -- NEW
        SectionPercentage     DECIMAL(5,2)      NOT NULL,   -- NEW: weight snapshot
        CriterionId           INT               NOT NULL,   -- was template_criterion_id

        -- Score
        Score                 DECIMAL(4,2)      NOT NULL,
        Comment               NVARCHAR(MAX)     NULL,

        -- Audit
        CreatedAt             DATETIME          NOT NULL CONSTRAINT DF_Responses_CreatedAt DEFAULT (GETDATE()),
        UpdatedAt             DATETIME          NULL,

        CONSTRAINT PK_Responses PRIMARY KEY (EvaluationResponseId),
        CONSTRAINT UQ_Responses_Evaluation_Criterion UNIQUE (EvaluationId, CriterionId),
        CONSTRAINT FK_Responses_Evaluations
            FOREIGN KEY (EvaluationId) REFERENCES pev.Evaluations (EvaluationId),
        CONSTRAINT FK_Responses_Sections
            FOREIGN KEY (SectionId)    REFERENCES pev.Sections    (SectionId),
        CONSTRAINT FK_Responses_Criteria
            FOREIGN KEY (CriterionId)  REFERENCES pev.Criteria    (CriterionId),
        CONSTRAINT CK_Responses_Score CHECK (Score >= 0)
    );

    CREATE INDEX IX_Responses_SectionId   ON pev.Responses (SectionId);
    CREATE INDEX IX_Responses_CriterionId ON pev.Responses (CriterionId);
END
GO


/* =============================================================================
   5. SNAPSHOT TABLES  (same design as scr)
   Copied from the summary report on submit (and on edit, before the employee
   signs); the evaluation then always reads from here.
   ============================================================================= */

/* -----------------------------------------------------------------------------
   5.1 pev.AttendanceRecords
   ABSENT / LATE / UNDERTIME rows from vw_staffings for the evaluation period.
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'pev.AttendanceRecords', N'U') IS NULL
BEGIN
    CREATE TABLE pev.AttendanceRecords
    (
        AttendanceRecordId  INT IDENTITY(1,1) NOT NULL,
        EvaluationId        INT               NOT NULL,

        -- Shift
        ShiftDate           DATE              NOT NULL,
        ShiftStart          DATETIME          NULL,
        ShiftEnd            DATETIME          NULL,

        -- Actual
        ClockIn             DATETIME          NULL,
        ClockOut            DATETIME          NULL,

        -- Result
        AttendanceRemarks   NVARCHAR(50)      NOT NULL,  -- 'ABSENT', 'LATE', 'UNDERTIME'
        Late                TIME(0)           NULL,
        Undertime           TIME(0)           NULL,

        -- Audit
        CreatedAt           DATETIME          NOT NULL CONSTRAINT DF_AttendanceRecords_CreatedAt DEFAULT (GETDATE()),

        CONSTRAINT PK_AttendanceRecords PRIMARY KEY (AttendanceRecordId),
        CONSTRAINT FK_AttendanceRecords_Evaluations
            FOREIGN KEY (EvaluationId) REFERENCES pev.Evaluations (EvaluationId),
        CONSTRAINT CK_AttendanceRecords_AttendanceRemarks
            CHECK (AttendanceRemarks IN (N'ABSENT', N'LATE', N'UNDERTIME'))
    );

    CREATE INDEX IX_AttendanceRecords_EvaluationId ON pev.AttendanceRecords (EvaluationId, ShiftDate);
END
GO

/* -----------------------------------------------------------------------------
   5.2 pev.ScoreRecords
   SFR3 weekly metrics + monthly aggregates (and future campaign sources) for the
   evaluation period. ScoreSourceId points to the shared scr.ScoreSources.
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'pev.ScoreRecords', N'U') IS NULL
BEGIN
    CREATE TABLE pev.ScoreRecords
    (
        ScoreRecordId     INT IDENTITY(1,1) NOT NULL,
        EvaluationId      INT               NOT NULL,

        -- Source
        ScoreSourceId     INT               NOT NULL,   -- scr.ScoreSources
        SourceRecordId    INT               NULL,       -- id of the source row, for traceability

        -- Score
        PeriodStartDate   DATE              NOT NULL,
        Cadence           NVARCHAR(100)     NULL,
        PerformanceScore  DECIMAL(6,3)      NULL,
        Color             NVARCHAR(50)      NULL,
        Notes             NVARCHAR(MAX)     NULL,

        -- Audit
        CreatedAt         DATETIME          NOT NULL CONSTRAINT DF_ScoreRecords_CreatedAt DEFAULT (GETDATE()),

        CONSTRAINT PK_ScoreRecords PRIMARY KEY (ScoreRecordId),
        CONSTRAINT FK_ScoreRecords_Evaluations
            FOREIGN KEY (EvaluationId)  REFERENCES pev.Evaluations  (EvaluationId),
        CONSTRAINT FK_ScoreRecords_ScoreSources
            FOREIGN KEY (ScoreSourceId) REFERENCES scr.ScoreSources (ScoreSourceId)
    );

    CREATE INDEX IX_ScoreRecords_EvaluationId  ON pev.ScoreRecords (EvaluationId, ScoreSourceId, PeriodStartDate);
    CREATE INDEX IX_ScoreRecords_ScoreSourceId ON pev.ScoreRecords (ScoreSourceId);
END
GO


SET NOEXEC OFF;
GO

/* =============================================================================
   QUICK CHECK  (expect 10 tables)
   ============================================================================= */
SELECT t.name AS TableName
FROM sys.tables t
WHERE t.schema_id = SCHEMA_ID(N'pev')
ORDER BY t.name;
GO
