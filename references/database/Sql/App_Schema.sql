/* =============================================================================
   CORETRACK - APP SCHEMA (GENERAL-PURPOSE SYSTEM TABLES)
   -----------------------------------------------------------------------------
   Database   : [cas.coretrack]
   Schema     : app
   Convention : PascalCase tables and columns (same as cch, scr, pev, pol, fmg, evr)
   Prepared   : 2026-11-06
   Basis      : Database/Manual/app.sql (tables created by hand) +
                core-ops-portal @ e795ed3 (user_access*, permissions, system_menus,
                saved_signatures, roster_teams, employee_rosters; UserAccessRepository,
                AccessTypes, SavedSignaturesService, RBAC matrix spec)

   This is the FRESH-BUILD version. For the tables already created by hand in
   the database, run Database/Manual/app_align.sql instead - it renames and
   reshapes them to match this file.

   Old DB (dbo)                   Manual app.sql                 app (this file)
   -----------------------------  -----------------------------  -----------------------------
   user_access_types              app.UserAccessTypes            app.UserAccessTypes
   permissions                    app.PERMISSIONS                app.Permissions
   user_access_type_permissions   app.UserAccessTypePermissions  app.UserAccessTypePermissions
   user_access                    app.UserAccess                 app.UserAccess
   system_menus                   app.SystemMenus                app.SystemMenus (one row per menu)
   (menus repeated per type)      -                              app.UserAccessTypeMenus   NEW map
   saved_signatures               app.EmployeeSavedSignatures    app.EmployeeSavedSignatures
   roster_teams                   app.RosterTeams                app.RosterTeams
   employee_rosters               app.EmployeeRoster             app.EmployeeRosters

   How the tables relate (all inside app):

     UserAccessTypes 1--* UserAccess                  (a user's access types)
     UserAccessTypes 1--* UserAccessTypePermissions *--1 Permissions
     UserAccessTypes 1--* UserAccessTypeMenus      *--1 SystemMenus
     SystemMenus     1--* SystemMenus              (ParentMenuId: menu tree)
     RosterTeams     1--* EmployeeRosters
     EmployeeSavedSignatures                       (stands alone; keyed by EmployeeId)

   Relations to users / employees / departments (UserAccess.UserId,
   EmployeeId, DepartmentId, TeamLeadId, CreatedBy, ...) are left for the
   cross-schema pass, once every module schema is done.

   Run order (this file, top to bottom):
     1  Schema
     2  Access control         UserAccessTypes, Permissions, UserAccessTypePermissions, UserAccess
     3  Menus                  SystemMenus, UserAccessTypeMenus
     4  Signatures             EmployeeSavedSignatures
     5  Roster                 RosterTeams, EmployeeRosters
     6  Seed data              access types (8) + permission catalog (61)

   Re-runnable: every CREATE and seed INSERT is guarded.
   ============================================================================= */

