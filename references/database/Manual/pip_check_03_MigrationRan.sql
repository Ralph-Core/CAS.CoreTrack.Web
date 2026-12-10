/* =============================================================================
   CORETRACK - CHECK: HAS Migration/03_PIP_Migration.sql RUN ON THIS DATABASE?
   -----------------------------------------------------------------------------
   Database : [cas.coretrack]  (run on the dev server .4 - or any copy)
   READ ONLY: no table is written; only #temp tables are used.

   Part A  works on its own: row counts and fingerprints that only migration
           03 leaves behind (old ids kept, known test data absent, check-in
           signatures split into their own table, ObjectiveName snapshot).
   Part B  runs only if the [old] synonyms from 00_Migration_Setup.sql exist
           (linked server to [cas.ops_portal]): compares old vs new row by id,
           after leaving out the same known test data 03 leaves out
           (PIP session 1; check-ins 2, 12, 13, 14; everything attached).
   Part C  says whether pip_align_1 (Status column) has run, and the
           Pending / Completed split if it has.

   Read the last result set (VERDICT) first.
   ============================================================================= */

USE [cas.coretrack];
GO
SET NOCOUNT ON;
GO

DROP TABLE IF EXISTS #Check;
CREATE TABLE #Check
(
    Part     CHAR(1)        NOT NULL,
    Seq      INT            NOT NULL,
    CheckFor NVARCHAR(200)  NOT NULL,
    Expected NVARCHAR(100)  NULL,
    Actual   NVARCHAR(100)  NULL,
    Outcome  NVARCHAR(10)   NOT NULL      -- OK / FAIL / INFO / SKIP
);
GO

/* =============================================================================
   PART A - fingerprints in the pip tables
   ============================================================================= */
IF SCHEMA_ID(N'pip') IS NULL OR OBJECT_ID(N'pip.Sessions', N'U') IS NULL
BEGIN
    INSERT INTO #Check VALUES ('A', 1, N'pip schema and pip.Sessions exist', N'yes', N'no', N'FAIL');
