/* =============================================================================
   CORETRACK - APP SCHEMA: ALIGN THE MANUALLY CREATED TABLES
   -----------------------------------------------------------------------------
   Database   : [cas.coretrack]
   Schema     : app
   Prepared   : 2026-11-06
   Run on     : the database where Database/Manual/app.sql was run by hand.
   Target     : the same structure as Database/Sql/App_Schema.sql (fresh build).

   What it does (each step is guarded, so the script can be re-run after a
   failure is fixed):
     1  Rename tables          PERMISSIONS -> Permissions, EmployeeRoster -> EmployeeRosters
     2  Rename columns         e.g. UserAccess.UserAccessId -> UserAccessTypeId,
                               CreatedDate/ModifiedBy/ModifiedDate -> CreatedAt/UpdatedBy/UpdatedAt
     3  Rename PK / default constraints to the App_Schema.sql names
     4  Fix column types       SavedSignatures.IsDeleted VARCHAR -> BIT, widen menu columns,
                               NULL -> NOT NULL where the fresh file says so
     5  Add new columns        AccessTypeCode, DisplayOrder, IsActive, audit columns
     6  Menus                  create UserAccessTypeMenus, fold the per-access-type copies
                               of each menu into one row, drop SystemMenus.UserAccessTypeId
     7  Data checks            stops before step 8 if duplicates/orphans would break it
     8  Relations              foreign keys, unique constraints, indexes
     9  Check                  lists the final columns

   BEFORE YOU RUN: take a backup. Step 6 deletes the duplicate menu rows after
   copying their access types into the new map.

   Not changed: column ORDER. SQL Server appends new columns at the end, so
   the existing tables keep their original column order; only a fresh build
   from App_Schema.sql has the grouped order.
   ============================================================================= */

USE [cas.coretrack];
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
GO


/* =============================================================================
   1. RENAME TABLES
   ============================================================================= */

-- 1.1 PERMISSIONS -> Permissions (case-only rename goes through a temporary name)
IF EXISTS (SELECT 1 FROM sys.tables
           WHERE schema_id = SCHEMA_ID(N'app')
             AND name COLLATE Latin1_General_BIN = N'PERMISSIONS')
BEGIN
    EXEC sp_rename N'app.PERMISSIONS', N'Permissions_tmp';
    EXEC sp_rename N'app.Permissions_tmp', N'Permissions';
END
GO

-- 1.2 EmployeeRoster -> EmployeeRosters
IF OBJECT_ID(N'app.EmployeeRoster', N'U') IS NOT NULL AND OBJECT_ID(N'app.EmployeeRosters', N'U') IS NULL
    EXEC sp_rename N'app.EmployeeRoster', N'EmployeeRosters';
GO


/* =============================================================================
   2. RENAME COLUMNS  (processed in Seq order; UserAccess.UserAccessId must
                       become UserAccessTypeId BEFORE AccessId becomes UserAccessId)
   ============================================================================= */
DECLARE @Renames TABLE (Seq INT, TableName SYSNAME, OldName SYSNAME, NewName SYSNAME);
INSERT INTO @Renames VALUES
    ( 1, N'UserAccessTypes',           N'AccessTypeId',           N'UserAccessTypeId'),
    ( 2, N'UserAccessTypes',           N'AccessType',             N'AccessTypeName'),
    ( 3, N'Permissions',               N'Permission',             N'PermissionCode'),
    ( 4, N'UserAccessTypePermissions', N'AccessTypePermissionId', N'UserAccessTypePermissionId'),
    ( 5, N'UserAccess',                N'UserAccessId',           N'UserAccessTypeId'),
    ( 6, N'UserAccess',                N'AccessId',               N'UserAccessId'),
    ( 7, N'UserAccess',                N'CreatedDate',            N'CreatedAt'),
    ( 8, N'SystemMenus',               N'ParentId',               N'ParentMenuId'),
    ( 9, N'SystemMenus',               N'OrderBy',                N'DisplayOrder'),
    (10, N'EmployeeSavedSignatures',   N'SignatureId',            N'SavedSignatureId'),
    (11, N'EmployeeSavedSignatures',   N'CreatedDate',            N'CreatedAt'),
    (12, N'RosterTeams',               N'CreatedDate',            N'CreatedAt'),
    (13, N'RosterTeams',               N'ModifiedBy',             N'UpdatedBy'),
    (14, N'RosterTeams',               N'ModifiedDate',           N'UpdatedAt'),
    (15, N'EmployeeRosters',           N'RosterId',               N'EmployeeRosterId'),
    (16, N'EmployeeRosters',           N'CreatedDate',            N'CreatedAt'),
    (17, N'EmployeeRosters',           N'ModifiedBy',             N'UpdatedBy'),
    (18, N'EmployeeRosters',           N'ModifiedDate',           N'UpdatedAt');

