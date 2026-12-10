/* =============================================================================
   CORETRACK - DATA MIGRATION 02: OPS VIOLATION REPORT (ovr)
   -----------------------------------------------------------------------------
   Target     : [cas.coretrack].ovr   (structure: Database/Sql/OVR_Schema.sql)
   Source     : old.<table> synonyms -> [cas.ops_portal].dbo on the old server
                (run 00_Migration_Setup.sql first)
   Prepared   : 2026-11-17

   Decisions (Ralph, 2026-11-17): old IDs kept (IDENTITY_INSERT); ovr tables
   empty before this runs; one module at a time.

   Old (cas.ops_portal.dbo)                  ->  New (cas.coretrack.ovr)
   ----------------------------------------      ----------------------------------------
   ovr_violation_types                       ->  ViolationTypes
   ovr_offense_levels                        ->  OffenseLevels
   ovr_violation_offense_level_map           ->  ViolationOffenseLevelMap
   ovr_offense_items                         ->  OffenseItems
   ovr_sanction_type                         ->  SanctionTypes
   ovr_violation_offense_level_sanction_map  ->  ViolationOffenseLevelSanctionMap
   ovr_templates                             ->  Templates
   ovr_violation_reports  (ovr_id)           ->  ViolationReports (ReportId = old ovr_id)
                                                 + Status: Completed when Employee AND Supervisor signed
                                                 + positon_title (old typo) -> PositionTitle
   ovr_violation_records  (violation_id)     ->  ViolationRecords  + ViolationName snapshot
   ovr_offense_records                       ->  OffenseRecords    + OffenseName / OffenseLevelId / OffenseLevelName snapshots
   ovr_sanction_records                      ->  SanctionRecords   + SanctionName snapshot
   ovr_signatures (signature_record_id)      ->  Signatures        (employee_id -> SignedByEmployeeId,
                                                                    role normalised to 'Supervisor' / 'Employee')
   ovr_offense_item_sanction_map             ->  (not migrated - dropped in the new design; row count reported)

   Blank setup codes (the old system never filled them) are generated from
   the name in step 2b, e.g. 'Sleeping on Duty' -> 'SLEEPING_ON_DUTY'.
   Blank offense items (no name) that no report uses are skipped (listed in the report).

   Snapshots are taken from the setup names as they are at migration time
   (the old system never stored them).
   ViolationReports.DepartmentId is left NULL: the old table only kept the
   department NAME.

   Steps: 1 pre-flight  2 stage  2b fill codes  3 transform  4 data checks  5 load  6 report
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
IF OBJECT_ID(N'old.ovr_violation_reports', N'SN') IS NULL
BEGIN
    RAISERROR (N'Synonyms in schema [old] not found. Run 00_Migration_Setup.sql first.', 16, 1);
    SET NOEXEC ON;
END
GO

DECLARE @NotEmpty NVARCHAR(MAX) = N'';
SELECT @NotEmpty += t.TableName + N' (' + CAST(t.RowCnt AS NVARCHAR(20)) + N' rows)  '
FROM (VALUES
        (N'ovr.ViolationTypes',                   (SELECT COUNT(*) FROM ovr.ViolationTypes)),
        (N'ovr.OffenseLevels',                    (SELECT COUNT(*) FROM ovr.OffenseLevels)),
        (N'ovr.ViolationOffenseLevelMap',         (SELECT COUNT(*) FROM ovr.ViolationOffenseLevelMap)),
        (N'ovr.OffenseItems',                     (SELECT COUNT(*) FROM ovr.OffenseItems)),
        (N'ovr.SanctionTypes',                    (SELECT COUNT(*) FROM ovr.SanctionTypes)),
        (N'ovr.ViolationOffenseLevelSanctionMap', (SELECT COUNT(*) FROM ovr.ViolationOffenseLevelSanctionMap)),
        (N'ovr.Templates',                        (SELECT COUNT(*) FROM ovr.Templates)),
        (N'ovr.ViolationReports',                 (SELECT COUNT(*) FROM ovr.ViolationReports)),
        (N'ovr.ViolationRecords',                 (SELECT COUNT(*) FROM ovr.ViolationRecords)),
        (N'ovr.OffenseRecords',                   (SELECT COUNT(*) FROM ovr.OffenseRecords)),
        (N'ovr.SanctionRecords',                  (SELECT COUNT(*) FROM ovr.SanctionRecords)),
        (N'ovr.Signatures',                       (SELECT COUNT(*) FROM ovr.Signatures))
     ) AS t (TableName, RowCnt)
WHERE t.RowCnt > 0;

IF @NotEmpty <> N''
BEGIN
    RAISERROR (N'These ovr tables already have data: %s. The migration expects empty tables (see the RESET block at the end).', 16, 1, @NotEmpty);
    SET NOEXEC ON;
END
GO


/* =============================================================================
   2. STAGE THE OLD ROWS  (linked-server reads, no transaction)
   ============================================================================= */
