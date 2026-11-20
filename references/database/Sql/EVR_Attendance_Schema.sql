/* =============================================================================
   CORETRACK - TRAINEE ATTENDANCE / EMPLOYEE VIOLATION REPORT (EVR) MODULE
   -----------------------------------------------------------------------------
   Database   : [cas.coretrack]
   Schema     : evr
   Convention : PascalCase tables and columns; no "evr_" prefix on table names
                because the evr schema already says it
   Prepared   : 2026-11-06
   Basis      : core-ops-portal @ e795ed3 - database/evr_attendance/001-016 and
                Core/Helpers/EvrAttendance (EvrConstants, EvrReportConstants,
                EvrSigningConstants, EvrPeriodRules)

   This module was already built table-per-concept (rule sets, enrolments,
   occurrences, level events, reports, signing, certification), so the layout
   is kept. The changes are naming, column grouping, folding the 001-016
   ALTERs into one CREATE per table, and the improvements in DESIGN NOTES.

   Old DB (dbo)                             evr (new DB)
   ---------------------------------------  -------------------------------
   evr_rule_sets                            evr.RuleSets
   evr_rule_levels                          evr.RuleLevels
   (none - one rule set for everyone)       evr.DepartmentRuleSetMap   NEW "just in case"
   evr_detection_runs                       evr.DetectionRuns
   evr_trainee_enrolments                   evr.Enrolments
   evr_trainee_statuses                     evr.TraineeStatuses
   evr_trainee_remarks                      evr.TraineeRemarks
   evr_occurrences                          evr.Occurrences
   evr_level_events                         evr.LevelEvents
   evr_reports                              evr.Reports
   evr_signing_requests                     evr.SigningRequests
   evr_report_signatures                    evr.ReportSignatures
   evr_report_notes                         evr.ReportNotes
   evr_certification_summaries              evr.CertificationSummaries
   evr_histories                            evr.Histories

   Not included: roster_teams / employee_rosters (now in the shared app
   schema as general-purpose tables), the HRIS views (vw_evr_shift_attendance_logs,
   vw_evr_trainee_employees) and the system_menus inserts. They belong to the
   shared employee/menu layer, same as vw_operation_employees for the other
   modules.

   Run order (this file, top to bottom):
     1  Schema
     2  Rules                  RuleSets, RuleLevels, DepartmentRuleSetMap
     3  Detection              DetectionRuns
     4  Trainees               Enrolments, TraineeStatuses, TraineeRemarks
     5  Detection results      Occurrences, LevelEvents
     6  Reports                Reports (+ LevelEvents -> Reports FK), SigningRequests,
                               ReportSignatures, ReportNotes
     7  Certification          CertificationSummaries
     8  History                Histories
     9  Seed data              Rule set v1 (OPS Training EVR Policy)

   Re-runnable: every CREATE, ALTER and seed INSERT is guarded.

   Cross-database note: EmployeeId, DepartmentId, TeamId, the HRIS attendance
   ids and the *By columns point to HRIS / user data outside this schema
   (no FK).
   ============================================================================= */

/* =============================================================================
   DESIGN NOTES - NEW TABLES / CHANGES: WHAT THEY ARE FOR AND WHAT THEY IMPROVE
   -----------------------------------------------------------------------------
   1) evr.DepartmentRuleSetMap   ("just in case": rule sets per campaign)
      Before : One rule set applies to every trainee; EvrRuleSetRepository
               picks the latest active rule set by EffectiveDate.
      Use    : Map a rule set to departments. Rule for the app when enrolling:
                 - Rule sets mapped to the trainee's department win (latest
                   EffectiveDate <= start date).
                 - If none are mapped, use the unmapped (global) rule sets as
                   today.
                   SELECT TOP 1 rs.*
                   FROM evr.RuleSets rs
                   WHERE rs.IsActive = 1 AND rs.EffectiveDate <= @StartDate
                     AND (EXISTS (SELECT 1 FROM evr.DepartmentRuleSetMap m
                                  WHERE m.RuleSetId = rs.RuleSetId AND m.DepartmentId = @DepartmentId)
                          OR (NOT EXISTS (SELECT 1 FROM evr.DepartmentRuleSetMap m
                                          WHERE m.DepartmentId = @DepartmentId)
                              AND NOT EXISTS (SELECT 1 FROM evr.DepartmentRuleSetMap m
                                              WHERE m.RuleSetId = rs.RuleSetId)))
                   ORDER BY rs.EffectiveDate DESC, rs.Version DESC;
      Improves: A campaign with stricter or looser attendance thresholds gets
               its own levels without affecting everyone else.
      If not needed yet: leave it empty.

   2) Status / type values are now enforced (CHECK constraints)
      Before : Status columns were free text; only the C# constants
               (EvrEnrolmentStatus, EvrEventStatus, EvrReportStatus, ...) kept
               them valid. A typo or a manual UPDATE could store "Aproved" and
               the EVR would vanish from every filter.
      Use    : Each CHECK lists exactly the values in the constants classes.
               When a new constant is added in code, add it to the CHECK too.
      Improves: Bad values are rejected by the database.

   3) Missing foreign keys added
      Before : Run, report and rule-set ids were stored without FKs:
               occurrences.last_detected_run_id, level_events.detected_run_id,
               level_events.consumed_by_evr_id, trainee_statuses.last_run_id,
               certification_summaries.rule_set_id / finalised_run_id.
      Use    : Same columns, now FKs (ConsumedByEvrId is ConsumedByReportId).
      Improves: No orphan ids; joins from an occurrence/event/summary to its
               run, report or rule set are guaranteed to resolve.

   4) evr.RuleLevels.Level no longer capped at 4
      Before : CHECK (level BETWEEN 1 AND 4) - a future policy with 5 levels
               would need a schema change.
      Use    : CHECK (Level >= 1); the rule set decides how many levels exist.
      Improves: New policy versions are data-only.

   5) evr.Histories gets an index
      Before : No index; the trainee/EVR history tabs scanned the whole table.
      Use    : IX on (EntityType, EntityId, PerformedAt).
      Improves: History tabs stay fast as the log grows. Columns renamed to
               PerformedBy / PerformedAt to match fmg.ActivityLog.

   6) Naming made consistent with the other schemas
      - Id -> <Table>Id (RuleSetId, EnrolmentId, ReportId, ...).
      - created_date / modified_* -> CreatedAt / UpdatedBy / UpdatedAt; other
        DATETIME "_date" columns -> "...At" (SignedAt, ApprovedAt, SentAt, ...).
        DATE-only columns keep "Date" (EffectiveDate, IssuedDate, ...).
      - Report snapshots: position/department/team_snapshot ->
        EmployeePosition / DepartmentName / TeamName, as in the other modules.

   Kept as is on purpose: OccurrenceDatesJson, TriggerCounters, SkippedLevels
   and SupersededLevels. They are snapshots of what the detection saw when the
   event/EVR was raised; occurrences can be re-detected later, so a join table
   would not preserve that moment.

   Possible later (code still hard-codes these, no table yet):
      - Auto-enrolment statuses ["Trainee", "Probationary"] (EvrEnrolmentRules).
      - OPS department filter GroupId = 2 / CoreServiceId = 2 (EvrConstants).
   RosterTeams / EmployeeRosters are not in this file: they are in the shared
   app schema with the other general-purpose tables.
   ============================================================================= */

