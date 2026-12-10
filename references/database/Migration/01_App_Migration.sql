/* =============================================================================
   CORETRACK - DATA MIGRATION 01: APP SCHEMA (base data)
   -----------------------------------------------------------------------------
   Target     : [cas.coretrack].app   (structure: Database/Sql/App_Schema.sql)
   Source     : old.<table> synonyms -> [cas.ops_portal].dbo on the old server
                (run 00_Migration_Setup.sql first)
   Prepared   : 2026-11-17   Scope reduced: 2026-11-18

   Decisions (Ralph)
     - Old IDs are KEPT (IDENTITY_INSERT), so every reference, file path and
       emailed link that uses an id stays valid.
     - The tables this script fills are EMPTY before it runs; it stops otherwise.
     - Modules are migrated one at a time; app goes first.
     - 2026-11-18: access is not copied from the old database. This script migrates
       only the base data. Menus and the RBAC grants are seeded by
       App_Menus_And_Grants.sql (run it AFTER this script); user access (UserAccess)
       is set up in CoreTrack.

   Old (cas.ops_portal.dbo)        ->  New (cas.coretrack.app)
   ------------------------------      --------------------------------------------
   user_access_types               ->  UserAccessTypes          (+ AccessTypeCode from the name)
   permissions                     ->  Permissions              (+ any catalog code still missing)
   saved_signatures                ->  EmployeeSavedSignatures  (isDeleted 'true'/'false' -> BIT)
   roster_teams                    ->  RosterTeams
   employee_rosters                ->  EmployeeRosters          (+ EmployeeName from HRIS,
                                                                 + EmployeeSystemName from sfr3_system_details)

   NOT migrated by this script
   user_access_type_permissions    ->  UserAccessTypePermissions   seeded by App_Menus_And_Grants.sql
   system_menus                    ->  SystemMenus + UserAccessTypeMenus   seeded by App_Menus_And_Grants.sql
   user_access                     ->  UserAccess                  granted in CoreTrack (System Configuration)
   permission_denial_logs          ->  NOT CARRIED OVER (decided 2026-11-24). It was the old portal's
                                       log of 403s written by [HasPermission]. CoreTrack answers an
                                       out-of-scope record with 404 (ADR 0006), so a 403-only table
                                       would show part of the picture; denials go to the application
                                       log instead. The old rows stay in [cas.ops_portal] if needed.
   App_Menus_And_Grants.sql joins by AccessTypeCode, PermissionCode and MenuPath, never by id,
   so the ids kept here do not matter to it. The old grants remain a reference for review
   (SELECT * FROM old.user_access_type_permissions); its drift report lists rows it does not know.

   How it runs
     1  Pre-flight     synonyms reachable, target tables empty
     2  Stage          copy the old rows into #temp tables (reads the linked
                       server OUTSIDE any transaction, so no distributed transaction)
     3  Transform      access type codes, employee names, system names
     4  Data checks    stops before loading if a row would break a new constraint
     5  Load           one transaction, parents before children, old ids kept
     6  Catalog        adds permission codes the old table did not have (new ids)
     7  Report         old vs new row counts + warnings

   Run the whole file in ONE query window/session (the #temp tables live in the
   session). If it stops at step 1 or 4, fix the cause and run the whole file
   again - nothing has been written to app yet at that point.

   To undo a completed run, see the RESET block at the end (commented out).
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
IF OBJECT_ID(N'old.user_access_types', N'SN') IS NULL
BEGIN
    RAISERROR (N'Synonyms in schema [old] not found. Run 00_Migration_Setup.sql first.', 16, 1);
    SET NOEXEC ON;
END
GO

DECLARE @NotEmpty NVARCHAR(MAX) = N'';
SELECT @NotEmpty += t.TableName + N' (' + CAST(t.RowCnt AS NVARCHAR(20)) + N' rows)  '
FROM (VALUES
        (N'app.UserAccessTypes',           (SELECT COUNT(*) FROM app.UserAccessTypes)),
        (N'app.Permissions',               (SELECT COUNT(*) FROM app.Permissions)),
        (N'app.EmployeeSavedSignatures',   (SELECT COUNT(*) FROM app.EmployeeSavedSignatures)),
        (N'app.RosterTeams',               (SELECT COUNT(*) FROM app.RosterTeams)),
        (N'app.EmployeeRosters',           (SELECT COUNT(*) FROM app.EmployeeRosters))
     ) AS t (TableName, RowCnt)
WHERE t.RowCnt > 0;

IF @NotEmpty <> N''
BEGIN
    RAISERROR (N'These app tables already have data: %s. The migration expects empty tables (see the RESET block at the end).', 16, 1, @NotEmpty);
    SET NOEXEC ON;
END
GO


/* =============================================================================
   2. STAGE THE OLD ROWS  (linked-server reads, no transaction)
   ============================================================================= */