DROP TABLE IF EXISTS #OldViolationTypes, #OldOffenseLevels, #OldLevelMap, #OldOffenseItems, #OldSanctionTypes,
                     #OldSanctionMap, #OldTemplates, #OldReports, #OldViolationRecords, #OldOffenseRecords,
                     #OldSanctionRecords, #OldSignatures, #OldItemSanctionMapCount;

SELECT violation_type_id, violation_type_code, violation_name, description, requires_explanation,
       display_order, is_active, created_by, created_date
INTO   #OldViolationTypes FROM old.ovr_violation_types;

SELECT offense_level_id, offense_level_code, offense_level_name, display_order, is_active, created_by, created_date
INTO   #OldOffenseLevels FROM old.ovr_offense_levels;

SELECT map_id, violation_type_id, offense_level_id
INTO   #OldLevelMap FROM old.ovr_violation_offense_level_map;

SELECT offense_item_id, violation_type_id, offense_level_id, offense_code, offense_name, description,
       requires_explanation, display_order, is_active, created_by, created_date
INTO   #OldOffenseItems FROM old.ovr_offense_items;

SELECT sanction_type_id, sanction_code, sanction_name, description, display_order, is_active, created_by, created_date
INTO   #OldSanctionTypes FROM old.ovr_sanction_type;

SELECT map_id, violation_type_id, offense_level_id, sanction_type_id
INTO   #OldSanctionMap FROM old.ovr_violation_offense_level_sanction_map;

SELECT template_id, template_name, is_active, created_by, created_at
INTO   #OldTemplates FROM old.ovr_templates;

SELECT ovr_id, employee_id, employee_fullname, positon_title, department_name, team_lead1_id, team_lead2_id,
       discussion_summary, violation_summary, employee_comments_commitments, supervisor_comments_commitments,
       additional_notes, created_by, created_date, is_deleted
INTO   #OldReports FROM old.ovr_violation_reports;

SELECT violation_id, ovr_id, violation_type_id, specifics, created_by, created_date
INTO   #OldViolationRecords FROM old.ovr_violation_records;

SELECT offense_record_id, ovr_id, offense_item_id, specifics, created_by, created_date
INTO   #OldOffenseRecords FROM old.ovr_offense_records;

SELECT sanction_record_id, ovr_id, sanction_type_id, created_by, created_date
INTO   #OldSanctionRecords FROM old.ovr_sanction_records;

SELECT signature_record_id, ovr_id, employee_id, role, signature, signed_at
INTO   #OldSignatures FROM old.ovr_signatures;

SELECT COUNT(*) AS RowCnt INTO #OldItemSanctionMapCount FROM old.ovr_offense_item_sanction_map;

PRINT N'Old rows staged.';
GO


/* =============================================================================
   2b. FILL MISSING SETUP CODES  (decided 2026-11-18)
   The old setup tables never filled their code columns (all NULL); the new
   tables require a code. Where the old code is blank it is made from the
   name: 'Ops Negligence / Efficiency' -> 'OPS_NEGLIGENCE_EFFICIENCY'.
   Codes that already exist are kept. If two names give the same code in the
   same scope (offense items: same violation + level), or the code is already
   taken there, the old id is added: 'LOITERING_10'. Codes can be edited later
   in OVR settings. Rows with no NAME are not touched (the data check stops on them).
   ============================================================================= */
DROP TABLE IF EXISTS #CodeSource, #DerivedCodes, #GeneratedCodes, #SkippedOffenseItems;