USE [cas.coretrack];
GO

-- Required for the filtered unique indexes.
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

/* =============================================================================
   1. SCHEMA
   ============================================================================= */
IF SCHEMA_ID(N'evr') IS NULL
    EXEC (N'CREATE SCHEMA evr AUTHORIZATION dbo;');
GO


/* =============================================================================
   2. RULES
   ============================================================================= */

/* -----------------------------------------------------------------------------
   2.1 evr.RuleSets  (was evr_rule_sets)
   A versioned copy of the OPS Training EVR Policy. Never edit a rule set that
   enrolments use - add a new Version with a later EffectiveDate.
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'evr.RuleSets', N'U') IS NULL
BEGIN
    CREATE TABLE evr.RuleSets
    (
        RuleSetId                   INT IDENTITY(1,1) NOT NULL,

        -- Version
        Version                     INT               NOT NULL,
        EffectiveDate               DATE              NOT NULL,

        -- Rules
        GraceMinutes                INT               NOT NULL,
        SettlementDays              INT               NOT NULL,
        ScoreWeightPercent          DECIMAL(5,2)      NOT NULL,
        DraftOnSameLevelOccurrence  BIT               NOT NULL CONSTRAINT DF_RuleSets_DraftOnSameLevelOccurrence DEFAULT (0),

        -- Display
        IsActive                    BIT               NOT NULL CONSTRAINT DF_RuleSets_IsActive  DEFAULT (1),

        -- Audit
        CreatedBy                   INT               NOT NULL,
        CreatedAt                   DATETIME          NOT NULL CONSTRAINT DF_RuleSets_CreatedAt DEFAULT (GETDATE()),

        CONSTRAINT PK_RuleSets PRIMARY KEY (RuleSetId),
        CONSTRAINT UQ_RuleSets_Version UNIQUE (Version),
        CONSTRAINT CK_RuleSets_GraceMinutes       CHECK (GraceMinutes >= 0),
        CONSTRAINT CK_RuleSets_SettlementDays     CHECK (SettlementDays >= 0),
        CONSTRAINT CK_RuleSets_ScoreWeightPercent CHECK (ScoreWeightPercent BETWEEN 0 AND 100)
    );
END
GO

/* -----------------------------------------------------------------------------
   2.2 evr.RuleLevels  (was evr_rule_levels)
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'evr.RuleLevels', N'U') IS NULL
BEGIN
    CREATE TABLE evr.RuleLevels
    (
        RuleLevelId               INT IDENTITY(1,1) NOT NULL,
        RuleSetId                 INT               NOT NULL,
        Level                     INT               NOT NULL,

        -- Thresholds (any one reached triggers the level)
        MinAbsences               INT               NULL,
        MinLateCount              INT               NULL,
        MinLateMinutesExclusive   INT               NULL,

        -- Outcome
        ScorePercent              DECIMAL(5,2)      NULL,
        SanctionName              NVARCHAR(200)     NOT NULL,
        CertificationEffectText   NVARCHAR(1000)    NULL,

        CONSTRAINT PK_RuleLevels PRIMARY KEY (RuleLevelId),
        CONSTRAINT UQ_RuleLevels_RuleSet_Level UNIQUE (RuleSetId, Level),
        CONSTRAINT FK_RuleLevels_RuleSets
            FOREIGN KEY (RuleSetId) REFERENCES evr.RuleSets (RuleSetId),
        CONSTRAINT CK_RuleLevels_Level        CHECK (Level >= 1),
        CONSTRAINT CK_RuleLevels_ScorePercent CHECK (ScorePercent IS NULL OR ScorePercent BETWEEN 0 AND 100)
    );
END
GO

/* -----------------------------------------------------------------------------
   2.3 evr.DepartmentRuleSetMap  (NEW, "just in case")
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'evr.DepartmentRuleSetMap', N'U') IS NULL
BEGIN
    CREATE TABLE evr.DepartmentRuleSetMap
    (
        MapId           INT IDENTITY(1,1) NOT NULL,
        DepartmentId    INT               NOT NULL,      -- no FK: HRIS department
        RuleSetId       INT               NOT NULL,

        CONSTRAINT PK_DepartmentRuleSetMap                    PRIMARY KEY (MapId),
        CONSTRAINT UQ_DepartmentRuleSetMap_Department_RuleSet UNIQUE (DepartmentId, RuleSetId),
        CONSTRAINT FK_DepartmentRuleSetMap_RuleSets
            FOREIGN KEY (RuleSetId) REFERENCES evr.RuleSets (RuleSetId)
    );

    CREATE INDEX IX_DepartmentRuleSetMap_RuleSetId ON evr.DepartmentRuleSetMap (RuleSetId);
END
GO


/* =============================================================================
   3. DETECTION
   ============================================================================= */