DECLARE @Seq INT = 1, @MaxSeq INT = (SELECT MAX(Seq) FROM @Renames),
        @Table SYSNAME, @Old SYSNAME, @New SYSNAME, @Obj NVARCHAR(400);
WHILE @Seq <= @MaxSeq
BEGIN
    SELECT @Table = TableName, @Old = OldName, @New = NewName FROM @Renames WHERE Seq = @Seq;
    IF COL_LENGTH(N'app.' + @Table, @Old) IS NOT NULL AND COL_LENGTH(N'app.' + @Table, @New) IS NULL
    BEGIN
        SET @Obj = N'app.' + QUOTENAME(@Table) + N'.' + QUOTENAME(@Old);
        EXEC sp_rename @objname = @Obj, @newname = @New, @objtype = N'COLUMN';
        PRINT N'Renamed app.' + @Table + N'.' + @Old + N' -> ' + @New;
    END
    SET @Seq += 1;
END
GO


/* =============================================================================
   3. RENAME PRIMARY KEY AND DEFAULT CONSTRAINTS  (to the App_Schema.sql names)
   ============================================================================= */
DECLARE @Constraints TABLE (Seq INT IDENTITY(1,1), OldName SYSNAME, NewName SYSNAME);
INSERT INTO @Constraints (OldName, NewName) VALUES
    (N'PK_UserAccessTypes_AccessTypeId',                      N'PK_UserAccessTypes'),
    (N'PK_Permissions_PermissionId',                          N'PK_Permissions'),
    (N'PK_UserAccessTypePermissions_AccessTypePermissionId',  N'PK_UserAccessTypePermissions'),
    (N'PK_UserAccess_UserAccessId',                           N'PK_UserAccess'),
    (N'PK_SystemMenus_MenuId',                                N'PK_SystemMenus'),
    (N'PK_app.EmployeeSavedSignatures_SignatureId',           N'PK_EmployeeSavedSignatures'),
    (N'PK_RosterTeams_TeamId',                                N'PK_RosterTeams'),
    (N'PK_EmployeeRoster_RosterId',                           N'PK_EmployeeRosters'),
    (N'DF_user_access_is_active',                             N'DF_UserAccessTypes_IsActive'),
    (N'DF_permissions_is_active',                             N'DF_Permissions_IsActive'),
    (N'DF_user_access_type_permissions_is_active',            N'DF_UserAccessTypePermissions_IsActive'),
    (N'DF_user_access_is_active_1',                           N'DF_UserAccess_IsActive'),
    (N'DF_roster_teams_is_active',                            N'DF_RosterTeams_IsActive'),
    (N'DF_employee_rosters_is_active',                        N'DF_EmployeeRosters_IsActive');

DECLARE @Seq INT = 1, @MaxSeq INT = (SELECT MAX(Seq) FROM @Constraints),
        @Old SYSNAME, @New SYSNAME, @Obj NVARCHAR(400);
WHILE @Seq <= @MaxSeq
BEGIN
    SELECT @Old = OldName, @New = NewName FROM @Constraints WHERE Seq = @Seq;
    SET @Obj = N'app.' + QUOTENAME(@Old);
    IF OBJECT_ID(@Obj) IS NOT NULL AND OBJECT_ID(N'app.' + QUOTENAME(@New)) IS NULL
    BEGIN
        EXEC sp_rename @objname = @Obj, @newname = @New, @objtype = N'OBJECT';
        PRINT N'Renamed constraint ' + @Old + N' -> ' + @New;
    END
    SET @Seq += 1;
END
GO


/* =============================================================================
   4. FIX COLUMN TYPES / NULLABILITY
   ============================================================================= */

