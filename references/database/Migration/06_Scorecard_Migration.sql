/* =============================================================================
   CORETRACK - DATA MIGRATION 06: SCORECARD (scr)
   -----------------------------------------------------------------------------
   Target     : [cas.coretrack].scr   (structure: Database/Sql/Scorecard_Schema.sql)
   Source     : old.<table> synonyms -> [cas.ops_portal].dbo on the old server
                (run 00_Migration_Setup.sql first)
   Needs      : Sql/Scorecard_Schema.sql run on cas.coretrack (tables + the two
                seeded SFR3 score sources). The script stops otherwise.
   Prepared   : 2026-11-18

   Decisions (Ralph): old IDs kept (IDENTITY_INSERT); target tables empty before
   this runs; values copied as they are; one module at a time.
   2026-11-18: snapshots are FILLED with exactly what the old portal shows for
   each scorecard today - attendance from vw_staffings and EVERY SFR3 row it
   lists (duplicate uploads included).

   Old (cas.ops_portal.dbo)            ->  New (cas.coretrack.scr)
   ----------------------------------      ------------------------------------------
   scorecards (scorecard_id)           ->  Scorecards (ScorecardId = old id)
       employee_department             ->  DepartmentName (as is)
       vw_operation_employees (current)->  DepartmentId (highest DepartmentId of the employee; NULL
                                            when the employee is not in the view - reported)
       (department 19 rule)            ->  HasSfr3MetricsCard / HasSfr3AggregateCard = 1 when the
                                            employee's current department is 19, or when the
                                            scorecard got score rows of that source (5.5)
       is_active                      ->  IsDeleted = NOT is_active
       (no created_by)                 ->  CreatedBy = evaluator_id (the evaluator
                                            creates the scorecard; old edit rights
                                            were checked against evaluator_id)
       status                          ->  Status as the old screens showed it:
                                            Completed when an employee signature
                                            exists, else Pending (differences with
                                            the stored status are listed)
                                        +  SnapshotAt = migration time
   scorecard_signatures                ->  Signatures (old ids; role copied as is)
   vw_staffings (read live before)     ->  AttendanceRecords (snapshot, new ids)
   sfr3_performance_metrics /
   sfr3_scorecard_aggregate (live)     ->  ScoreRecords (snapshot, new ids;
                                            SourceRecordId = the SFR3 row's old id)

   Snapshot rules = the old EmployeeSummaryReportRepository, unchanged:
     Attendance : employee's vw_staffings rows with Tag ABSENT / LATE / UNDERTIME,
                  ShiftDate between period start and end (both included); LATE
                  rows under 1 minute are left out (grace period).
     SFR3       : only when the employee's CURRENT department in
                  vw_operation_employees is 19 (as the old code checked it);
                  metrics with start_of_period >= period start AND < period end
                  (end day NOT included, as before); aggregates with month
                  between period start and end (both included).

   2026-11-27: runs against the CURRENT schema: DepartmentId is filled (the current department, same
   source as Manual/scr_align_1 and scr_align_3), the two SFR3 card flags are filled (NOT NULL, no
   default), and duplicate live (scorecard, role) signatures stop the script (unique index
   UX_Signatures_ScorecardId_Role_Live, Manual/scr_align_2). Databases already migrated before this
   change are fixed by scr_align_1 / scr_align_2 / scr_align_3 - do not re-run this file on them.

   Steps: 1 pre-flight  2 stage  3 transform  4 data checks  5 load  6 report
   Run the whole file in ONE query window/session. If it stops at step 1 or 4,
   nothing was written - fix the cause and run the whole file again.
   ============================================================================= */

USE [cas.coretrack];
GO

SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO


/* =============================================================================
   1. PRE-FLIGHT
   ============================================================================= */
IF OBJECT_ID(N'old.scorecards', N'SN') IS NULL
BEGIN
    RAISERROR (N'Synonyms in schema [old] not found. Run 00_Migration_Setup.sql first.', 16, 1);
    SET NOEXEC ON;
