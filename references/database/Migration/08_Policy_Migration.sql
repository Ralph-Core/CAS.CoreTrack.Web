/* =============================================================================
   CORETRACK - DATA MIGRATION 08: POLICIES (pol)
   -----------------------------------------------------------------------------
   Target     : [cas.coretrack].pol   (structure: Sql/Policy_Schema.sql)
   Source     : old.<table> synonyms -> [cas.ops_portal].dbo on the old server
                (run 00_Migration_Setup.sql first; it already creates the five policy_* synonyms)
   Needs      : Sql/Policy_Schema.sql run on cas.coretrack (tables + the seeded 'Management' role)
                and, on a database built before 2026-12-02, Manual/pol_align_1_StoredFileName.sql
                (pol.Documents.StoredFileName). The script stops otherwise.
   Prepared   : 2026-12-02   (Plan 06, Task 2, ruling R17)
   Run before : Plan 11 go-live. Files are NOT copied by this script: see 08_Policy_Files_Copy.ps1.

   Decisions (Ralph): old IDs kept (IDENTITY_INSERT); target tables empty before this runs;
   values copied as they are; one module at a time. Nothing is deleted from the old database.

   Old (cas.ops_portal.dbo)                   ->  New (cas.coretrack.pol)
   -----------------------------------------      ----------------------------------------------
   policy_document_templates                  ->  Documents
       document_template_id / _name / _file       DocumentId (old id) / DocumentName / FileName (the old
                                                  ORIGINAL file name, kept exactly, NOT trimmed: the copy
                                                  script looks for that name on disk); StoredFileName stays NULL until
                                                  08_Policy_Files_Copy.ps1 + its generated .sql run
       created_by (NVARCHAR(50) in the old DB)    CreatedBy INT (must be a whole number)
       created_date NULL                          the migration time (counted in the report)
   policy_document_permissions                ->  DocumentPermissions (old ids; ScopeLevel is computed)
   policy_employee_acknowledgments            ->  Acknowledgments (old ids; sign_at -> SignedAt)
   policy_management_signatures               ->  ManagementSignatures (old ids; role text -> ManagementRoleId
                                                  by RoleCode, case-insensitive; text with no matching role is
                                                  NOT inserted, it is listed in the report)
   policy_employee_admin_signatures           ->  EmployeeAdminSignatures (old ids)
   (none)                                         DocumentManagementRoleMap stays EMPTY: no rows means the
                                                  single role 'Management' applies, as today (Plan 06 R6)

   Who-columns and ids (checked against ADR 0010 and the earlier migrations, 2026-12-02)
     The old portal wrote User.GetUserId() into policy_employee_acknowledgments.employee_id and into the
     created_by columns. ADR 0010: login id = HRIS EmployeeId for every employee login (Ralph, 2026-11-24),
     and migrations 05/06/07 copy these columns as they are. So NO id conversion is done here either.
     Where the new column literally says "User" (SignedByUserId) the old signed_by_user_id is copied.
     Open item (as PIP's open question (ag)): a client login (user_type 2) would break the equality.
     Whether every migrated employee id exists in HRIS is NOT checked here (no HRIS access): that is the
     cross-schema pass.

   Steps: 1 pre-flight  2 stage  3 transform  4 data checks  5 load  6 report
   Run the whole file in ONE query window/session. If it stops at step 1 or 4,
   nothing was written - fix the cause and run the whole file again.
   Needs QUOTED_IDENTIFIER / ANSI_NULLS ON (set below); run with sqlcmd -I.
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
IF OBJECT_ID(N'old.policy_document_templates', N'SN') IS NULL
   OR OBJECT_ID(N'old.policy_document_permissions', N'SN') IS NULL
   OR OBJECT_ID(N'old.policy_employee_acknowledgments', N'SN') IS NULL
   OR OBJECT_ID(N'old.policy_management_signatures', N'SN') IS NULL
   OR OBJECT_ID(N'old.policy_employee_admin_signatures', N'SN') IS NULL
BEGIN
    RAISERROR (N'Synonyms in schema [old] not found. Run 00_Migration_Setup.sql first.', 16, 1);
    SET NOEXEC ON;
END
GO

IF OBJECT_ID(N'pol.Documents', N'U') IS NULL OR OBJECT_ID(N'pol.ManagementRoles', N'U') IS NULL
   OR OBJECT_ID(N'pol.DocumentPermissions', N'U') IS NULL OR OBJECT_ID(N'pol.Acknowledgments', N'U') IS NULL
   OR OBJECT_ID(N'pol.ManagementSignatures', N'U') IS NULL OR OBJECT_ID(N'pol.EmployeeAdminSignatures', N'U') IS NULL
   OR COL_LENGTH(N'pol.Documents', N'StoredFileName') IS NULL                                   -- pol_align_1
   OR NOT EXISTS (SELECT 1 FROM pol.ManagementRoles WHERE RoleCode = N'Management')
BEGIN
    RAISERROR (N'The pol tables (with Documents.StoredFileName) or the seeded ''Management'' role are missing. Run Sql/Policy_Schema.sql, or Manual/pol_align_1_StoredFileName.sql on an existing database, first.', 16, 1);
    SET NOEXEC ON;
END
GO

DECLARE @NotEmpty NVARCHAR(MAX) = N'';
SELECT @NotEmpty += t.TableName + N' (' + CAST(t.RowCnt AS NVARCHAR(20)) + N' rows)  '
FROM (VALUES
        (N'pol.Documents',                (SELECT COUNT(*) FROM pol.Documents)),
        (N'pol.DocumentManagementRoleMap',(SELECT COUNT(*) FROM pol.DocumentManagementRoleMap)),
        (N'pol.DocumentPermissions',      (SELECT COUNT(*) FROM pol.DocumentPermissions)),
        (N'pol.Acknowledgments',          (SELECT COUNT(*) FROM pol.Acknowledgments)),
        (N'pol.ManagementSignatures',     (SELECT COUNT(*) FROM pol.ManagementSignatures)),
        (N'pol.EmployeeAdminSignatures',  (SELECT COUNT(*) FROM pol.EmployeeAdminSignatures))
     ) AS t (TableName, RowCnt)
WHERE t.RowCnt > 0;

IF @NotEmpty <> N''
BEGIN
    RAISERROR (N'These pol tables already have data: %s. The migration expects them empty (see the RESET block at the end).', 16, 1, @NotEmpty);
    SET NOEXEC ON;
END
GO


/* =============================================================================
   2. STAGE THE OLD ROWS  (linked-server reads, no transaction)
   ============================================================================= */
