/* =============================================================================
   CORETRACK - DATA MIGRATION 07: PERFORMANCE EVALUATION (pev)
   -----------------------------------------------------------------------------
   Target     : [cas.coretrack].pev   (structure: Database/Sql/Performance_Evaluation_Schema.sql)
   Source     : old.<table> synonyms -> [cas.ops_portal].dbo on the old server
                (run 00_Migration_Setup.sql first)
   Needs      : Sql/Scorecard_Schema.sql and Sql/Performance_Evaluation_Schema.sql
                run on cas.coretrack (pev tables + the SFR3 score sources in scr).
                The script stops otherwise.
   Prepared   : 2026-11-18

   Decisions (Ralph): old IDs kept (IDENTITY_INSERT); target tables empty before
   this runs; values copied as they are; one module at a time.
   2026-11-18: snapshots are FILLED with exactly what the old portal shows for
   each evaluation today - attendance from vw_staffings and EVERY SFR3 row it
   lists (duplicate uploads included). Same rules as 06_Scorecard_Migration.sql.

   Old (cas.ops_portal.dbo)                ->  New (cas.coretrack.pev)
   --------------------------------------      ------------------------------------------
   performance_evaluation_templates        ->  Templates   (name -> TemplateName, IsActive = 1)
   performance_evaluation_sections         ->  Sections    (DisplayOrder = old section_id order
                                                            within the template; the old table had none)
   performance_evaluation_criteria         ->  Criteria    (scorecard_section_id -> SectionId)
   performance_evaluation_rating_scales    ->  RatingScales (TemplateId NULL = all templates;
                                                            DisplayOrder = by MinScoreInclusive)
   (hard-coded TemplateId == 1)            ->  DepartmentTemplateMap stays EMPTY (= default template)
   performance_evaluations                 ->  Evaluations (EvaluationId = old id)
       employee_department                 ->  DepartmentName (as is)
       vw_operation_employees (current)    ->  DepartmentId (highest DepartmentId of the employee; NULL
                                                when the employee is not in the view - reported)
       (department 19 rule)                ->  HasSfr3MetricsCard / HasSfr3AggregateCard = 1 when the
                                                employee's current department is 19, or when the
                                                evaluation got score rows of that source (5.3)
       (no status column)                  ->  Status as the old screens showed it: Completed
                                                when an employee signature exists, else Pending
       (no rating stored)                  ->  RatingId / RatingLabel = the band the old screens
                                                showed: highest band whose minimum the
                                                OverallScore reaches
       (no created_by / created_at)        ->  CreatedBy = evaluator_id; CreatedAt = migration time
                                            +  SnapshotAt = migration time
   performance_evaluation_response         ->  Responses (old ids; template_criterion_id -> CriterionId;
                                                + SectionId / SectionPercentage from the template)
   performance_evaluation_signature        ->  Signatures (old ids; role copied as is)
   vw_staffings / sfr3_* (read live before)->  AttendanceRecords / ScoreRecords (snapshots, new ids)

   2026-11-27: runs against the CURRENT schema: DepartmentId is filled (the current department, same
   source as Manual/pev_align_1 and pev_align_3), the two SFR3 card flags are filled (NOT NULL, no
   default), and duplicate (evaluation, role) signatures stop the script (unique index
   UX_Signatures_EvaluationId_Role, Manual/pev_align_2). Databases already migrated before this
   change are fixed by pev_align_1 / pev_align_2 / pev_align_3 - do not re-run this file on them.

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
IF OBJECT_ID(N'old.performance_evaluations', N'SN') IS NULL
BEGIN
    RAISERROR (N'Synonyms in schema [old] not found. Run 00_Migration_Setup.sql first.', 16, 1);
    SET NOEXEC ON;
END
GO

IF OBJECT_ID(N'pev.Evaluations', N'U') IS NULL OR OBJECT_ID(N'scr.ScoreSources', N'U') IS NULL
   OR (SELECT COUNT(*) FROM scr.ScoreSources
       WHERE SourceCode IN (N'SFR3_PERFORMANCE_METRIC', N'SFR3_SCORECARD_AGGREGATE')) <> 2
BEGIN
    RAISERROR (N'The pev tables or the SFR3 score sources (scr) are missing. Run Database/Sql/Scorecard_Schema.sql, then Performance_Evaluation_Schema.sql.', 16, 1);
    SET NOEXEC ON;
END
GO

DECLARE @NotEmpty NVARCHAR(MAX) = N'';
SELECT @NotEmpty += t.TableName + N' (' + CAST(t.RowCnt AS NVARCHAR(20)) + N' rows)  '
FROM (VALUES
        (N'pev.Templates',             (SELECT COUNT(*) FROM pev.Templates)),
        (N'pev.Sections',              (SELECT COUNT(*) FROM pev.Sections)),
        (N'pev.Criteria',              (SELECT COUNT(*) FROM pev.Criteria)),
        (N'pev.RatingScales',          (SELECT COUNT(*) FROM pev.RatingScales)),
        (N'pev.DepartmentTemplateMap', (SELECT COUNT(*) FROM pev.DepartmentTemplateMap)),
        (N'pev.Evaluations',           (SELECT COUNT(*) FROM pev.Evaluations)),
        (N'pev.Signatures',            (SELECT COUNT(*) FROM pev.Signatures)),
        (N'pev.Responses',             (SELECT COUNT(*) FROM pev.Responses)),
        (N'pev.AttendanceRecords',     (SELECT COUNT(*) FROM pev.AttendanceRecords)),
        (N'pev.ScoreRecords',          (SELECT COUNT(*) FROM pev.ScoreRecords))
     ) AS t (TableName, RowCnt)
WHERE t.RowCnt > 0;

IF @NotEmpty <> N''
BEGIN
    RAISERROR (N'These pev tables already have data: %s. The migration expects them empty (see the RESET block at the end).', 16, 1, @NotEmpty);
    SET NOEXEC ON;
END
GO


/* =============================================================================
   2. STAGE THE OLD ROWS  (linked-server reads, no transaction)
   ============================================================================= */
