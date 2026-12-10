/* =============================================================================
   CORETRACK - DATA MIGRATION 03: PERFORMANCE IMPROVEMENT PLAN (pip)
   -----------------------------------------------------------------------------
   Target     : [cas.coretrack].pip   (structure: Database/Sql/PIP_Schema.sql)
   Source     : old.<table> synonyms -> [cas.ops_portal].dbo on the old server
                (run 00_Migration_Setup.sql first)
   Prepared   : 2026-11-17

   Decisions (Ralph, 2026-11-17): old IDs kept (IDENTITY_INSERT); pip tables
   empty before this runs; one module at a time.

   Old (cas.ops_portal.dbo)                ->  New (cas.coretrack.pip)
   --------------------------------------      ----------------------------------------
   pip_status                              ->  Statuses            (+ StatusCode from the name)
   pip_review_objectives                   ->  ReviewObjectives    (description INT -> text)
   pip_templates                           ->  Templates
   pip_sessions  (pip_session_id)          ->  Sessions (SessionId = old id; pip_* prefixes dropped,
                                                department -> DepartmentName; no attachment column in the old table)
   pip_issues                              ->  Issues   (pip_issue -> Issue, pip_issue_details -> IssueDetails)
   pip_signatures (signature_record_id)    ->  Signatures (employee_id -> SignedByEmployeeId,
                                                role normalised to 'Supervisor' / 'Employee')
   pip_weekly_checkin_logs (id)            ->  WeeklyCheckInLogs (WeeklyCheckInId = old id)
       inline employee_* / manager_*       ->  WeeklyCheckInSignatures (one row per signer, new ids)
       inline supervisor_*                 ->  stops the script if any exist (never used by the app)
   pip_review_objective_records (record_id)->  ReviewObjectiveRecords (+ ObjectiveName snapshot)

   Known test data (2b): PIP session 1 (deleted, no status / created_by) and
   check-ins 2, 12, 13, 14 (evaluation end before start) are left out with
   everything attached to them; the old-vs-new counts compare AFTER that, and
   the report lists every row left out.

   Sessions.Status (Pending / Completed, Manual/pip_align_1_SessionStatus.sql) is set after the
   check-in signatures are loaded: Completed when the PIP has an Employee signature and no live
   check-in lacks an Employee signature (BR-PIP-004), otherwise Pending.

   Steps: 1 pre-flight  2 stage  2b known test data  3 transform  4 data checks  5 load  6 report
   Run the whole file in ONE SSMS session. If it stops at step 1 or 4, nothing
   was written - fix the cause and run the whole file again.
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
IF OBJECT_ID(N'old.pip_sessions', N'SN') IS NULL
BEGIN
    RAISERROR (N'Synonyms in schema [old] not found. Run 00_Migration_Setup.sql first.', 16, 1);
    SET NOEXEC ON;
END
GO

IF OBJECT_ID(N'pip.Sessions', N'U') IS NULL OR COL_LENGTH(N'pip.Sessions', N'Status') IS NULL   -- pip_align_1
BEGIN
    RAISERROR (N'pip.Sessions.Status is missing. Run Database/Sql/PIP_Schema.sql, or Manual/pip_align_1_SessionStatus.sql on an existing database, first.', 16, 1);
    SET NOEXEC ON;
END
GO

DECLARE @NotEmpty NVARCHAR(MAX) = N'';
SELECT @NotEmpty += t.TableName + N' (' + CAST(t.RowCnt AS NVARCHAR(20)) + N' rows)  '
FROM (VALUES
        (N'pip.Statuses',                (SELECT COUNT(*) FROM pip.Statuses)),
        (N'pip.ReviewObjectives',        (SELECT COUNT(*) FROM pip.ReviewObjectives)),
        (N'pip.Templates',               (SELECT COUNT(*) FROM pip.Templates)),
        (N'pip.Sessions',                (SELECT COUNT(*) FROM pip.Sessions)),
        (N'pip.Issues',                  (SELECT COUNT(*) FROM pip.Issues)),
        (N'pip.Signatures',              (SELECT COUNT(*) FROM pip.Signatures)),
        (N'pip.WeeklyCheckInLogs',       (SELECT COUNT(*) FROM pip.WeeklyCheckInLogs)),
        (N'pip.WeeklyCheckInSignatures', (SELECT COUNT(*) FROM pip.WeeklyCheckInSignatures)),
        (N'pip.ReviewObjectiveRecords',  (SELECT COUNT(*) FROM pip.ReviewObjectiveRecords))
     ) AS t (TableName, RowCnt)
WHERE t.RowCnt > 0;

IF @NotEmpty <> N''
BEGIN
    RAISERROR (N'These pip tables already have data: %s. The migration expects empty tables (see the RESET block at the end).', 16, 1, @NotEmpty);
    SET NOEXEC ON;
END
GO


/* =============================================================================
   2. STAGE THE OLD ROWS  (linked-server reads, no transaction)
   ============================================================================= */