/* -----------------------------------------------------------------------------
   3.1 evr.DetectionRuns  (was evr_detection_runs)
   One row per detection run (scheduled or manual). At most one Running row
   at a time - the filtered unique index is the run lock.
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'evr.DetectionRuns', N'U') IS NULL
BEGIN
    CREATE TABLE evr.DetectionRuns
    (
        DetectionRunId     INT IDENTITY(1,1) NOT NULL,

        -- Scope
        TriggerType        NVARCHAR(20)      NOT NULL,
        RangeStart         DATE              NOT NULL,
        RangeEnd           DATE              NOT NULL,
        DepartmentId       INT               NULL,
        TeamId             INT               NULL,

        -- Run
        Status             NVARCHAR(30)      NOT NULL,
        StartedBy          INT               NULL,        -- NULL for scheduled runs
        StartedAt          DATETIME          NOT NULL CONSTRAINT DF_DetectionRuns_StartedAt DEFAULT (GETDATE()),
        FinishedAt         DATETIME          NULL,

        -- Results: trainees
        TraineesProcessed  INT               NOT NULL CONSTRAINT DF_DetectionRuns_TraineesProcessed DEFAULT (0),
        TraineesFinalised  INT               NOT NULL CONSTRAINT DF_DetectionRuns_TraineesFinalised DEFAULT (0),

        -- Results: level events
        EventsCreated      INT               NOT NULL CONSTRAINT DF_DetectionRuns_EventsCreated   DEFAULT (0),
        EventsFlagged      INT               NOT NULL CONSTRAINT DF_DetectionRuns_EventsFlagged   DEFAULT (0),
        EventsWithdrawn    INT               NOT NULL CONSTRAINT DF_DetectionRuns_EventsWithdrawn DEFAULT (0),

        -- Results: EVR drafts
        DraftsCreated      INT               NOT NULL CONSTRAINT DF_DetectionRuns_DraftsCreated    DEFAULT (0),
        DraftsUpdated      INT               NOT NULL CONSTRAINT DF_DetectionRuns_DraftsUpdated    DEFAULT (0),
        DraftsRemoved      INT               NOT NULL CONSTRAINT DF_DetectionRuns_DraftsRemoved    DEFAULT (0),
        DraftsSuperseded   INT               NOT NULL CONSTRAINT DF_DetectionRuns_DraftsSuperseded DEFAULT (0),

        -- Errors
        ErrorsJson         NVARCHAR(MAX)     NULL,

        CONSTRAINT PK_DetectionRuns PRIMARY KEY (DetectionRunId),
        CONSTRAINT CK_DetectionRuns_TriggerType CHECK (TriggerType IN (N'Scheduled', N'Manual')),
        CONSTRAINT CK_DetectionRuns_Status      CHECK (Status IN (N'Running', N'Completed', N'CompletedWithErrors', N'Failed')),
        CONSTRAINT CK_DetectionRuns_Range       CHECK (RangeEnd >= RangeStart)
    );

    CREATE UNIQUE INDEX UX_DetectionRuns_SingleRunning ON evr.DetectionRuns (Status) WHERE Status = N'Running';
END
GO


/* =============================================================================
   4. TRAINEES
   ============================================================================= */