-- 4.1 EmployeeSavedSignatures.IsDeleted: VARCHAR 'true'/'false' -> BIT
IF EXISTS (SELECT 1 FROM sys.columns
           WHERE object_id = OBJECT_ID(N'app.EmployeeSavedSignatures')
             AND name = N'IsDeleted' AND TYPE_NAME(system_type_id) <> N'bit')
BEGIN
    EXEC (N'ALTER TABLE app.EmployeeSavedSignatures
              ADD IsDeleted_Bit BIT NOT NULL CONSTRAINT DF_EmployeeSavedSignatures_IsDeleted DEFAULT (0);');
    EXEC (N'UPDATE app.EmployeeSavedSignatures
              SET IsDeleted_Bit = CASE WHEN LOWER(LTRIM(RTRIM(IsDeleted))) IN (N''true'', N''1'') THEN 1 ELSE 0 END;');
    EXEC (N'ALTER TABLE app.EmployeeSavedSignatures DROP COLUMN IsDeleted;');
    EXEC sp_rename N'app.EmployeeSavedSignatures.IsDeleted_Bit', N'IsDeleted', N'COLUMN';
    PRINT N'Converted app.EmployeeSavedSignatures.IsDeleted to BIT';
END
GO

-- 4.2 EmployeeSavedSignatures.CreatedAt: NULL -> NOT NULL with default
IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'app.EmployeeSavedSignatures') AND name = N'CreatedAt' AND is_nullable = 1)
BEGIN
    EXEC (N'UPDATE app.EmployeeSavedSignatures SET CreatedAt = GETDATE() WHERE CreatedAt IS NULL;');
    EXEC (N'ALTER TABLE app.EmployeeSavedSignatures ALTER COLUMN CreatedAt DATETIME NOT NULL;');
END
GO

-- 4.3 UserAccess.CreatedAt: NULL -> NOT NULL with default
IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'app.UserAccess') AND name = N'CreatedAt' AND is_nullable = 1)
BEGIN
    EXEC (N'UPDATE app.UserAccess SET CreatedAt = GETDATE() WHERE CreatedAt IS NULL;');
    EXEC (N'ALTER TABLE app.UserAccess ALTER COLUMN CreatedAt DATETIME NOT NULL;');
END
GO

-- 4.4 SystemMenus: widen text columns; IsParent / IsSubParent NULL -> NOT NULL
IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'app.SystemMenus') AND name = N'MenuPath' AND max_length < 400)
BEGIN
    ALTER TABLE app.SystemMenus ALTER COLUMN MenuName NVARCHAR(100) NOT NULL;
    ALTER TABLE app.SystemMenus ALTER COLUMN MenuPath NVARCHAR(200) NOT NULL;
    ALTER TABLE app.SystemMenus ALTER COLUMN MenuIcon NVARCHAR(100) NULL;
END
GO
IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'app.SystemMenus') AND name = N'IsParent' AND is_nullable = 1)
BEGIN
    UPDATE app.SystemMenus SET IsParent = 0 WHERE IsParent IS NULL;
    ALTER TABLE app.SystemMenus ALTER COLUMN IsParent BIT NOT NULL;
END
GO
IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'app.SystemMenus') AND name = N'IsSubParent' AND is_nullable = 1)
BEGIN
    UPDATE app.SystemMenus SET IsSubParent = 0 WHERE IsSubParent IS NULL;
    ALTER TABLE app.SystemMenus ALTER COLUMN IsSubParent BIT NOT NULL;
END
GO

-- 4.5 Missing default constraints on existing columns
DECLARE @Defaults TABLE (Seq INT IDENTITY(1,1), TableName SYSNAME, ColumnName SYSNAME, ConstraintName SYSNAME, DefaultExpr NVARCHAR(50));
INSERT INTO @Defaults (TableName, ColumnName, ConstraintName, DefaultExpr) VALUES
    (N'EmployeeSavedSignatures', N'CreatedAt',   N'DF_EmployeeSavedSignatures_CreatedAt', N'(GETDATE())'),
    (N'UserAccess',              N'CreatedAt',   N'DF_UserAccess_CreatedAt',              N'(GETDATE())'),
    (N'SystemMenus',             N'IsParent',    N'DF_SystemMenus_IsParent',              N'(0)'),
    (N'SystemMenus',             N'IsSubParent', N'DF_SystemMenus_IsSubParent',           N'(0)'),
    (N'RosterTeams',             N'CreatedAt',   N'DF_RosterTeams_CreatedAt',             N'(GETDATE())'),
    (N'EmployeeRosters',         N'CreatedAt',   N'DF_EmployeeRosters_CreatedAt',         N'(GETDATE())');

