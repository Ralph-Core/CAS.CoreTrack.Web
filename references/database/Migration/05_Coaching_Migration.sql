/* =============================================================================
   CORETRACK - DATA MIGRATION 05: COACHING (cch)
   -----------------------------------------------------------------------------
   Target     : [cas.coretrack].cch   (structure: Database/Sql/Coaching_Schema.sql)
   Source     : old.<table> synonyms -> [cas.ops_portal].dbo on the old server
                (run 00_Migration_Setup.sql first)
   Needs      : Sql/Coaching_Schema.sql run on cas.coretrack (tables + the seeded
                4 categories / 19 checkbox items) and, on a database built before 2026-11-27,
                Manual/cch_align_1..3 (Sessions.Status, UX_Signatures_CoachingId_Role, cch.Attachments).
                The script stops otherwise. Attachment files are NOT migrated (ruling R4):
                Sessions.AttachmentFileName is filled, cch.Attachments stays empty.
   Prepared   : 2026-11-18

   Decisions (Ralph): old IDs kept (IDENTITY_INSERT); target tables empty before
   this runs; values copied as they are; one module at a time.

   Old (cas.ops_portal.dbo)            ->  New (cas.coretrack.cch)
   ----------------------------------      ------------------------------------------
   coaching_sessions (coaching_id)     ->  Sessions (CoachingId = old id; Status = Completed when the
                                            session has an employee signature, else Pending)
       15 checkbox bit columns          ->  ItemRecords: one row per ticked box (new ids),
       4 *_others_text columns          ->  ItemRecords: the section's "Others" item,
                                            text in Specifics (only when text is filled)
       (Campaign/Department never saved)->  DepartmentId / DepartmentName stay NULL
       is_deleted / distribution_* NULL ->  0
   coaching_signatures                 ->  Signatures (old ids; role copied as is;
                                            signed_at converted to DATETIME)
   coaching_templates (id)             ->  Templates (TemplateId = old id)

   Checkbox column -> cch.Items.ItemCode (seeded by Coaching_Schema.sql):
     ftc_quality_assurance  FTC_QUALITY_ASSURANCE     opc_monthly_scorecard   OPC_MONTHLY_SCORECARD
     ftc_peer_coaching      FTC_PEER_COACHING         opc_mishandled_cases    OPC_MISHANDLED_CASES
     ftc_side_by_side_...   FTC_SIDE_BY_SIDE_COACHING opc_audit_error         OPC_AUDIT_ERROR
     ftc_client_request_... FTC_CLIENT_REQUEST_COACHING opc_client_escalations OPC_CLIENT_ESCALATIONS
     ftc_others_text        FTC_OTHERS                opc_others_text         OPC_OTHERS
     hrv_ops_house_rules    HRV_OPS_HOUSE_RULES       pip_quality_assurance   PIP_QUALITY_ASSURANCE
     hrv_program_specific.. HRV_PROGRAM_SPECIFIC_RULES pip_monthly_scorecard  PIP_MONTHLY_SCORECARD
     hrv_training_coc       HRV_TRAINING_COC          pip_overall_performance PIP_OVERALL_PERFORMANCE
     hrv_core_coc_attend..  HRV_CORE_COC_ATTENDANCE   pip_others_text         PIP_OTHERS
     hrv_others_text        HRV_OTHERS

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
IF OBJECT_ID(N'old.coaching_sessions', N'SN') IS NULL
BEGIN
    RAISERROR (N'Synonyms in schema [old] not found. Run 00_Migration_Setup.sql first.', 16, 1);
    SET NOEXEC ON;
END
GO

IF OBJECT_ID(N'cch.Sessions', N'U') IS NULL OR OBJECT_ID(N'cch.Items', N'U') IS NULL
   OR COL_LENGTH(N'cch.Sessions', N'Status') IS NULL                                   -- cch_align_1
   OR NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'cch.Signatures')
                     AND name = N'UX_Signatures_CoachingId_Role')                          -- cch_align_2
   OR OBJECT_ID(N'cch.Attachments', N'U') IS NULL                                    -- cch_align_3
   OR (SELECT COUNT(*) FROM cch.Items WHERE ItemCode IN (
          N'FTC_QUALITY_ASSURANCE', N'FTC_PEER_COACHING', N'FTC_SIDE_BY_SIDE_COACHING', N'FTC_CLIENT_REQUEST_COACHING', N'FTC_OTHERS',
          N'OPC_MONTHLY_SCORECARD', N'OPC_MISHANDLED_CASES', N'OPC_AUDIT_ERROR', N'OPC_CLIENT_ESCALATIONS', N'OPC_OTHERS',
          N'HRV_OPS_HOUSE_RULES', N'HRV_PROGRAM_SPECIFIC_RULES', N'HRV_TRAINING_COC', N'HRV_CORE_COC_ATTENDANCE', N'HRV_OTHERS',
          N'PIP_QUALITY_ASSURANCE', N'PIP_MONTHLY_SCORECARD', N'PIP_OVERALL_PERFORMANCE', N'PIP_OTHERS')) <> 19
BEGIN
    RAISERROR (N'The cch tables (with Sessions.Status, cch.Attachments and the UX_Signatures_CoachingId_Role index) or their 19 seeded checkbox items are missing. Run Database/Sql/Coaching_Schema.sql, or Manual/cch_align_1..3 on an existing database, first.', 16, 1);
    SET NOEXEC ON;
END
GO

DECLARE @NotEmpty NVARCHAR(MAX) = N'';
SELECT @NotEmpty += t.TableName + N' (' + CAST(t.RowCnt AS NVARCHAR(20)) + N' rows)  '
FROM (VALUES
        (N'cch.Sessions',    (SELECT COUNT(*) FROM cch.Sessions)),
        (N'cch.Signatures',  (SELECT COUNT(*) FROM cch.Signatures)),
        (N'cch.ItemRecords', (SELECT COUNT(*) FROM cch.ItemRecords)),
        (N'cch.Attachments', (SELECT COUNT(*) FROM cch.Attachments)),
        (N'cch.Templates',   (SELECT COUNT(*) FROM cch.Templates))
     ) AS t (TableName, RowCnt)
WHERE t.RowCnt > 0;

IF @NotEmpty <> N''
BEGIN
    RAISERROR (N'These cch tables already have data: %s. The migration expects them empty (see the RESET block at the end).', 16, 1, @NotEmpty);
    SET NOEXEC ON;
END
GO


/* =============================================================================
   2. STAGE THE OLD ROWS  (linked-server reads, no transaction)
   ============================================================================= */