/* -----------------------------------------------------------------------------
   4.1 evr.Enrolments  (was evr_trainee_enrolments)
   A trainee's monitored training window under one rule set.
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'evr.Enrolments', N'U') IS NULL
BEGIN
    CREATE TABLE evr.Enrolments
    (
        EnrolmentId    INT IDENTITY(1,1) NOT NULL,

        -- Trainee
        EmployeeId     INT               NOT NULL,

        -- Window
        WindowStart    DATE              NOT NULL,
        WindowEnd      DATE              NOT NULL,       -- moved by training extensions (logged in Histories)
        PeriodEndDate  DATE              NULL,           -- set when the period ends early
        EndReason      NVARCHAR(200)     NULL,

        -- Rules
        RuleSetId      INT               NOT NULL,

        -- Status
        Source         NVARCHAR(20)      NOT NULL,
        Status         NVARCHAR(20)      NOT NULL,
        Reason         NVARCHAR(1000)    NULL,

        -- Audit
        CreatedBy      INT               NOT NULL,
        CreatedAt      DATETIME          NOT NULL CONSTRAINT DF_Enrolments_CreatedAt DEFAULT (GETDATE()),
        UpdatedBy      INT               NULL,
        UpdatedAt      DATETIME          NULL,

        CONSTRAINT PK_Enrolments PRIMARY KEY (EnrolmentId),
        CONSTRAINT UQ_Enrolments_Employee_WindowStart UNIQUE (EmployeeId, WindowStart),
        CONSTRAINT FK_Enrolments_RuleSets
            FOREIGN KEY (RuleSetId) REFERENCES evr.RuleSets (RuleSetId),
        CONSTRAINT CK_Enrolments_Window CHECK (WindowEnd >= WindowStart),
        CONSTRAINT CK_Enrolments_Source CHECK (Source IN (N'Auto', N'Manual')),
        CONSTRAINT CK_Enrolments_Status CHECK (Status IN (N'Active', N'Excluded', N'Completed'))
    );

    CREATE INDEX IX_Enrolments_RuleSetId ON evr.Enrolments (RuleSetId);
    CREATE INDEX IX_Enrolments_Status    ON evr.Enrolments (Status, WindowEnd);
END
GO

/* -----------------------------------------------------------------------------
   4.2 evr.TraineeStatuses  (was evr_trainee_statuses)
   Current counters per enrolment (1:1), refreshed by each detection run.
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'evr.TraineeStatuses', N'U') IS NULL
BEGIN
    CREATE TABLE evr.TraineeStatuses
    (
        EnrolmentId           INT               NOT NULL,

        -- Counters
        AbsenceCount          INT               NOT NULL,
        LateCount             INT               NOT NULL,
        LateMinutesTotal      INT               NOT NULL,

        -- Level
        CurrentLevel          INT               NOT NULL,
        HighestLevelReached   INT               NOT NULL,

        -- Score
        ScorePercent          DECIMAL(5,2)      NULL,
        ScorePoints           DECIMAL(5,2)      NULL,

        -- Last evaluation
        EvaluatedThroughDate  DATE              NULL,
        LastRunId             INT               NULL,
        LastEvaluatedAt       DATETIME          NULL,

        CONSTRAINT PK_TraineeStatuses PRIMARY KEY (EnrolmentId),
        CONSTRAINT FK_TraineeStatuses_Enrolments
            FOREIGN KEY (EnrolmentId) REFERENCES evr.Enrolments    (EnrolmentId),
        CONSTRAINT FK_TraineeStatuses_DetectionRuns
            FOREIGN KEY (LastRunId)   REFERENCES evr.DetectionRuns (DetectionRunId),   -- NEW FK
        CONSTRAINT CK_TraineeStatuses_Counters
            CHECK (AbsenceCount >= 0 AND LateCount >= 0 AND LateMinutesTotal >= 0)
    );
END
GO

/* -----------------------------------------------------------------------------
   4.3 evr.TraineeRemarks  (was evr_trainee_remarks)
   Append-only remarks on an enrolment (trainee detail, Remarks tab).
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'evr.TraineeRemarks', N'U') IS NULL
BEGIN
    CREATE TABLE evr.TraineeRemarks
    (
        TraineeRemarkId  INT IDENTITY(1,1) NOT NULL,
        EnrolmentId      INT               NOT NULL,

        -- Remark
        Remark           NVARCHAR(2000)    NOT NULL,

        -- Author (name kept as written; NULL if no HRIS row)
        CreatedBy        INT               NOT NULL,
        CreatedByName    NVARCHAR(200)     NULL,
        CreatedAt        DATETIME          NOT NULL CONSTRAINT DF_TraineeRemarks_CreatedAt DEFAULT (GETDATE()),

        CONSTRAINT PK_TraineeRemarks PRIMARY KEY (TraineeRemarkId),
        CONSTRAINT FK_TraineeRemarks_Enrolments
            FOREIGN KEY (EnrolmentId) REFERENCES evr.Enrolments (EnrolmentId)
    );

    CREATE INDEX IX_TraineeRemarks_EnrolmentId ON evr.TraineeRemarks (EnrolmentId, CreatedAt DESC);
END
GO


/* =============================================================================
   5. DETECTION RESULTS
   ============================================================================= */