/* =============================================================================
   DESIGN NOTES - NEW TABLES / CHANGES: WHAT THEY ARE FOR AND WHAT THEY IMPROVE
   -----------------------------------------------------------------------------
   1) The tables now point at each other (foreign keys)
      Before : The manual tables had no FKs at all; in the old system only
               system_menus, user_access and user_access_type_permissions had
               them, and only in EF code.
      Use    : UserAccess, UserAccessTypePermissions and UserAccessTypeMenus
               reference UserAccessTypes; grants reference Permissions;
               EmployeeRosters references RosterTeams; menus reference their
               parent menu.
      Improves: No grant, menu or roster row can point at a type, permission,
               parent menu or team that does not exist.

   2) app.UserAccessTypeMenus   (NEW map: which access types see which menu)
      Before : system_menus held one copy of every menu PER access type. The
               EVR scripts insert each new menu 7 times (types 1,3,4,5,6,7,8),
               and ParentId pointed at that type's own copy of the parent.
      Use    : SystemMenus holds each menu once; this map grants it to types.
               Loading a user's menus:
                   SELECT DISTINCT m.*
                   FROM app.UserAccess ua
                   JOIN app.UserAccessTypes t      ON t.UserAccessTypeId = ua.UserAccessTypeId AND t.IsActive = 1
                   JOIN app.UserAccessTypeMenus tm ON tm.UserAccessTypeId = t.UserAccessTypeId AND tm.IsActive = 1
                   JOIN app.SystemMenus m          ON m.MenuId = tm.MenuId AND m.IsActive = 1
                   WHERE ua.UserId = @UserId AND ua.IsActive = 1
                   ORDER BY m.DisplayOrder;
      Improves:
               - New menu = 1 row + 1 map row per type (not 7 full copies).
               - Renaming, re-ordering or moving a menu is a single UPDATE.
               - DISTINCT is natural: a user with several types sees a menu
                 once (the RBAC spec allows several types per user).

   3) UserAccessTypes.AccessTypeCode   (NEW stable code)
      Before : The code compares access types by "canonical name" (trim,
               lower-case) because ids differ between databases and the
               spelling has changed before ('admin' -> 'Admin').
      Use    : A fixed code per type (ADMIN, TEAM_LEAD, ...). The display name
               (AccessTypeName) can change freely; code/queries use the code.
      Improves: No more string canonicalising; renaming a type cannot break
               access checks.

   4) Uniqueness the code relied on, now enforced
      - A user holds each access type once      (UserAccess: UserId + type).
      - A permission is granted once per type   (UserAccessTypePermissions).
      - A menu is mapped once per type          (UserAccessTypeMenus).
      - Permission codes are unique             ('coaching.view', ...).
      - One active roster row per employee; active team names unique
        (same rules as the old roster scripts).

   5) Column fixes
      - UserAccess.UserAccessId held the ACCESS TYPE id -> UserAccessTypeId
        (and the PK AccessId becomes UserAccessId).
      - EmployeeSavedSignatures.IsDeleted was VARCHAR 'true'/'false' -> BIT.
        The 3-active-signatures limit stays in SavedSignaturesService.
      - SystemMenus: OrderBy -> DisplayOrder, ParentId -> ParentMenuId,
        MenuPath/MenuName/MenuIcon widened (50 was tight for paths like
        '/evr-attendance/certification'), IsActive added so a menu can be
        hidden without deleting it.
      - CreatedDate / ModifiedBy / ModifiedDate -> CreatedAt / UpdatedBy /
        UpdatedAt; EmployeeRoster -> EmployeeRosters; PERMISSIONS -> Permissions.
      - Grants (UserAccess, UserAccessTypePermissions) get CreatedBy/At and
        UpdatedBy/At, so "who gave this user Admin, and when" is answerable.

   Old general-purpose tables NOT in app yet (decide later if they belong
   here): permission_denial_logs (403 log written by [HasPermission]),
   application_settings, user_types, login_credentials, core_systems,
   core_system_access, client_informations, database_connections.
   ============================================================================= */

USE [cas.coretrack];
GO

-- Required for the filtered unique indexes.
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

/* =============================================================================
   1. SCHEMA
   ============================================================================= */
IF SCHEMA_ID(N'app') IS NULL
    EXEC (N'CREATE SCHEMA app AUTHORIZATION dbo;');
GO


/* =============================================================================
   2. ACCESS CONTROL
   ============================================================================= */