DECLARE @Seq INT = 1, @MaxSeq INT = (SELECT MAX(Seq) FROM @Defaults),
        @Table SYSNAME, @Col SYSNAME, @Name SYSNAME, @Expr NVARCHAR(50), @Sql NVARCHAR(MAX);
WHILE @Seq <= @MaxSeq
BEGIN
    SELECT @Table = TableName, @Col = ColumnName, @Name = ConstraintName, @Expr = DefaultExpr FROM @Defaults WHERE Seq = @Seq;
    IF COL_LENGTH(N'app.' + @Table, @Col) IS NOT NULL
       AND NOT EXISTS (SELECT 1 FROM sys.default_constraints dc
                       JOIN sys.columns c ON c.object_id = dc.parent_object_id AND c.column_id = dc.parent_column_id
                       WHERE dc.parent_object_id = OBJECT_ID(N'app.' + @Table) AND c.name = @Col)
    BEGIN
        SET @Sql = N'ALTER TABLE app.' + QUOTENAME(@Table) + N' ADD CONSTRAINT ' + QUOTENAME(@Name)
                 + N' DEFAULT ' + @Expr + N' FOR ' + QUOTENAME(@Col) + N';';
        EXEC (@Sql);
        PRINT N'Added ' + @Name;
    END
    SET @Seq += 1;
END
GO


/* =============================================================================
   5. ADD NEW COLUMNS
   ============================================================================= */
DECLARE @Columns TABLE (Seq INT IDENTITY(1,1), TableName SYSNAME, ColumnName SYSNAME, Definition NVARCHAR(300));
INSERT INTO @Columns (TableName, ColumnName, Definition) VALUES
    (N'UserAccessTypes',           N'AccessTypeCode', N'NVARCHAR(50) NULL'),     -- filled below, then NOT NULL
    (N'UserAccessTypes',           N'DisplayOrder',   N'INT NULL'),
    (N'UserAccessTypes',           N'CreatedBy',      N'INT NULL'),
    (N'UserAccessTypes',           N'CreatedAt',      N'DATETIME NOT NULL CONSTRAINT DF_UserAccessTypes_CreatedAt DEFAULT (GETDATE())'),
    (N'UserAccessTypes',           N'UpdatedBy',      N'INT NULL'),
    (N'UserAccessTypes',           N'UpdatedAt',      N'DATETIME NULL'),
    (N'Permissions',               N'CreatedBy',      N'INT NULL'),
    (N'Permissions',               N'CreatedAt',      N'DATETIME NOT NULL CONSTRAINT DF_Permissions_CreatedAt DEFAULT (GETDATE())'),
    (N'Permissions',               N'UpdatedBy',      N'INT NULL'),
    (N'Permissions',               N'UpdatedAt',      N'DATETIME NULL'),
    (N'UserAccessTypePermissions', N'CreatedBy',      N'INT NULL'),
    (N'UserAccessTypePermissions', N'CreatedAt',      N'DATETIME NOT NULL CONSTRAINT DF_UserAccessTypePermissions_CreatedAt DEFAULT (GETDATE())'),
    (N'UserAccessTypePermissions', N'UpdatedBy',      N'INT NULL'),
    (N'UserAccessTypePermissions', N'UpdatedAt',      N'DATETIME NULL'),
    (N'UserAccess',                N'UpdatedBy',      N'INT NULL'),
    (N'UserAccess',                N'UpdatedAt',      N'DATETIME NULL'),
    (N'SystemMenus',               N'IsActive',       N'BIT NOT NULL CONSTRAINT DF_SystemMenus_IsActive DEFAULT (1)'),
    (N'SystemMenus',               N'CreatedBy',      N'INT NULL'),
    (N'SystemMenus',               N'CreatedAt',      N'DATETIME NOT NULL CONSTRAINT DF_SystemMenus_CreatedAt DEFAULT (GETDATE())'),
    (N'SystemMenus',               N'UpdatedBy',      N'INT NULL'),
    (N'SystemMenus',               N'UpdatedAt',      N'DATETIME NULL'),
    (N'EmployeeSavedSignatures',   N'DeletedAt',      N'DATETIME NULL');