/* -----------------------------------------------------------------------------
   5.1 evr.Occurrences  (was evr_occurrences)
   One absence or late per enrolment per shift date.
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'evr.Occurrences', N'U') IS NULL
BEGIN
    CREATE TABLE evr.Occurrences
    (
        OccurrenceId           INT IDENTITY(1,1) NOT NULL,
        EnrolmentId            INT               NOT NULL,

        -- Shift
        ShiftDate              DATE              NOT NULL,
        MnlShiftDate           DATE              NULL,

        -- Source (HRIS ShiftAttendanceLogs / TransactionTypes ids, no FK)
        SourceAttendanceLogId  INT               NOT NULL,
        ScheduleTagId          INT               NULL,

        -- Occurrence
        OccurrenceType         NVARCHAR(20)      NOT NULL,
        EffectiveStart         DATETIME          NULL,
        ActualClockIn          DATETIME          NULL,
        MinutesLate            INT               NULL,
        CounterSequence        INT               NOT NULL,

        -- Detection
        LastDetectedRunId      INT               NOT NULL,

        CONSTRAINT PK_Occurrences PRIMARY KEY (OccurrenceId),
        CONSTRAINT UQ_Occurrences_Enrolment_ShiftDate UNIQUE (EnrolmentId, ShiftDate),
        CONSTRAINT FK_Occurrences_Enrolments
            FOREIGN KEY (EnrolmentId)       REFERENCES evr.Enrolments    (EnrolmentId),
        CONSTRAINT FK_Occurrences_DetectionRuns
            FOREIGN KEY (LastDetectedRunId) REFERENCES evr.DetectionRuns (DetectionRunId),   -- NEW FK
        CONSTRAINT CK_Occurrences_OccurrenceType CHECK (OccurrenceType IN (N'Absence', N'Late')),
        CONSTRAINT CK_Occurrences_MinutesLate    CHECK (MinutesLate IS NULL OR MinutesLate >= 0)
    );

    CREATE INDEX IX_Occurrences_LastDetectedRunId ON evr.Occurrences (LastDetectedRunId);
END
GO

/* -----------------------------------------------------------------------------
   5.2 evr.LevelEvents  (was evr_level_events)
   A level reached by a trainee. One live event per level; a Withdrawn event
   may be raised again later. ConsumedByReportId gets its FK in section 6,
   after evr.Reports exists.
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'evr.LevelEvents', N'U') IS NULL
BEGIN
    CREATE TABLE evr.LevelEvents
    (
        LevelEventId         INT IDENTITY(1,1) NOT NULL,
        EnrolmentId          INT               NOT NULL,

        -- Level
        Level                INT               NOT NULL,
        PreviousLevel        INT               NOT NULL,
        SkippedLevels        NVARCHAR(20)      NULL,

        -- What triggered it (snapshot at detection)
        TriggerCounters      NVARCHAR(100)     NOT NULL,
        AbsenceCount         INT               NOT NULL,
        LateCount            INT               NOT NULL,
        LateMinutesTotal     INT               NOT NULL,
        OccurrenceDatesJson  NVARCHAR(MAX)     NOT NULL,

        -- Status
        Status               NVARCHAR(20)      NOT NULL,
        ConsumedByReportId   INT               NULL,      -- was consumed_by_evr_id
        DetectedRunId        INT               NOT NULL,
        AlertSentAt          DATETIME          NULL,      -- Level 4 alert e-mail

        -- Audit
        CreatedAt            DATETIME          NOT NULL CONSTRAINT DF_LevelEvents_CreatedAt DEFAULT (GETDATE()),
        UpdatedAt            DATETIME          NULL,

        CONSTRAINT PK_LevelEvents PRIMARY KEY (LevelEventId),
        CONSTRAINT FK_LevelEvents_Enrolments
            FOREIGN KEY (EnrolmentId)   REFERENCES evr.Enrolments    (EnrolmentId),
        CONSTRAINT FK_LevelEvents_DetectionRuns
            FOREIGN KEY (DetectedRunId) REFERENCES evr.DetectionRuns (DetectionRunId),   -- NEW FK
        CONSTRAINT CK_LevelEvents_Status CHECK (Status IN (N'Pending', N'Consumed', N'NeedsReview', N'Withdrawn'))
    );

    CREATE UNIQUE INDEX UX_LevelEvents_Enrolment_Level_Live
        ON evr.LevelEvents (EnrolmentId, Level) WHERE Status <> N'Withdrawn';
    CREATE INDEX IX_LevelEvents_DetectedRunId ON evr.LevelEvents (DetectedRunId);
END
GO


/* =============================================================================
   6. REPORTS
   ============================================================================= */