/* -----------------------------------------------------------------------------
   2.1 app.UserAccessTypes  (roles: Admin, OM, BPM, HR, DL, STL, TL, Agent)
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'app.UserAccessTypes', N'U') IS NULL
BEGIN
    CREATE TABLE app.UserAccessTypes
    (
        UserAccessTypeId  INT IDENTITY(1,1) NOT NULL,     -- was AccessTypeId

        -- Identity
        AccessTypeCode    NVARCHAR(50)      NOT NULL,     -- NEW: stable code, e.g. 'TEAM_LEAD'
        AccessTypeName    NVARCHAR(50)      NOT NULL,     -- was AccessType (display name)

        -- Display
        DisplayOrder      INT               NULL,         -- NEW
        IsActive          BIT               NOT NULL CONSTRAINT DF_UserAccessTypes_IsActive  DEFAULT (1),

        -- Audit (NEW)
        CreatedBy         INT               NULL,
        CreatedAt         DATETIME          NOT NULL CONSTRAINT DF_UserAccessTypes_CreatedAt DEFAULT (GETDATE()),
        UpdatedBy         INT               NULL,
        UpdatedAt         DATETIME          NULL,

        CONSTRAINT PK_UserAccessTypes                PRIMARY KEY (UserAccessTypeId),
        CONSTRAINT UQ_UserAccessTypes_AccessTypeCode UNIQUE (AccessTypeCode)
    );
END
GO

/* -----------------------------------------------------------------------------
   2.2 app.Permissions  (the catalog [HasPermission("...")] checks against)
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'app.Permissions', N'U') IS NULL
BEGIN
    CREATE TABLE app.Permissions
    (
        PermissionId     INT IDENTITY(1,1) NOT NULL,

        -- Identity
        PermissionCode   NVARCHAR(100)     NOT NULL,      -- was Permission, e.g. 'coaching.view'
        Description      NVARCHAR(500)     NULL,

        -- Display
        IsActive         BIT               NOT NULL CONSTRAINT DF_Permissions_IsActive  DEFAULT (1),

        -- Audit (NEW)
        CreatedBy        INT               NULL,
        CreatedAt        DATETIME          NOT NULL CONSTRAINT DF_Permissions_CreatedAt DEFAULT (GETDATE()),
        UpdatedBy        INT               NULL,
        UpdatedAt        DATETIME          NULL,

        CONSTRAINT PK_Permissions                PRIMARY KEY (PermissionId),
        CONSTRAINT UQ_Permissions_PermissionCode UNIQUE (PermissionCode)
    );
END
GO

/* -----------------------------------------------------------------------------
   2.3 app.UserAccessTypePermissions  (which permissions each access type has)
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'app.UserAccessTypePermissions', N'U') IS NULL
BEGIN
    CREATE TABLE app.UserAccessTypePermissions
    (
        UserAccessTypePermissionId  INT IDENTITY(1,1) NOT NULL,   -- was AccessTypePermissionId

        -- Grant
        UserAccessTypeId            INT               NOT NULL,
        PermissionId                INT               NOT NULL,
        IsActive                    BIT               NOT NULL CONSTRAINT DF_UserAccessTypePermissions_IsActive  DEFAULT (1),

        -- Audit (NEW)
        CreatedBy                   INT               NULL,
        CreatedAt                   DATETIME          NOT NULL CONSTRAINT DF_UserAccessTypePermissions_CreatedAt DEFAULT (GETDATE()),
        UpdatedBy                   INT               NULL,
        UpdatedAt                   DATETIME          NULL,

        CONSTRAINT PK_UserAccessTypePermissions PRIMARY KEY (UserAccessTypePermissionId),
        CONSTRAINT UQ_UserAccessTypePermissions_Type_Permission UNIQUE (UserAccessTypeId, PermissionId),
        CONSTRAINT FK_UserAccessTypePermissions_UserAccessTypes
            FOREIGN KEY (UserAccessTypeId) REFERENCES app.UserAccessTypes (UserAccessTypeId),
        CONSTRAINT FK_UserAccessTypePermissions_Permissions
            FOREIGN KEY (PermissionId)     REFERENCES app.Permissions     (PermissionId)
    );

    CREATE INDEX IX_UserAccessTypePermissions_PermissionId ON app.UserAccessTypePermissions (PermissionId);
END
GO

/* -----------------------------------------------------------------------------
   2.4 app.UserAccess  (which access types a user holds - can be several)
   A user with no row is treated as Agent (RBAC spec).
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'app.UserAccess', N'U') IS NULL
BEGIN
    CREATE TABLE app.UserAccess
    (
        UserAccessId      INT IDENTITY(1,1) NOT NULL,     -- was AccessId

        -- User + access type
        UserId            INT               NOT NULL,     -- login user id (cross-schema FK later)
        UserAccessTypeId  INT               NOT NULL,     -- was UserAccessId (it held the type id)
        IsActive          BIT               NOT NULL CONSTRAINT DF_UserAccess_IsActive  DEFAULT (1),

        -- Audit
        CreatedBy         INT               NULL,
        CreatedAt         DATETIME          NOT NULL CONSTRAINT DF_UserAccess_CreatedAt DEFAULT (GETDATE()),
        UpdatedBy         INT               NULL,         -- NEW
        UpdatedAt         DATETIME          NULL,         -- NEW

        CONSTRAINT PK_UserAccess PRIMARY KEY (UserAccessId),
        CONSTRAINT UQ_UserAccess_User_Type UNIQUE (UserId, UserAccessTypeId),
        CONSTRAINT FK_UserAccess_UserAccessTypes
            FOREIGN KEY (UserAccessTypeId) REFERENCES app.UserAccessTypes (UserAccessTypeId)
    );

    CREATE INDEX IX_UserAccess_UserAccessTypeId ON app.UserAccess (UserAccessTypeId);
END
GO


/* =============================================================================
   3. MENUS
   ============================================================================= */

