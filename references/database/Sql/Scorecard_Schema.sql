/* =============================================================================
   CORETRACK - SCORECARD MODULE
   -----------------------------------------------------------------------------
   Database   : [cas.coretrack]
   Schema     : scr
   Convention : PascalCase tables and columns; table names have no "Scorecard"
                prefix because the scr schema already says it (same as cch)
   Prepared   : 2026-11-05
   Basis      : core-ops-portal @ e795ed3 (scorecards, scorecard_signatures,
                EmployeeSummaryReportRepository)

   Old DB                                   scr (new DB)
   ---------------------------------------  -------------------------------
   scorecards                               scr.Scorecards
   scorecard_signatures                     scr.Signatures
   (none - read live from vw_staffings)     scr.AttendanceRecords   NEW snapshot
   (none - read live from sfr3_* tables)    scr.ScoreRecords        NEW snapshot
   (hard-coded: departmentId == 19)         scr.ScoreSources        NEW lookup
   (hard-coded: departmentId == 19)         scr.DepartmentScoreSourceMap  NEW map

   Why snapshots: today a scorecard stores no scores. Attendance and SFR3 scores
   are re-read every time the scorecard is opened, so a signed scorecard can
   change when SFR3 data is re-uploaded. The app should copy the summary report
   into AttendanceRecords / ScoreRecords on submit (and on edit, before the
   employee signs), then always read from the snapshot.

   Run order (this file, top to bottom):
     1  Schema
     2  Lookup / mapping       ScoreSources, DepartmentScoreSourceMap
     3  Transaction tables     Scorecards, Signatures
     4  Snapshot tables        AttendanceRecords, ScoreRecords
     5  Seed data              SFR3 score sources + department 19 mapping

   Re-runnable: every CREATE and seed INSERT is guarded.

   Cross-database note: EmployeeId, EvaluatorId, DepartmentId and the *By
   columns point to employee/department data outside this schema (no FK).
   ============================================================================= */

/* =============================================================================
   DESIGN NOTES - NEW TABLES: WHAT THEY ARE FOR AND WHAT THEY IMPROVE
   -----------------------------------------------------------------------------
   1) scr.AttendanceRecords + scr.ScoreRecords   (snapshots)
      Before : A scorecard stored no scores. Attendance (vw_staffings) and SFR3
               scores (sfr3_performance_metrics, sfr3_scorecard_aggregate) were
               re-read every time it was opened, so a re-upload changed scorecards
               the employee had already signed, and a regenerated PDF could
               differ from the signed one.
      Use    : On submit (and on edit, while still Pending) the app copies the
               summary report into these tables and sets Scorecards.SnapshotAt.
               Views and PDFs read only from here. Once the employee signs, the
               snapshot is never refreshed.
      Improves:
               - A signed scorecard is frozen and audit-proof.
               - Opening a scorecard no longer recomputes anything.
               - Counts come straight from the snapshot:
                   SELECT AttendanceRemarks, COUNT(*) AS Total
                   FROM scr.AttendanceRecords
                   WHERE ScorecardId = @ScorecardId
                   GROUP BY AttendanceRemarks;

   2) scr.ScoreSources   (lookup)
      Before : The two SFR3 feeds were wired in as two separate lists in the
               summary report DTO.
      Use    : Tags each ScoreRecords row with where it came from
               (SFR3_PERFORMANCE_METRIC, SFR3_SCORECARD_AGGREGATE).
      Improves: Another campaign's metrics = one new row here, stored in the
               same ScoreRecords table, no new table or column.
               Shared with pev.ScoreRecords.

   3) scr.DepartmentScoreSourceMap   ("just in case")
      Before : `if (departmentId == 19)` in EmployeeSummaryReportRepository
               decided who gets SFR3 scores.
      Use    : The app asks which sources apply to the employee's department:
                   SELECT s.ScoreSourceId, s.SourceCode
                   FROM scr.DepartmentScoreSourceMap m
                   JOIN scr.ScoreSources s ON s.ScoreSourceId = m.ScoreSourceId
                   WHERE m.DepartmentId = @DepartmentId AND s.IsActive = 1;
      Improves: Turning SFR3-style metrics on for another campaign is data, not
               a code change. Also used by Performance Evaluation (pev).

   4) scr.Scorecards.HasSfr3MetricsCard + HasSfr3AggregateCard   (frozen card flags)
      Before : Which SFR3 cards a scorecard shows was worked out on every read from the
               live DepartmentScoreSourceMap setting (and, before it, from `departmentId == 19`).
      Use    : On submit the app stores which of the two SFR3 cards applied (same rule as the
               map lookup above). Reads use the stored flags; a stored report never asks the
               setting again. Not refreshed once the employee signs, like the snapshot tables.
      Improves: Changing the setting later cannot add or remove a card on a signed scorecard
               (BR-SCR-005, design 6.5); an empty card and "not applicable" are told apart.
      If not needed yet: nothing to do. Existing databases: Manual/scr_align_1_Sfr3CardFlags.sql.

   5) scr.Signatures  UX_Signatures_ScorecardId_Role_Live   (one live signature per role)
      Before : Only a non-unique index on ScorecardId; two live rows for the same scorecard
               and role were possible.
      Use    : Filtered unique index on (ScorecardId, Role) WHERE IsDeleted = 0.
      Improves: BR-SIG-006 / design 6.4 are enforced by the database, not only by app code.
               Case follows the Role column collation (case-insensitive = 'Employee' and
               'employee' collide); the align script prints the collation.
      If not needed yet: nothing to do. Existing databases: Manual/scr_align_2_SignatureRoleUnique.sql.
               Needs QUOTED_IDENTIFIER and ANSI_NULLS ON (sqlcmd -I).

   Also new on scr.Scorecards: DepartmentId (drives the map above), SnapshotAt,
   CreatedBy and UpdatedBy (UpdateScorecardDto already sent UpdatedBy but the
   old table could not store it).
   ============================================================================= */