DROP TABLE IF EXISTS #OldTypes, #OldPermissions, #OldSignatures, #OldTeams, #OldRosters,
                     #OldSystemDetails, #OldEmployeeNames;

SELECT id, access_type, is_active
INTO   #OldTypes
FROM   old.user_access_types;

SELECT id, permission, description, is_active
INTO   #OldPermissions
FROM   old.permissions;

SELECT id, employeeId, signature, createdDate, isDeleted
INTO   #OldSignatures
FROM   old.saved_signatures;

SELECT id, name, department_id, default_team_lead_id, is_active, created_by, created_date, modified_by, modified_date
INTO   #OldTeams
FROM   old.roster_teams;

SELECT id, employee_id, team_id, team_lead_id, is_active, created_by, created_date, modified_by, modified_date
INTO   #OldRosters
FROM   old.employee_rosters;

SELECT employee_id, system_name
INTO   #OldSystemDetails
FROM   old.sfr3_system_details;

-- HR names for rostered employees (vw_evr_trainee_employees covers all HRIS employees, active or not)
SELECT e.employee_id, e.first_name, e.last_name
INTO   #OldEmployeeNames
FROM   old.vw_evr_trainee_employees e
WHERE  e.employee_id IN (SELECT DISTINCT employee_id FROM #OldRosters);

PRINT N'Staged old rows:';
SELECT N'user_access_types' AS OldTable, COUNT(*) AS RowsRead FROM #OldTypes
UNION ALL SELECT N'permissions',                  COUNT(*) FROM #OldPermissions
UNION ALL SELECT N'saved_signatures',             COUNT(*) FROM #OldSignatures
UNION ALL SELECT N'roster_teams',                 COUNT(*) FROM #OldTeams
UNION ALL SELECT N'employee_rosters',             COUNT(*) FROM #OldRosters
UNION ALL SELECT N'sfr3_system_details',          COUNT(*) FROM #OldSystemDetails;
GO


/* =============================================================================
   3. TRANSFORM
   ============================================================================= */
DROP TABLE IF EXISTS #Types, #Rosters;

-- 3.1 Access types: code from the name ('Senior Team Lead' -> 'SENIOR_TEAM_LEAD')
SELECT  id,
        AccessTypeName = LTRIM(RTRIM(access_type)),
        AccessTypeCode = UPPER(REPLACE(REPLACE(REPLACE(LTRIM(RTRIM(access_type)), N'  ', N' '), N'  ', N' '), N' ', N'_')),
        IsActive       = ISNULL(is_active, 1)
INTO    #Types
FROM    #OldTypes;

-- 3.2 Rosters: HR name + SFR3 system name (system name only on the ACTIVE roster row)
SELECT  r.id,
        r.employee_id,
        EmployeeName = COALESCE(NULLIF(LTRIM(RTRIM(CONCAT(n.first_name, N' ', n.last_name))), N''),
                                CONCAT(N'(no HR name - EmployeeId ', r.employee_id, N')')),
        HasHrName    = CASE WHEN NULLIF(LTRIM(RTRIM(CONCAT(n.first_name, N' ', n.last_name))), N'') IS NULL THEN 0 ELSE 1 END,
        EmployeeSystemName = CASE WHEN r.is_active = 1 THEN NULLIF(LTRIM(RTRIM(s.system_name)), N'') END,
        r.team_id, r.team_lead_id, r.is_active, r.created_by, r.created_date, r.modified_by, r.modified_date
INTO    #Rosters
FROM    #OldRosters r
LEFT JOIN #OldEmployeeNames n ON n.employee_id = r.employee_id
LEFT JOIN #OldSystemDetails s ON s.employee_id = r.employee_id;
GO


/* =============================================================================
   4. DATA CHECKS  (stop before loading - fix the old rows, or tell Claude the rule to apply)
   ============================================================================= */
DROP TABLE IF EXISTS #Issues;
CREATE TABLE #Issues (Issue NVARCHAR(200), Detail NVARCHAR(400));

-- Access types
INSERT INTO #Issues SELECT N'user_access_types: name missing', CONCAT(N'id ', id) FROM #Types WHERE NULLIF(AccessTypeName, N'') IS NULL;
INSERT INTO #Issues SELECT N'user_access_types: two types give the same code', CONCAT(AccessTypeCode, N' (ids ', STRING_AGG(CAST(id AS NVARCHAR(20)), N', '), N')')
FROM #Types GROUP BY AccessTypeCode HAVING COUNT(*) > 1;

-- Permissions
INSERT INTO #Issues SELECT N'permissions: code missing', CONCAT(N'id ', id) FROM #OldPermissions WHERE NULLIF(LTRIM(RTRIM(permission)), N'') IS NULL;
INSERT INTO #Issues SELECT N'permissions: duplicate code', CONCAT(UPPER(LTRIM(RTRIM(permission))), N' (ids ', STRING_AGG(CAST(id AS NVARCHAR(20)), N', '), N')')
FROM #OldPermissions GROUP BY UPPER(LTRIM(RTRIM(permission))) HAVING COUNT(*) > 1;

-- Saved signatures
INSERT INTO #Issues SELECT N'saved_signatures: employee or signature missing', CONCAT(N'id ', id)
FROM #OldSignatures WHERE employeeId IS NULL OR signature IS NULL;

-- Roster
INSERT INTO #Issues SELECT N'roster_teams: name missing or > 100 characters', CONCAT(N'id ', id)
FROM #OldTeams WHERE NULLIF(LTRIM(RTRIM(name)), N'') IS NULL OR LEN(name) > 100;
INSERT INTO #Issues SELECT N'roster_teams: two active teams with the same name', CONCAT(name, N' (ids ', STRING_AGG(CAST(id AS NVARCHAR(20)), N', '), N')')
FROM #OldTeams WHERE is_active = 1 GROUP BY name HAVING COUNT(*) > 1;
INSERT INTO #Issues SELECT N'employee_rosters: unknown team', CONCAT(N'id ', r.id, N', team ', r.team_id)
FROM #OldRosters r WHERE NOT EXISTS (SELECT 1 FROM #OldTeams t WHERE t.id = r.team_id);
INSERT INTO #Issues SELECT N'employee_rosters: employee on more than one active team',
       CONCAT(N'employee ', employee_id, N' (ids ', STRING_AGG(CAST(id AS NVARCHAR(20)), N', '), N')')
FROM #OldRosters WHERE is_active = 1 GROUP BY employee_id HAVING COUNT(*) > 1;
INSERT INTO #Issues SELECT N'sfr3_system_details: system name > 500 characters', CONCAT(N'employee ', employee_id)
FROM #OldSystemDetails WHERE LEN(system_name) > 500;

IF EXISTS (SELECT 1 FROM #Issues)
BEGIN
    SELECT * FROM #Issues ORDER BY Issue, Detail;
    RAISERROR (N'Data checks failed - nothing was written. See the list above.', 16, 1);
    SET NOEXEC ON;
END
GO


/* =============================================================================
   5. LOAD  (one transaction; old ids kept)
   ============================================================================= */
SET XACT_ABORT ON;
BEGIN TRY
    BEGIN TRAN;

    -- 5.1 Access types
    SET IDENTITY_INSERT app.UserAccessTypes ON;
    INSERT INTO app.UserAccessTypes (UserAccessTypeId, AccessTypeCode, AccessTypeName, IsActive)
    SELECT id, AccessTypeCode, AccessTypeName, IsActive FROM #Types;
    SET IDENTITY_INSERT app.UserAccessTypes OFF;

    -- 5.2 Permissions
    SET IDENTITY_INSERT app.Permissions ON;
    INSERT INTO app.Permissions (PermissionId, PermissionCode, Description, IsActive)
    SELECT id, LTRIM(RTRIM(permission)), description, ISNULL(is_active, 1) FROM #OldPermissions;
    SET IDENTITY_INSERT app.Permissions OFF;

    -- 5.3 Saved signatures
    SET IDENTITY_INSERT app.EmployeeSavedSignatures ON;
    INSERT INTO app.EmployeeSavedSignatures (SavedSignatureId, EmployeeId, Signature, IsDeleted, CreatedAt)
    SELECT id, employeeId, signature,
           CASE WHEN LOWER(LTRIM(RTRIM(isDeleted))) IN (N'true', N'1') THEN 1 ELSE 0 END,
           ISNULL(createdDate, CAST(SYSDATETIMEOFFSET() AT TIME ZONE N'Singapore Standard Time' AS DATETIME))
    FROM #OldSignatures;
    SET IDENTITY_INSERT app.EmployeeSavedSignatures OFF;

    -- 5.4 Roster teams
    SET IDENTITY_INSERT app.RosterTeams ON;
    INSERT INTO app.RosterTeams (TeamId, TeamName, DepartmentId, DefaultTeamLeadId, IsActive, CreatedBy, CreatedAt, UpdatedBy, UpdatedAt)
    SELECT id, LTRIM(RTRIM(name)), department_id, default_team_lead_id, ISNULL(is_active, 1),
           created_by, created_date, modified_by, modified_date
    FROM #OldTeams;
    SET IDENTITY_INSERT app.RosterTeams OFF;

    -- 5.5 Employee rosters
    SET IDENTITY_INSERT app.EmployeeRosters ON;
    INSERT INTO app.EmployeeRosters (EmployeeRosterId, EmployeeId, EmployeeName, EmployeeSystemName, TeamId, TeamLeadId,
                                     IsActive, CreatedBy, CreatedAt, UpdatedBy, UpdatedAt)
    SELECT id, employee_id, EmployeeName, EmployeeSystemName, team_id, team_lead_id,
           ISNULL(is_active, 1), created_by, created_date, modified_by, modified_date
    FROM #Rosters;
    SET IDENTITY_INSERT app.EmployeeRosters OFF;

    COMMIT;
    PRINT N'App base data loaded.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK;
    SET NOEXEC ON;   -- nothing was written; skip steps 6-7 so no catalog rows take an old id
    THROW;
END CATCH;
GO


/* =============================================================================
   6. PERMISSION CATALOG  (codes the new app checks but the old table did not have)
   ============================================================================= */
INSERT INTO app.Permissions (PermissionCode)
SELECT v.PermissionCode
FROM (VALUES
    (N'coaching.acknowledge'), (N'coaching.create'), (N'coaching.delete'), (N'coaching.edit'), (N'coaching.view'),
    (N'evr.acknowledge'), (N'evr.approve'), (N'evr.detect'), (N'evr.edit'), (N'evr.enrol'), (N'evr.note'),
    (N'evr.roster'), (N'evr.settings'), (N'evr.team'), (N'evr.view'),
    (N'filemanager.create'), (N'filemanager.delete'), (N'filemanager.edit'), (N'filemanager.view'),
    (N'global.view'),
    (N'ovr.acknowledge'), (N'ovr.create'), (N'ovr.delete'), (N'ovr.edit'), (N'ovr.view'),
    (N'ovrsettings.create'), (N'ovrsettings.delete'), (N'ovrsettings.edit'), (N'ovrsettings.view'),
    (N'performanceevaluation.acknowledge'), (N'performanceevaluation.create'), (N'performanceevaluation.delete'),
    (N'performanceevaluation.edit'), (N'performanceevaluation.email'), (N'performanceevaluation.view'),
    (N'pip.acknowledge'), (N'pip.create'), (N'pip.delete'), (N'pip.edit'), (N'pip.view'),
    (N'policy.acknowledge'), (N'policy.create'), (N'policy.delete'), (N'policy.edit'), (N'policy.sign'), (N'policy.view'),
    (N'savedsignature.create'), (N'savedsignature.delete'), (N'savedsignature.view'),
    (N'scorecard.acknowledge'), (N'scorecard.create'), (N'scorecard.delete'), (N'scorecard.edit'),
    (N'scorecard.email'), (N'scorecard.view'),
    (N'sfr3.create'), (N'sfr3.view'),
    (N'systemsettings.create'), (N'systemsettings.delete'), (N'systemsettings.edit'), (N'systemsettings.view')
) AS v (PermissionCode)
WHERE NOT EXISTS (SELECT 1 FROM app.Permissions p WHERE p.PermissionCode = v.PermissionCode);

PRINT CONCAT(N'Permission catalog: ', @@ROWCOUNT, N' code(s) added that the old table did not have (not granted to anyone yet).');
GO


/* =============================================================================
   7. REPORT
   ============================================================================= */

-- 7.1 Old vs new counts
SELECT N'user_access_types -> UserAccessTypes' AS Mapping,
       (SELECT COUNT(*) FROM #OldTypes) AS OldRows, (SELECT COUNT(*) FROM app.UserAccessTypes) AS NewRows
UNION ALL SELECT N'permissions -> Permissions (old rows only)',
       (SELECT COUNT(*) FROM #OldPermissions), (SELECT COUNT(*) FROM app.Permissions WHERE PermissionId IN (SELECT id FROM #OldPermissions))
UNION ALL SELECT N'permission catalog codes added (new ids)',
       0, (SELECT COUNT(*) FROM app.Permissions WHERE PermissionId NOT IN (SELECT id FROM #OldPermissions))
UNION ALL SELECT N'saved_signatures -> EmployeeSavedSignatures',
       (SELECT COUNT(*) FROM #OldSignatures), (SELECT COUNT(*) FROM app.EmployeeSavedSignatures)
UNION ALL SELECT N'roster_teams -> RosterTeams',
       (SELECT COUNT(*) FROM #OldTeams), (SELECT COUNT(*) FROM app.RosterTeams)
UNION ALL SELECT N'employee_rosters -> EmployeeRosters',
       (SELECT COUNT(*) FROM #OldRosters), (SELECT COUNT(*) FROM app.EmployeeRosters);

-- 7.2 Warnings (loaded, but worth a look)
SELECT N'Roster row has no HR name - a placeholder name was stored' AS Warning, CONCAT(N'EmployeeRosterId ', id, N', employee ', employee_id) AS Detail
FROM #Rosters WHERE HasHrName = 0
UNION ALL
SELECT N'SFR3 system name could not be placed - employee has no ACTIVE roster row (SFR3 imports will not match them)',
       CONCAT(N'employee ', s.employee_id, N': ', s.system_name)
FROM #OldSystemDetails s
WHERE NOT EXISTS (SELECT 1 FROM #OldRosters r WHERE r.employee_id = s.employee_id AND r.is_active = 1)
UNION ALL
SELECT N'Same SFR3 system name on more than one active roster row (an import would match the first one)',
       CONCAT(EmployeeSystemName, N' (', COUNT(*), N' rows)')
FROM app.EmployeeRosters WHERE IsActive = 1 AND EmployeeSystemName IS NOT NULL
GROUP BY EmployeeSystemName HAVING COUNT(*) > 1
UNION ALL
SELECT N'Saved signature had no created date - migration time used', CONCAT(N'SavedSignatureId ', id)
FROM #OldSignatures WHERE createdDate IS NULL;

-- 7.3 Next ids (new rows continue after the highest old id)
SELECT N'app.UserAccessTypes' AS TableName, IDENT_CURRENT(N'app.UserAccessTypes') AS CurrentIdentity
UNION ALL SELECT N'app.Permissions',               IDENT_CURRENT(N'app.Permissions')
UNION ALL SELECT N'app.EmployeeSavedSignatures',   IDENT_CURRENT(N'app.EmployeeSavedSignatures')
UNION ALL SELECT N'app.RosterTeams',               IDENT_CURRENT(N'app.RosterTeams')
UNION ALL SELECT N'app.EmployeeRosters',           IDENT_CURRENT(N'app.EmployeeRosters');
GO

SET NOEXEC OFF;   -- always last: re-enables the session if an earlier step stopped the script
GO


/* =============================================================================
   RESET  (commented out on purpose) - empties the tables this script fills so
   it can be run again from scratch. Only use before go-live.
   Access types and permissions cannot be deleted while grants, menu grants or user access
   you added by hand point to them: delete those first (the two lines marked
   below) - they will have to be added again afterwards (re-run App_Menus_And_Grants.sql).
   ============================================================================= */
/*
BEGIN TRAN;
    -- DELETE FROM app.UserAccessTypeMenus;         -- menu grants (App_Menus_And_Grants.sql or by hand; FK to UserAccessTypes)
    -- DELETE FROM app.UserAccessTypePermissions;   -- hand-made grants (only if any exist)
    -- DELETE FROM app.UserAccess;                  -- hand-made user access (only if any exist)
    DELETE FROM app.EmployeeRosters;
    DELETE FROM app.RosterTeams;
    DELETE FROM app.EmployeeSavedSignatures;
    DELETE FROM app.Permissions;
    DELETE FROM app.UserAccessTypes;
COMMIT;
-- Restart the identities so the next run reuses the old ids cleanly
DBCC CHECKIDENT (N'app.UserAccessTypes', RESEED, 0);
DBCC CHECKIDENT (N'app.Permissions', RESEED, 0);
DBCC CHECKIDENT (N'app.EmployeeSavedSignatures', RESEED, 0);
DBCC CHECKIDENT (N'app.RosterTeams', RESEED, 0);
DBCC CHECKIDENT (N'app.EmployeeRosters', RESEED, 0);
GO
*/