/* -----------------------------------------------------------------------------
   3.1 app.SystemMenus  (each menu ONCE; tree via ParentMenuId)
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'app.SystemMenus', N'U') IS NULL
BEGIN
    CREATE TABLE app.SystemMenus
    (
        MenuId         INT IDENTITY(1,1) NOT NULL,
        ParentMenuId   INT               NULL,            -- was ParentId

        -- Menu
        MenuName       NVARCHAR(100)     NOT NULL,        -- was NVARCHAR(50)
        MenuPath       NVARCHAR(200)     NOT NULL,        -- was NVARCHAR(50)
        MenuIcon       NVARCHAR(100)     NULL,            -- was NVARCHAR(50)
        IsParent       BIT               NOT NULL CONSTRAINT DF_SystemMenus_IsParent    DEFAULT (0),
        IsSubParent    BIT               NOT NULL CONSTRAINT DF_SystemMenus_IsSubParent DEFAULT (0),

        -- Display
        DisplayOrder   INT               NULL,            -- was OrderBy
        IsActive       BIT               NOT NULL CONSTRAINT DF_SystemMenus_IsActive    DEFAULT (1),   -- NEW

        -- Audit (NEW)
        CreatedBy      INT               NULL,
        CreatedAt      DATETIME          NOT NULL CONSTRAINT DF_SystemMenus_CreatedAt   DEFAULT (GETDATE()),
        UpdatedBy      INT               NULL,
        UpdatedAt      DATETIME          NULL,

        CONSTRAINT PK_SystemMenus PRIMARY KEY (MenuId),
        CONSTRAINT FK_SystemMenus_ParentMenu
            FOREIGN KEY (ParentMenuId) REFERENCES app.SystemMenus (MenuId),
        CONSTRAINT CK_SystemMenus_NotOwnParent CHECK (ParentMenuId IS NULL OR ParentMenuId <> MenuId)
    );

    CREATE INDEX IX_SystemMenus_ParentMenuId ON app.SystemMenus (ParentMenuId, DisplayOrder);
END
GO

/* -----------------------------------------------------------------------------
   3.2 app.UserAccessTypeMenus  (NEW: which access types see which menu)
   Replaces SystemMenus.UserAccessTypeId.
   ----------------------------------------------------------------------------- */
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

        CONSTRAINT PK_UserAccessTypeMenus PRIMARY KEY (UserAccessTypeMenuId),
        CONSTRAINT UQ_UserAccessTypeMenus_Type_Menu UNIQUE (UserAccessTypeId, MenuId),
        CONSTRAINT FK_UserAccessTypeMenus_UserAccessTypes
            FOREIGN KEY (UserAccessTypeId) REFERENCES app.UserAccessTypes (UserAccessTypeId),
        CONSTRAINT FK_UserAccessTypeMenus_SystemMenus
            FOREIGN KEY (MenuId)           REFERENCES app.SystemMenus     (MenuId)
    );

    CREATE INDEX IX_UserAccessTypeMenus_MenuId ON app.UserAccessTypeMenus (MenuId);