DROP TABLE IF EXISTS #OldSessions, #OldSignatures, #OldTemplates;

SELECT coaching_id, employee_id,
       ftc_quality_assurance, ftc_peer_coaching, ftc_side_by_side_coaching, ftc_client_request_coaching, ftc_others_text,
       opc_monthly_scorecard, opc_mishandled_cases, opc_audit_error, opc_client_escalations, opc_others_text,
       hrv_ops_house_rules, hrv_program_specific_rules, hrv_training_coc, hrv_core_coc_attendance, hrv_others_text,
       pip_quality_assurance, pip_monthly_scorecard, pip_overall_performance, pip_others_text,
       perf_concerns, start_doing, stop_doing, continue_doing, supervisor_notes,
       employee_response, employee_commitment,
       distribution_employee, distribution_supervisor, distribution_department,
       attachment_file_name, is_deleted, created_by, created_at, updated_by, updated_at
INTO   #OldSessions FROM old.coaching_sessions;

SELECT coaching_signature_id, coaching_id, role, signed_by_employee_id, signature,
       CAST(signed_at AS NVARCHAR(50)) AS signed_at_text,
       TRY_CONVERT(DATETIME, signed_at) AS SignedAt
INTO   #OldSignatures FROM old.coaching_signatures;

SELECT id, file_name, is_active
INTO   #OldTemplates FROM old.coaching_templates;