DROP TABLE IF EXISTS #OldStatuses, #OldObjectives, #OldTemplates, #OldSessions, #OldIssues,
                     #OldSignatures, #OldCheckIns, #OldObjectiveRecords;

SELECT status_id, status_name, description, created_by, created_date
INTO   #OldStatuses FROM old.pip_status;

SELECT objective_id, objective_name, description, order_by, is_active, created_by, created_date
INTO   #OldObjectives FROM old.pip_review_objectives;

SELECT template_id, template_name, is_active, created_by, created_at
INTO   #OldTemplates FROM old.pip_templates;

SELECT pip_session_id, employee_id, position_title, department, l1_manager_id, l1_position_title,
       l2_manager_id, l2_position_title, status_id, pip_period_start, pip_period_end, pip_review_length,
       pip_duration_start, pip_duration_end, first_month_end_review, second_month_end_review,
       created_by, created_date, is_deleted
INTO   #OldSessions FROM old.pip_sessions;

SELECT pip_issue_id, pip_session_id, pip_issue, pip_issue_details, created_date
INTO   #OldIssues FROM old.pip_issues;

SELECT signature_record_id, pip_session_id, employee_id, role, signature, signed_at
INTO   #OldSignatures FROM old.pip_signatures;

SELECT id, pip_session_id, evaluation_start, evaluation_end, check_in_date, weekly_checkout_date,
       employee_id, employee_signature, employee_signature_date,
       supervisor_id, supervisor_signature, supervisor_signature_date,
       manager_id, CAST(manager_signature AS NVARCHAR(MAX)) AS manager_signature, manager_signature_date,
       created_by, created_date, is_deleted
INTO   #OldCheckIns FROM old.pip_weekly_checkin_logs;

SELECT record_id, pip_session_id, weekly_check_in_id, objective_id, notes, created_by, created_date
INTO   #OldObjectiveRecords FROM old.pip_review_objective_records;

PRINT N'Old rows staged.';
GO


/* =============================================================================
   2b. KNOWN TEST DATA  (confirmed by Ralph, 2026-11-18) - left out on purpose
   Listed rows are removed from the staged data together with everything that
   hangs off them, and listed in the report. To leave out more rows, add them
   to the VALUES list (TableName = old table name, Id = old id).
   A row that is NOT on the list still stops the script at the data checks.
   ============================================================================= */
DROP TABLE IF EXISTS #SkipList, #Skipped;

CREATE TABLE #SkipList (TableName NVARCHAR(50) NOT NULL, Id INT NOT NULL, Reason NVARCHAR(200) NOT NULL);
INSERT INTO #SkipList (TableName, Id, Reason) VALUES
    (N'pip_sessions',            1,  N'deleted test PIP: no status, no created_by'),
    (N'pip_weekly_checkin_logs', 2,  N'test check-in: evaluation end before start'),
    (N'pip_weekly_checkin_logs', 12, N'test check-in: evaluation end before start'),
    (N'pip_weekly_checkin_logs', 13, N'test check-in: evaluation end before start'),
    (N'pip_weekly_checkin_logs', 14, N'test check-in: evaluation end before start');