USE [cas.coretrack];
GO

/* =============================================================================
   1. SCHEMA
   ============================================================================= */
IF SCHEMA_ID(N'scr') IS NULL
    EXEC (N'CREATE SCHEMA scr AUTHORIZATION dbo;');
GO


/* =============================================================================
   2. LOOKUP / MAPPING
   ============================================================================= */

/* -----------------------------------------------------------------------------
   2.1 scr.ScoreSources
   Where a score line came from. Today: the two SFR3 feeds. A new campaign's
   metrics = a new row here, not a new table.
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'scr.ScoreSources', N'U') IS NULL
BEGIN
    CREATE TABLE scr.ScoreSources
    (
        ScoreSourceId   INT IDENTITY(1,1) NOT NULL,

        -- Identity
        SourceCode      NVARCHAR(100)     NOT NULL,
        SourceName      NVARCHAR(300)     NOT NULL,
        Description     NVARCHAR(MAX)     NULL,

        -- Display
        DisplayOrder    INT               NULL,
        IsActive        BIT               NOT NULL CONSTRAINT DF_ScoreSources_IsActive  DEFAULT (1),

        -- Audit
        CreatedBy       INT               NULL,
        CreatedAt       DATETIME          NOT NULL CONSTRAINT DF_ScoreSources_CreatedAt DEFAULT (GETDATE()),
        UpdatedBy       INT               NULL,
        UpdatedAt       DATETIME          NULL,

        CONSTRAINT PK_ScoreSources            PRIMARY KEY (ScoreSourceId),
        CONSTRAINT UQ_ScoreSources_SourceCode UNIQUE (SourceCode)
    );
END
GO

/* -----------------------------------------------------------------------------
   2.2 scr.DepartmentScoreSourceMap  ("just in case")
   Which departments/campaigns pull which score sources. Replaces the
   hard-coded `departmentId == 19` check in EmployeeSummaryReportRepository.
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'scr.DepartmentScoreSourceMap', N'U') IS NULL
BEGIN
    CREATE TABLE scr.DepartmentScoreSourceMap
    (
        MapId           INT IDENTITY(1,1) NOT NULL,
        DepartmentId    INT               NOT NULL,      -- no FK: department data lives outside scr
        ScoreSourceId   INT               NOT NULL,

        CONSTRAINT PK_DepartmentScoreSourceMap                   PRIMARY KEY (MapId),
        CONSTRAINT UQ_DepartmentScoreSourceMap_Department_Source UNIQUE (DepartmentId, ScoreSourceId),
        CONSTRAINT FK_DepartmentScoreSourceMap_ScoreSources
            FOREIGN KEY (ScoreSourceId) REFERENCES scr.ScoreSources (ScoreSourceId)
    );

    CREATE INDEX IX_DepartmentScoreSourceMap_ScoreSourceId ON scr.DepartmentScoreSourceMap (ScoreSourceId);
END
GO


/* =============================================================================
   3. TRANSACTION TABLES
   ============================================================================= */

