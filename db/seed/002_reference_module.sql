-- CAS System Template: reference module (categories, items).
-- Idempotent. Safe to re-run. Requires 001_template_tables.sql to have run first
-- (system_menus, user_access_types).

IF OBJECT_ID('categories', 'U') IS NULL
CREATE TABLE categories (
    id           INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_categories PRIMARY KEY,
    name         NVARCHAR(150)  NOT NULL,
    description  NVARCHAR(500)  NULL,
    is_active    BIT            NOT NULL CONSTRAINT DF_categories_is_active DEFAULT (1),
    created_at   DATETIME       NOT NULL,
    created_by   NVARCHAR(50)   NULL,
    updated_at   DATETIME       NULL,
    updated_by   NVARCHAR(50)   NULL
);

-- Filtered to active rows: a category is soft-deleted (is_active = 0) and keeps its
-- name, so an unfiltered unique index would permanently burn that name for a row
-- the user can no longer see. CategoryService's uniqueness guard is scoped to match.
-- On a database created before this change, drop the unfiltered index first --
-- the guard below is a no-op while an index of that name already exists.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_categories_name')
CREATE UNIQUE INDEX UX_categories_name ON categories (name) WHERE is_active = 1;

IF OBJECT_ID('items', 'U') IS NULL
CREATE TABLE items (
    id           INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_items PRIMARY KEY,
    name         NVARCHAR(200)  NOT NULL,
    description  NVARCHAR(1000) NULL,
    category_id  INT            NOT NULL,
    unit_price   DECIMAL(18,2)  NOT NULL CONSTRAINT DF_items_unit_price DEFAULT (0),
    quantity     INT            NOT NULL CONSTRAINT DF_items_quantity DEFAULT (0),
    status       INT            NOT NULL CONSTRAINT DF_items_status DEFAULT (1),
    is_active    BIT            NOT NULL CONSTRAINT DF_items_is_active DEFAULT (1),
    created_at   DATETIME       NOT NULL,
    created_by   NVARCHAR(50)   NULL,
    updated_at   DATETIME       NULL,
    updated_by   NVARCHAR(50)   NULL,
    CONSTRAINT FK_items_categories FOREIGN KEY (category_id) REFERENCES categories (id)
);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_items_category_id')
CREATE INDEX IX_items_category_id ON items (category_id);

-- Menu rows, granted to Administrator only. Re-runnable: guarded on menu_path.
IF NOT EXISTS (SELECT 1 FROM system_menus WHERE menu_path = '/categories')
INSERT INTO system_menus (user_access_type_id, menu_name, menu_path, menu_icon, parent_id, is_parent, is_sub_parent, order_by)
SELECT id, 'Categories', '/categories', 'tags', NULL, 0, 0, 10
FROM user_access_types WHERE access_type = 'Administrator';

IF NOT EXISTS (SELECT 1 FROM system_menus WHERE menu_path = '/items')
INSERT INTO system_menus (user_access_type_id, menu_name, menu_path, menu_icon, parent_id, is_parent, is_sub_parent, order_by)
SELECT id, 'Items', '/items', 'package', NULL, 0, 0, 20
FROM user_access_types WHERE access_type = 'Administrator';