-- Blank offense items (no name) that no report uses are leftovers from the old
-- settings screen (e.g. id 50: every column NULL). They are skipped and listed in
-- the report. A blank item that IS used by a report still stops the script.
SELECT  i.offense_item_id
INTO    #SkippedOffenseItems
FROM    #OldOffenseItems i
WHERE   NULLIF(LTRIM(RTRIM(i.offense_name)), N'') IS NULL
  AND   NOT EXISTS (SELECT 1 FROM #OldOffenseRecords r WHERE r.offense_item_id = i.offense_item_id);

DELETE i FROM #OldOffenseItems i
WHERE EXISTS (SELECT 1 FROM #SkippedOffenseItems k WHERE k.offense_item_id = i.offense_item_id);

-- the staged code columns take the old column sizes; widen them to the new size (300) first
ALTER TABLE #OldViolationTypes ALTER COLUMN violation_type_code NVARCHAR(300) NULL;
ALTER TABLE #OldOffenseLevels  ALTER COLUMN offense_level_code  NVARCHAR(300) NULL;
ALTER TABLE #OldOffenseItems   ALTER COLUMN offense_code        NVARCHAR(300) NULL;
ALTER TABLE #OldSanctionTypes  ALTER COLUMN sanction_code       NVARCHAR(300) NULL;

SELECT  TableName, Id, ScopeKey, ExistingCode = NULLIF(UPPER(LTRIM(RTRIM(Code))), N''), Name
INTO    #CodeSource
FROM (
    SELECT N'ovr_violation_types', violation_type_id, N'', violation_type_code, violation_name FROM #OldViolationTypes
    UNION ALL
    SELECT N'ovr_offense_levels',  offense_level_id,  N'', offense_level_code,  offense_level_name FROM #OldOffenseLevels
    UNION ALL
    SELECT N'ovr_offense_items',   offense_item_id,
           CONCAT(ISNULL(CAST(violation_type_id AS NVARCHAR(20)), N'-'), N'|', ISNULL(CAST(offense_level_id AS NVARCHAR(20)), N'-')),
           offense_code, offense_name FROM #OldOffenseItems
    UNION ALL
    SELECT N'ovr_sanction_type',   sanction_type_id,  N'', sanction_code,       sanction_name FROM #OldSanctionTypes
) AS x (TableName, Id, ScopeKey, Code, Name);

SELECT  c.TableName, c.Id, c.ScopeKey,
        Code = LEFT(REPLACE(s2.Collapsed, N' ', N'_'), 100)
INTO    #DerivedCodes
FROM    #CodeSource c
CROSS APPLY (SELECT Cleaned = LTRIM(RTRIM(TRANSLATE(UPPER(REPLACE(c.Name, N'&', N' AND ')),
                                                  N'()/\:.,-''"+!?;[]{}#%*@$|<>=~`^', N'                              ')))) s1
-- collapse runs of spaces ('<' and '>' were already turned into spaces above, so they are safe markers)
CROSS APPLY (SELECT Collapsed = REPLACE(REPLACE(REPLACE(s1.Cleaned, N' ', N'<>'), N'><', N''), N'<>', N' ')) s2
WHERE   c.ExistingCode IS NULL
  AND   NULLIF(LTRIM(RTRIM(c.Name)), N'') IS NOT NULL;

SELECT  d.TableName, d.Id,
        Code = CASE
                   WHEN d.Code = N'' THEN CONCAT(N'CODE_', d.Id)
                   WHEN ROW_NUMBER() OVER (PARTITION BY d.TableName, d.ScopeKey, d.Code ORDER BY d.Id) > 1
                     OR EXISTS (SELECT 1 FROM #CodeSource c
                                WHERE c.TableName = d.TableName AND c.ScopeKey = d.ScopeKey AND c.ExistingCode = d.Code)
                   THEN CONCAT(d.Code, N'_', d.Id)
                   ELSE d.Code
               END
INTO    #GeneratedCodes
FROM    #DerivedCodes d;

UPDATE o SET o.violation_type_code = g.Code FROM #OldViolationTypes o
JOIN #GeneratedCodes g ON g.TableName = N'ovr_violation_types' AND g.Id = o.violation_type_id;
UPDATE o SET o.offense_level_code  = g.Code FROM #OldOffenseLevels o
JOIN #GeneratedCodes g ON g.TableName = N'ovr_offense_levels'  AND g.Id = o.offense_level_id;
UPDATE o SET o.offense_code        = g.Code FROM #OldOffenseItems o
JOIN #GeneratedCodes g ON g.TableName = N'ovr_offense_items'   AND g.Id = o.offense_item_id;
UPDATE o SET o.sanction_code       = g.Code FROM #OldSanctionTypes o
JOIN #GeneratedCodes g ON g.TableName = N'ovr_sanction_type'   AND g.Id = o.sanction_type_id;

DECLARE @Generated INT = (SELECT COUNT(*) FROM #GeneratedCodes);   -- PRINT cannot take a subquery
PRINT CONCAT(N'Setup codes generated from names: ', @Generated, N' row(s).');
GO


/* =============================================================================
   3. TRANSFORM
   ============================================================================= */
DROP TABLE IF EXISTS #Signatures, #ReportStatus;

-- 3.1 Signature roles normalised to the values the new CHECK allows
SELECT  signature_record_id, ovr_id, employee_id, signature, signed_at,
        role AS OldRole,
        Role = CASE LOWER(LTRIM(RTRIM(role)))
                   WHEN N'supervisor' THEN N'Supervisor'
                   WHEN N'employee'   THEN N'Employee'
               END
INTO    #Signatures
FROM    #OldSignatures;

-- 3.2 Report status (old dashboard rule: both Employee and Supervisor signed = Completed)
SELECT  r.ovr_id,
        Status = CASE WHEN EXISTS (SELECT 1 FROM #Signatures s WHERE s.ovr_id = r.ovr_id AND s.Role = N'Employee')
                       AND EXISTS (SELECT 1 FROM #Signatures s WHERE s.ovr_id = r.ovr_id AND s.Role = N'Supervisor')
                      THEN N'Completed' ELSE N'Pending' END
INTO    #ReportStatus
FROM    #OldReports r;
GO


/* =============================================================================
   4. DATA CHECKS  (stop before loading)
   ============================================================================= */
DROP TABLE IF EXISTS #Issues;
CREATE TABLE #Issues (Issue NVARCHAR(200), Detail NVARCHAR(400));

-- 4.1 Setup tables: required values and duplicates
INSERT INTO #Issues SELECT N'ovr_violation_types: code or name missing', CONCAT(N'id ', violation_type_id)
FROM #OldViolationTypes WHERE NULLIF(LTRIM(RTRIM(violation_type_code)), N'') IS NULL OR NULLIF(LTRIM(RTRIM(violation_name)), N'') IS NULL;
INSERT INTO #Issues SELECT N'ovr_violation_types: duplicate code', CONCAT(violation_type_code, N' (ids ', STRING_AGG(CAST(violation_type_id AS NVARCHAR(20)), N', '), N')')
FROM #OldViolationTypes WHERE violation_type_code IS NOT NULL GROUP BY violation_type_code HAVING COUNT(*) > 1;

INSERT INTO #Issues SELECT N'ovr_offense_levels: code or name missing', CONCAT(N'id ', offense_level_id)
FROM #OldOffenseLevels WHERE NULLIF(LTRIM(RTRIM(offense_level_code)), N'') IS NULL OR NULLIF(LTRIM(RTRIM(offense_level_name)), N'') IS NULL;
INSERT INTO #Issues SELECT N'ovr_offense_levels: duplicate code', CONCAT(offense_level_code, N' (ids ', STRING_AGG(CAST(offense_level_id AS NVARCHAR(20)), N', '), N')')
FROM #OldOffenseLevels WHERE offense_level_code IS NOT NULL GROUP BY offense_level_code HAVING COUNT(*) > 1;

INSERT INTO #Issues SELECT N'ovr_offense_items: code or name missing', CONCAT(N'id ', offense_item_id)
FROM #OldOffenseItems WHERE NULLIF(LTRIM(RTRIM(offense_code)), N'') IS NULL OR NULLIF(LTRIM(RTRIM(offense_name)), N'') IS NULL;
INSERT INTO #Issues SELECT N'ovr_offense_items: duplicate code within violation + level',
       CONCAT(N'violation ', violation_type_id, N', level ', offense_level_id, N', code ', offense_code,
              N' (ids ', STRING_AGG(CAST(offense_item_id AS NVARCHAR(20)), N', '), N')')
FROM #OldOffenseItems WHERE offense_code IS NOT NULL
GROUP BY violation_type_id, offense_level_id, offense_code HAVING COUNT(*) > 1;

INSERT INTO #Issues SELECT N'ovr_sanction_type: code or name missing', CONCAT(N'id ', sanction_type_id)
FROM #OldSanctionTypes WHERE NULLIF(LTRIM(RTRIM(sanction_code)), N'') IS NULL OR NULLIF(LTRIM(RTRIM(sanction_name)), N'') IS NULL;
INSERT INTO #Issues SELECT N'ovr_sanction_type: duplicate code', CONCAT(sanction_code, N' (ids ', STRING_AGG(CAST(sanction_type_id AS NVARCHAR(20)), N', '), N')')
FROM #OldSanctionTypes WHERE sanction_code IS NOT NULL GROUP BY sanction_code HAVING COUNT(*) > 1;

INSERT INTO #Issues SELECT N'ovr_templates: name missing', CONCAT(N'id ', template_id)
FROM #OldTemplates WHERE NULLIF(LTRIM(RTRIM(template_name)), N'') IS NULL;

-- 4.2 Cascade maps
INSERT INTO #Issues SELECT N'ovr_violation_offense_level_map: duplicate pair',
       CONCAT(N'violation ', violation_type_id, N', level ', offense_level_id, N' (map ids ', STRING_AGG(CAST(map_id AS NVARCHAR(20)), N', '), N')')
FROM #OldLevelMap GROUP BY violation_type_id, offense_level_id HAVING COUNT(*) > 1;
INSERT INTO #Issues SELECT N'ovr_violation_offense_level_map: unknown violation or level', CONCAT(N'map id ', m.map_id)
FROM #OldLevelMap m
WHERE NOT EXISTS (SELECT 1 FROM #OldViolationTypes v WHERE v.violation_type_id = m.violation_type_id)
   OR NOT EXISTS (SELECT 1 FROM #OldOffenseLevels  l WHERE l.offense_level_id  = m.offense_level_id);

INSERT INTO #Issues SELECT N'ovr_violation_offense_level_sanction_map: duplicate rule',
       CONCAT(N'violation ', violation_type_id, N', level ', offense_level_id, N', sanction ', sanction_type_id)
FROM #OldSanctionMap GROUP BY violation_type_id, offense_level_id, sanction_type_id HAVING COUNT(*) > 1;
INSERT INTO #Issues SELECT N'ovr_violation_offense_level_sanction_map: violation + level not in the level map (add the pair to the old map first)',
       CONCAT(N'map id ', s.map_id, N': violation ', s.violation_type_id, N', level ', s.offense_level_id)
FROM #OldSanctionMap s
WHERE NOT EXISTS (SELECT 1 FROM #OldLevelMap m WHERE m.violation_type_id = s.violation_type_id AND m.offense_level_id = s.offense_level_id);
INSERT INTO #Issues SELECT N'ovr_violation_offense_level_sanction_map: unknown sanction', CONCAT(N'map id ', s.map_id)
FROM #OldSanctionMap s WHERE NOT EXISTS (SELECT 1 FROM #OldSanctionTypes t WHERE t.sanction_type_id = s.sanction_type_id);

INSERT INTO #Issues SELECT N'ovr_offense_items: unknown violation or level', CONCAT(N'id ', i.offense_item_id)
FROM #OldOffenseItems i
WHERE (i.violation_type_id IS NOT NULL AND NOT EXISTS (SELECT 1 FROM #OldViolationTypes v WHERE v.violation_type_id = i.violation_type_id))
   OR (i.offense_level_id  IS NOT NULL AND NOT EXISTS (SELECT 1 FROM #OldOffenseLevels  l WHERE l.offense_level_id  = i.offense_level_id));
INSERT INTO #Issues SELECT N'ovr_offense_items: violation + level not in the level map (add the pair to the old map first)',
       CONCAT(N'id ', i.offense_item_id, N': violation ', i.violation_type_id, N', level ', i.offense_level_id)
FROM #OldOffenseItems i
WHERE i.violation_type_id IS NOT NULL AND i.offense_level_id IS NOT NULL
  AND NOT EXISTS (SELECT 1 FROM #OldLevelMap m WHERE m.violation_type_id = i.violation_type_id AND m.offense_level_id = i.offense_level_id);

-- 4.3 Reports
INSERT INTO #Issues SELECT N'ovr_violation_reports: employee_id or created_by missing', CONCAT(N'ovr_id ', ovr_id)
FROM #OldReports WHERE employee_id IS NULL OR created_by IS NULL;

-- 4.4 Records
INSERT INTO #Issues SELECT N'ovr_violation_records: report or violation missing / unknown', CONCAT(N'violation_id ', r.violation_id)
FROM #OldViolationRecords r
WHERE r.ovr_id IS NULL OR r.violation_type_id IS NULL OR r.created_by IS NULL
   OR NOT EXISTS (SELECT 1 FROM #OldReports h WHERE h.ovr_id = r.ovr_id)
   OR NOT EXISTS (SELECT 1 FROM #OldViolationTypes v WHERE v.violation_type_id = r.violation_type_id);
INSERT INTO #Issues SELECT N'ovr_violation_records: same violation twice on a report', CONCAT(N'ovr_id ', ovr_id, N', violation ', violation_type_id)
FROM #OldViolationRecords GROUP BY ovr_id, violation_type_id HAVING COUNT(*) > 1;

INSERT INTO #Issues SELECT N'ovr_offense_records: report or offense item missing / unknown', CONCAT(N'offense_record_id ', r.offense_record_id)
FROM #OldOffenseRecords r
WHERE r.ovr_id IS NULL OR r.offense_item_id IS NULL
   OR NOT EXISTS (SELECT 1 FROM #OldReports h WHERE h.ovr_id = r.ovr_id)
   OR NOT EXISTS (SELECT 1 FROM #OldOffenseItems i WHERE i.offense_item_id = r.offense_item_id);
INSERT INTO #Issues SELECT N'ovr_offense_records: same offense item twice on a report', CONCAT(N'ovr_id ', ovr_id, N', item ', offense_item_id)
FROM #OldOffenseRecords GROUP BY ovr_id, offense_item_id HAVING COUNT(*) > 1;

INSERT INTO #Issues SELECT N'ovr_sanction_records: report or sanction missing / unknown', CONCAT(N'sanction_record_id ', r.sanction_record_id)
FROM #OldSanctionRecords r
WHERE r.ovr_id IS NULL OR r.sanction_type_id IS NULL
   OR NOT EXISTS (SELECT 1 FROM #OldReports h WHERE h.ovr_id = r.ovr_id)
   OR NOT EXISTS (SELECT 1 FROM #OldSanctionTypes s WHERE s.sanction_type_id = r.sanction_type_id);
INSERT INTO #Issues SELECT N'ovr_sanction_records: same sanction twice on a report', CONCAT(N'ovr_id ', ovr_id, N', sanction ', sanction_type_id)
FROM #OldSanctionRecords GROUP BY ovr_id, sanction_type_id HAVING COUNT(*) > 1;

-- 4.5 Signatures
INSERT INTO #Issues SELECT N'ovr_signatures: report missing / unknown', CONCAT(N'signature_record_id ', s.signature_record_id)
FROM #Signatures s WHERE s.ovr_id IS NULL OR NOT EXISTS (SELECT 1 FROM #OldReports h WHERE h.ovr_id = s.ovr_id);
INSERT INTO #Issues SELECT N'ovr_signatures: signature or signed_at missing (a signing time is not invented)', CONCAT(N'signature_record_id ', signature_record_id)
FROM #Signatures WHERE signature IS NULL OR signed_at IS NULL;
INSERT INTO #Issues SELECT N'ovr_signatures: role is not Supervisor or Employee', CONCAT(N'signature_record_id ', signature_record_id, N': ', OldRole)
FROM #Signatures WHERE Role IS NULL;
INSERT INTO #Issues SELECT N'ovr_signatures: same role twice on a report',
       CONCAT(N'ovr_id ', ovr_id, N', role ', Role, N' (ids ', STRING_AGG(CAST(signature_record_id AS NVARCHAR(20)), N', '), N')')
FROM #Signatures WHERE Role IS NOT NULL GROUP BY ovr_id, Role HAVING COUNT(*) > 1;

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
    SET IDENTITY_INSERT ovr.ViolationTypes ON;
    INSERT INTO ovr.ViolationTypes (ViolationTypeId, ViolationTypeCode, ViolationName, Description, RequiresExplanation,
                                    DisplayOrder, IsActive, CreatedBy, CreatedAt)
    SELECT violation_type_id, LTRIM(RTRIM(violation_type_code)), LTRIM(RTRIM(violation_name)), description,
           ISNULL(requires_explanation, 0), display_order, ISNULL(is_active, 1), created_by, ISNULL(created_date, CAST(SYSDATETIMEOFFSET() AT TIME ZONE N'Singapore Standard Time' AS DATETIME))
    FROM #OldViolationTypes;
    SET IDENTITY_INSERT ovr.ViolationTypes OFF;

    SET IDENTITY_INSERT ovr.OffenseLevels ON;
    INSERT INTO ovr.OffenseLevels (OffenseLevelId, OffenseLevelCode, OffenseLevelName, DisplayOrder, IsActive, CreatedBy, CreatedAt)
    SELECT offense_level_id, LTRIM(RTRIM(offense_level_code)), LTRIM(RTRIM(offense_level_name)), display_order,
           ISNULL(is_active, 1), created_by, ISNULL(created_date, CAST(SYSDATETIMEOFFSET() AT TIME ZONE N'Singapore Standard Time' AS DATETIME))
    FROM #OldOffenseLevels;
    SET IDENTITY_INSERT ovr.OffenseLevels OFF;

    SET IDENTITY_INSERT ovr.ViolationOffenseLevelMap ON;
    INSERT INTO ovr.ViolationOffenseLevelMap (MapId, ViolationTypeId, OffenseLevelId)
    SELECT map_id, violation_type_id, offense_level_id FROM #OldLevelMap;
    SET IDENTITY_INSERT ovr.ViolationOffenseLevelMap OFF;

    SET IDENTITY_INSERT ovr.OffenseItems ON;
    INSERT INTO ovr.OffenseItems (OffenseItemId, ViolationTypeId, OffenseLevelId, OffenseCode, OffenseName, Description,
                                  RequiresExplanation, DisplayOrder, IsActive, CreatedBy, CreatedAt)
    SELECT offense_item_id, violation_type_id, offense_level_id, LTRIM(RTRIM(offense_code)), LTRIM(RTRIM(offense_name)), description,
           ISNULL(requires_explanation, 0), display_order, ISNULL(is_active, 1), created_by, ISNULL(created_date, CAST(SYSDATETIMEOFFSET() AT TIME ZONE N'Singapore Standard Time' AS DATETIME))
    FROM #OldOffenseItems;
    SET IDENTITY_INSERT ovr.OffenseItems OFF;

    SET IDENTITY_INSERT ovr.SanctionTypes ON;
    INSERT INTO ovr.SanctionTypes (SanctionTypeId, SanctionCode, SanctionName, Description, DisplayOrder, IsActive, CreatedBy, CreatedAt)
    SELECT sanction_type_id, LTRIM(RTRIM(sanction_code)), LTRIM(RTRIM(sanction_name)), description, display_order,
           ISNULL(is_active, 1), created_by, ISNULL(created_date, CAST(SYSDATETIMEOFFSET() AT TIME ZONE N'Singapore Standard Time' AS DATETIME))
    FROM #OldSanctionTypes;
    SET IDENTITY_INSERT ovr.SanctionTypes OFF;

    SET IDENTITY_INSERT ovr.ViolationOffenseLevelSanctionMap ON;
    INSERT INTO ovr.ViolationOffenseLevelSanctionMap (MapId, ViolationTypeId, OffenseLevelId, SanctionTypeId)
    SELECT map_id, violation_type_id, offense_level_id, sanction_type_id FROM #OldSanctionMap;
    SET IDENTITY_INSERT ovr.ViolationOffenseLevelSanctionMap OFF;

    SET IDENTITY_INSERT ovr.Templates ON;
    INSERT INTO ovr.Templates (TemplateId, TemplateName, IsActive, CreatedBy, CreatedAt)
    SELECT template_id, LTRIM(RTRIM(template_name)), ISNULL(is_active, 1), created_by, ISNULL(created_at, CAST(SYSDATETIMEOFFSET() AT TIME ZONE N'Singapore Standard Time' AS DATETIME))
    FROM #OldTemplates;
    SET IDENTITY_INSERT ovr.Templates OFF;

    -- 5.2 Reports
    SET IDENTITY_INSERT ovr.ViolationReports ON;
    INSERT INTO ovr.ViolationReports (ReportId, EmployeeId, EmployeeFullName, PositionTitle, DepartmentName,
                                      TeamLead1Id, TeamLead2Id, DiscussionSummary, ViolationSummary,
                                      EmployeeCommentsCommitments, SupervisorCommentsCommitments, AdditionalNotes,
                                      Status, IsDeleted, CreatedBy, CreatedAt)
    SELECT r.ovr_id, r.employee_id, r.employee_fullname, r.positon_title, r.department_name,
           r.team_lead1_id, r.team_lead2_id, r.discussion_summary, r.violation_summary,
           r.employee_comments_commitments, r.supervisor_comments_commitments, r.additional_notes,
           st.Status, ISNULL(r.is_deleted, 0), r.created_by, ISNULL(r.created_date, CAST(SYSDATETIMEOFFSET() AT TIME ZONE N'Singapore Standard Time' AS DATETIME))
    FROM #OldReports r
    JOIN #ReportStatus st ON st.ovr_id = r.ovr_id;
    SET IDENTITY_INSERT ovr.ViolationReports OFF;

    -- 5.3 Records (+ name snapshots from the setup as migrated above)
    SET IDENTITY_INSERT ovr.ViolationRecords ON;
    INSERT INTO ovr.ViolationRecords (ViolationRecordId, ReportId, ViolationTypeId, ViolationName, Specifics, CreatedBy, CreatedAt)
    SELECT r.violation_id, r.ovr_id, r.violation_type_id, LTRIM(RTRIM(v.violation_name)), r.specifics,
           r.created_by, ISNULL(r.created_date, CAST(SYSDATETIMEOFFSET() AT TIME ZONE N'Singapore Standard Time' AS DATETIME))
    FROM #OldViolationRecords r
    JOIN #OldViolationTypes v ON v.violation_type_id = r.violation_type_id;
    SET IDENTITY_INSERT ovr.ViolationRecords OFF;

    SET IDENTITY_INSERT ovr.OffenseRecords ON;
    INSERT INTO ovr.OffenseRecords (OffenseRecordId, ReportId, OffenseItemId, OffenseName, OffenseLevelId, OffenseLevelName,
                                    Specifics, CreatedBy, CreatedAt)
    SELECT r.offense_record_id, r.ovr_id, r.offense_item_id, LTRIM(RTRIM(i.offense_name)), i.offense_level_id,
           LTRIM(RTRIM(l.offense_level_name)), r.specifics, r.created_by, ISNULL(r.created_date, CAST(SYSDATETIMEOFFSET() AT TIME ZONE N'Singapore Standard Time' AS DATETIME))
    FROM #OldOffenseRecords r
    JOIN #OldOffenseItems i ON i.offense_item_id = r.offense_item_id
    LEFT JOIN #OldOffenseLevels l ON l.offense_level_id = i.offense_level_id;
    SET IDENTITY_INSERT ovr.OffenseRecords OFF;

    SET IDENTITY_INSERT ovr.SanctionRecords ON;
    INSERT INTO ovr.SanctionRecords (SanctionRecordId, ReportId, SanctionTypeId, SanctionName, CreatedBy, CreatedAt)
    SELECT r.sanction_record_id, r.ovr_id, r.sanction_type_id, LTRIM(RTRIM(s.sanction_name)), r.created_by, ISNULL(r.created_date, CAST(SYSDATETIMEOFFSET() AT TIME ZONE N'Singapore Standard Time' AS DATETIME))
    FROM #OldSanctionRecords r
    JOIN #OldSanctionTypes s ON s.sanction_type_id = r.sanction_type_id;
    SET IDENTITY_INSERT ovr.SanctionRecords OFF;

    -- 5.4 Signatures
    SET IDENTITY_INSERT ovr.Signatures ON;
    INSERT INTO ovr.Signatures (SignatureId, ReportId, Role, SignedByEmployeeId, Signature, SignedAt)
    SELECT signature_record_id, ovr_id, Role, employee_id, signature, signed_at
    FROM #Signatures;
    SET IDENTITY_INSERT ovr.Signatures OFF;

    COMMIT;
    PRINT N'OVR data loaded.';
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
SELECT N'ovr_violation_types -> ViolationTypes' AS Mapping, (SELECT COUNT(*) FROM #OldViolationTypes) AS OldRows, (SELECT COUNT(*) FROM ovr.ViolationTypes) AS NewRows
UNION ALL SELECT N'ovr_offense_levels -> OffenseLevels',                 (SELECT COUNT(*) FROM #OldOffenseLevels),    (SELECT COUNT(*) FROM ovr.OffenseLevels)
UNION ALL SELECT N'ovr_violation_offense_level_map -> ViolationOffenseLevelMap', (SELECT COUNT(*) FROM #OldLevelMap), (SELECT COUNT(*) FROM ovr.ViolationOffenseLevelMap)
UNION ALL SELECT N'ovr_offense_items -> OffenseItems',                   (SELECT COUNT(*) FROM #OldOffenseItems),     (SELECT COUNT(*) FROM ovr.OffenseItems)
UNION ALL SELECT N'ovr_offense_items skipped (blank, unused)',            (SELECT COUNT(*) FROM #SkippedOffenseItems), 0
UNION ALL SELECT N'ovr_sanction_type -> SanctionTypes',                  (SELECT COUNT(*) FROM #OldSanctionTypes),    (SELECT COUNT(*) FROM ovr.SanctionTypes)
UNION ALL SELECT N'ovr_violation_offense_level_sanction_map -> ViolationOffenseLevelSanctionMap', (SELECT COUNT(*) FROM #OldSanctionMap), (SELECT COUNT(*) FROM ovr.ViolationOffenseLevelSanctionMap)
UNION ALL SELECT N'ovr_templates -> Templates',                          (SELECT COUNT(*) FROM #OldTemplates),        (SELECT COUNT(*) FROM ovr.Templates)
UNION ALL SELECT N'ovr_violation_reports -> ViolationReports',           (SELECT COUNT(*) FROM #OldReports),          (SELECT COUNT(*) FROM ovr.ViolationReports)
UNION ALL SELECT N'ovr_violation_records -> ViolationRecords',           (SELECT COUNT(*) FROM #OldViolationRecords), (SELECT COUNT(*) FROM ovr.ViolationRecords)
UNION ALL SELECT N'ovr_offense_records -> OffenseRecords',               (SELECT COUNT(*) FROM #OldOffenseRecords),   (SELECT COUNT(*) FROM ovr.OffenseRecords)
UNION ALL SELECT N'ovr_sanction_records -> SanctionRecords',             (SELECT COUNT(*) FROM #OldSanctionRecords),  (SELECT COUNT(*) FROM ovr.SanctionRecords)
UNION ALL SELECT N'ovr_signatures -> Signatures',                        (SELECT COUNT(*) FROM #OldSignatures),       (SELECT COUNT(*) FROM ovr.Signatures)
UNION ALL SELECT N'ovr_offense_item_sanction_map -> (not migrated)',     (SELECT RowCnt FROM #OldItemSanctionMapCount), 0;

SELECT Status, COUNT(*) AS Reports FROM ovr.ViolationReports GROUP BY Status;

-- Codes generated from names in step 2b (review; editable later in OVR settings)
SELECT g.TableName, g.Id, g.Code AS GeneratedCode, c.Name
FROM #GeneratedCodes g
JOIN #CodeSource c ON c.TableName = g.TableName AND c.Id = g.Id
ORDER BY g.TableName, g.Id;

-- Warnings (loaded, but worth a look)
SELECT N'Report has no DepartmentId (old table kept only the name)' AS Warning, CONCAT(COUNT(*), N' report(s)') AS Detail
FROM ovr.ViolationReports WHERE DepartmentId IS NULL HAVING COUNT(*) > 0
UNION ALL
SELECT N'Blank offense item skipped (no name, used by no report)', CONCAT(N'offense_item_id ', offense_item_id)
FROM #SkippedOffenseItems
UNION ALL
SELECT N'Created date was missing - migration time used', CONCAT(Cnt, N' row(s) in ', Tbl)
FROM (SELECT N'ovr_violation_types' AS Tbl, COUNT(*) AS Cnt FROM #OldViolationTypes WHERE created_date IS NULL
      UNION ALL SELECT N'ovr_offense_levels',    COUNT(*) FROM #OldOffenseLevels    WHERE created_date IS NULL
      UNION ALL SELECT N'ovr_offense_items',     COUNT(*) FROM #OldOffenseItems     WHERE created_date IS NULL
      UNION ALL SELECT N'ovr_sanction_type',     COUNT(*) FROM #OldSanctionTypes    WHERE created_date IS NULL
      UNION ALL SELECT N'ovr_templates',         COUNT(*) FROM #OldTemplates        WHERE created_at   IS NULL
      UNION ALL SELECT N'ovr_violation_reports', COUNT(*) FROM #OldReports          WHERE created_date IS NULL
      UNION ALL SELECT N'ovr_violation_records', COUNT(*) FROM #OldViolationRecords WHERE created_date IS NULL
      UNION ALL SELECT N'ovr_offense_records',   COUNT(*) FROM #OldOffenseRecords   WHERE created_date IS NULL
      UNION ALL SELECT N'ovr_sanction_records',  COUNT(*) FROM #OldSanctionRecords  WHERE created_date IS NULL) x
WHERE Cnt > 0
UNION ALL
SELECT N'Signature role was re-cased to Supervisor / Employee', CONCAT(COUNT(*), N' signature(s)')
FROM #Signatures WHERE OldRole COLLATE Latin1_General_BIN <> Role HAVING COUNT(*) > 0;
GO

SET NOEXEC OFF;   -- always last
GO


/* =============================================================================
   RESET  (commented out) - empties the ovr tables to run again. Before go-live only.
   ============================================================================= */
/*
BEGIN TRAN;
    DELETE FROM ovr.Signatures;
    DELETE FROM ovr.SanctionRecords;
    DELETE FROM ovr.OffenseRecords;
    DELETE FROM ovr.ViolationRecords;
    DELETE FROM ovr.ViolationReports;
    DELETE FROM ovr.Templates;
    DELETE FROM ovr.ViolationOffenseLevelSanctionMap;
    DELETE FROM ovr.OffenseItems;
    DELETE FROM ovr.SanctionTypes;
    DELETE FROM ovr.ViolationOffenseLevelMap;
    DELETE FROM ovr.OffenseLevels;
    DELETE FROM ovr.ViolationTypes;
COMMIT;
GO
*/