DROP TABLE IF EXISTS #OldDocuments, #OldPermissions, #OldAcks, #OldMgmtSigs, #OldAdminSigs;

SELECT document_template_id, document_template_name, document_template_file,
       CAST(created_by AS NVARCHAR(50))   AS created_by_text,
       TRY_CONVERT(INT, created_by)       AS CreatedBy,
       created_date, is_deleted
INTO   #OldDocuments FROM old.policy_document_templates;

SELECT permission_id, document_id, department_id, team_id, employee_id,
       CAST(created_by AS NVARCHAR(50))   AS created_by_text,
       TRY_CONVERT(INT, created_by)       AS CreatedBy,
       created_date
INTO   #OldPermissions FROM old.policy_document_permissions;

SELECT employee_acknowledgement_id, document_id, employee_id, employee_signature,
       CAST(sign_at AS NVARCHAR(50)) AS sign_at_text,
       TRY_CONVERT(DATETIME, sign_at) AS SignedAt
INTO   #OldAcks FROM old.policy_employee_acknowledgments;

SELECT management_signature_id, document_id, role, signature, signed_by_user_id, signed_by_employee_id, signed_by_name,
       CAST(signed_at AS NVARCHAR(50)) AS signed_at_text,
       TRY_CONVERT(DATETIME, signed_at) AS SignedAt,
       is_deleted
INTO   #OldMgmtSigs FROM old.policy_management_signatures;

SELECT admin_signature_id, document_id, employee_id, signature, signed_by_user_id, signed_by_employee_id, signed_by_name,
       CAST(signed_at AS NVARCHAR(50)) AS signed_at_text,
       TRY_CONVERT(DATETIME, signed_at) AS SignedAt,
       is_deleted
INTO   #OldAdminSigs FROM old.policy_employee_admin_signatures;