/* -----------------------------------------------------------------------------
   3.1 scr.Scorecards  (header, was scorecards)
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'scr.Scorecards', N'U') IS NULL
BEGIN
    CREATE TABLE scr.Scorecards
    (
        ScorecardId          INT IDENTITY(1,1) NOT NULL,

        -- Evaluated employee (position/department snapshotted at submit)
        EmployeeId           INT               NOT NULL,
        EmployeePosition     NVARCHAR(300)     NULL,
        DepartmentId         INT               NULL,     -- NEW: drives DepartmentScoreSourceMap
        DepartmentName       NVARCHAR(300)     NULL,     -- was employee_department

        -- Evaluator (supervisor)
        EvaluatorId          INT               NOT NULL,

        -- Evaluation period
        PeriodStartDate      DATE              NOT NULL,
        PeriodEndDate        DATE              NOT NULL,
        EvaluationDate       DATE              NOT NULL,

        -- Comments
        SupervisorComments   NVARCHAR(MAX)     NULL,
        AgentComments        NVARCHAR(MAX)     NULL,

        -- Workflow
        Status               NVARCHAR(50)      NOT NULL CONSTRAINT DF_Scorecards_Status DEFAULT (N'Pending'),
        SnapshotAt           DATETIME          NULL,     -- NEW: when scores/attendance were last frozen
        HasSfr3MetricsCard   BIT               NOT NULL,   -- NEW: SFR3 Performance Metrics card applies; frozen at submit (note 4), no default: the app sets it
        HasSfr3AggregateCard BIT               NOT NULL,   -- NEW: SFR3 Scorecard Aggregate card applies; frozen at submit (note 4)

        -- Audit (IsDeleted replaces is_active, same as cch.Sessions)
        IsDeleted            BIT               NOT NULL CONSTRAINT DF_Scorecards_IsDeleted DEFAULT (0),
        CreatedBy            INT               NOT NULL,
        CreatedAt            DATETIME          NOT NULL CONSTRAINT DF_Scorecards_CreatedAt DEFAULT (GETDATE()),
        UpdatedBy            INT               NULL,     -- NEW: UpdateScorecardDto already sends it
        UpdatedAt            DATETIME          NULL,

        CONSTRAINT PK_Scorecards PRIMARY KEY (ScorecardId),
        CONSTRAINT CK_Scorecards_Status CHECK (Status IN (N'Pending', N'Completed')),
        CONSTRAINT CK_Scorecards_Period CHECK (PeriodEndDate >= PeriodStartDate)
    );

    CREATE INDEX IX_Scorecards_EmployeeId   ON scr.Scorecards (EmployeeId);
    CREATE INDEX IX_Scorecards_EvaluatorId  ON scr.Scorecards (EvaluatorId);
    CREATE INDEX IX_Scorecards_DepartmentId ON scr.Scorecards (DepartmentId);
END
GO

/* -----------------------------------------------------------------------------
   3.2 scr.Signatures  (was scorecard_signatures)
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'scr.Signatures', N'U') IS NULL
BEGIN
    CREATE TABLE scr.Signatures
    (
        ScorecardSignatureId  INT IDENTITY(1,1) NOT NULL,
        ScorecardId           INT               NOT NULL,

        -- Signer
        Role                  NVARCHAR(100)     NOT NULL,  -- 'supervisor', 'employee'
        SignedByEmployeeId    INT               NOT NULL,
        Signature             NVARCHAR(MAX)     NOT NULL,
        SignedAt              DATETIME          NOT NULL CONSTRAINT DF_Signatures_SignedAt  DEFAULT (GETDATE()),

        -- Audit
        IsDeleted             BIT               NOT NULL CONSTRAINT DF_Signatures_IsDeleted DEFAULT (0),

        CONSTRAINT PK_Signatures PRIMARY KEY (ScorecardSignatureId),
        CONSTRAINT FK_Signatures_Scorecards
            FOREIGN KEY (ScorecardId) REFERENCES scr.Scorecards (ScorecardId)
    );

    CREATE INDEX IX_Signatures_ScorecardId ON scr.Signatures (ScorecardId);

    -- One live signature per role per scorecard (BR-SIG-006). Serves the "already signed
    -- for this role?" check on sign. Needs QUOTED_IDENTIFIER / ANSI_NULLS ON (sqlcmd -I).
    CREATE UNIQUE INDEX UX_Signatures_ScorecardId_Role_Live
        ON scr.Signatures (ScorecardId, Role) WHERE IsDeleted = 0;
END
GO


/* =============================================================================
   4. SNAPSHOT TABLES
   ============================================================================= */