/* -----------------------------------------------------------------------------
   6.1 evr.Reports  (was evr_reports)
   The EVR itself. Counters, sanction and trainee details are snapshots taken
   when the draft is created/updated, so an issued EVR never changes.
   RowVersion = optimistic concurrency (a stale detection run cannot overwrite
   an EVR a manager just approved).
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'evr.Reports', N'U') IS NULL
BEGIN
    CREATE TABLE evr.Reports
    (
        ReportId              INT IDENTITY(1,1) NOT NULL,
        EnrolmentId           INT               NOT NULL,
        LevelEventId          INT               NULL,       -- NULL for manual EVRs
        ReferenceCode         VARCHAR(20)       NOT NULL,   -- DRAFT-... until issued, then EVR-...

        -- Trainee snapshot
        EmployeeId            INT               NOT NULL,
        EmployeePosition      NVARCHAR(200)     NULL,       -- was position_snapshot
        DepartmentName        NVARCHAR(200)     NULL,       -- was department_snapshot
        TeamName              NVARCHAR(200)     NULL,       -- was team_snapshot

        -- Level
        Level                 INT               NOT NULL,
        PreviousLevel         INT               NOT NULL,
        SkippedLevels         NVARCHAR(20)      NULL,
        SupersededLevels      NVARCHAR(20)      NULL,

        -- Counters + score (snapshot)
        TriggerCounters       NVARCHAR(100)     NOT NULL,
        AbsenceCount          INT               NOT NULL,
        LateCount             INT               NOT NULL,
        LateMinutesTotal      INT               NOT NULL,
        ScorePercent          DECIMAL(5,2)      NULL,
        ScorePoints           DECIMAL(5,2)      NULL,
        OccurrenceDatesJson   NVARCHAR(MAX)     NOT NULL,

        -- Sanction (from the rule level) + optional override
        SanctionName          NVARCHAR(200)     NOT NULL,
        PolicyBasis           NVARCHAR(1000)    NOT NULL,
        SanctionOverride      NVARCHAR(200)     NULL,
        PolicyBasisOverride   NVARCHAR(1000)    NULL,
        OverrideReason        NVARCHAR(1000)    NULL,

        -- Manual EVR
        IsManual              BIT               NOT NULL CONSTRAINT DF_Reports_IsManual DEFAULT (0),
        ManualJustification   NVARCHAR(1000)    NULL,

        -- Workflow
        Status                NVARCHAR(20)      NOT NULL,
        NeedsReview           BIT               NOT NULL CONSTRAINT DF_Reports_NeedsReview DEFAULT (0),
        ReviewedAt            DATETIME          NULL,       -- was reviewed_date
        IssuedDate            DATE              NULL,       -- was date_issued

        -- Approval
        ApprovedBy            INT               NULL,
        ApprovedAt            DATETIME          NULL,

        -- Cancellation
        CancelledBy           INT               NULL,
        CancelledAt           DATETIME          NULL,
        CancelReason          NVARCHAR(1000)    NULL,

        -- Memo (generated Word/PDF)
        MemoStatus            NVARCHAR(20)      NOT NULL CONSTRAINT DF_Reports_MemoStatus DEFAULT (N'None'),
        MemoPdfPath           NVARCHAR(500)     NULL,
        MemoDocxPath          NVARCHAR(500)     NULL,
        MemoError             NVARCHAR(1000)    NULL,

        -- Audit
        CreatedBy             INT               NOT NULL,
        CreatedAt             DATETIME          NOT NULL CONSTRAINT DF_Reports_CreatedAt DEFAULT (GETDATE()),
        UpdatedBy             INT               NULL,
        UpdatedAt             DATETIME          NULL,
        RowVersion            ROWVERSION        NOT NULL,

        CONSTRAINT PK_Reports PRIMARY KEY (ReportId),
        CONSTRAINT UQ_Reports_ReferenceCode UNIQUE (ReferenceCode),
        CONSTRAINT FK_Reports_Enrolments
            FOREIGN KEY (EnrolmentId)  REFERENCES evr.Enrolments  (EnrolmentId),
        CONSTRAINT FK_Reports_LevelEvents
            FOREIGN KEY (LevelEventId) REFERENCES evr.LevelEvents (LevelEventId),
        CONSTRAINT CK_Reports_Status
            CHECK (Status IN (N'Draft Ready', N'Approved', N'Issued', N'Signed', N'Cancelled')),
        CONSTRAINT CK_Reports_MemoStatus
            CHECK (MemoStatus IN (N'None', N'Generated', N'Failed'))
    );

    CREATE UNIQUE INDEX UX_Reports_LevelEventId     ON evr.Reports (LevelEventId) WHERE LevelEventId IS NOT NULL;
    CREATE INDEX        IX_Reports_Employee_Status  ON evr.Reports (EmployeeId, Status);
    CREATE INDEX        IX_Reports_Enrolment_Status ON evr.Reports (EnrolmentId, Status);
END
GO

-- 6.1b LevelEvents.ConsumedByReportId -> Reports (NEW FK; added here because the two tables point at each other)
IF OBJECT_ID(N'evr.FK_LevelEvents_Reports', N'F') IS NULL
    ALTER TABLE evr.LevelEvents
        ADD CONSTRAINT FK_LevelEvents_Reports
            FOREIGN KEY (ConsumedByReportId) REFERENCES evr.Reports (ReportId);
GO

/* -----------------------------------------------------------------------------
   6.2 evr.SigningRequests  (was evr_signing_requests)
   E-signing request to the department head. One Active request per EVR.
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'evr.SigningRequests', N'U') IS NULL
BEGIN
    CREATE TABLE evr.SigningRequests
    (
        SigningRequestId  INT IDENTITY(1,1) NOT NULL,
        ReportId          INT               NOT NULL,

        -- Head (signer) + recipients
        HeadEmployeeId    INT               NOT NULL,
        HeadName          NVARCHAR(200)     NOT NULL,
        HeadEmail         NVARCHAR(200)     NOT NULL,
        CcEmails          NVARCHAR(1000)    NULL,

        -- Status
        Status            NVARCHAR(20)      NOT NULL,

        -- Sending
        SentBy            INT               NOT NULL,
        SentAt            DATETIME          NOT NULL CONSTRAINT DF_SigningRequests_SentAt DEFAULT (GETDATE()),
        LastSentAt        DATETIME          NOT NULL CONSTRAINT DF_SigningRequests_LastSentAt DEFAULT (GETDATE()),
        CompletedAt       DATETIME          NULL,

        -- Voiding
        VoidedBy          INT               NULL,
        VoidedAt          DATETIME          NULL,
        VoidReason        NVARCHAR(500)     NULL,

        -- Concurrency
        RowVersion        ROWVERSION        NOT NULL,

        CONSTRAINT PK_SigningRequests PRIMARY KEY (SigningRequestId),
        CONSTRAINT FK_SigningRequests_Reports
            FOREIGN KEY (ReportId) REFERENCES evr.Reports (ReportId) ON DELETE CASCADE,
        CONSTRAINT CK_SigningRequests_Status CHECK (Status IN (N'Active', N'Completed', N'Voided'))
    );

    CREATE UNIQUE INDEX UX_SigningRequests_Report_Active ON evr.SigningRequests (ReportId) WHERE Status = N'Active';
    CREATE INDEX        IX_SigningRequests_Head_Status   ON evr.SigningRequests (HeadEmployeeId, Status);
END
GO

/* -----------------------------------------------------------------------------
   6.3 evr.ReportSignatures  (was evr_report_signatures)
   One signature per role per EVR.
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'evr.ReportSignatures', N'U') IS NULL
BEGIN
    CREATE TABLE evr.ReportSignatures
    (
        ReportSignatureId  INT IDENTITY(1,1) NOT NULL,
        ReportId           INT               NOT NULL,
        SigningRequestId   INT               NULL,

        -- Signer
        Role               NVARCHAR(20)      NOT NULL,
        SignedBy           INT               NULL,
        SignerName         NVARCHAR(200)     NOT NULL,
        Signature          NVARCHAR(MAX)     NOT NULL,
        SignedAt           DATETIME          NOT NULL CONSTRAINT DF_ReportSignatures_SignedAt DEFAULT (GETDATE()),   -- was signed_date
        Comment            NVARCHAR(2000)    NULL,       -- e.g. the trainee's explanation

        CONSTRAINT PK_ReportSignatures PRIMARY KEY (ReportSignatureId),
        CONSTRAINT UQ_ReportSignatures_Report_Role UNIQUE (ReportId, Role),
        CONSTRAINT FK_ReportSignatures_Reports
            FOREIGN KEY (ReportId)         REFERENCES evr.Reports         (ReportId) ON DELETE CASCADE,
        CONSTRAINT FK_ReportSignatures_SigningRequests
            FOREIGN KEY (SigningRequestId) REFERENCES evr.SigningRequests (SigningRequestId),
        CONSTRAINT CK_ReportSignatures_Role CHECK (Role IN (N'Approver', N'Head', N'Trainee'))
    );

    CREATE INDEX IX_ReportSignatures_SigningRequestId ON evr.ReportSignatures (SigningRequestId);
END
GO

/* -----------------------------------------------------------------------------
   6.4 evr.ReportNotes  (was evr_report_notes)
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'evr.ReportNotes', N'U') IS NULL
BEGIN
    CREATE TABLE evr.ReportNotes
    (
        ReportNoteId  INT IDENTITY(1,1) NOT NULL,
        ReportId      INT               NOT NULL,

        -- Note
        Note          NVARCHAR(2000)    NOT NULL,

        -- Audit
        CreatedBy     INT               NOT NULL,
        CreatedAt     DATETIME          NOT NULL CONSTRAINT DF_ReportNotes_CreatedAt DEFAULT (GETDATE()),

        CONSTRAINT PK_ReportNotes PRIMARY KEY (ReportNoteId),
        CONSTRAINT FK_ReportNotes_Reports
            FOREIGN KEY (ReportId) REFERENCES evr.Reports (ReportId) ON DELETE CASCADE
    );

    CREATE INDEX IX_ReportNotes_ReportId ON evr.ReportNotes (ReportId, CreatedAt);
END
GO


/* =============================================================================
   7. CERTIFICATION
   ============================================================================= */

