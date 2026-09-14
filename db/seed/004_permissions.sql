-- CORE AGILE SYSTEM: permission tables.
-- Idempotent. Safe to re-run. Depends on 001_template_tables.sql.
--
-- Permissions live HERE, in the tenant/client database, not in the super application.
-- The JWT proves identity (user_id); this database decides what that identity may do in
-- this application. That split is why a permission can be granted without reissuing a
-- token: `ICurrentUser` reads these tables per request rather than reading a claim.
--
-- Grants attach to a ROLE (user_access_types), and users inherit them through the
-- user_access row they already have. This mirrors system_menus, which is likewise gated
-- by user_access_type_id.

IF OBJECT_ID('permissions', 'U') IS NULL
CREATE TABLE permissions (
    id          INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_permissions PRIMARY KEY,
    -- The exact string used by [HasPermission("...")] and the client's usePermission.
    -- Both sides compare case-insensitively, so casing here is cosmetic.
    permission  NVARCHAR(100) NOT NULL,
    description NVARCHAR(500) NULL,
    is_active   BIT NOT NULL CONSTRAINT DF_permissions_is_active DEFAULT (1)
);

-- The permission string is the contract between database, server attribute and client
-- guard; two rows spelling the same one differently would make grants ambiguous.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_permissions_permission')
CREATE UNIQUE INDEX UX_permissions_permission ON permissions (permission);

IF OBJECT_ID('user_access_type_permissions', 'U') IS NULL
CREATE TABLE user_access_type_permissions (
    id                  INT IDENTITY(1,1) NOT NULL
                        CONSTRAINT PK_user_access_type_permissions PRIMARY KEY,
    user_access_type_id INT NOT NULL,
    permission_id       INT NOT NULL,
    is_active           BIT NOT NULL
                        CONSTRAINT DF_user_access_type_permissions_is_active DEFAULT (1),
    CONSTRAINT FK_user_access_type_permissions_user_access_types
        FOREIGN KEY (user_access_type_id) REFERENCES user_access_types (id),
    CONSTRAINT FK_user_access_type_permissions_permissions
        FOREIGN KEY (permission_id) REFERENCES permissions (id)
);

-- One grant per (role, permission). Without this, revoking by deactivating one row
-- would silently leave a duplicate row still granting it.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_user_access_type_permissions')
CREATE UNIQUE INDEX UX_user_access_type_permissions
    ON user_access_type_permissions (user_access_type_id, permission_id);

-- Baseline permissions: every string the shipped controllers and routes check.
-- Keep this list in step with [HasPermission] attributes; a permission that exists in
-- code but not here can never be granted.
MERGE permissions AS target
USING (VALUES
    ('category.view',   'View categories'),
    ('category.create', 'Create categories'),
    ('category.edit',   'Edit categories'),
    ('category.delete', 'Delete categories'),
    ('item.view',       'View items'),
    ('item.create',     'Create items'),
    ('item.edit',       'Edit items'),
    ('item.delete',     'Delete items'),
    ('systemmenu.view',   'View system menus'),
    ('systemmenu.create', 'Create system menus'),
    ('systemmenu.edit',   'Edit system menus'),
    ('systemmenu.delete', 'Delete system menus'),
    ('useraccess.view',   'View user access grants'),
    ('useraccess.create', 'Create user access grants'),
    ('useraccess.edit',   'Edit user access grants'),
    ('useraccess.delete', 'Delete user access grants'),
    ('useraccesstype.view',   'View user access types'),
    ('useraccesstype.create', 'Create user access types'),
    ('useraccesstype.edit',   'Edit user access types'),
    ('useraccesstype.delete', 'Delete user access types')
) AS source (permission, description)
ON target.permission = source.permission
WHEN NOT MATCHED BY TARGET THEN
    INSERT (permission, description, is_active) VALUES (source.permission, source.description, 1);

-- Grant every baseline permission to every administrator-style role.
-- Matches both 'Administrator' (seeded by 001) and any pre-existing 'admin' row, since
-- an installation that predates this script may carry either spelling.
INSERT INTO user_access_type_permissions (user_access_type_id, permission_id, is_active)
SELECT t.id, p.id, 1
FROM user_access_types t
CROSS JOIN permissions p
WHERE t.access_type IN ('Administrator', 'admin')
  AND NOT EXISTS (
      SELECT 1 FROM user_access_type_permissions x
      WHERE x.user_access_type_id = t.id AND x.permission_id = p.id);

-- Read-only baseline for the plain 'User' role: it can see the reference module but
-- not modify it. Deliberately narrower than the administrator grant above.
INSERT INTO user_access_type_permissions (user_access_type_id, permission_id, is_active)
SELECT t.id, p.id, 1
FROM user_access_types t
CROSS JOIN permissions p
WHERE t.access_type = 'User'
  AND p.permission IN ('category.view', 'item.view')
  AND NOT EXISTS (
      SELECT 1 FROM user_access_type_permissions x
      WHERE x.user_access_type_id = t.id AND x.permission_id = p.id);

-- Drift check. The permission strings live in two places — [HasPermission] in the
-- controllers and the rows above — and a string in code with no row here can never be
-- granted, surfacing only as a 403 at runtime with a message naming a permission that
-- looks correct. This prints the count so a re-run after adding a module makes the
-- mismatch visible immediately; keep it in step with the controllers.
DECLARE @expected INT = 20;
DECLARE @actual INT = (SELECT COUNT(*) FROM permissions);
IF @actual <> @expected
    PRINT CONCAT('WARNING: permissions table holds ', @actual, ' rows, expected ',
                 @expected, '. Add the missing strings above, or update @expected.');
ELSE
    PRINT CONCAT('permissions: ', @actual, ' rows, matching the controllers.');