/* -----------------------------------------------------------------------------
   4.1 scr.AttendanceRecords
   Frozen copy of the ABSENT / LATE / UNDERTIME rows from vw_staffings for the
   scorecard period (same filter as EmployeeSummaryReportRepository, incl. the
   1-minute LATE grace period). Absence/Late counts = COUNT by AttendanceRemarks.
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'scr.AttendanceRecords', N'U') IS NULL
BEGIN
    CREATE TABLE scr.AttendanceRecords
    (
        AttendanceRecordId  INT IDENTITY(1,1) NOT NULL,
        ScorecardId         INT               NOT NULL,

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
        CONSTRAINT FK_AttendanceRecords_Scorecards
            FOREIGN KEY (ScorecardId) REFERENCES scr.Scorecards (ScorecardId),
        CONSTRAINT CK_AttendanceRecords_AttendanceRemarks
            CHECK (AttendanceRemarks IN (N'ABSENT', N'LATE', N'UNDERTIME'))
    );

    CREATE INDEX IX_AttendanceRecords_ScorecardId ON scr.AttendanceRecords (ScorecardId, ShiftDate);
END
GO

/* -----------------------------------------------------------------------------
   4.2 scr.ScoreRecords
   Frozen copy of the performance scores for the scorecard period. One table for
   every source (SFR3 weekly metrics, SFR3 monthly aggregates, future campaigns),
   told apart by ScoreSourceId.

     Source                        PeriodStartDate   Cadence             Color  Notes
     ----------------------------  ----------------  ------------------  -----  -----
     sfr3_performance_metrics      start_of_period   cadence             -      notes
     sfr3_scorecard_aggregate      month             scorecard_cadence   color  -
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'scr.ScoreRecords', N'U') IS NULL
BEGIN
    CREATE TABLE scr.ScoreRecords
    (
        ScoreRecordId     INT IDENTITY(1,1) NOT NULL,
        ScorecardId       INT               NOT NULL,

        -- Source
        ScoreSourceId     INT               NOT NULL,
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
        CONSTRAINT FK_ScoreRecords_Scorecards
            FOREIGN KEY (ScorecardId)   REFERENCES scr.Scorecards   (ScorecardId),
        CONSTRAINT FK_ScoreRecords_ScoreSources
            FOREIGN KEY (ScoreSourceId) REFERENCES scr.ScoreSources (ScoreSourceId)
    );

    CREATE INDEX IX_ScoreRecords_ScorecardId   ON scr.ScoreRecords (ScorecardId, ScoreSourceId, PeriodStartDate);
    CREATE INDEX IX_ScoreRecords_ScoreSourceId ON scr.ScoreRecords (ScoreSourceId);
END
GO


/* =============================================================================
   5. SEED DATA
   ============================================================================= */

-- 5.1 Score sources (the two SFR3 feeds used today)
INSERT INTO scr.ScoreSources (SourceCode, SourceName, Description, DisplayOrder)
SELECT v.SourceCode, v.SourceName, v.Description, v.DisplayOrder
FROM (VALUES
    (N'SFR3_PERFORMANCE_METRIC',  N'SFR3 Performance Metrics', N'From sfr3_performance_metrics (per start_of_period)', 1),
    (N'SFR3_SCORECARD_AGGREGATE', N'SFR3 Scorecard Aggregate', N'From sfr3_scorecard_aggregate (per month)',           2)
) AS v (SourceCode, SourceName, Description, DisplayOrder)
WHERE NOT EXISTS (SELECT 1 FROM scr.ScoreSources s WHERE s.SourceCode = v.SourceCode);
GO

-- 5.2 Department 19 (SFR3 / American Ave) uses both SFR3 sources.
--     Confirm 19 is still the right DepartmentId in the new environment.
INSERT INTO scr.DepartmentScoreSourceMap (DepartmentId, ScoreSourceId)
SELECT 19, s.ScoreSourceId
FROM scr.ScoreSources s
WHERE s.SourceCode IN (N'SFR3_PERFORMANCE_METRIC', N'SFR3_SCORECARD_AGGREGATE')
  AND NOT EXISTS (SELECT 1 FROM scr.DepartmentScoreSourceMap m
                  WHERE m.DepartmentId = 19 AND m.ScoreSourceId = s.ScoreSourceId);
GO


/* =============================================================================
   QUICK CHECK  (expect 2 sources, 2 map rows)
   ============================================================================= */
SELECT
    (SELECT COUNT(*) FROM scr.ScoreSources)             AS ScoreSources,
    (SELECT COUNT(*) FROM scr.DepartmentScoreSourceMap) AS DepartmentScoreSourceMaps;
GO