PRINT N'Old rows staged.';
SELECT N'policy_document_templates' AS OldTable, COUNT(*) AS RowsRead FROM #OldDocuments
UNION ALL SELECT N'policy_document_permissions',     COUNT(*) FROM #OldPermissions
UNION ALL SELECT N'policy_employee_acknowledgments', COUNT(*) FROM #OldAcks
UNION ALL SELECT N'policy_management_signatures',    COUNT(*) FROM #OldMgmtSigs
UNION ALL SELECT N'policy_employee_admin_signatures',COUNT(*) FROM #OldAdminSigs;
GO


/* =============================================================================
   3. TRANSFORM  (management role text -> ManagementRoleId; the migration time)
   ============================================================================= */
DROP TABLE IF EXISTS #MgmtSigRole, #Run;

-- Role text -> pol.ManagementRoles by RoleCode (trimmed, case-insensitive). NULL = no matching role.
SELECT s.management_signature_id, r.ManagementRoleId
INTO   #MgmtSigRole
FROM   #OldMgmtSigs s
LEFT JOIN pol.ManagementRoles r
       ON r.RoleCode = LTRIM(RTRIM(s.role)) COLLATE Latin1_General_CI_AS;

-- A missing created date gets the migration time (Manila), counted in the report.
SELECT CAST(SYSDATETIMEOFFSET() AT TIME ZONE N'Singapore Standard Time' AS DATETIME) AS MigratedAt
INTO   #Run;
GO


/* =============================================================================
   4. DATA CHECKS  (stop before loading)
   ============================================================================= */
DROP TABLE IF EXISTS #Issues;
CREATE TABLE #Issues (Issue NVARCHAR(200), Detail NVARCHAR(400));

-- Documents
INSERT INTO #Issues SELECT N'policy_document_templates: name or file name missing', CONCAT(N'document_template_id ', document_template_id)
FROM #OldDocuments WHERE NULLIF(LTRIM(RTRIM(document_template_name)), N'') IS NULL OR NULLIF(LTRIM(RTRIM(document_template_file)), N'') IS NULL;
INSERT INTO #Issues SELECT N'policy_document_templates: created_by is not a whole number (CreatedBy is INT NOT NULL)',
       CONCAT(N'document_template_id ', document_template_id, N': ', ISNULL(created_by_text, N'NULL'))
FROM #OldDocuments WHERE CreatedBy IS NULL;
-- Task 2 M6: the old columns are unbounded; a value over the new length is listed here instead of failing the load.
INSERT INTO #Issues SELECT N'policy_document_templates: name over 550 characters (DocumentName NVARCHAR(550))', CONCAT(N'document_template_id ', document_template_id)
FROM #OldDocuments WHERE LEN(LTRIM(RTRIM(document_template_name))) > 550;
INSERT INTO #Issues SELECT N'policy_document_templates: file name over 500 characters (FileName NVARCHAR(500))', CONCAT(N'document_template_id ', document_template_id)
FROM #OldDocuments WHERE LEN(document_template_file + N'x') - 1 > 500;

-- Permissions
INSERT INTO #Issues SELECT N'policy_document_permissions: document missing / unknown', CONCAT(N'permission_id ', p.permission_id, N', document_id ', p.document_id)
FROM #OldPermissions p WHERE NOT EXISTS (SELECT 1 FROM #OldDocuments d WHERE d.document_template_id = p.document_id);
INSERT INTO #Issues SELECT N'policy_document_permissions: department_id missing (DepartmentId is NOT NULL)', CONCAT(N'permission_id ', permission_id)
FROM #OldPermissions WHERE department_id IS NULL;
INSERT INTO #Issues SELECT N'policy_document_permissions: created_by is not a whole number (CreatedBy is INT NOT NULL)',
       CONCAT(N'permission_id ', permission_id, N': ', ISNULL(created_by_text, N'NULL'))
FROM #OldPermissions WHERE CreatedBy IS NULL;
-- pol.DocumentPermissions has UQ (DocumentId, DepartmentId, TeamId, EmployeeId); NULLs count as equal there too.
INSERT INTO #Issues SELECT N'policy_document_permissions: same audience row twice on a document',
       CONCAT(N'document_id ', document_id, N', department ', department_id, N', team ', ISNULL(CAST(team_id AS NVARCHAR(20)), N'-'),
              N', employee ', ISNULL(CAST(employee_id AS NVARCHAR(20)), N'-'), N' (permission_ids ',
              STRING_AGG(CAST(permission_id AS NVARCHAR(20)), N', '), N')')