END
GO

IF OBJECT_ID(N'scr.Scorecards', N'U') IS NULL OR OBJECT_ID(N'scr.ScoreSources', N'U') IS NULL
   OR (SELECT COUNT(*) FROM scr.ScoreSources
       WHERE SourceCode IN (N'SFR3_PERFORMANCE_METRIC', N'SFR3_SCORECARD_AGGREGATE')) <> 2
BEGIN
    RAISERROR (N'The scr tables or the two seeded SFR3 score sources are missing. Run Database/Sql/Scorecard_Schema.sql first.', 16, 1);
    SET NOEXEC ON;
END
GO

DECLARE @NotEmpty NVARCHAR(MAX) = N'';
SELECT @NotEmpty += t.TableName + N' (' + CAST(t.RowCnt AS NVARCHAR(20)) + N' rows)  '
FROM (VALUES
        (N'scr.Scorecards',        (SELECT COUNT(*) FROM scr.Scorecards)),
        (N'scr.Signatures',        (SELECT COUNT(*) FROM scr.Signatures)),
        (N'scr.AttendanceRecords', (SELECT COUNT(*) FROM scr.AttendanceRecords)),
        (N'scr.ScoreRecords',      (SELECT COUNT(*) FROM scr.ScoreRecords))
     ) AS t (TableName, RowCnt)
WHERE t.RowCnt > 0;

IF @NotEmpty <> N''
BEGIN
    RAISERROR (N'These scr tables already have data: %s. The migration expects them empty (see the RESET block at the end).', 16, 1, @NotEmpty);
    SET NOEXEC ON;
END
GO


/* =============================================================================
   2. STAGE THE OLD ROWS  (linked-server reads, no transaction)
   ============================================================================= */
DROP TABLE IF EXISTS #OldScorecards, #OldSignatures, #OldEmployees, #OldStaffings, #OldMetrics, #OldAggregates;

SELECT scorecard_id, employee_id, evaluator_id, period_start_date, period_end_date, evaluation_date,
       supervisor_comments, agent_comments, status, employee_position, employee_department,
       is_active, created_at, updated_at
INTO   #OldScorecards FROM old.scorecards;

SELECT scorecard_signature_id, scorecard_id, role, signed_by_employee_id, signature, signed_at, is_deleted
INTO   #OldSignatures FROM old.scorecard_signatures;

-- Current department of each evaluated employee (the old code checked DepartmentId == 19 here)
SELECT EmployeeId, DepartmentId
INTO   #OldEmployees FROM old.vw_operation_employees;