DROP TABLE IF EXISTS #OldTemplates, #OldSections, #OldCriteria, #OldRatings, #OldEvaluations, #OldResponses,
                     #OldSignatures, #OldEmployees, #OldStaffings, #OldMetrics, #OldAggregates;

SELECT template_id, name, description
INTO   #OldTemplates FROM old.performance_evaluation_templates;

SELECT section_id, template_id, title, description, percentage
INTO   #OldSections FROM old.performance_evaluation_sections;

SELECT criterion_id, scorecard_section_id, name, description, display_order
INTO   #OldCriteria FROM old.performance_evaluation_criteria;

SELECT rating_id, label, min_score_inclusive, max_score_inclusive
INTO   #OldRatings FROM old.performance_evaluation_rating_scales;

SELECT evaluation_id, template_id, employee_id, evaluator_id, period_start_date, period_end_date, evaluation_date,
       overall_score, strengths, areas_for_improvement, additional_remarks,
       employee_position, employee_department, is_deleted
INTO   #OldEvaluations FROM old.performance_evaluations;

SELECT evaluation_response_id, evaluation_id, template_criterion_id, score, comment
INTO   #OldResponses FROM old.performance_evaluation_response;

SELECT evaluation_signature_id, evaluation_id, role, signed_by_employee_id, signature, signed_at
INTO   #OldSignatures FROM old.performance_evaluation_signature;

-- Current department of each evaluated employee (the old code checked DepartmentId == 19 here)
SELECT EmployeeId, DepartmentId
INTO   #OldEmployees FROM old.vw_operation_employees;