PRINT N'Old rows staged.';
SELECT N'coaching_sessions' AS OldTable, COUNT(*) AS RowsRead FROM #OldSessions
UNION ALL SELECT N'coaching_signatures', COUNT(*) FROM #OldSignatures
UNION ALL SELECT N'coaching_templates',  COUNT(*) FROM #OldTemplates;
GO


/* =============================================================================
   3. TRANSFORM  (checkbox columns -> one row per ticked item)
   ============================================================================= */
DROP TABLE IF EXISTS #Ticks;

SELECT  s.coaching_id, v.ItemCode, v.Specifics, s.created_by, s.created_at
INTO    #Ticks
FROM    #OldSessions s
CROSS APPLY (VALUES
    (N'FTC_QUALITY_ASSURANCE',       CASE WHEN s.ftc_quality_assurance       = 1 THEN 1 END, CAST(NULL AS NVARCHAR(MAX))),
    (N'FTC_PEER_COACHING',           CASE WHEN s.ftc_peer_coaching           = 1 THEN 1 END, NULL),
    (N'FTC_SIDE_BY_SIDE_COACHING',   CASE WHEN s.ftc_side_by_side_coaching   = 1 THEN 1 END, NULL),
    (N'FTC_CLIENT_REQUEST_COACHING', CASE WHEN s.ftc_client_request_coaching = 1 THEN 1 END, NULL),
    (N'FTC_OTHERS',                  CASE WHEN NULLIF(LTRIM(RTRIM(s.ftc_others_text)), N'') IS NOT NULL THEN 1 END, CAST(s.ftc_others_text AS NVARCHAR(MAX))),
    (N'OPC_MONTHLY_SCORECARD',       CASE WHEN s.opc_monthly_scorecard       = 1 THEN 1 END, NULL),
    (N'OPC_MISHANDLED_CASES',        CASE WHEN s.opc_mishandled_cases        = 1 THEN 1 END, NULL),
    (N'OPC_AUDIT_ERROR',             CASE WHEN s.opc_audit_error             = 1 THEN 1 END, NULL),
    (N'OPC_CLIENT_ESCALATIONS',      CASE WHEN s.opc_client_escalations      = 1 THEN 1 END, NULL),
    (N'OPC_OTHERS',                  CASE WHEN NULLIF(LTRIM(RTRIM(s.opc_others_text)), N'') IS NOT NULL THEN 1 END, CAST(s.opc_others_text AS NVARCHAR(MAX))),
    (N'HRV_OPS_HOUSE_RULES',         CASE WHEN s.hrv_ops_house_rules         = 1 THEN 1 END, NULL),
    (N'HRV_PROGRAM_SPECIFIC_RULES',  CASE WHEN s.hrv_program_specific_rules  = 1 THEN 1 END, NULL),
    (N'HRV_TRAINING_COC',            CASE WHEN s.hrv_training_coc            = 1 THEN 1 END, NULL),
    (N'HRV_CORE_COC_ATTENDANCE',     CASE WHEN s.hrv_core_coc_attendance     = 1 THEN 1 END, NULL),
    (N'HRV_OTHERS',                  CASE WHEN NULLIF(LTRIM(RTRIM(s.hrv_others_text)), N'') IS NOT NULL THEN 1 END, CAST(s.hrv_others_text AS NVARCHAR(MAX))),
    (N'PIP_QUALITY_ASSURANCE',       CASE WHEN s.pip_quality_assurance       = 1 THEN 1 END, NULL),
    (N'PIP_MONTHLY_SCORECARD',       CASE WHEN s.pip_monthly_scorecard       = 1 THEN 1 END, NULL),
    (N'PIP_OVERALL_PERFORMANCE',     CASE WHEN s.pip_overall_performance     = 1 THEN 1 END, NULL),
    (N'PIP_OTHERS',                  CASE WHEN NULLIF(LTRIM(RTRIM(s.pip_others_text)), N'') IS NOT NULL THEN 1 END, CAST(s.pip_others_text AS NVARCHAR(MAX)))
) AS v (ItemCode, Ticked, Specifics)
WHERE v.Ticked = 1;
GO


/* =============================================================================
   4. DATA CHECKS  (stop before loading)
   ============================================================================= */