/* -----------------------------------------------------------------------------
   7.1 evr.CertificationSummaries  (was evr_certification_summaries)
   Frozen end-of-period attendance summary, one per enrolment. Only a
   recompute (logged in the Recompute columns) changes it.
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'evr.CertificationSummaries', N'U') IS NULL
BEGIN
    CREATE TABLE evr.CertificationSummaries
    (
        CertificationSummaryId  INT IDENTITY(1,1) NOT NULL,
        EnrolmentId             INT               NOT NULL,

        -- Trainee snapshot
        EmployeeId              INT               NOT NULL,
        Eid                     NVARCHAR(20)      NULL,
        TraineeName             NVARCHAR(200)     NOT NULL,
        Position                NVARCHAR(200)     NULL,
        DepartmentId            INT               NOT NULL,
        DepartmentName          NVARCHAR(200)     NULL,
        TeamId                  INT               NULL,
        TeamName                NVARCHAR(200)     NULL,

        -- Period
        WindowStart             DATE              NOT NULL,
        WindowEnd               DATE              NOT NULL,
        PeriodEnd               DATE              NOT NULL,
        EndType                 NVARCHAR(20)      NOT NULL,
        EndReason               NVARCHAR(200)     NULL,

        -- Rules
        RuleSetId               INT               NOT NULL,
        RuleSetVersion          INT               NOT NULL,

        -- Result
        FinalLevel              INT               NOT NULL,
        SanctionName            NVARCHAR(200)     NULL,
        ScorePercent            DECIMAL(5,2)      NULL,
        ScorePoints             DECIMAL(5,2)      NULL,

        -- Counters
        AbsenceCount            INT               NOT NULL,
        LateCount               INT               NOT NULL,
        LateMinutesTotal        INT               NOT NULL,
        TriggerCounters         NVARCHAR(100)     NULL,
        EvaluatedThrough        DATE              NOT NULL,

        -- Finalisation
        FinalisedAt             DATETIME          NOT NULL CONSTRAINT DF_CertificationSummaries_FinalisedAt DEFAULT (GETDATE()),
        FinalisedRunId          INT               NULL,

        -- Recompute
        RecomputeCount          INT               NOT NULL CONSTRAINT DF_CertificationSummaries_RecomputeCount DEFAULT (0),
        LastRecomputedBy        INT               NULL,
        LastRecomputedAt        DATETIME          NULL,
        LastRecomputeReason     NVARCHAR(500)     NULL,

        -- Concurrency
        RowVersion              ROWVERSION        NOT NULL,

        CONSTRAINT PK_CertificationSummaries PRIMARY KEY (CertificationSummaryId),
        CONSTRAINT UQ_CertificationSummaries_EnrolmentId UNIQUE (EnrolmentId),
        CONSTRAINT FK_CertificationSummaries_Enrolments
            FOREIGN KEY (EnrolmentId)    REFERENCES evr.Enrolments    (EnrolmentId),
        CONSTRAINT FK_CertificationSummaries_RuleSets
            FOREIGN KEY (RuleSetId)      REFERENCES evr.RuleSets      (RuleSetId),        -- NEW FK
        CONSTRAINT FK_CertificationSummaries_DetectionRuns
            FOREIGN KEY (FinalisedRunId) REFERENCES evr.DetectionRuns (DetectionRunId),   -- NEW FK
        CONSTRAINT CK_CertificationSummaries_EndType CHECK (EndType IN (N'Completed', N'Ended early'))
    );

    CREATE INDEX IX_CertificationSummaries_PeriodEnd_Department ON evr.CertificationSummaries (PeriodEnd, DepartmentId);
END
GO


/* =============================================================================
   8. HISTORY
   ============================================================================= */