-- Attendance rows in the overall date range of all scorecards (filtered per scorecard in step 3)
DECLARE @MinDate DATETIME = (SELECT CAST(MIN(CAST(period_start_date AS DATE)) AS DATETIME) FROM #OldScorecards);
DECLARE @MaxDate DATETIME = (SELECT DATEADD(DAY, 1, CAST(MAX(CAST(period_end_date AS DATE)) AS DATETIME)) FROM #OldScorecards);

SELECT EmployeeId, ShiftDate, ShiftStart, ShiftEnd, ClockIn, ClockOut, Tag, Late, Undertime
INTO   #OldStaffings
FROM   old.vw_staffings
WHERE  Tag IN (N'ABSENT', N'LATE', N'UNDERTIME')
  AND  ShiftDate >= @MinDate AND ShiftDate < @MaxDate;

SELECT [Id], employee_id, start_of_period, cadence, performance_score, notes
INTO   #OldMetrics FROM old.sfr3_performance_metrics WHERE start_of_period IS NOT NULL;

SELECT [Id], employee_id, [month], scorecard_cadence, performance_score, color
INTO   #OldAggregates FROM old.sfr3_scorecard_aggregate WHERE [month] IS NOT NULL;

PRINT N'Old rows staged.';
SELECT N'scorecards' AS OldTable, COUNT(*) AS RowsRead FROM #OldScorecards
UNION ALL SELECT N'scorecard_signatures',            COUNT(*) FROM #OldSignatures
UNION ALL SELECT N'vw_staffings (in date range)',    COUNT(*) FROM #OldStaffings
UNION ALL SELECT N'sfr3_performance_metrics',        COUNT(*) FROM #OldMetrics
UNION ALL SELECT N'sfr3_scorecard_aggregate',        COUNT(*) FROM #OldAggregates;
GO


/* =============================================================================
   3. TRANSFORM
   ============================================================================= */
DROP TABLE IF EXISTS #Scorecards, #Attendance, #Scores;

-- 3.1 Header
SELECT  sc.*,
        PeriodStart  = CAST(sc.period_start_date AS DATE),
        PeriodEnd    = CAST(sc.period_end_date   AS DATE),
        NewStatus    = CASE WHEN EXISTS (SELECT 1 FROM #OldSignatures g
                                         WHERE g.scorecard_id = sc.scorecard_id AND g.role = N'employee')
                            THEN N'Completed' ELSE N'Pending' END,
        CurrentDepartmentId = e.DepartmentId,
        DepartmentRows      = e.DepartmentRows
INTO    #Scorecards
FROM    #OldScorecards sc
LEFT JOIN (SELECT EmployeeId, MAX(DepartmentId) AS DepartmentId, COUNT(DISTINCT DepartmentId) AS DepartmentRows
           FROM #OldEmployees GROUP BY EmployeeId) e     -- one row per employee (the view should already be)
       ON e.EmployeeId = sc.employee_id;

-- 3.2 Attendance snapshot (same filter as EmployeeSummaryReportRepository, incl. the 1-minute LATE grace)
SELECT  sc.scorecard_id,
        ShiftDate         = CAST(st.ShiftDate AS DATE),
        st.ShiftStart, st.ShiftEnd, st.ClockIn, st.ClockOut,
        AttendanceRemarks = st.Tag,
        Late              = CAST(st.Late AS TIME(0)),
        Undertime         = CAST(st.Undertime AS TIME(0))
INTO    #Attendance
FROM    #Scorecards sc
JOIN    #OldStaffings st
  ON    st.EmployeeId = sc.employee_id
 AND    CAST(st.ShiftDate AS DATE) BETWEEN sc.PeriodStart AND sc.PeriodEnd
WHERE   st.Tag <> N'LATE' OR st.Late IS NULL OR st.Late >= CAST('00:01:00' AS TIME);

-- 3.3 SFR3 snapshot (department 19 only; every copy, as the old portal listed them)
DECLARE @MetricSource INT = (SELECT ScoreSourceId FROM scr.ScoreSources WHERE SourceCode = N'SFR3_PERFORMANCE_METRIC');
DECLARE @AggSource    INT = (SELECT ScoreSourceId FROM scr.ScoreSources WHERE SourceCode = N'SFR3_SCORECARD_AGGREGATE');

SELECT  sc.scorecard_id, ScoreSourceId = @MetricSource, SourceRecordId = m.[Id],
        PeriodStartDate = CAST(m.start_of_period AS DATE), Cadence = m.cadence,
        PerformanceScore = m.performance_score, Color = CAST(NULL AS NVARCHAR(500)), Notes = CAST(m.notes AS NVARCHAR(MAX))
INTO    #Scores
FROM    #Scorecards sc
JOIN    #OldMetrics m
  ON    m.employee_id = sc.employee_id
 AND    CAST(m.start_of_period AS DATE) >= sc.PeriodStart
 AND    CAST(m.start_of_period AS DATE) <  sc.PeriodEnd          -- end day not included (old rule)
WHERE   sc.CurrentDepartmentId = 19
UNION ALL
SELECT  sc.scorecard_id, @AggSource, a.[Id],
        CAST(a.[month] AS DATE), a.scorecard_cadence,
        a.performance_score, a.color, NULL
FROM    #Scorecards sc
JOIN    #OldAggregates a
  ON    a.employee_id = sc.employee_id
 AND    CAST(a.[month] AS DATE) BETWEEN sc.PeriodStart AND sc.PeriodEnd
WHERE   sc.CurrentDepartmentId = 19;
GO


/* =============================================================================
   4. DATA CHECKS  (stop before loading)
   ============================================================================= */
DROP TABLE IF EXISTS #Issues;
CREATE TABLE #Issues (Issue NVARCHAR(200), Detail NVARCHAR(400));

INSERT INTO #Issues SELECT N'scorecards: employee_id or evaluator_id missing', CONCAT(N'scorecard_id ', scorecard_id)
FROM #Scorecards WHERE employee_id IS NULL OR evaluator_id IS NULL;
INSERT INTO #Issues SELECT N'scorecards: period end before period start', CONCAT(N'scorecard_id ', scorecard_id, N': ', PeriodStart, N' - ', PeriodEnd)
FROM #Scorecards WHERE PeriodEnd < PeriodStart;
INSERT INTO #Issues SELECT N'scorecards: period or evaluation date missing', CONCAT(N'scorecard_id ', scorecard_id)
FROM #Scorecards WHERE PeriodStart IS NULL OR PeriodEnd IS NULL OR evaluation_date IS NULL;
INSERT INTO #Issues SELECT N'scorecards: position or department longer than 300 characters', CONCAT(N'scorecard_id ', scorecard_id)
FROM #Scorecards WHERE LEN(employee_position) > 300 OR LEN(employee_department) > 300;

INSERT INTO #Issues SELECT N'scorecard_signatures: scorecard missing / unknown', CONCAT(N'id ', g.scorecard_signature_id, N', scorecard_id ', g.scorecard_id)
FROM #OldSignatures g WHERE NOT EXISTS (SELECT 1 FROM #Scorecards s WHERE s.scorecard_id = g.scorecard_id);
INSERT INTO #Issues SELECT N'scorecard_signatures: role, signer or signature missing', CONCAT(N'id ', scorecard_signature_id)
FROM #OldSignatures WHERE NULLIF(LTRIM(RTRIM(role)), N'') IS NULL OR signed_by_employee_id IS NULL OR signature IS NULL;
INSERT INTO #Issues SELECT N'scorecard_signatures: signed_at missing (a signing time is not invented)', CONCAT(N'id ', scorecard_signature_id)
FROM #OldSignatures WHERE signed_at IS NULL;
-- scr.Signatures has a filtered unique index on (ScorecardId, Role) WHERE IsDeleted = 0; roles compared
-- case-insensitively ('employee' and 'Employee' collide), like Manual/scr_align_2. Only live rows count
-- (is_deleted = 1 rows are not in the index). Resolve by hand in the old data (or agree a narrow skip
-- rule with Ralph); nothing is deleted here.
INSERT INTO #Issues SELECT N'scorecard_signatures: same role signed twice on a scorecard',
       CONCAT(N'scorecard_id ', scorecard_id, N', role ', MIN(role), N' (ids ', STRING_AGG(CAST(scorecard_signature_id AS NVARCHAR(20)), N', '), N')')
FROM #OldSignatures
WHERE role IS NOT NULL AND ISNULL(is_deleted, 0) = 0
GROUP BY scorecard_id, role COLLATE Latin1_General_CI_AS
HAVING COUNT(*) > 1;

INSERT INTO #Issues SELECT N'snapshot: SFR3 cadence > 100 or color > 50 characters', CONCAT(N'scorecard_id ', scorecard_id, N', SFR3 id ', SourceRecordId)
FROM #Scores WHERE LEN(Cadence) > 100 OR LEN(Color) > 50;

IF EXISTS (SELECT 1 FROM #Issues)
BEGIN
    SELECT * FROM #Issues ORDER BY Issue, Detail;
    RAISERROR (N'Data checks failed - nothing was written. See the list above.', 16, 1);
    SET NOEXEC ON;
END
GO


/* =============================================================================
   5. LOAD  (one transaction; old ids kept; parents before children)
   ============================================================================= */
SET XACT_ABORT ON;
BEGIN TRY
    BEGIN TRAN;

    DECLARE @Now DATETIME = CAST(SYSDATETIMEOFFSET() AT TIME ZONE N'Singapore Standard Time' AS DATETIME);

    SET IDENTITY_INSERT scr.Scorecards ON;
    INSERT INTO scr.Scorecards (ScorecardId, EmployeeId, EmployeePosition, DepartmentId, DepartmentName, EvaluatorId,
                                PeriodStartDate, PeriodEndDate, EvaluationDate, SupervisorComments, AgentComments,
                                Status, SnapshotAt, IsDeleted, CreatedBy, CreatedAt, UpdatedBy, UpdatedAt,
                                HasSfr3MetricsCard, HasSfr3AggregateCard)
    SELECT scorecard_id, employee_id, employee_position, CurrentDepartmentId, employee_department, evaluator_id,
           PeriodStart, PeriodEnd, CAST(evaluation_date AS DATE), supervisor_comments, agent_comments,
           NewStatus, @Now, CASE WHEN is_active = 0 THEN 1 ELSE 0 END, evaluator_id, ISNULL(created_at, @Now), NULL, updated_at,
           CASE WHEN CurrentDepartmentId = 19 THEN 1 ELSE 0 END,      -- department-19 rule; 5.5 adds the score-row rule
           CASE WHEN CurrentDepartmentId = 19 THEN 1 ELSE 0 END
    FROM #Scorecards;
    SET IDENTITY_INSERT scr.Scorecards OFF;

    SET IDENTITY_INSERT scr.Signatures ON;
    INSERT INTO scr.Signatures (ScorecardSignatureId, ScorecardId, Role, SignedByEmployeeId, Signature, SignedAt, IsDeleted)
    SELECT scorecard_signature_id, scorecard_id, role, signed_by_employee_id, signature, signed_at, ISNULL(is_deleted, 0)
    FROM #OldSignatures;
    SET IDENTITY_INSERT scr.Signatures OFF;

    INSERT INTO scr.AttendanceRecords (ScorecardId, ShiftDate, ShiftStart, ShiftEnd, ClockIn, ClockOut,
                                       AttendanceRemarks, Late, Undertime, CreatedAt)
    SELECT scorecard_id, ShiftDate, ShiftStart, ShiftEnd, ClockIn, ClockOut, AttendanceRemarks, Late, Undertime, @Now
    FROM #Attendance
    ORDER BY scorecard_id, ShiftDate;

    INSERT INTO scr.ScoreRecords (ScorecardId, ScoreSourceId, SourceRecordId, PeriodStartDate, Cadence,
                                  PerformanceScore, Color, Notes, CreatedAt)
    SELECT scorecard_id, ScoreSourceId, SourceRecordId, PeriodStartDate, Cadence, PerformanceScore, Color, Notes, @Now
    FROM #Scores
    ORDER BY scorecard_id, ScoreSourceId, PeriodStartDate, SourceRecordId;

    -- 5.5 Card flags: a scorecard that has score rows of a source was shown that card (same rule as
    --     Manual/scr_align_1 step 2). The department-19 rule was applied in the Scorecards insert.
    UPDATE s
    SET    s.HasSfr3MetricsCard = 1
    FROM   scr.Scorecards s
    WHERE  s.HasSfr3MetricsCard = 0
      AND  EXISTS (SELECT 1 FROM scr.ScoreRecords r
                   JOIN scr.ScoreSources x ON x.ScoreSourceId = r.ScoreSourceId
                   WHERE r.ScorecardId = s.ScorecardId AND x.SourceCode = N'SFR3_PERFORMANCE_METRIC');

    UPDATE s
    SET    s.HasSfr3AggregateCard = 1
    FROM   scr.Scorecards s
    WHERE  s.HasSfr3AggregateCard = 0
      AND  EXISTS (SELECT 1 FROM scr.ScoreRecords r
                   JOIN scr.ScoreSources x ON x.ScoreSourceId = r.ScoreSourceId
                   WHERE r.ScorecardId = s.ScorecardId AND x.SourceCode = N'SFR3_SCORECARD_AGGREGATE');

    COMMIT;
    PRINT N'Scorecard data loaded (snapshots taken now from the old data).';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK;
    SET NOEXEC ON;   -- nothing was written; skip the report
    THROW;
END CATCH;
GO


/* =============================================================================
   6. REPORT
   ============================================================================= */
SELECT N'scorecards -> Scorecards' AS Mapping, (SELECT COUNT(*) FROM #Scorecards) AS OldRows, (SELECT COUNT(*) FROM scr.Scorecards) AS NewRows
UNION ALL SELECT N'scorecard_signatures -> Signatures',            (SELECT COUNT(*) FROM #OldSignatures), (SELECT COUNT(*) FROM scr.Signatures)
UNION ALL SELECT N'attendance snapshot -> AttendanceRecords',      (SELECT COUNT(*) FROM #Attendance),    (SELECT COUNT(*) FROM scr.AttendanceRecords)
UNION ALL SELECT N'SFR3 snapshot -> ScoreRecords',                 (SELECT COUNT(*) FROM #Scores),        (SELECT COUNT(*) FROM scr.ScoreRecords);

SELECT Status, IsDeleted, COUNT(*) AS Scorecards FROM scr.Scorecards GROUP BY Status, IsDeleted ORDER BY Status, IsDeleted;

-- Warnings (loaded, but worth a look)
SELECT N'Stored status differs from what the old screens showed (signatures) - the screen value was used' AS Warning,
       CONCAT(N'scorecard_id ', scorecard_id, N': stored ''', ISNULL(status, N'NULL'), N''', shown ''', NewStatus, N'''') AS Detail
FROM #Scorecards WHERE ISNULL(UPPER(LTRIM(RTRIM(status))), N'') <> UPPER(NewStatus)
UNION ALL
SELECT N'Employee not found in vw_operation_employees - DepartmentId left NULL (an edit would drop the SFR3 cards) and no SFR3 snapshot (same as the old portal)', CONCAT(N'scorecard_id ', scorecard_id, N', employee ', employee_id)
FROM #Scorecards WHERE CurrentDepartmentId IS NULL
UNION ALL
SELECT N'Employee has more than one department in vw_operation_employees - the highest DepartmentId was used for DepartmentId and the SFR3 rule', CONCAT(N'scorecard_id ', scorecard_id, N', employee ', employee_id)
FROM #Scorecards WHERE DepartmentRows > 1
UNION ALL
SELECT N'Created date was missing - migration time used', CONCAT(COUNT(*), N' scorecard(s)')
FROM #Scorecards WHERE created_at IS NULL HAVING COUNT(*) > 0
UNION ALL
SELECT N'Snapshots reflect the old data as of this migration (the old portal read them live)', CONCAT(COUNT(*), N' scorecard(s), SnapshotAt set')
FROM scr.Scorecards
UNION ALL
SELECT N'Signature roles found (copied as they are)', STRING_AGG(CONCAT(r.role, N' x', r.Cnt), N', ')
FROM (SELECT role, COUNT(*) AS Cnt FROM #OldSignatures GROUP BY role) r;
GO

SET NOEXEC OFF;   -- always last
GO


/* =============================================================================
   RESET  (commented out) - empties the migrated scr tables to run again.
   Keeps the seeded ScoreSources / DepartmentScoreSourceMap. Before go-live only.
   ============================================================================= */
/*
BEGIN TRAN;
    DELETE FROM scr.ScoreRecords;
    DELETE FROM scr.AttendanceRecords;
    DELETE FROM scr.Signatures;
    DELETE FROM scr.Scorecards;
COMMIT;
DBCC CHECKIDENT (N'scr.ScoreRecords', RESEED, 0);
DBCC CHECKIDENT (N'scr.AttendanceRecords', RESEED, 0);
GO
*/