END
ELSE
BEGIN
    DECLARE @Sessions INT        = (SELECT COUNT(*) FROM pip.Sessions);
    DECLARE @CheckIns INT        = (SELECT COUNT(*) FROM pip.WeeklyCheckInLogs);
    DECLARE @CheckInSigs INT     = (SELECT COUNT(*) FROM pip.WeeklyCheckInSignatures);
    DECLARE @ObjRecords INT      = (SELECT COUNT(*) FROM pip.ReviewObjectiveRecords);
    DECLARE @ObjNameBlank INT    = (SELECT COUNT(*) FROM pip.ReviewObjectiveRecords WHERE NULLIF(LTRIM(RTRIM(ObjectiveName)), N'') IS NULL);
    DECLARE @Statuses INT        = (SELECT COUNT(*) FROM pip.Statuses);
    DECLARE @Objectives INT      = (SELECT COUNT(*) FROM pip.ReviewObjectives);
    DECLARE @Issues INT          = (SELECT COUNT(*) FROM pip.Issues);
    DECLARE @PipSigs INT         = (SELECT COUNT(*) FROM pip.Signatures);
    DECLARE @HasSession1 BIT     = CASE WHEN EXISTS (SELECT 1 FROM pip.Sessions WHERE SessionId = 1) THEN 1 ELSE 0 END;
    DECLARE @TestCheckIns INT    = (SELECT COUNT(*) FROM pip.WeeklyCheckInLogs WHERE WeeklyCheckInId IN (2, 12, 13, 14));

    INSERT INTO #Check (Part, Seq, CheckFor, Expected, Actual, Outcome) VALUES
      ('A', 1,  N'pip.Sessions rows',                 N'> 0',  CAST(@Sessions AS NVARCHAR(20)),   CASE WHEN @Sessions > 0 THEN N'OK' ELSE N'FAIL' END),
      ('A', 2,  N'pip.Issues rows',                   N'> 0',  CAST(@Issues AS NVARCHAR(20)),     CASE WHEN @Issues > 0 THEN N'OK' ELSE N'FAIL' END),
      ('A', 3,  N'pip.Signatures rows',               N'> 0',  CAST(@PipSigs AS NVARCHAR(20)),    CASE WHEN @PipSigs > 0 THEN N'OK' ELSE N'FAIL' END),
      ('A', 4,  N'pip.WeeklyCheckInLogs rows',        N'> 0',  CAST(@CheckIns AS NVARCHAR(20)),   CASE WHEN @CheckIns > 0 THEN N'OK' ELSE N'INFO' END),
      ('A', 5,  N'pip.WeeklyCheckInSignatures rows (split out of the old inline columns by 03)',
                                                      N'> 0 when check-ins exist', CAST(@CheckInSigs AS NVARCHAR(20)),
                                                      CASE WHEN @CheckIns = 0 OR @CheckInSigs > 0 THEN N'OK' ELSE N'FAIL' END),
      ('A', 6,  N'pip.ReviewObjectiveRecords rows',   N'> 0 when check-ins exist', CAST(@ObjRecords AS NVARCHAR(20)),
                                                      CASE WHEN @CheckIns = 0 OR @ObjRecords > 0 THEN N'OK' ELSE N'FAIL' END),
      ('A', 7,  N'ReviewObjectiveRecords with a blank ObjectiveName snapshot', N'0', CAST(@ObjNameBlank AS NVARCHAR(20)),
                                                      CASE WHEN @ObjNameBlank = 0 THEN N'OK' ELSE N'FAIL' END),
      ('A', 8,  N'pip.Statuses rows (copied from pip_status)',           N'> 0', CAST(@Statuses AS NVARCHAR(20)),   CASE WHEN @Statuses > 0 THEN N'OK' ELSE N'FAIL' END),
      ('A', 9,  N'pip.ReviewObjectives rows (copied from pip_review_objectives)', N'> 0 (6 expected)', CAST(@Objectives AS NVARCHAR(20)), CASE WHEN @Objectives > 0 THEN N'OK' ELSE N'FAIL' END),
      ('A', 10, N'Known test PIP session 1 left out',  N'absent', CASE WHEN @HasSession1 = 1 THEN N'present' ELSE N'absent' END,
                                                      CASE WHEN @HasSession1 = 1 THEN N'FAIL' ELSE N'OK' END),
      ('A', 11, N'Known test check-ins 2, 12, 13, 14 left out', N'0 present', CONCAT(@TestCheckIns, N' present'),
                                                      CASE WHEN @TestCheckIns > 0 THEN N'FAIL' ELSE N'OK' END),
      ('A', 12, N'SessionId range (03 keeps the old ids)', N'old ids', NULL, N'INFO'),
      ('A', 13, N'Sessions.CreatedAt range',          N'old dates', NULL, N'INFO');
END
GO

-- (separate statements keep Part A simple when pip.Sessions is empty)
IF OBJECT_ID(N'pip.Sessions', N'U') IS NOT NULL
BEGIN
    UPDATE #Check
    SET Actual = CONCAT((SELECT MIN(SessionId) FROM pip.Sessions), N' .. ', (SELECT MAX(SessionId) FROM pip.Sessions))
    WHERE Part = 'A' AND Seq = 12;

    UPDATE #Check
    SET Actual = CONCAT(CONVERT(NVARCHAR(10), (SELECT MIN(CreatedAt) FROM pip.Sessions), 23), N' .. ',
                        CONVERT(NVARCHAR(10), (SELECT MAX(CreatedAt) FROM pip.Sessions), 23))
    WHERE Part = 'A' AND Seq = 13;
END
GO

/* =============================================================================
   PART B - old vs new, id by id (needs the [old] synonyms / linked server)
   ============================================================================= */
IF OBJECT_ID(N'old.pip_sessions', N'SN') IS NULL
BEGIN
    INSERT INTO #Check VALUES ('B', 0, N'old.* synonyms (00_Migration_Setup.sql) - old vs new comparison', N'present', N'missing', N'SKIP');