DECLARE @Seq INT = 1, @MaxSeq INT = (SELECT MAX(Seq) FROM @Columns),
        @Table SYSNAME, @Col SYSNAME, @Def NVARCHAR(300), @Sql NVARCHAR(MAX);
WHILE @Seq <= @MaxSeq
BEGIN
    SELECT @Table = TableName, @Col = ColumnName, @Def = Definition FROM @Columns WHERE Seq = @Seq;
    IF COL_LENGTH(N'app.' + @Table, @Col) IS NULL
    BEGIN
        SET @Sql = N'ALTER TABLE app.' + QUOTENAME(@Table) + N' ADD ' + QUOTENAME(@Col) + N' ' + @Def + N';';
        EXEC (@Sql);
        PRINT N'Added app.' + @Table + N'.' + @Col;
    END
    SET @Seq += 1;
END
GO

-- 5.1 Fill AccessTypeCode from the name (e.g. 'Senior Team Lead' -> 'SENIOR_TEAM_LEAD'), then make it required
IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'app.UserAccessTypes') AND name = N'AccessTypeCode' AND is_nullable = 1)
BEGIN
    EXEC (N'UPDATE app.UserAccessTypes
              SET AccessTypeCode = UPPER(REPLACE(REPLACE(REPLACE(LTRIM(RTRIM(AccessTypeName)), N''  '', N'' ''), N''  '', N'' ''), N'' '', N''_''))
            WHERE AccessTypeCode IS NULL;');
    EXEC (N'ALTER TABLE app.UserAccessTypes ALTER COLUMN AccessTypeCode NVARCHAR(50) NOT NULL;');
END
GO


/* =============================================================================
   6. MENUS: one row per menu + app.UserAccessTypeMenus
   ============================================================================= */

-- 6.1 Create the map table
IF OBJECT_ID(N'app.UserAccessTypeMenus', N'U') IS NULL
BEGIN
    CREATE TABLE app.UserAccessTypeMenus
    (
        UserAccessTypeMenuId  INT IDENTITY(1,1) NOT NULL,

        -- Grant
        UserAccessTypeId      INT               NOT NULL,
        MenuId                INT               NOT NULL,
        IsActive              BIT               NOT NULL CONSTRAINT DF_UserAccessTypeMenus_IsActive  DEFAULT (1),

        -- Audit
        CreatedBy             INT               NULL,
        CreatedAt             DATETIME          NOT NULL CONSTRAINT DF_UserAccessTypeMenus_CreatedAt DEFAULT (GETDATE()),

        CONSTRAINT PK_UserAccessTypeMenus PRIMARY KEY (UserAccessTypeMenuId)
    );
END
GO

-- 6.2 Fold the per-access-type copies into one menu row and move the type into the map.
--     A "same menu" = same MenuName + MenuPath under a parent with the same MenuName + MenuPath.
--     The lowest MenuId of each group is kept; children are re-pointed to the kept parent.
--     If copies of one menu had different icons or orders, the kept row's values win.
IF COL_LENGTH(N'app.SystemMenus', N'UserAccessTypeId') IS NOT NULL
BEGIN
    EXEC (N'
    SET XACT_ABORT ON;
    BEGIN TRY
        BEGIN TRAN;

        SELECT  m.MenuId,
                m.UserAccessTypeId,
                MenuKey = CONCAT(m.MenuName, N''|'', m.MenuPath, N''|'', p.MenuName, N''|'', p.MenuPath)
        INTO    #Menus
        FROM    app.SystemMenus m
        LEFT JOIN app.SystemMenus p ON p.MenuId = m.ParentMenuId;

        SELECT  MenuId, UserAccessTypeId, MenuKey,
                KeepId = MIN(MenuId) OVER (PARTITION BY MenuKey)
        INTO    #Keep
        FROM    #Menus;

        INSERT INTO app.UserAccessTypeMenus (UserAccessTypeId, MenuId)
        SELECT DISTINCT k.UserAccessTypeId, k.KeepId
        FROM   #Keep k
        WHERE  NOT EXISTS (SELECT 1 FROM app.UserAccessTypeMenus x
                           WHERE x.UserAccessTypeId = k.UserAccessTypeId AND x.MenuId = k.KeepId);

        UPDATE m
        SET    ParentMenuId = pk.KeepId
        FROM   app.SystemMenus m
        JOIN   #Keep mk ON mk.MenuId = m.MenuId AND mk.KeepId = m.MenuId
        JOIN   #Keep pk ON pk.MenuId = m.ParentMenuId;

        DELETE m
        FROM   app.SystemMenus m
        JOIN   #Keep k ON k.MenuId = m.MenuId
        WHERE  k.KeepId <> m.MenuId;

        ALTER TABLE app.SystemMenus DROP COLUMN UserAccessTypeId;

        COMMIT;
        PRINT N''Menus folded into one row each; access types moved to app.UserAccessTypeMenus.'';
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK;
        THROW;
    END CATCH;');
END
GO


/* =============================================================================
   7. DATA CHECKS  (anything listed here would make step 8 fail - fix and re-run)
   ============================================================================= */
DECLARE @Issues TABLE (Issue NVARCHAR(200), Detail NVARCHAR(400));

INSERT INTO @Issues
SELECT N'UserAccess: user holds the same type twice', CONCAT(N'UserId ', UserId, N', type ', UserAccessTypeId)
FROM app.UserAccess GROUP BY UserId, UserAccessTypeId HAVING COUNT(*) > 1;

INSERT INTO @Issues
SELECT N'UserAccess: unknown access type', CONCAT(N'UserAccessId ', ua.UserAccessId, N', type ', ua.UserAccessTypeId)
FROM app.UserAccess ua WHERE NOT EXISTS (SELECT 1 FROM app.UserAccessTypes t WHERE t.UserAccessTypeId = ua.UserAccessTypeId);

INSERT INTO @Issues
SELECT N'UserAccessTypes: duplicate code', AccessTypeCode
FROM app.UserAccessTypes GROUP BY AccessTypeCode HAVING COUNT(*) > 1;

INSERT INTO @Issues
SELECT N'Permissions: duplicate code', PermissionCode
FROM app.Permissions GROUP BY PermissionCode HAVING COUNT(*) > 1;

INSERT INTO @Issues
SELECT N'UserAccessTypePermissions: duplicate grant', CONCAT(N'type ', UserAccessTypeId, N', permission ', PermissionId)
FROM app.UserAccessTypePermissions GROUP BY UserAccessTypeId, PermissionId HAVING COUNT(*) > 1;

INSERT INTO @Issues
SELECT N'UserAccessTypePermissions: unknown type or permission', CONCAT(N'row ', g.UserAccessTypePermissionId)
FROM app.UserAccessTypePermissions g
WHERE NOT EXISTS (SELECT 1 FROM app.UserAccessTypes t WHERE t.UserAccessTypeId = g.UserAccessTypeId)
   OR NOT EXISTS (SELECT 1 FROM app.Permissions     p WHERE p.PermissionId     = g.PermissionId);

INSERT INTO @Issues
SELECT N'SystemMenus: parent menu does not exist', CONCAT(N'MenuId ', m.MenuId, N', parent ', m.ParentMenuId)
FROM app.SystemMenus m
WHERE m.ParentMenuId IS NOT NULL AND NOT EXISTS (SELECT 1 FROM app.SystemMenus p WHERE p.MenuId = m.ParentMenuId);

INSERT INTO @Issues
SELECT N'UserAccessTypeMenus: unknown access type', CONCAT(N'row ', x.UserAccessTypeMenuId, N', type ', x.UserAccessTypeId)
FROM app.UserAccessTypeMenus x WHERE NOT EXISTS (SELECT 1 FROM app.UserAccessTypes t WHERE t.UserAccessTypeId = x.UserAccessTypeId);

INSERT INTO @Issues
SELECT N'EmployeeRosters: unknown team', CONCAT(N'EmployeeRosterId ', r.EmployeeRosterId, N', team ', r.TeamId)
FROM app.EmployeeRosters r WHERE NOT EXISTS (SELECT 1 FROM app.RosterTeams t WHERE t.TeamId = r.TeamId);

INSERT INTO @Issues
SELECT N'EmployeeRosters: more than one active team', CONCAT(N'EmployeeId ', EmployeeId)
FROM app.EmployeeRosters WHERE IsActive = 1 GROUP BY EmployeeId HAVING COUNT(*) > 1;

INSERT INTO @Issues
SELECT N'RosterTeams: duplicate active team name', TeamName
FROM app.RosterTeams WHERE IsActive = 1 GROUP BY TeamName HAVING COUNT(*) > 1;

IF EXISTS (SELECT 1 FROM @Issues)
BEGIN
    SELECT * FROM @Issues ORDER BY Issue, Detail;
    RAISERROR (N'Data checks failed - see the list above. Fix the rows and re-run this script.', 16, 1);
    SET NOEXEC ON;   -- skip steps 8 and 9
END
GO


/* =============================================================================
   8. RELATIONS: FOREIGN KEYS, UNIQUE CONSTRAINTS, INDEXES
   ============================================================================= */

-- 8.1 Unique constraints
IF OBJECT_ID(N'app.UQ_UserAccessTypes_AccessTypeCode', N'UQ') IS NULL
    ALTER TABLE app.UserAccessTypes ADD CONSTRAINT UQ_UserAccessTypes_AccessTypeCode UNIQUE (AccessTypeCode);
IF OBJECT_ID(N'app.UQ_Permissions_PermissionCode', N'UQ') IS NULL
    ALTER TABLE app.Permissions ADD CONSTRAINT UQ_Permissions_PermissionCode UNIQUE (PermissionCode);
IF OBJECT_ID(N'app.UQ_UserAccessTypePermissions_Type_Permission', N'UQ') IS NULL
    ALTER TABLE app.UserAccessTypePermissions ADD CONSTRAINT UQ_UserAccessTypePermissions_Type_Permission UNIQUE (UserAccessTypeId, PermissionId);
IF OBJECT_ID(N'app.UQ_UserAccess_User_Type', N'UQ') IS NULL
    ALTER TABLE app.UserAccess ADD CONSTRAINT UQ_UserAccess_User_Type UNIQUE (UserId, UserAccessTypeId);
IF OBJECT_ID(N'app.UQ_UserAccessTypeMenus_Type_Menu', N'UQ') IS NULL
    ALTER TABLE app.UserAccessTypeMenus ADD CONSTRAINT UQ_UserAccessTypeMenus_Type_Menu UNIQUE (UserAccessTypeId, MenuId);
GO

-- 8.2 Foreign keys
IF OBJECT_ID(N'app.FK_UserAccessTypePermissions_UserAccessTypes', N'F') IS NULL
    ALTER TABLE app.UserAccessTypePermissions ADD CONSTRAINT FK_UserAccessTypePermissions_UserAccessTypes
        FOREIGN KEY (UserAccessTypeId) REFERENCES app.UserAccessTypes (UserAccessTypeId);
IF OBJECT_ID(N'app.FK_UserAccessTypePermissions_Permissions', N'F') IS NULL
    ALTER TABLE app.UserAccessTypePermissions ADD CONSTRAINT FK_UserAccessTypePermissions_Permissions
        FOREIGN KEY (PermissionId) REFERENCES app.Permissions (PermissionId);
IF OBJECT_ID(N'app.FK_UserAccess_UserAccessTypes', N'F') IS NULL
    ALTER TABLE app.UserAccess ADD CONSTRAINT FK_UserAccess_UserAccessTypes
        FOREIGN KEY (UserAccessTypeId) REFERENCES app.UserAccessTypes (UserAccessTypeId);
IF OBJECT_ID(N'app.FK_SystemMenus_ParentMenu', N'F') IS NULL
    ALTER TABLE app.SystemMenus ADD CONSTRAINT FK_SystemMenus_ParentMenu
        FOREIGN KEY (ParentMenuId) REFERENCES app.SystemMenus (MenuId);
IF OBJECT_ID(N'app.CK_SystemMenus_NotOwnParent', N'C') IS NULL
    ALTER TABLE app.SystemMenus ADD CONSTRAINT CK_SystemMenus_NotOwnParent
        CHECK (ParentMenuId IS NULL OR ParentMenuId <> MenuId);
IF OBJECT_ID(N'app.FK_UserAccessTypeMenus_UserAccessTypes', N'F') IS NULL
    ALTER TABLE app.UserAccessTypeMenus ADD CONSTRAINT FK_UserAccessTypeMenus_UserAccessTypes
        FOREIGN KEY (UserAccessTypeId) REFERENCES app.UserAccessTypes (UserAccessTypeId);
IF OBJECT_ID(N'app.FK_UserAccessTypeMenus_SystemMenus', N'F') IS NULL
    ALTER TABLE app.UserAccessTypeMenus ADD CONSTRAINT FK_UserAccessTypeMenus_SystemMenus
        FOREIGN KEY (MenuId) REFERENCES app.SystemMenus (MenuId);
IF OBJECT_ID(N'app.FK_EmployeeRosters_RosterTeams', N'F') IS NULL
    ALTER TABLE app.EmployeeRosters ADD CONSTRAINT FK_EmployeeRosters_RosterTeams
        FOREIGN KEY (TeamId) REFERENCES app.RosterTeams (TeamId);
GO

-- 8.3 Indexes (same as App_Schema.sql)
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_UserAccessTypePermissions_PermissionId' AND object_id = OBJECT_ID(N'app.UserAccessTypePermissions'))
    CREATE INDEX IX_UserAccessTypePermissions_PermissionId ON app.UserAccessTypePermissions (PermissionId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_UserAccess_UserAccessTypeId' AND object_id = OBJECT_ID(N'app.UserAccess'))
    CREATE INDEX IX_UserAccess_UserAccessTypeId ON app.UserAccess (UserAccessTypeId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_SystemMenus_ParentMenuId' AND object_id = OBJECT_ID(N'app.SystemMenus'))
    CREATE INDEX IX_SystemMenus_ParentMenuId ON app.SystemMenus (ParentMenuId, DisplayOrder);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_UserAccessTypeMenus_MenuId' AND object_id = OBJECT_ID(N'app.UserAccessTypeMenus'))
    CREATE INDEX IX_UserAccessTypeMenus_MenuId ON app.UserAccessTypeMenus (MenuId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_EmployeeSavedSignatures_EmployeeId_Active' AND object_id = OBJECT_ID(N'app.EmployeeSavedSignatures'))
    CREATE INDEX IX_EmployeeSavedSignatures_EmployeeId_Active ON app.EmployeeSavedSignatures (EmployeeId) WHERE IsDeleted = 0;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_RosterTeams_TeamName_Active' AND object_id = OBJECT_ID(N'app.RosterTeams'))
    CREATE UNIQUE INDEX UX_RosterTeams_TeamName_Active ON app.RosterTeams (TeamName) WHERE IsActive = 1;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_RosterTeams_DepartmentId' AND object_id = OBJECT_ID(N'app.RosterTeams'))
    CREATE INDEX IX_RosterTeams_DepartmentId ON app.RosterTeams (DepartmentId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_EmployeeRosters_EmployeeId_Active' AND object_id = OBJECT_ID(N'app.EmployeeRosters'))
    CREATE UNIQUE INDEX UX_EmployeeRosters_EmployeeId_Active ON app.EmployeeRosters (EmployeeId) WHERE IsActive = 1;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_EmployeeRosters_TeamId_Active' AND object_id = OBJECT_ID(N'app.EmployeeRosters'))
    CREATE INDEX IX_EmployeeRosters_TeamId_Active ON app.EmployeeRosters (TeamId) WHERE IsActive = 1;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_EmployeeRosters_TeamLeadId' AND object_id = OBJECT_ID(N'app.EmployeeRosters'))
    CREATE INDEX IX_EmployeeRosters_TeamLeadId ON app.EmployeeRosters (TeamLeadId);
GO


SET NOEXEC OFF;
GO

/* =============================================================================
   9. CHECK  (compare with App_Schema.sql; column order will differ - see header)
   ============================================================================= */
SELECT t.name AS TableName, c.column_id, c.name AS ColumnName,
       TYPE_NAME(c.user_type_id) AS DataType, c.max_length, c.is_nullable
FROM sys.tables t
JOIN sys.columns c ON c.object_id = t.object_id
WHERE t.schema_id = SCHEMA_ID(N'app')
ORDER BY t.name, c.column_id;

SELECT OBJECT_NAME(f.parent_object_id) AS TableName, f.name AS ForeignKey,
       OBJECT_NAME(f.referenced_object_id) AS ReferencedTable
FROM sys.foreign_keys f
WHERE f.schema_id = SCHEMA_ID(N'app')
ORDER BY TableName, ForeignKey;
GO