FROM #OldPermissions WHERE department_id IS NOT NULL
GROUP BY document_id, department_id, team_id, employee_id
HAVING COUNT(*) > 1;

-- Acknowledgments
INSERT INTO #Issues SELECT N'policy_employee_acknowledgments: document missing / unknown', CONCAT(N'id ', a.employee_acknowledgement_id, N', document_id ', a.document_id)
FROM #OldAcks a WHERE NOT EXISTS (SELECT 1 FROM #OldDocuments d WHERE d.document_template_id = a.document_id);
INSERT INTO #Issues SELECT N'policy_employee_acknowledgments: employee or signature missing', CONCAT(N'id ', employee_acknowledgement_id)
FROM #OldAcks WHERE employee_id IS NULL OR employee_signature IS NULL;
INSERT INTO #Issues SELECT N'policy_employee_acknowledgments: sign_at missing or not a date (a signing time is not invented)',
       CONCAT(N'id ', employee_acknowledgement_id, N': ', ISNULL(sign_at_text, N'NULL'))
FROM #OldAcks WHERE SignedAt IS NULL;
-- pol.Acknowledgments has UQ (DocumentId, EmployeeId); the old table had none (old bug OP 12.4: silent duplicates).
INSERT INTO #Issues SELECT N'policy_employee_acknowledgments: employee acknowledged a document twice',
       CONCAT(N'document_id ', document_id, N', employee_id ', employee_id, N' (ids ', STRING_AGG(CAST(employee_acknowledgement_id AS NVARCHAR(20)), N', '), N')')
FROM #OldAcks WHERE employee_id IS NOT NULL
GROUP BY document_id, employee_id
HAVING COUNT(*) > 1;

-- Management signatures (a role text with no matching role is NOT an issue: it is skipped and listed, step 6)
INSERT INTO #Issues SELECT N'policy_management_signatures: document missing / unknown', CONCAT(N'id ', s.management_signature_id, N', document_id ', s.document_id)
FROM #OldMgmtSigs s WHERE NOT EXISTS (SELECT 1 FROM #OldDocuments d WHERE d.document_template_id = s.document_id);
INSERT INTO #Issues SELECT N'policy_management_signatures: signature or signer missing', CONCAT(N'id ', management_signature_id)
FROM #OldMgmtSigs WHERE signature IS NULL OR signed_by_user_id IS NULL;
INSERT INTO #Issues SELECT N'policy_management_signatures: signed_at missing or not a date (a signing time is not invented)',
       CONCAT(N'id ', management_signature_id, N': ', ISNULL(signed_at_text, N'NULL'))
FROM #OldMgmtSigs WHERE SignedAt IS NULL;
INSERT INTO #Issues SELECT N'policy_management_signatures: two active signatures for one document and role',
       CONCAT(N'document_id ', s.document_id, N', ManagementRoleId ', x.ManagementRoleId, N' (ids ', STRING_AGG(CAST(s.management_signature_id AS NVARCHAR(20)), N', '), N')')
FROM #OldMgmtSigs s JOIN #MgmtSigRole x ON x.management_signature_id = s.management_signature_id
WHERE x.ManagementRoleId IS NOT NULL AND ISNULL(s.is_deleted, 0) = 0
GROUP BY s.document_id, x.ManagementRoleId
HAVING COUNT(*) > 1;

-- Employee admin ("copy") signatures
INSERT INTO #Issues SELECT N'policy_employee_admin_signatures: document missing / unknown', CONCAT(N'id ', s.admin_signature_id, N', document_id ', s.document_id)
FROM #OldAdminSigs s WHERE NOT EXISTS (SELECT 1 FROM #OldDocuments d WHERE d.document_template_id = s.document_id);
INSERT INTO #Issues SELECT N'policy_employee_admin_signatures: employee, signature or signer missing', CONCAT(N'id ', admin_signature_id)
FROM #OldAdminSigs WHERE employee_id IS NULL OR signature IS NULL OR signed_by_user_id IS NULL;
INSERT INTO #Issues SELECT N'policy_employee_admin_signatures: signed_at missing or not a date (a signing time is not invented)',
       CONCAT(N'id ', admin_signature_id, N': ', ISNULL(signed_at_text, N'NULL'))