END
ELSE IF OBJECT_ID(N'pip.Sessions', N'U') IS NOT NULL
BEGIN
    BEGIN TRY
        DROP TABLE IF EXISTS #OldS, #OldC, #OldI, #OldG, #OldR, #OldSt, #OldO, #OldT;

        -- one remote read per table; same left-out rules as 03 step 2b
        SELECT pip_session_id AS Id INTO #OldS FROM old.pip_sessions WHERE pip_session_id <> 1;
        SELECT id AS Id, pip_session_id AS SessionId,
               CASE WHEN NULLIF(LTRIM(RTRIM(employee_signature)), N'') IS NOT NULL THEN 1 ELSE 0 END AS HasEmp,
               CASE WHEN NULLIF(LTRIM(RTRIM(CAST(manager_signature AS NVARCHAR(MAX)))), N'') IS NOT NULL THEN 1 ELSE 0 END AS HasMgr
        INTO #OldC FROM old.pip_weekly_checkin_logs
        WHERE id NOT IN (2, 12, 13, 14) AND pip_session_id <> 1;
        SELECT pip_issue_id AS Id INTO #OldI FROM old.pip_issues WHERE pip_session_id <> 1;
        SELECT signature_record_id AS Id INTO #OldG FROM old.pip_signatures WHERE pip_session_id <> 1;
        SELECT record_id AS Id INTO #OldR FROM old.pip_review_objective_records
        WHERE pip_session_id <> 1 AND weekly_check_in_id NOT IN (2, 12, 13, 14);
        SELECT status_id AS Id INTO #OldSt FROM old.pip_status;
        SELECT objective_id AS Id INTO #OldO FROM old.pip_review_objectives;
        SELECT template_id AS Id INTO #OldT FROM old.pip_templates;

        ;WITH Pairs AS (
            SELECT 1 AS Seq, N'pip_sessions -> Sessions' AS T,
                   (SELECT COUNT(*) FROM #OldS) AS OldKept,
                   (SELECT COUNT(*) FROM #OldS o WHERE NOT EXISTS (SELECT 1 FROM pip.Sessions n WHERE n.SessionId = o.Id)) AS Missing,
                   (SELECT COUNT(*) FROM pip.Sessions n WHERE NOT EXISTS (SELECT 1 FROM #OldS o WHERE o.Id = n.SessionId)) AS Extra
            UNION ALL SELECT 2, N'pip_issues -> Issues', (SELECT COUNT(*) FROM #OldI),
                   (SELECT COUNT(*) FROM #OldI o WHERE NOT EXISTS (SELECT 1 FROM pip.Issues n WHERE n.IssueId = o.Id)),
                   (SELECT COUNT(*) FROM pip.Issues n WHERE NOT EXISTS (SELECT 1 FROM #OldI o WHERE o.Id = n.IssueId))
            UNION ALL SELECT 3, N'pip_signatures -> Signatures', (SELECT COUNT(*) FROM #OldG),
                   (SELECT COUNT(*) FROM #OldG o WHERE NOT EXISTS (SELECT 1 FROM pip.Signatures n WHERE n.SignatureId = o.Id)),
                   (SELECT COUNT(*) FROM pip.Signatures n WHERE NOT EXISTS (SELECT 1 FROM #OldG o WHERE o.Id = n.SignatureId))
            UNION ALL SELECT 4, N'pip_weekly_checkin_logs -> WeeklyCheckInLogs', (SELECT COUNT(*) FROM #OldC),
                   (SELECT COUNT(*) FROM #OldC o WHERE NOT EXISTS (SELECT 1 FROM pip.WeeklyCheckInLogs n WHERE n.WeeklyCheckInId = o.Id)),
                   (SELECT COUNT(*) FROM pip.WeeklyCheckInLogs n WHERE NOT EXISTS (SELECT 1 FROM #OldC o WHERE o.Id = n.WeeklyCheckInId))
            UNION ALL SELECT 5, N'inline check-in signatures -> WeeklyCheckInSignatures (migrated check-ins only)',
                   (SELECT SUM(HasEmp) + SUM(HasMgr) FROM #OldC),
                   -- signatures the old row had but the new table lacks
                   (SELECT COUNT(*) FROM #OldC o WHERE o.HasEmp = 1 AND NOT EXISTS (SELECT 1 FROM pip.WeeklyCheckInSignatures n WHERE n.WeeklyCheckInId = o.Id AND n.Role = N'Employee'))
                 + (SELECT COUNT(*) FROM #OldC o WHERE o.HasMgr = 1 AND NOT EXISTS (SELECT 1 FROM pip.WeeklyCheckInSignatures n WHERE n.WeeklyCheckInId = o.Id AND n.Role = N'Manager')),
                   -- signatures on migrated check-ins that the old row did not have (e.g. signed in CoreTrack since)
                   (SELECT COUNT(*) FROM pip.WeeklyCheckInSignatures n JOIN #OldC o ON o.Id = n.WeeklyCheckInId
                    WHERE (n.Role = N'Employee' AND o.HasEmp = 0) OR (n.Role = N'Manager' AND o.HasMgr = 0))
            UNION ALL SELECT 6, N'pip_review_objective_records -> ReviewObjectiveRecords', (SELECT COUNT(*) FROM #OldR),
                   (SELECT COUNT(*) FROM #OldR o WHERE NOT EXISTS (SELECT 1 FROM pip.ReviewObjectiveRecords n WHERE n.ObjectiveRecordId = o.Id)),
                   (SELECT COUNT(*) FROM pip.ReviewObjectiveRecords n WHERE NOT EXISTS (SELECT 1 FROM #OldR o WHERE o.Id = n.ObjectiveRecordId))
            UNION ALL SELECT 7, N'pip_status -> Statuses', (SELECT COUNT(*) FROM #OldSt),
                   (SELECT COUNT(*) FROM #OldSt o WHERE NOT EXISTS (SELECT 1 FROM pip.Statuses n WHERE n.StatusId = o.Id)),
                   (SELECT COUNT(*) FROM pip.Statuses n WHERE NOT EXISTS (SELECT 1 FROM #OldSt o WHERE o.Id = n.StatusId))
            UNION ALL SELECT 8, N'pip_review_objectives -> ReviewObjectives', (SELECT COUNT(*) FROM #OldO),
                   (SELECT COUNT(*) FROM #OldO o WHERE NOT EXISTS (SELECT 1 FROM pip.ReviewObjectives n WHERE n.ObjectiveId = o.Id)),
                   (SELECT COUNT(*) FROM pip.ReviewObjectives n WHERE NOT EXISTS (SELECT 1 FROM #OldO o WHERE o.Id = n.ObjectiveId))
            UNION ALL SELECT 9, N'pip_templates -> Templates', (SELECT COUNT(*) FROM #OldT),
                   (SELECT COUNT(*) FROM #OldT o WHERE NOT EXISTS (SELECT 1 FROM pip.Templates n WHERE n.TemplateId = o.Id)),
                   (SELECT COUNT(*) FROM pip.Templates n WHERE NOT EXISTS (SELECT 1 FROM #OldT o WHERE o.Id = n.TemplateId))
        )
        INSERT INTO #Check (Part, Seq, CheckFor, Expected, Actual, Outcome)
        SELECT 'B', Seq, T,
               CONCAT(OldKept, N' old (kept) - all present'),
               CONCAT(OldKept - Missing, N' present, ', Missing, N' missing, ', Extra, N' new-only'),
               CASE WHEN OldKept = 0 THEN N'INFO'
                    WHEN Missing = 0 THEN N'OK'
                    WHEN Missing = OldKept THEN N'FAIL'
                    ELSE N'FAIL' END
        FROM Pairs;
        -- "new-only" rows are normal when PIPs were created or signed in CoreTrack after the migration.
    END TRY
    BEGIN CATCH
        INSERT INTO #Check VALUES ('B', 0, N'Reading the old database through old.* failed: ' + LEFT(ERROR_MESSAGE(), 150), N'readable', N'error', N'SKIP');
    END CATCH
END
GO

/* =============================================================================
   PART C - pip_align_1 (Status column)
   ============================================================================= */
IF COL_LENGTH(N'pip.Sessions', N'Status') IS NULL
BEGIN
    INSERT INTO #Check VALUES ('C', 1, N'pip.Sessions.Status column (Manual/pip_align_1_SessionStatus.sql)', N'present', N'missing - run pip_align_1', N'INFO');
END
ELSE
BEGIN
    -- dynamic: the column may not exist when this batch is compiled on an older database
    EXEC (N'
    INSERT INTO #Check (Part, Seq, CheckFor, Expected, Actual, Outcome)
    SELECT ''C'', 1, N''pip.Sessions.Status column (Manual/pip_align_1_SessionStatus.sql)'', N''present'', N''present'', N''OK''
    UNION ALL
    SELECT ''C'', 2, N''Status split (live PIPs)'', NULL,
           CONCAT(SUM(CASE WHEN Status = N''Pending'' THEN 1 ELSE 0 END), N'' Pending, '',
                  SUM(CASE WHEN Status = N''Completed'' THEN 1 ELSE 0 END), N'' Completed''), N''INFO''
    FROM pip.Sessions WHERE IsDeleted = 0
    UNION ALL
    SELECT ''C'', 3, N''Status agrees with BR-PIP-004 (employee signed the PIP and every live check-in)'', N''0 mismatches'',
           CONCAT(COUNT(*), N'' mismatches''), CASE WHEN COUNT(*) = 0 THEN N''OK'' ELSE N''FAIL'' END
    FROM pip.Sessions s
    WHERE s.Status <> CASE WHEN EXISTS (SELECT 1 FROM pip.Signatures g WHERE g.SessionId = s.SessionId AND g.Role = N''Employee'')
                            AND NOT EXISTS (SELECT 1 FROM pip.WeeklyCheckInLogs c
                                            WHERE c.SessionId = s.SessionId AND c.IsDeleted = 0
                                              AND NOT EXISTS (SELECT 1 FROM pip.WeeklyCheckInSignatures cs
                                                              WHERE cs.WeeklyCheckInId = c.WeeklyCheckInId AND cs.Role = N''Employee''))
                           THEN N''Completed'' ELSE N''Pending'' END;');
END
GO

/* =============================================================================
   RESULTS
   ============================================================================= */
SELECT Part, Seq, CheckFor, Expected, Actual, Outcome
FROM #Check
ORDER BY Part, Seq;

-- VERDICT
DECLARE @AFail INT = (SELECT COUNT(*) FROM #Check WHERE Part = 'A' AND Outcome = N'FAIL');
DECLARE @BRan  BIT = CASE WHEN EXISTS (SELECT 1 FROM #Check WHERE Part = 'B' AND Outcome <> N'SKIP') THEN 1 ELSE 0 END;
DECLARE @BFail INT = (SELECT COUNT(*) FROM #Check WHERE Part = 'B' AND Outcome = N'FAIL');
DECLARE @NoRows BIT = CASE WHEN EXISTS (SELECT 1 FROM #Check WHERE Part = 'A' AND Seq = 1 AND Outcome = N'FAIL') THEN 1 ELSE 0 END;

SELECT CASE
           WHEN @NoRows = 1
               THEN N'NOT RUN - pip.Sessions is missing or empty. Run 00_Migration_Setup.sql, pip_align_1, then 03_PIP_Migration.sql.'
           WHEN @BRan = 1 AND @BFail = 0 AND @AFail = 0
               THEN N'RAN - every kept old row is in the pip tables, the known test data is absent, and the fingerprints match.'
           WHEN @BRan = 1
               THEN N'INCOMPLETE - rows are missing (see Part B / Part A FAIL rows). 03 may have stopped part-way or the old data changed since.'
           WHEN @AFail = 0
               THEN N'VERY LIKELY RAN - fingerprints match (old ids, test data absent, signatures split, snapshots filled). Old-vs-new comparison skipped: no old.* synonyms.'
           ELSE N'DOUBTFUL - data exists but some fingerprints fail (see Part A FAIL rows); it may have been entered another way.'
       END AS Verdict,
       CASE WHEN COL_LENGTH(N'pip.Sessions', N'Status') IS NULL
            THEN N'pip_align_1 NOT yet run (Status column missing) - run it before testing PIP.'
            ELSE N'pip_align_1 has run (Status column present).' END AS StatusColumn;
GO

DROP TABLE IF EXISTS #Check, #OldS, #OldC, #OldI, #OldG, #OldR, #OldSt, #OldO, #OldT;
GO