/* -----------------------------------------------------------------------------
   8.1 evr.Histories  (was evr_histories)
   Audit log for any EVR entity: EntityType + EntityId point to the row
   (e.g. 'Enrolment', 'Evr', 'RuleSet'). Not constrained - new entity types
   can be logged without a schema change.
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'evr.Histories', N'U') IS NULL
BEGIN
    CREATE TABLE evr.Histories
    (
        HistoryId     INT IDENTITY(1,1) NOT NULL,

        -- Target
        EntityType    NVARCHAR(50)      NOT NULL,
        EntityId      INT               NOT NULL,

        -- Action
        Action        NVARCHAR(50)      NOT NULL,
        Detail        NVARCHAR(MAX)     NULL,

        -- Who / when
        PerformedBy   INT               NULL,          -- was actor_user_id (NULL = system)
        PerformedAt   DATETIME          NOT NULL CONSTRAINT DF_Histories_PerformedAt DEFAULT (GETDATE()),   -- was actor_date

        CONSTRAINT PK_Histories PRIMARY KEY (HistoryId)
    );

    CREATE INDEX IX_Histories_Entity ON evr.Histories (EntityType, EntityId, PerformedAt);   -- NEW
END
GO


/* =============================================================================
   9. SEED DATA - Rule set v1 (OPS Training EVR Policy, from 003_seed_rule_set_v1.sql)
   ============================================================================= */
IF NOT EXISTS (SELECT 1 FROM evr.RuleSets WHERE Version = 1)
BEGIN
    DECLARE @RuleSetId INT;

    INSERT INTO evr.RuleSets
        (Version, EffectiveDate, GraceMinutes, SettlementDays, ScoreWeightPercent,
         DraftOnSameLevelOccurrence, IsActive, CreatedBy, CreatedAt)
    VALUES (1, '2026-01-01', 0, 2, 40.00, 0, 1, 0, DATEADD(HOUR, 8, GETUTCDATE()));

    SET @RuleSetId = SCOPE_IDENTITY();

    INSERT INTO evr.RuleLevels
        (RuleSetId, Level, MinAbsences, MinLateCount, MinLateMinutesExclusive,
         ScorePercent, SanctionName, CertificationEffectText)
    VALUES
        (@RuleSetId, 1, 1,  1,   0, 100.00, N'Verbal Warning',
         N'Employees remain eligible for certification. Attendance expectations are reinforced and documented.'),
        (@RuleSetId, 2, 2,  4,  60,  90.00, N'Written Warning',
         N'Employees remain eligible but are placed under formal attendance monitoring.'),
        (@RuleSetId, 3, 3,  7, 120,  80.00, N'Final Written Warning',
         N'Employees are at the maximum allowable attendance threshold for certification. Any succeeding occurrence may result in non-certification.'),
        (@RuleSetId, 4, 5, 10, 180,   NULL, N'End of Probationary Employment / Non-Certification',
         N'Employee exceeds the allowable attendance threshold. Subject to formal review which may result in non-certification.');
END
GO


/* =============================================================================
   QUICK CHECK  (expect 15 tables, rule set v1 with 4 levels)
   ============================================================================= */
SELECT t.name AS TableName
FROM sys.tables t
WHERE t.schema_id = SCHEMA_ID(N'evr')
ORDER BY t.name;

SELECT rs.Version, rl.Level, rl.SanctionName
FROM evr.RuleSets rs
JOIN evr.RuleLevels rl ON rl.RuleSetId = rs.RuleSetId
ORDER BY rs.Version, rl.Level;
GO