-- Attendance rows in the overall date range of all evaluations (filtered per evaluation in step 3)
DECLARE @MinDate DATETIME = (SELECT CAST(MIN(CAST(period_start_date AS DATE)) AS DATETIME) FROM #OldEvaluations);
DECLARE @MaxDate DATETIME = (SELECT DATEADD(DAY, 1, CAST(MAX(CAST(period_end_date AS DATE)) AS DATETIME)) FROM #OldEvaluations);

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
SELECT N'performance_evaluation_templates' AS OldTable, COUNT(*) AS RowsRead FROM #OldTemplates
UNION ALL SELECT N'performance_evaluation_sections',      COUNT(*) FROM #OldSections
UNION ALL SELECT N'performance_evaluation_criteria',      COUNT(*) FROM #OldCriteria
UNION ALL SELECT N'performance_evaluation_rating_scales', COUNT(*) FROM #OldRatings
UNION ALL SELECT N'performance_evaluations',              COUNT(*) FROM #OldEvaluations
UNION ALL SELECT N'performance_evaluation_response',      COUNT(*) FROM #OldResponses
UNION ALL SELECT N'performance_evaluation_signature',     COUNT(*) FROM #OldSignatures
UNION ALL SELECT N'vw_staffings (in date range)',         COUNT(*) FROM #OldStaffings
UNION ALL SELECT N'sfr3_performance_metrics',             COUNT(*) FROM #OldMetrics
UNION ALL SELECT N'sfr3_scorecard_aggregate',             COUNT(*) FROM #OldAggregates;
GO


/* =============================================================================
   3. TRANSFORM
   ============================================================================= */
DROP TABLE IF EXISTS #Sections, #Ratings, #Evaluations, #Responses, #Attendance, #Scores;

-- 3.1 Sections: display order = old id order within the template
SELECT  s.*, DisplayOrder = ROW_NUMBER() OVER (PARTITION BY s.template_id ORDER BY s.section_id)
INTO    #Sections
FROM    #OldSections s;

-- 3.2 Rating bands: display order by minimum score
SELECT  r.*, DisplayOrder = ROW_NUMBER() OVER (ORDER BY r.min_score_inclusive, r.rating_id)
INTO    #Ratings
FROM    #OldRatings r;

-- 3.3 Evaluations: status and rating as the old screens showed them
SELECT  ev.*,
        PeriodStart = CAST(ev.period_start_date AS DATE),
        PeriodEnd   = CAST(ev.period_end_date   AS DATE),
        NewStatus   = CASE WHEN EXISTS (SELECT 1 FROM #OldSignatures g
                                        WHERE g.evaluation_id = ev.evaluation_id AND g.role = N'employee')
                           THEN N'Completed' ELSE N'Pending' END,
        RatingId    = rb.rating_id,
        RatingLabel = rb.label,
        CurrentDepartmentId = e.DepartmentId,
        DepartmentRows      = e.DepartmentRows
INTO    #Evaluations
FROM    #OldEvaluations ev
OUTER APPLY (SELECT TOP 1 r.rating_id, r.label
             FROM #OldRatings r
             WHERE ev.overall_score IS NOT NULL AND ev.overall_score >= r.min_score_inclusive
             ORDER BY r.min_score_inclusive DESC) rb
LEFT JOIN (SELECT EmployeeId, MAX(DepartmentId) AS DepartmentId, COUNT(DISTINCT DepartmentId) AS DepartmentRows
           FROM #OldEmployees GROUP BY EmployeeId) e
       ON e.EmployeeId = ev.employee_id;

-- 3.4 Responses: section and its weight from the template
SELECT  rs.*, SectionId = c.scorecard_section_id, SectionPercentage = CAST(s.percentage AS DECIMAL(5,2))
INTO    #Responses
FROM    #OldResponses rs
LEFT JOIN #OldCriteria c ON c.criterion_id = rs.template_criterion_id
LEFT JOIN #OldSections s ON s.section_id   = c.scorecard_section_id;

-- 3.5 Attendance snapshot (same filter as EmployeeSummaryReportRepository, incl. the 1-minute LATE grace)
SELECT  ev.evaluation_id,
        ShiftDate         = CAST(st.ShiftDate AS DATE),
        st.ShiftStart, st.ShiftEnd, st.ClockIn, st.ClockOut,
        AttendanceRemarks = st.Tag,
        Late              = CAST(st.Late AS TIME(0)),
        Undertime         = CAST(st.Undertime AS TIME(0))
INTO    #Attendance
FROM    #Evaluations ev
JOIN    #OldStaffings st
  ON    st.EmployeeId = ev.employee_id
 AND    CAST(st.ShiftDate AS DATE) BETWEEN ev.PeriodStart AND ev.PeriodEnd
WHERE   st.Tag <> N'LATE' OR st.Late IS NULL OR st.Late >= CAST('00:01:00' AS TIME);

-- 3.6 SFR3 snapshot (department 19 only; every copy, as the old portal listed them)
DECLARE @MetricSource INT = (SELECT ScoreSourceId FROM scr.ScoreSources WHERE SourceCode = N'SFR3_PERFORMANCE_METRIC');
DECLARE @AggSource    INT = (SELECT ScoreSourceId FROM scr.ScoreSources WHERE SourceCode = N'SFR3_SCORECARD_AGGREGATE');

SELECT  ev.evaluation_id, ScoreSourceId = @MetricSource, SourceRecordId = m.[Id],
        PeriodStartDate = CAST(m.start_of_period AS DATE), Cadence = m.cadence,
        PerformanceScore = m.performance_score, Color = CAST(NULL AS NVARCHAR(500)), Notes = CAST(m.notes AS NVARCHAR(MAX))
INTO    #Scores
FROM    #Evaluations ev
JOIN    #OldMetrics m
  ON    m.employee_id = ev.employee_id
 AND    CAST(m.start_of_period AS DATE) >= ev.PeriodStart
 AND    CAST(m.start_of_period AS DATE) <  ev.PeriodEnd          -- end day not included (old rule)
WHERE   ev.CurrentDepartmentId = 19
UNION ALL
SELECT  ev.evaluation_id, @AggSource, a.[Id],
        CAST(a.[month] AS DATE), a.scorecard_cadence,
        a.performance_score, a.color, NULL
FROM    #Evaluations ev
JOIN    #OldAggregates a
  ON    a.employee_id = ev.employee_id
 AND    CAST(a.[month] AS DATE) BETWEEN ev.PeriodStart AND ev.PeriodEnd
WHERE   ev.CurrentDepartmentId = 19;
GO


/* =============================================================================
   4. DATA CHECKS  (stop before loading)
   ============================================================================= */
DROP TABLE IF EXISTS #Issues;
CREATE TABLE #Issues (Issue NVARCHAR(200), Detail NVARCHAR(400));

-- 4.1 Form setup
INSERT INTO #Issues SELECT N'performance_evaluation_templates: name missing', CONCAT(N'template_id ', template_id)
FROM #OldTemplates WHERE NULLIF(LTRIM(RTRIM(name)), N'') IS NULL;
INSERT INTO #Issues SELECT N'performance_evaluation_sections: template missing / unknown', CONCAT(N'section_id ', s.section_id, N', template ', s.template_id)
FROM #Sections s WHERE NOT EXISTS (SELECT 1 FROM #OldTemplates t WHERE t.template_id = s.template_id);
INSERT INTO #Issues SELECT N'performance_evaluation_sections: title missing or percentage not 0-100', CONCAT(N'section_id ', section_id, N': ', percentage)
FROM #Sections WHERE NULLIF(LTRIM(RTRIM(title)), N'') IS NULL OR percentage IS NULL OR percentage < 0 OR percentage > 100;
INSERT INTO #Issues SELECT N'performance_evaluation_criteria: section missing / unknown', CONCAT(N'criterion_id ', c.criterion_id, N', section ', c.scorecard_section_id)
FROM #OldCriteria c WHERE NOT EXISTS (SELECT 1 FROM #OldSections s WHERE s.section_id = c.scorecard_section_id);
INSERT INTO #Issues SELECT N'performance_evaluation_criteria: name missing', CONCAT(N'criterion_id ', criterion_id)
FROM #OldCriteria WHERE NULLIF(LTRIM(RTRIM(name)), N'') IS NULL;
INSERT INTO #Issues SELECT N'performance_evaluation_rating_scales: label or min score missing, or max below min', CONCAT(N'rating_id ', rating_id)
FROM #OldRatings WHERE NULLIF(LTRIM(RTRIM(label)), N'') IS NULL OR min_score_inclusive IS NULL
                    OR (max_score_inclusive IS NOT NULL AND max_score_inclusive < min_score_inclusive);

-- 4.2 Evaluations
INSERT INTO #Issues SELECT N'performance_evaluations: template, employee or evaluator missing / unknown', CONCAT(N'evaluation_id ', evaluation_id)
FROM #Evaluations ev WHERE ev.employee_id IS NULL OR ev.evaluator_id IS NULL
                        OR NOT EXISTS (SELECT 1 FROM #OldTemplates t WHERE t.template_id = ev.template_id);
INSERT INTO #Issues SELECT N'performance_evaluations: period end before period start', CONCAT(N'evaluation_id ', evaluation_id, N': ', PeriodStart, N' - ', PeriodEnd)
FROM #Evaluations WHERE PeriodEnd < PeriodStart;
INSERT INTO #Issues SELECT N'performance_evaluations: position or department longer than 300 characters', CONCAT(N'evaluation_id ', evaluation_id)
FROM #Evaluations WHERE LEN(employee_position) > 300 OR LEN(employee_department) > 300;
INSERT INTO #Issues SELECT N'performance_evaluations: rating label longer than 100 characters', CONCAT(N'evaluation_id ', evaluation_id)
FROM #Evaluations WHERE LEN(RatingLabel) > 100;

-- 4.3 Responses
INSERT INTO #Issues SELECT N'performance_evaluation_response: evaluation missing / unknown', CONCAT(N'id ', r.evaluation_response_id, N', evaluation ', r.evaluation_id)
FROM #Responses r WHERE NOT EXISTS (SELECT 1 FROM #OldEvaluations e WHERE e.evaluation_id = r.evaluation_id);
INSERT INTO #Issues SELECT N'performance_evaluation_response: criterion or its section missing / unknown', CONCAT(N'id ', evaluation_response_id, N', criterion ', template_criterion_id)
FROM #Responses WHERE SectionId IS NULL OR SectionPercentage IS NULL;
INSERT INTO #Issues SELECT N'performance_evaluation_response: score missing or below 0', CONCAT(N'id ', evaluation_response_id)
FROM #Responses WHERE score IS NULL OR score < 0;
INSERT INTO #Issues SELECT N'performance_evaluation_response: same criterion scored twice on an evaluation',
       CONCAT(N'evaluation ', evaluation_id, N', criterion ', template_criterion_id, N' (ids ', STRING_AGG(CAST(evaluation_response_id AS NVARCHAR(20)), N', '), N')')
FROM #Responses GROUP BY evaluation_id, template_criterion_id HAVING COUNT(*) > 1;

-- 4.4 Signatures
INSERT INTO #Issues SELECT N'performance_evaluation_signature: evaluation missing / unknown', CONCAT(N'id ', g.evaluation_signature_id, N', evaluation ', g.evaluation_id)
FROM #OldSignatures g WHERE NOT EXISTS (SELECT 1 FROM #OldEvaluations e WHERE e.evaluation_id = g.evaluation_id);
INSERT INTO #Issues SELECT N'performance_evaluation_signature: role, signer or signature missing', CONCAT(N'id ', evaluation_signature_id)
FROM #OldSignatures WHERE NULLIF(LTRIM(RTRIM(role)), N'') IS NULL OR signed_by_employee_id IS NULL OR signature IS NULL;
INSERT INTO #Issues SELECT N'performance_evaluation_signature: signed_at missing (a signing time is not invented)', CONCAT(N'id ', evaluation_signature_id)
FROM #OldSignatures WHERE signed_at IS NULL;
-- pev.Signatures has a unique index on (EvaluationId, Role); roles compared case-insensitively
-- ('employee' and 'Employee' collide), like Manual/pev_align_2. Resolve by hand in the old data
-- (or agree a narrow skip rule with Ralph); nothing is deleted here.
INSERT INTO #Issues SELECT N'performance_evaluation_signature: same role signed twice on an evaluation',
       CONCAT(N'evaluation ', evaluation_id, N', role ', MIN(role), N' (ids ', STRING_AGG(CAST(evaluation_signature_id AS NVARCHAR(20)), N', '), N')')
FROM #OldSignatures
WHERE role IS NOT NULL
GROUP BY evaluation_id, role COLLATE Latin1_General_CI_AS
HAVING COUNT(*) > 1;

-- 4.5 Snapshot sizes
INSERT INTO #Issues SELECT N'snapshot: SFR3 cadence > 100 or color > 50 characters', CONCAT(N'evaluation_id ', evaluation_id, N', SFR3 id ', SourceRecordId)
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

    -- 5.1 Form setup
    SET IDENTITY_INSERT pev.Templates ON;
    INSERT INTO pev.Templates (TemplateId, TemplateName, Description, IsActive, CreatedAt)
    SELECT template_id, name, description, 1, @Now FROM #OldTemplates;
    SET IDENTITY_INSERT pev.Templates OFF;

    SET IDENTITY_INSERT pev.Sections ON;
    INSERT INTO pev.Sections (SectionId, TemplateId, Title, Description, Percentage, DisplayOrder, IsActive, CreatedAt)
    SELECT section_id, template_id, title, description, CAST(percentage AS DECIMAL(5,2)), DisplayOrder, 1, @Now FROM #Sections;
    SET IDENTITY_INSERT pev.Sections OFF;

    SET IDENTITY_INSERT pev.Criteria ON;
    INSERT INTO pev.Criteria (CriterionId, SectionId, CriterionName, Description, DisplayOrder, IsActive, CreatedAt)
    SELECT criterion_id, scorecard_section_id, name, description, ISNULL(display_order, 0), 1, @Now FROM #OldCriteria;
    SET IDENTITY_INSERT pev.Criteria OFF;

    SET IDENTITY_INSERT pev.RatingScales ON;
    INSERT INTO pev.RatingScales (RatingId, TemplateId, Label, MinScoreInclusive, MaxScoreInclusive, DisplayOrder, IsActive, CreatedAt)
    SELECT rating_id, NULL, label, min_score_inclusive, max_score_inclusive, DisplayOrder, 1, @Now FROM #Ratings;
    SET IDENTITY_INSERT pev.RatingScales OFF;

    -- 5.2 Evaluations
    SET IDENTITY_INSERT pev.Evaluations ON;
    INSERT INTO pev.Evaluations (EvaluationId, TemplateId, EmployeeId, EmployeePosition, DepartmentId, DepartmentName, EvaluatorId,
                                 PeriodStartDate, PeriodEndDate, EvaluationDate, OverallScore, RatingId, RatingLabel,
                                 Strengths, AreasForImprovement, AdditionalRemarks, Status, SnapshotAt,
                                 IsDeleted, CreatedBy, CreatedAt, UpdatedBy, UpdatedAt,
                                 HasSfr3MetricsCard, HasSfr3AggregateCard)
    SELECT evaluation_id, template_id, employee_id, employee_position, CurrentDepartmentId, employee_department, evaluator_id,
           PeriodStart, PeriodEnd, CAST(evaluation_date AS DATE), overall_score, RatingId, RatingLabel,
           strengths, areas_for_improvement, additional_remarks, NewStatus, @Now,
           ISNULL(is_deleted, 0), evaluator_id, @Now, NULL, NULL,
           CASE WHEN CurrentDepartmentId = 19 THEN 1 ELSE 0 END,      -- department-19 rule; 5.3 adds the score-row rule
           CASE WHEN CurrentDepartmentId = 19 THEN 1 ELSE 0 END
    FROM #Evaluations;
    SET IDENTITY_INSERT pev.Evaluations OFF;

    SET IDENTITY_INSERT pev.Signatures ON;
    INSERT INTO pev.Signatures (EvaluationSignatureId, EvaluationId, Role, SignedByEmployeeId, Signature, SignedAt)
    SELECT evaluation_signature_id, evaluation_id, role, signed_by_employee_id, signature, signed_at FROM #OldSignatures;
    SET IDENTITY_INSERT pev.Signatures OFF;

    SET IDENTITY_INSERT pev.Responses ON;
    INSERT INTO pev.Responses (EvaluationResponseId, EvaluationId, SectionId, SectionPercentage, CriterionId, Score, Comment, CreatedAt)
    SELECT evaluation_response_id, evaluation_id, SectionId, SectionPercentage, template_criterion_id, score, comment, @Now FROM #Responses;
    SET IDENTITY_INSERT pev.Responses OFF;

    -- 5.3 Snapshots (new ids)
    INSERT INTO pev.AttendanceRecords (EvaluationId, ShiftDate, ShiftStart, ShiftEnd, ClockIn, ClockOut,
                                       AttendanceRemarks, Late, Undertime, CreatedAt)
    SELECT evaluation_id, ShiftDate, ShiftStart, ShiftEnd, ClockIn, ClockOut, AttendanceRemarks, Late, Undertime, @Now
    FROM #Attendance
    ORDER BY evaluation_id, ShiftDate;

    INSERT INTO pev.ScoreRecords (EvaluationId, ScoreSourceId, SourceRecordId, PeriodStartDate, Cadence,
                                  PerformanceScore, Color, Notes, CreatedAt)
    SELECT evaluation_id, ScoreSourceId, SourceRecordId, PeriodStartDate, Cadence, PerformanceScore, Color, Notes, @Now
    FROM #Scores
    ORDER BY evaluation_id, ScoreSourceId, PeriodStartDate, SourceRecordId;

    -- 5.4 Card flags: an evaluation that has score rows of a source was shown that card (same rule as
    --     Manual/pev_align_1 step 2). The department-19 rule was applied in 5.2.
    UPDATE v
    SET    v.HasSfr3MetricsCard = 1
    FROM   pev.Evaluations v
    WHERE  v.HasSfr3MetricsCard = 0
      AND  EXISTS (SELECT 1 FROM pev.ScoreRecords r
                   JOIN scr.ScoreSources x ON x.ScoreSourceId = r.ScoreSourceId
                   WHERE r.EvaluationId = v.EvaluationId AND x.SourceCode = N'SFR3_PERFORMANCE_METRIC');

    UPDATE v
    SET    v.HasSfr3AggregateCard = 1
    FROM   pev.Evaluations v
    WHERE  v.HasSfr3AggregateCard = 0
      AND  EXISTS (SELECT 1 FROM pev.ScoreRecords r
                   JOIN scr.ScoreSources x ON x.ScoreSourceId = r.ScoreSourceId
                   WHERE r.EvaluationId = v.EvaluationId AND x.SourceCode = N'SFR3_SCORECARD_AGGREGATE');

    COMMIT;
    PRINT N'Performance evaluation data loaded (snapshots taken now from the old data).';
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
SELECT N'performance_evaluation_templates -> Templates' AS Mapping, (SELECT COUNT(*) FROM #OldTemplates) AS OldRows, (SELECT COUNT(*) FROM pev.Templates) AS NewRows
UNION ALL SELECT N'performance_evaluation_sections -> Sections',          (SELECT COUNT(*) FROM #OldSections),   (SELECT COUNT(*) FROM pev.Sections)
UNION ALL SELECT N'performance_evaluation_criteria -> Criteria',          (SELECT COUNT(*) FROM #OldCriteria),   (SELECT COUNT(*) FROM pev.Criteria)
UNION ALL SELECT N'performance_evaluation_rating_scales -> RatingScales', (SELECT COUNT(*) FROM #OldRatings),    (SELECT COUNT(*) FROM pev.RatingScales)
UNION ALL SELECT N'performance_evaluations -> Evaluations',               (SELECT COUNT(*) FROM #OldEvaluations), (SELECT COUNT(*) FROM pev.Evaluations)
UNION ALL SELECT N'performance_evaluation_response -> Responses',         (SELECT COUNT(*) FROM #OldResponses),   (SELECT COUNT(*) FROM pev.Responses)
UNION ALL SELECT N'performance_evaluation_signature -> Signatures',       (SELECT COUNT(*) FROM #OldSignatures),  (SELECT COUNT(*) FROM pev.Signatures)
UNION ALL SELECT N'attendance snapshot -> AttendanceRecords',             (SELECT COUNT(*) FROM #Attendance),     (SELECT COUNT(*) FROM pev.AttendanceRecords)
UNION ALL SELECT N'SFR3 snapshot -> ScoreRecords',                        (SELECT COUNT(*) FROM #Scores),         (SELECT COUNT(*) FROM pev.ScoreRecords);

SELECT Status, RatingLabel, IsDeleted, COUNT(*) AS Evaluations
FROM pev.Evaluations GROUP BY Status, RatingLabel, IsDeleted ORDER BY Status, RatingLabel, IsDeleted;

-- Warnings (loaded, but worth a look)
SELECT N'Evaluation has a score but no rating band reaches it (RatingLabel left NULL, as the old screens showed blank)' AS Warning,
       CONCAT(N'evaluation_id ', evaluation_id, N': ', overall_score) AS Detail
FROM #Evaluations WHERE overall_score IS NOT NULL AND RatingId IS NULL
UNION ALL
SELECT N'Employee not found in vw_operation_employees - DepartmentId left NULL (HR cannot see it) and no SFR3 snapshot (same as the old portal)', CONCAT(N'evaluation_id ', evaluation_id, N', employee ', employee_id)
FROM #Evaluations WHERE CurrentDepartmentId IS NULL
UNION ALL
SELECT N'Employee has more than one department in vw_operation_employees - the highest DepartmentId was used for DepartmentId and the SFR3 rule', CONCAT(N'evaluation_id ', evaluation_id, N', employee ', employee_id)
FROM #Evaluations WHERE DepartmentRows > 1
UNION ALL
SELECT N'Evaluations had no created date in the old table - CreatedAt = migration time, CreatedBy = evaluator', CONCAT(COUNT(*), N' evaluation(s)')
FROM pev.Evaluations
UNION ALL
SELECT N'Signature roles found (copied as they are)', STRING_AGG(CONCAT(r.role, N' x', r.Cnt), N', ')
FROM (SELECT role, COUNT(*) AS Cnt FROM #OldSignatures GROUP BY role) r;
GO

SET NOEXEC OFF;   -- always last
GO


/* =============================================================================
   RESET  (commented out) - empties the pev tables to run again. Before go-live only.
   ============================================================================= */
/*
BEGIN TRAN;
    DELETE FROM pev.ScoreRecords;
    DELETE FROM pev.AttendanceRecords;
    DELETE FROM pev.Responses;
    DELETE FROM pev.Signatures;
    DELETE FROM pev.Evaluations;
    DELETE FROM pev.DepartmentTemplateMap;
    DELETE FROM pev.RatingScales;
    DELETE FROM pev.Criteria;
    DELETE FROM pev.Sections;
    DELETE FROM pev.Templates;
COMMIT;
DBCC CHECKIDENT (N'pev.ScoreRecords', RESEED, 0);
DBCC CHECKIDENT (N'pev.AttendanceRecords', RESEED, 0);
GO
*/