DROP TABLE IF EXISTS #Issues;
CREATE TABLE #Issues (Issue NVARCHAR(200), Detail NVARCHAR(400));

INSERT INTO #Issues SELECT N'coaching_sessions: employee_id or created_by missing', CONCAT(N'coaching_id ', coaching_id)
FROM #OldSessions WHERE employee_id IS NULL OR created_by IS NULL;
INSERT INTO #Issues SELECT N'coaching_sessions: created_at missing', CONCAT(N'coaching_id ', coaching_id)
FROM #OldSessions WHERE created_at IS NULL;

INSERT INTO #Issues SELECT N'coaching_signatures: session missing / unknown', CONCAT(N'id ', g.coaching_signature_id, N', coaching_id ', g.coaching_id)
FROM #OldSignatures g WHERE NOT EXISTS (SELECT 1 FROM #OldSessions s WHERE s.coaching_id = g.coaching_id);
INSERT INTO #Issues SELECT N'coaching_signatures: role, signer or signature missing', CONCAT(N'id ', coaching_signature_id)
FROM #OldSignatures WHERE NULLIF(LTRIM(RTRIM(role)), N'') IS NULL OR signed_by_employee_id IS NULL OR signature IS NULL;
INSERT INTO #Issues SELECT N'coaching_signatures: signed_at missing or not a date (a signing time is not invented)',
       CONCAT(N'id ', coaching_signature_id, N': ', ISNULL(signed_at_text, N'NULL'))
FROM #OldSignatures WHERE SignedAt IS NULL;

-- cch.Signatures has a unique index on (CoachingId, Role); roles compared case-insensitively
-- ('employee' and 'Employee' collide), like Manual/cch_align_2. Resolve by hand in the old data
-- (or agree a narrow skip rule with Ralph); nothing is deleted here.
INSERT INTO #Issues SELECT N'coaching_signatures: same role signed twice on a session',
       CONCAT(N'coaching_id ', coaching_id, N', role ', MIN(role), N' (ids ', STRING_AGG(CAST(coaching_signature_id AS NVARCHAR(20)), N', '), N')')
FROM #OldSignatures
WHERE role IS NOT NULL
GROUP BY coaching_id, role COLLATE Latin1_General_CI_AS
HAVING COUNT(*) > 1;