END
GO


/* =============================================================================
   4. SIGNATURES
   ============================================================================= */

/* -----------------------------------------------------------------------------
   4.1 app.EmployeeSavedSignatures  (was saved_signatures)
   Reusable signatures an employee picks from when signing any module's
   record (max 3 active - enforced in SavedSignaturesService).
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'app.EmployeeSavedSignatures', N'U') IS NULL
BEGIN
    CREATE TABLE app.EmployeeSavedSignatures
    (
        SavedSignatureId  INT IDENTITY(1,1) NOT NULL,     -- was SignatureId

        -- Employee + signature
        EmployeeId        INT               NOT NULL,
        Signature         NVARCHAR(MAX)     NOT NULL,     -- base64 data URL

        -- Audit
        IsDeleted         BIT               NOT NULL CONSTRAINT DF_EmployeeSavedSignatures_IsDeleted DEFAULT (0),   -- was VARCHAR 'true'/'false'
        CreatedAt         DATETIME          NOT NULL CONSTRAINT DF_EmployeeSavedSignatures_CreatedAt DEFAULT (GETDATE()),
        DeletedAt         DATETIME          NULL,         -- NEW

        CONSTRAINT PK_EmployeeSavedSignatures PRIMARY KEY (SavedSignatureId)
    );

    CREATE INDEX IX_EmployeeSavedSignatures_EmployeeId_Active
        ON app.EmployeeSavedSignatures (EmployeeId) WHERE IsDeleted = 0;
END
GO


/* =============================================================================
   5. ROSTER  (portal-owned teams and team leads; replaces HRIS TeamId /
              ImmediateSuperior as the source of truth)
   ============================================================================= */

/* -----------------------------------------------------------------------------
   5.1 app.RosterTeams  (was roster_teams)
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'app.RosterTeams', N'U') IS NULL
BEGIN
    CREATE TABLE app.RosterTeams
    (
        TeamId             INT IDENTITY(1,1) NOT NULL,

        -- Team
        TeamName           NVARCHAR(100)     NOT NULL,
        DepartmentId       INT               NULL,
        DefaultTeamLeadId  INT               NULL,       -- HRIS employee id

        -- Display
        IsActive           BIT               NOT NULL CONSTRAINT DF_RosterTeams_IsActive  DEFAULT (1),

        -- Audit
        CreatedBy          INT               NOT NULL,
        CreatedAt          DATETIME          NOT NULL CONSTRAINT DF_RosterTeams_CreatedAt DEFAULT (GETDATE()),   -- was CreatedDate
        UpdatedBy          INT               NULL,       -- was ModifiedBy
        UpdatedAt          DATETIME          NULL,       -- was ModifiedDate

        CONSTRAINT PK_RosterTeams PRIMARY KEY (TeamId)
    );

    CREATE UNIQUE INDEX UX_RosterTeams_TeamName_Active ON app.RosterTeams (TeamName) WHERE IsActive = 1;
    CREATE INDEX        IX_RosterTeams_DepartmentId    ON app.RosterTeams (DepartmentId);
END
GO

/* -----------------------------------------------------------------------------
   5.2 app.EmployeeRosters  (was employee_rosters; manual table EmployeeRoster)
   One active team per employee; a deactivated row frees the employee.
   ----------------------------------------------------------------------------- */