FROM #OldAdminSigs WHERE SignedAt IS NULL;
INSERT INTO #Issues SELECT N'policy_employee_admin_signatures: two active signatures for one document and employee',
       CONCAT(N'document_id ', document_id, N', employee_id ', employee_id, N' (ids ', STRING_AGG(CAST(admin_signature_id AS NVARCHAR(20)), N', '), N')')
FROM #OldAdminSigs WHERE employee_id IS NOT NULL AND ISNULL(is_deleted, 0) = 0
GROUP BY document_id, employee_id
HAVING COUNT(*) > 1;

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

    DECLARE @MigratedAt DATETIME = (SELECT MigratedAt FROM #Run);

    SET IDENTITY_INSERT pol.Documents ON;
    INSERT INTO pol.Documents (DocumentId, DocumentName, FileName, StoredFileName, IsDeleted, CreatedBy, CreatedAt, UpdatedBy, UpdatedAt)
    -- FileName kept exactly as the old one (Task 2 M6): 08_Policy_Files_Copy.ps1 finds the file on disk by it.
    SELECT document_template_id, LTRIM(RTRIM(document_template_name)), document_template_file, NULL,
           ISNULL(is_deleted, 0), CreatedBy, ISNULL(created_date, @MigratedAt), NULL, NULL
    FROM #OldDocuments;
    SET IDENTITY_INSERT pol.Documents OFF;

    -- ScopeLevel is a computed column: not listed.
    SET IDENTITY_INSERT pol.DocumentPermissions ON;
    INSERT INTO pol.DocumentPermissions (PermissionId, DocumentId, DepartmentId, TeamId, EmployeeId, CreatedBy, CreatedAt)
    SELECT permission_id, document_id, department_id, team_id, employee_id, CreatedBy, ISNULL(created_date, @MigratedAt)
    FROM #OldPermissions;
    SET IDENTITY_INSERT pol.DocumentPermissions OFF;

    SET IDENTITY_INSERT pol.Acknowledgments ON;
    INSERT INTO pol.Acknowledgments (AcknowledgmentId, DocumentId, EmployeeId, EmployeeSignature, SignedAt)
    SELECT employee_acknowledgement_id, document_id, employee_id, employee_signature, SignedAt
    FROM #OldAcks;
    SET IDENTITY_INSERT pol.Acknowledgments OFF;

    -- Only rows whose role text matches a pol.ManagementRoles code (the rest are listed in the report).
    SET IDENTITY_INSERT pol.ManagementSignatures ON;
    INSERT INTO pol.ManagementSignatures (ManagementSignatureId, DocumentId, ManagementRoleId, SignedByUserId, SignedByEmployeeId,
                                          SignedByName, Signature, SignedAt, IsDeleted)
    SELECT s.management_signature_id, s.document_id, x.ManagementRoleId, s.signed_by_user_id, s.signed_by_employee_id,
           s.signed_by_name, s.signature, s.SignedAt, ISNULL(s.is_deleted, 0)
    FROM #OldMgmtSigs s
    JOIN #MgmtSigRole x ON x.management_signature_id = s.management_signature_id
    WHERE x.ManagementRoleId IS NOT NULL;
    SET IDENTITY_INSERT pol.ManagementSignatures OFF;

    SET IDENTITY_INSERT pol.EmployeeAdminSignatures ON;
    INSERT INTO pol.EmployeeAdminSignatures (AdminSignatureId, DocumentId, EmployeeId, SignedByUserId, SignedByEmployeeId,
                                             SignedByName, Signature, SignedAt, IsDeleted)
    SELECT admin_signature_id, document_id, employee_id, signed_by_user_id, signed_by_employee_id,
           signed_by_name, signature, SignedAt, ISNULL(is_deleted, 0)
    FROM #OldAdminSigs;
    SET IDENTITY_INSERT pol.EmployeeAdminSignatures OFF;

    COMMIT;
    PRINT N'Policy data loaded.';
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
SELECT N'policy_document_templates -> Documents'              AS Mapping, (SELECT COUNT(*) FROM #OldDocuments) AS OldRows, (SELECT COUNT(*) FROM pol.Documents) AS NewRows
UNION ALL SELECT N'policy_document_permissions -> DocumentPermissions', (SELECT COUNT(*) FROM #OldPermissions), (SELECT COUNT(*) FROM pol.DocumentPermissions)
UNION ALL SELECT N'policy_employee_acknowledgments -> Acknowledgments', (SELECT COUNT(*) FROM #OldAcks),        (SELECT COUNT(*) FROM pol.Acknowledgments)
UNION ALL SELECT N'policy_management_signatures -> ManagementSignatures', (SELECT COUNT(*) FROM #OldMgmtSigs),  (SELECT COUNT(*) FROM pol.ManagementSignatures)
UNION ALL SELECT N'policy_employee_admin_signatures -> EmployeeAdminSignatures', (SELECT COUNT(*) FROM #OldAdminSigs), (SELECT COUNT(*) FROM pol.EmployeeAdminSignatures);

-- Management signatures NOT inserted: the role text matches no pol.ManagementRoles.RoleCode (count and list).
DECLARE @Unmatched INT = (SELECT COUNT(*) FROM #MgmtSigRole WHERE ManagementRoleId IS NULL);
PRINT CONCAT(N'Management signatures not inserted (role text matches no pol.ManagementRoles code): ', @Unmatched);
SELECT N'Management signature NOT inserted (unknown role text)' AS Skipped,
       s.management_signature_id, s.document_id, s.role, s.signed_by_name, s.SignedAt, ISNULL(s.is_deleted, 0) AS IsDeleted
FROM #OldMgmtSigs s JOIN #MgmtSigRole x ON x.management_signature_id = s.management_signature_id
WHERE x.ManagementRoleId IS NULL
ORDER BY s.document_id, s.management_signature_id;

-- Warnings (loaded, but worth a look)
SELECT N'Missing created_date replaced by the migration time (documents)' AS Warning, CONCAT(COUNT(*), N' row(s)') AS Detail
FROM #OldDocuments WHERE created_date IS NULL HAVING COUNT(*) > 0
UNION ALL
SELECT N'Missing created_date replaced by the migration time (permissions)', CONCAT(COUNT(*), N' row(s)')
FROM #OldPermissions WHERE created_date IS NULL HAVING COUNT(*) > 0
UNION ALL
SELECT N'Document has no permission row (nobody is assigned; the old portal allowed this)', CONCAT(COUNT(*), N' document(s)')
FROM pol.Documents d WHERE NOT EXISTS (SELECT 1 FROM pol.DocumentPermissions p WHERE p.DocumentId = d.DocumentId) HAVING COUNT(*) > 0
UNION ALL
SELECT N'Management signature role texts found (matched case-insensitively to RoleCode)', STRING_AGG(CONCAT(r.role, N' x', r.Cnt), N', ')
FROM (SELECT role, COUNT(*) AS Cnt FROM #OldMgmtSigs GROUP BY role) r HAVING COUNT(*) > 0
UNION ALL
SELECT N'Documents whose file still has to be copied (StoredFileName NULL)', CONCAT(COUNT(*), N' document(s): run 08_Policy_Files_Copy.ps1')
FROM pol.Documents WHERE StoredFileName IS NULL HAVING COUNT(*) > 0;

-- Input for 08_Policy_Files_Copy.ps1 (optional): save this result as CSV (header row included) and pass it with
-- -DocumentsCsv. Without it the script scans the old policies folder itself.
SELECT DocumentId, FileName FROM pol.Documents WHERE StoredFileName IS NULL ORDER BY DocumentId;
GO

SET NOEXEC OFF;   -- always last
GO


/* =============================================================================
   RESET  (commented out) - empties the migrated pol tables to run again.
   Keeps the seeded ManagementRoles. Before go-live only.
   ============================================================================= */
/*
BEGIN TRAN;
    DELETE FROM pol.EmployeeAdminSignatures;
    DELETE FROM pol.ManagementSignatures;
    DELETE FROM pol.Acknowledgments;
    DELETE FROM pol.DocumentManagementRoleMap;
    DELETE FROM pol.DocumentPermissions;
    DELETE FROM pol.Documents;
COMMIT;
DBCC CHECKIDENT (N'pol.Documents', RESEED, 0);
DBCC CHECKIDENT (N'pol.DocumentPermissions', RESEED, 0);
DBCC CHECKIDENT (N'pol.Acknowledgments', RESEED, 0);
DBCC CHECKIDENT (N'pol.ManagementSignatures', RESEED, 0);
DBCC CHECKIDENT (N'pol.EmployeeAdminSignatures', RESEED, 0);
GO
*/