INSERT INTO #Issues SELECT N'coaching_templates: file_name missing', CONCAT(N'id ', id)
FROM #OldTemplates WHERE NULLIF(LTRIM(RTRIM(file_name)), N'') IS NULL;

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

    SET IDENTITY_INSERT cch.Templates ON;
    INSERT INTO cch.Templates (TemplateId, FileName, IsActive)
    SELECT id, file_name, ISNULL(is_active, 1) FROM #OldTemplates;
    SET IDENTITY_INSERT cch.Templates OFF;

    SET IDENTITY_INSERT cch.Sessions ON;
    INSERT INTO cch.Sessions (CoachingId, EmployeeId, DepartmentId, DepartmentName,
                              PerfConcerns, StartDoing, StopDoing, ContinueDoing, SupervisorNotes,
                              EmployeeResponse, EmployeeCommitment,
                              DistributionEmployee, DistributionSupervisor, DistributionDepartment,
                              AttachmentFileName, Status, IsDeleted, CreatedBy, CreatedAt, UpdatedBy, UpdatedAt)
    SELECT coaching_id, employee_id, NULL, NULL,
           perf_concerns, start_doing, stop_doing, continue_doing, supervisor_notes,
           employee_response, employee_commitment,
           ISNULL(distribution_employee, 0), ISNULL(distribution_supervisor, 0), ISNULL(distribution_department, 0),
           attachment_file_name,
           CASE WHEN EXISTS (SELECT 1 FROM #OldSignatures g
                             WHERE g.coaching_id = #OldSessions.coaching_id
                               AND g.role COLLATE Latin1_General_CI_AS = N'employee')
                THEN N'Completed' ELSE N'Pending' END,
           ISNULL(is_deleted, 0), created_by, created_at, updated_by, updated_at
    FROM #OldSessions;
    SET IDENTITY_INSERT cch.Sessions OFF;

    SET IDENTITY_INSERT cch.Signatures ON;
    INSERT INTO cch.Signatures (CoachingSignatureId, CoachingId, Role, SignedByEmployeeId, Signature, SignedAt)
    SELECT coaching_signature_id, coaching_id, role, signed_by_employee_id, signature, SignedAt
    FROM #OldSignatures;
    SET IDENTITY_INSERT cch.Signatures OFF;

    -- Ticked checkboxes (new ids: this table did not exist before)
    INSERT INTO cch.ItemRecords (CoachingId, CoachingCategoryId, CoachingItemId, Specifics, CreatedBy, CreatedAt)
    SELECT t.coaching_id, i.CoachingCategoryId, i.CoachingItemId, t.Specifics, t.created_by, t.created_at
    FROM #Ticks t
    JOIN cch.Items i ON i.ItemCode = t.ItemCode
    ORDER BY t.coaching_id, i.CoachingCategoryId, i.DisplayOrder;

    COMMIT;
    PRINT N'Coaching data loaded.';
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
SELECT N'coaching_sessions -> Sessions' AS Mapping, (SELECT COUNT(*) FROM #OldSessions) AS OldRows, (SELECT COUNT(*) FROM cch.Sessions) AS NewRows
UNION ALL SELECT N'coaching_signatures -> Signatures',  (SELECT COUNT(*) FROM #OldSignatures), (SELECT COUNT(*) FROM cch.Signatures)
UNION ALL SELECT N'coaching_templates -> Templates',    (SELECT COUNT(*) FROM #OldTemplates),  (SELECT COUNT(*) FROM cch.Templates)
UNION ALL SELECT N'ticked checkboxes -> ItemRecords',   (SELECT COUNT(*) FROM #Ticks),         (SELECT COUNT(*) FROM cch.ItemRecords);

-- Ticks per checkbox (old ticked count vs new rows)
SELECT c.CategoryCode, i.ItemCode, i.ItemName,
       (SELECT COUNT(*) FROM #Ticks t WHERE t.ItemCode = i.ItemCode)                AS OldTicked,
       (SELECT COUNT(*) FROM cch.ItemRecords r WHERE r.CoachingItemId = i.CoachingItemId) AS NewRows
FROM cch.Items i
JOIN cch.Categories c ON c.CoachingCategoryId = i.CoachingCategoryId
ORDER BY c.DisplayOrder, i.DisplayOrder;

-- Warnings (loaded, but worth a look)
SELECT N'Session has no ticked checkbox and no Others text' AS Warning, CONCAT(COUNT(*), N' session(s)') AS Detail
FROM #OldSessions s WHERE NOT EXISTS (SELECT 1 FROM #Ticks t WHERE t.coaching_id = s.coaching_id) HAVING COUNT(*) > 0
UNION ALL
SELECT N'Session DepartmentId / DepartmentName left NULL (the old form never saved the campaign)', CONCAT(COUNT(*), N' session(s)')
FROM cch.Sessions WHERE DepartmentId IS NULL HAVING COUNT(*) > 0
UNION ALL
SELECT N'Signature roles found (copied as they are)', STRING_AGG(CONCAT(r.role, N' x', r.Cnt), N', ')
FROM (SELECT role, COUNT(*) AS Cnt FROM #OldSignatures GROUP BY role) r;
GO

SET NOEXEC OFF;   -- always last
GO


/* =============================================================================
   RESET  (commented out) - empties the migrated cch tables to run again.
   Keeps the seeded Categories / Items / CategoryItemMap. Before go-live only.
   ============================================================================= */
/*
BEGIN TRAN;
    DELETE FROM cch.ItemRecords;
    DELETE FROM cch.Signatures;
    DELETE FROM cch.Attachments;
    DELETE FROM cch.Sessions;
    DELETE FROM cch.Templates;
COMMIT;
DBCC CHECKIDENT (N'cch.ItemRecords', RESEED, 0);
GO
*/