CREATE TABLE #Skipped (TableName NVARCHAR(50) NOT NULL, Id INT NOT NULL, Reason NVARCHAR(300) NOT NULL);

-- Sessions on the list
INSERT INTO #Skipped (TableName, Id, Reason)
SELECT N'pip_sessions', s.pip_session_id, k.Reason
FROM #OldSessions s JOIN #SkipList k ON k.TableName = N'pip_sessions' AND k.Id = s.pip_session_id;

-- Check-ins on the list, or belonging to a skipped session
INSERT INTO #Skipped (TableName, Id, Reason)
SELECT N'pip_weekly_checkin_logs', c.id,
       COALESCE(k.Reason, CONCAT(N'belongs to skipped PIP session ', c.pip_session_id))
FROM #OldCheckIns c
LEFT JOIN #SkipList k ON k.TableName = N'pip_weekly_checkin_logs' AND k.Id = c.id
WHERE k.Id IS NOT NULL
   OR EXISTS (SELECT 1 FROM #Skipped x WHERE x.TableName = N'pip_sessions' AND x.Id = c.pip_session_id);

-- Children of skipped sessions / check-ins
INSERT INTO #Skipped (TableName, Id, Reason)
SELECT N'pip_issues', i.pip_issue_id, CONCAT(N'belongs to skipped PIP session ', i.pip_session_id)
FROM #OldIssues i
WHERE EXISTS (SELECT 1 FROM #Skipped x WHERE x.TableName = N'pip_sessions' AND x.Id = i.pip_session_id);

INSERT INTO #Skipped (TableName, Id, Reason)
SELECT N'pip_signatures', g.signature_record_id, CONCAT(N'belongs to skipped PIP session ', g.pip_session_id)
FROM #OldSignatures g
WHERE EXISTS (SELECT 1 FROM #Skipped x WHERE x.TableName = N'pip_sessions' AND x.Id = g.pip_session_id);

INSERT INTO #Skipped (TableName, Id, Reason)
SELECT N'pip_review_objective_records', r.record_id,
       CASE WHEN EXISTS (SELECT 1 FROM #Skipped x WHERE x.TableName = N'pip_sessions' AND x.Id = r.pip_session_id)
            THEN CONCAT(N'belongs to skipped PIP session ', r.pip_session_id)
            ELSE CONCAT(N'belongs to skipped check-in ', r.weekly_check_in_id) END
FROM #OldObjectiveRecords r
WHERE EXISTS (SELECT 1 FROM #Skipped x WHERE x.TableName = N'pip_sessions'            AND x.Id = r.pip_session_id)
   OR EXISTS (SELECT 1 FROM #Skipped x WHERE x.TableName = N'pip_weekly_checkin_logs' AND x.Id = r.weekly_check_in_id);

-- Remove them from the staged data
DELETE r FROM #OldObjectiveRecords r WHERE EXISTS (SELECT 1 FROM #Skipped x WHERE x.TableName = N'pip_review_objective_records' AND x.Id = r.record_id);
DELETE c FROM #OldCheckIns c         WHERE EXISTS (SELECT 1 FROM #Skipped x WHERE x.TableName = N'pip_weekly_checkin_logs'      AND x.Id = c.id);
DELETE g FROM #OldSignatures g       WHERE EXISTS (SELECT 1 FROM #Skipped x WHERE x.TableName = N'pip_signatures'               AND x.Id = g.signature_record_id);
DELETE i FROM #OldIssues i           WHERE EXISTS (SELECT 1 FROM #Skipped x WHERE x.TableName = N'pip_issues'                   AND x.Id = i.pip_issue_id);
DELETE s FROM #OldSessions s         WHERE EXISTS (SELECT 1 FROM #Skipped x WHERE x.TableName = N'pip_sessions'                 AND x.Id = s.pip_session_id);

DECLARE @SkippedRows INT = (SELECT COUNT(*) FROM #Skipped);
PRINT CONCAT(N'Known test data left out: ', @SkippedRows, N' row(s) - listed in the report.');
GO


/* =============================================================================
   3. TRANSFORM
   ============================================================================= */
DROP TABLE IF EXISTS #Statuses, #Signatures, #CheckInSignatures;

-- 3.1 Status code from the name ('In Progress' -> 'IN_PROGRESS')
SELECT  status_id,
        StatusName = LTRIM(RTRIM(status_name)),
        StatusCode = UPPER(REPLACE(REPLACE(REPLACE(LTRIM(RTRIM(status_name)), N'  ', N' '), N'  ', N' '), N' ', N'_')),
        description, created_by, created_date
INTO    #Statuses
FROM    #OldStatuses;

-- 3.2 PIP signature roles normalised
SELECT  signature_record_id, pip_session_id, employee_id, signature, signed_at,
        role AS OldRole,
        Role = CASE LOWER(LTRIM(RTRIM(role)))
                   WHEN N'supervisor' THEN N'Supervisor'
                   WHEN N'employee'   THEN N'Employee'
               END
INTO    #Signatures
FROM    #OldSignatures;

-- 3.3 Inline check-in signatures -> one row per signer
SELECT  c.id AS WeeklyCheckInId, N'Employee' AS Role, c.employee_id AS SignedByEmployeeId,
        c.employee_signature AS Signature, c.employee_signature_date AS SignedAt
INTO    #CheckInSignatures
FROM    #OldCheckIns c
WHERE   NULLIF(LTRIM(RTRIM(c.employee_signature)), N'') IS NOT NULL
UNION ALL
SELECT  c.id, N'Manager', c.manager_id, c.manager_signature, c.manager_signature_date
FROM    #OldCheckIns c
WHERE   NULLIF(LTRIM(RTRIM(c.manager_signature)), N'') IS NOT NULL;
GO


/* =============================================================================
   4. DATA CHECKS  (stop before loading)
   ============================================================================= */
DROP TABLE IF EXISTS #Issues;
CREATE TABLE #Issues (Issue NVARCHAR(200), Detail NVARCHAR(400));

-- 4.1 Setup
INSERT INTO #Issues SELECT N'pip_status: name missing', CONCAT(N'status_id ', status_id)
FROM #Statuses WHERE NULLIF(StatusName, N'') IS NULL;
INSERT INTO #Issues SELECT N'pip_status: two statuses give the same code', CONCAT(StatusCode, N' (ids ', STRING_AGG(CAST(status_id AS NVARCHAR(20)), N', '), N')')
FROM #Statuses WHERE StatusCode IS NOT NULL GROUP BY StatusCode HAVING COUNT(*) > 1;
INSERT INTO #Issues SELECT N'pip_review_objectives: name missing', CONCAT(N'objective_id ', objective_id)
FROM #OldObjectives WHERE NULLIF(LTRIM(RTRIM(objective_name)), N'') IS NULL;
INSERT INTO #Issues SELECT N'pip_templates: name missing', CONCAT(N'template_id ', template_id)
FROM #OldTemplates WHERE NULLIF(LTRIM(RTRIM(template_name)), N'') IS NULL;

-- 4.2 Sessions
INSERT INTO #Issues SELECT N'pip_sessions: employee_id or created_by missing', CONCAT(N'pip_session_id ', pip_session_id)
FROM #OldSessions WHERE employee_id IS NULL OR created_by IS NULL;
INSERT INTO #Issues SELECT N'pip_sessions: unknown status', CONCAT(N'pip_session_id ', s.pip_session_id, N', status ', s.status_id)
FROM #OldSessions s WHERE s.status_id IS NOT NULL AND NOT EXISTS (SELECT 1 FROM #OldStatuses t WHERE t.status_id = s.status_id);
INSERT INTO #Issues SELECT N'pip_sessions: period or duration ends before it starts', CONCAT(N'pip_session_id ', pip_session_id)
FROM #OldSessions WHERE pip_period_end < pip_period_start OR pip_duration_end < pip_duration_start;
INSERT INTO #Issues SELECT N'pip_sessions: review length negative or above 999.99', CONCAT(N'pip_session_id ', pip_session_id, N': ', pip_review_length)
FROM #OldSessions WHERE pip_review_length < 0 OR pip_review_length > 999.99;

-- 4.3 Issues and PIP signatures
INSERT INTO #Issues SELECT N'pip_issues: PIP missing / unknown, or issue text empty', CONCAT(N'pip_issue_id ', i.pip_issue_id)
FROM #OldIssues i
WHERE i.pip_session_id IS NULL OR i.pip_issue IS NULL
   OR NOT EXISTS (SELECT 1 FROM #OldSessions s WHERE s.pip_session_id = i.pip_session_id);

INSERT INTO #Issues SELECT N'pip_signatures: PIP missing / unknown', CONCAT(N'signature_record_id ', g.signature_record_id)
FROM #Signatures g WHERE g.pip_session_id IS NULL OR NOT EXISTS (SELECT 1 FROM #OldSessions s WHERE s.pip_session_id = g.pip_session_id);
INSERT INTO #Issues SELECT N'pip_signatures: signature or signed_at missing (a signing time is not invented)', CONCAT(N'signature_record_id ', signature_record_id)
FROM #Signatures WHERE signature IS NULL OR signed_at IS NULL;
INSERT INTO #Issues SELECT N'pip_signatures: role is not Supervisor or Employee', CONCAT(N'signature_record_id ', signature_record_id, N': ', OldRole)
FROM #Signatures WHERE Role IS NULL;
INSERT INTO #Issues SELECT N'pip_signatures: same role twice on a PIP',
       CONCAT(N'pip_session_id ', pip_session_id, N', role ', Role, N' (ids ', STRING_AGG(CAST(signature_record_id AS NVARCHAR(20)), N', '), N')')
FROM #Signatures WHERE Role IS NOT NULL GROUP BY pip_session_id, Role HAVING COUNT(*) > 1;

-- 4.4 Weekly check-ins
INSERT INTO #Issues SELECT N'pip_weekly_checkin_logs: PIP missing / unknown', CONCAT(N'id ', c.id)
FROM #OldCheckIns c WHERE c.pip_session_id IS NULL OR NOT EXISTS (SELECT 1 FROM #OldSessions s WHERE s.pip_session_id = c.pip_session_id);
INSERT INTO #Issues SELECT N'pip_weekly_checkin_logs: evaluation ends before it starts', CONCAT(N'id ', id)
FROM #OldCheckIns WHERE evaluation_end < evaluation_start;
INSERT INTO #Issues SELECT N'pip_weekly_checkin_logs: ' + LOWER(Role) + N' signature without a date (a signing time is not invented)',
       CONCAT(N'id ', WeeklyCheckInId)
FROM #CheckInSignatures WHERE SignedAt IS NULL;
INSERT INTO #Issues SELECT N'pip_weekly_checkin_logs: supervisor signature present (the app never uses it - move it to manager_* or clear it in the old table)',
       CONCAT(N'id ', id)
FROM #OldCheckIns WHERE NULLIF(LTRIM(RTRIM(supervisor_signature)), N'') IS NOT NULL;

-- 4.5 Objective notes
INSERT INTO #Issues SELECT N'pip_review_objective_records: PIP, check-in or objective missing / unknown', CONCAT(N'record_id ', r.record_id)
FROM #OldObjectiveRecords r
WHERE r.pip_session_id IS NULL OR r.weekly_check_in_id IS NULL OR r.objective_id IS NULL
   OR NOT EXISTS (SELECT 1 FROM #OldSessions   s WHERE s.pip_session_id = r.pip_session_id)
   OR NOT EXISTS (SELECT 1 FROM #OldCheckIns   c WHERE c.id = r.weekly_check_in_id)
   OR NOT EXISTS (SELECT 1 FROM #OldObjectives o WHERE o.objective_id = r.objective_id);
INSERT INTO #Issues SELECT N'pip_review_objective_records: PIP differs from its check-in''s PIP',
       CONCAT(N'record_id ', r.record_id, N': record PIP ', r.pip_session_id, N', check-in PIP ', c.pip_session_id)
FROM #OldObjectiveRecords r JOIN #OldCheckIns c ON c.id = r.weekly_check_in_id
WHERE r.pip_session_id <> c.pip_session_id;
INSERT INTO #Issues SELECT N'pip_review_objective_records: same objective twice on a check-in',
       CONCAT(N'check-in ', weekly_check_in_id, N', objective ', objective_id, N' (ids ', STRING_AGG(CAST(record_id AS NVARCHAR(20)), N', '), N')')
FROM #OldObjectiveRecords GROUP BY weekly_check_in_id, objective_id HAVING COUNT(*) > 1;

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

    -- 5.1 Setup
    SET IDENTITY_INSERT pip.Statuses ON;
    INSERT INTO pip.Statuses (StatusId, StatusCode, StatusName, Description, IsActive, CreatedBy, CreatedAt)
    SELECT status_id, StatusCode, StatusName, description, 1, created_by, ISNULL(created_date, CAST(SYSDATETIMEOFFSET() AT TIME ZONE N'Singapore Standard Time' AS DATETIME))
    FROM #Statuses;
    SET IDENTITY_INSERT pip.Statuses OFF;

    SET IDENTITY_INSERT pip.ReviewObjectives ON;
    INSERT INTO pip.ReviewObjectives (ObjectiveId, ObjectiveName, Description, DisplayOrder, IsActive, CreatedBy, CreatedAt)
    SELECT objective_id, LTRIM(RTRIM(objective_name)), CONVERT(NVARCHAR(MAX), description), order_by,
           ISNULL(is_active, 1), created_by, ISNULL(created_date, CAST(SYSDATETIMEOFFSET() AT TIME ZONE N'Singapore Standard Time' AS DATETIME))
    FROM #OldObjectives;
    SET IDENTITY_INSERT pip.ReviewObjectives OFF;

    SET IDENTITY_INSERT pip.Templates ON;
    INSERT INTO pip.Templates (TemplateId, TemplateName, IsActive, CreatedBy, CreatedAt)
    SELECT template_id, LTRIM(RTRIM(template_name)), ISNULL(is_active, 1), created_by, ISNULL(created_at, CAST(SYSDATETIMEOFFSET() AT TIME ZONE N'Singapore Standard Time' AS DATETIME))
    FROM #OldTemplates;
    SET IDENTITY_INSERT pip.Templates OFF;

    -- 5.2 PIPs
    SET IDENTITY_INSERT pip.Sessions ON;
    INSERT INTO pip.Sessions (SessionId, EmployeeId, PositionTitle, DepartmentName,
                              L1ManagerId, L1PositionTitle, L2ManagerId, L2PositionTitle, StatusId,
                              PeriodStart, PeriodEnd, ReviewLength, DurationStart, DurationEnd,
                              FirstMonthEndReview, SecondMonthEndReview,
                              IsDeleted, CreatedBy, CreatedAt)
    SELECT pip_session_id, employee_id, position_title, department,
           l1_manager_id, l1_position_title, l2_manager_id, l2_position_title, status_id,
           pip_period_start, pip_period_end, CAST(pip_review_length AS DECIMAL(5,2)), pip_duration_start, pip_duration_end,
           first_month_end_review, second_month_end_review,
           ISNULL(is_deleted, 0), created_by, ISNULL(created_date, CAST(SYSDATETIMEOFFSET() AT TIME ZONE N'Singapore Standard Time' AS DATETIME))
    FROM #OldSessions;
    SET IDENTITY_INSERT pip.Sessions OFF;

    SET IDENTITY_INSERT pip.Issues ON;
    INSERT INTO pip.Issues (IssueId, SessionId, Issue, IssueDetails, CreatedAt)
    SELECT pip_issue_id, pip_session_id, pip_issue, pip_issue_details, ISNULL(created_date, CAST(SYSDATETIMEOFFSET() AT TIME ZONE N'Singapore Standard Time' AS DATETIME))
    FROM #OldIssues;
    SET IDENTITY_INSERT pip.Issues OFF;

    SET IDENTITY_INSERT pip.Signatures ON;
    INSERT INTO pip.Signatures (SignatureId, SessionId, Role, SignedByEmployeeId, Signature, SignedAt)
    SELECT signature_record_id, pip_session_id, Role, employee_id, signature, signed_at
    FROM #Signatures;
    SET IDENTITY_INSERT pip.Signatures OFF;

    -- 5.3 Weekly check-ins
    SET IDENTITY_INSERT pip.WeeklyCheckInLogs ON;
    INSERT INTO pip.WeeklyCheckInLogs (WeeklyCheckInId, SessionId, EmployeeId, ManagerId,
                                       EvaluationStart, EvaluationEnd, CheckInDate, WeeklyCheckoutDate,
                                       IsDeleted, CreatedBy, CreatedAt)
    SELECT id, pip_session_id, employee_id, manager_id,
           evaluation_start, evaluation_end, check_in_date, weekly_checkout_date,
           ISNULL(is_deleted, 0), created_by, ISNULL(created_date, CAST(SYSDATETIMEOFFSET() AT TIME ZONE N'Singapore Standard Time' AS DATETIME))
    FROM #OldCheckIns;
    SET IDENTITY_INSERT pip.WeeklyCheckInLogs OFF;

    -- new ids (this table did not exist in the old system)
    INSERT INTO pip.WeeklyCheckInSignatures (WeeklyCheckInId, Role, SignedByEmployeeId, Signature, SignedAt)
    SELECT WeeklyCheckInId, Role, SignedByEmployeeId, Signature, SignedAt
    FROM #CheckInSignatures
    ORDER BY WeeklyCheckInId, Role;

    SET IDENTITY_INSERT pip.ReviewObjectiveRecords ON;
    INSERT INTO pip.ReviewObjectiveRecords (ObjectiveRecordId, SessionId, WeeklyCheckInId, ObjectiveId, ObjectiveName,
                                            Notes, CreatedBy, CreatedAt)
    SELECT r.record_id, r.pip_session_id, r.weekly_check_in_id, r.objective_id, LTRIM(RTRIM(o.objective_name)),
           r.notes, r.created_by, ISNULL(r.created_date, CAST(SYSDATETIMEOFFSET() AT TIME ZONE N'Singapore Standard Time' AS DATETIME))
    FROM #OldObjectiveRecords r
    JOIN #OldObjectives o ON o.objective_id = r.objective_id;
    SET IDENTITY_INSERT pip.ReviewObjectiveRecords OFF;

    -- 5.4 Status (BR-PIP-004): needs the check-in signatures loaded above
    UPDATE s
    SET    s.Status = CASE WHEN EXISTS (SELECT 1 FROM pip.Signatures g
                                        WHERE g.SessionId = s.SessionId AND g.Role = N'Employee')
                            AND NOT EXISTS (SELECT 1 FROM pip.WeeklyCheckInLogs c
                                            WHERE c.SessionId = s.SessionId AND c.IsDeleted = 0
                                              AND NOT EXISTS (SELECT 1 FROM pip.WeeklyCheckInSignatures cs
                                                              WHERE cs.WeeklyCheckInId = c.WeeklyCheckInId
                                                                AND cs.Role = N'Employee'))
                           THEN N'Completed' ELSE N'Pending' END
    FROM   pip.Sessions s;

    COMMIT;
    PRINT N'PIP data loaded.';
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
SELECT N'pip_status -> Statuses' AS Mapping, (SELECT COUNT(*) FROM #OldStatuses) AS OldRows, (SELECT COUNT(*) FROM pip.Statuses) AS NewRows
UNION ALL SELECT N'pip_review_objectives -> ReviewObjectives', (SELECT COUNT(*) FROM #OldObjectives),       (SELECT COUNT(*) FROM pip.ReviewObjectives)
UNION ALL SELECT N'pip_templates -> Templates',                (SELECT COUNT(*) FROM #OldTemplates),        (SELECT COUNT(*) FROM pip.Templates)
UNION ALL SELECT N'pip_sessions -> Sessions',                  (SELECT COUNT(*) FROM #OldSessions),         (SELECT COUNT(*) FROM pip.Sessions)
UNION ALL SELECT N'pip_issues -> Issues',                      (SELECT COUNT(*) FROM #OldIssues),           (SELECT COUNT(*) FROM pip.Issues)
UNION ALL SELECT N'pip_signatures -> Signatures',              (SELECT COUNT(*) FROM #OldSignatures),       (SELECT COUNT(*) FROM pip.Signatures)
UNION ALL SELECT N'pip_weekly_checkin_logs -> WeeklyCheckInLogs', (SELECT COUNT(*) FROM #OldCheckIns),      (SELECT COUNT(*) FROM pip.WeeklyCheckInLogs)
UNION ALL SELECT N'check-in inline signatures -> WeeklyCheckInSignatures', (SELECT COUNT(*) FROM #CheckInSignatures), (SELECT COUNT(*) FROM pip.WeeklyCheckInSignatures)
UNION ALL SELECT N'pip_review_objective_records -> ReviewObjectiveRecords', (SELECT COUNT(*) FROM #OldObjectiveRecords), (SELECT COUNT(*) FROM pip.ReviewObjectiveRecords);

-- Known test data left out (step 2b)
SELECT TableName, COUNT(*) AS RowsLeftOut FROM #Skipped GROUP BY TableName ORDER BY TableName;
SELECT TableName, Id, Reason FROM #Skipped ORDER BY TableName, Id;

-- Warnings (loaded, but worth a look)
SELECT N'Review length had decimals that the old DECIMAL(18,0) column could not keep - the stored (rounded) value was copied' AS Warning,
       N'Check PIPs whose review length should be e.g. 1.5' AS Detail
WHERE EXISTS (SELECT 1 FROM #OldSessions WHERE pip_review_length IS NOT NULL)
UNION ALL
SELECT N'PIP has no DepartmentId (old table kept only the name)', CONCAT(COUNT(*), N' PIP(s)')
FROM pip.Sessions WHERE DepartmentId IS NULL HAVING COUNT(*) > 0
UNION ALL
SELECT N'Signature role was re-cased to Supervisor / Employee', CONCAT(COUNT(*), N' signature(s)')
FROM #Signatures WHERE OldRole COLLATE Latin1_General_BIN <> Role HAVING COUNT(*) > 0
UNION ALL
SELECT N'Created date was missing - migration time used', CONCAT(Cnt, N' row(s) in ', Tbl)
FROM (SELECT N'pip_sessions' AS Tbl, COUNT(*) AS Cnt FROM #OldSessions WHERE created_date IS NULL
      UNION ALL SELECT N'pip_issues',                   COUNT(*) FROM #OldIssues           WHERE created_date IS NULL
      UNION ALL SELECT N'pip_weekly_checkin_logs',      COUNT(*) FROM #OldCheckIns         WHERE created_date IS NULL
      UNION ALL SELECT N'pip_review_objective_records', COUNT(*) FROM #OldObjectiveRecords WHERE created_date IS NULL) x
WHERE Cnt > 0
UNION ALL
SELECT N'Reminder: Sessions.CreatedBy holds an EMPLOYEE id, WeeklyCheckInLogs.CreatedBy a USER id (as in the old system)', N'Handled in the cross-schema pass';
GO

SET NOEXEC OFF;   -- always last
GO


/* =============================================================================
   RESET  (commented out) - empties the pip tables to run again. Before go-live only.
   ============================================================================= */
/*
BEGIN TRAN;
    DELETE FROM pip.ReviewObjectiveRecords;
    DELETE FROM pip.WeeklyCheckInSignatures;
    DELETE FROM pip.WeeklyCheckInLogs;
    DELETE FROM pip.Signatures;
    DELETE FROM pip.Issues;
    DELETE FROM pip.Sessions;
    DELETE FROM pip.Templates;
    DELETE FROM pip.ReviewObjectives;
    DELETE FROM pip.Statuses;
COMMIT;
DBCC CHECKIDENT (N'pip.WeeklyCheckInSignatures', RESEED, 0);
GO
*/