IF OBJECT_ID(N'app.EmployeeRosters', N'U') IS NULL
BEGIN
    CREATE TABLE app.EmployeeRosters
    (
        EmployeeRosterId    INT IDENTITY(1,1) NOT NULL,   -- was RosterId

        -- Employee
        EmployeeId          INT               NOT NULL,
        EmployeeName        NVARCHAR(500)     NOT NULL,
        EmployeeSystemName  NVARCHAR(500)     NULL,

        -- Team + team lead
        TeamId              INT               NOT NULL,
        TeamLeadId          INT               NULL,       -- HRIS employee id

        -- Display
        IsActive            BIT               NOT NULL CONSTRAINT DF_EmployeeRosters_IsActive  DEFAULT (1),

        -- Audit
        CreatedBy           INT               NOT NULL,
        CreatedAt           DATETIME          NOT NULL CONSTRAINT DF_EmployeeRosters_CreatedAt DEFAULT (GETDATE()),   -- was CreatedDate
        UpdatedBy           INT               NULL,       -- was ModifiedBy
        UpdatedAt           DATETIME          NULL,       -- was ModifiedDate

        CONSTRAINT PK_EmployeeRosters PRIMARY KEY (EmployeeRosterId),
        CONSTRAINT FK_EmployeeRosters_RosterTeams
            FOREIGN KEY (TeamId) REFERENCES app.RosterTeams (TeamId)
    );

    CREATE UNIQUE INDEX UX_EmployeeRosters_EmployeeId_Active ON app.EmployeeRosters (EmployeeId) WHERE IsActive = 1;
    CREATE INDEX        IX_EmployeeRosters_TeamId_Active     ON app.EmployeeRosters (TeamId)     WHERE IsActive = 1;
    CREATE INDEX        IX_EmployeeRosters_TeamLeadId        ON app.EmployeeRosters (TeamLeadId);
END
GO


/* =============================================================================
   6. SEED DATA
   Grants (UserAccessTypePermissions), menus and user access are data from
   the old database and are not seeded here. Menus and the RBAC grants are seeded by
   App_Menus_And_Grants.sql (run it AFTER 01_App_Migration.sql); UserAccess rows are
   set up in CoreTrack.
   ============================================================================= */

-- 6.1 Access types (names as in AccessTypes.cs, title-cased)
INSERT INTO app.UserAccessTypes (AccessTypeCode, AccessTypeName, DisplayOrder)
SELECT v.AccessTypeCode, v.AccessTypeName, v.DisplayOrder
FROM (VALUES
    (N'ADMIN',                    N'Admin',                    1),
    (N'OPERATIONS_MANAGER',       N'Operations Manager',       2),
    (N'BUSINESS_PROCESS_MANAGER', N'Business Process Manager', 3),
    (N'HR_PERSONNEL',             N'HR Personnel',             4),
    (N'DEPARTMENT_LEAD',          N'Department Lead',          5),
    (N'SENIOR_TEAM_LEAD',         N'Senior Team Lead',         6),
    (N'TEAM_LEAD',                N'Team Lead',                7),
    (N'AGENT',                    N'Agent',                    8)
) AS v (AccessTypeCode, AccessTypeName, DisplayOrder)
WHERE NOT EXISTS (SELECT 1 FROM app.UserAccessTypes t WHERE t.AccessTypeCode = v.AccessTypeCode);
GO

-- 6.2 Permission catalog: every [HasPermission("...")] used by the old portal's controllers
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
GO


/* =============================================================================
   QUICK CHECK  (expect 9 tables, 8 access types, 61 permissions)
   ============================================================================= */
SELECT t.name AS TableName
FROM sys.tables t
WHERE t.schema_id = SCHEMA_ID(N'app')
ORDER BY t.name;

SELECT
    (SELECT COUNT(*) FROM app.UserAccessTypes) AS AccessTypes,
    (SELECT COUNT(*) FROM app.Permissions)     AS Permissions;
GO
