-- CAS System Template: spine tables.
-- Idempotent. Safe to re-run. Does NOT touch the super application database.

IF OBJECT_ID('user_access_types', 'U') IS NULL
CREATE TABLE user_access_types (
    id          INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_user_access_types PRIMARY KEY,
    access_type NVARCHAR(50) NOT NULL,
    is_active   BIT NOT NULL CONSTRAINT DF_user_access_types_is_active DEFAULT (1)
);

IF OBJECT_ID('user_access', 'U') IS NULL
CREATE TABLE user_access (
    id             INT NOT NULL CONSTRAINT PK_user_access_1 PRIMARY KEY,
    user_id        INT NOT NULL,
    user_access_id INT NOT NULL,
    is_active      BIT NOT NULL CONSTRAINT DF_user_access_is_active DEFAULT (1),
    created_by     INT NOT NULL,
    created_date   DATETIME NOT NULL,
    CONSTRAINT FK_user_access_user_access_types
        FOREIGN KEY (user_access_id) REFERENCES user_access_types (id)
);

IF OBJECT_ID('system_menus', 'U') IS NULL
CREATE TABLE system_menus (
    id                   INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_system_menus PRIMARY KEY,
    user_access_type_id  INT NOT NULL,
    menu_name            NVARCHAR(50) NOT NULL,
    menu_path            NVARCHAR(50) NOT NULL,
    menu_icon            NVARCHAR(50) NULL,
    parent_id            INT NULL,
    is_parent            BIT NULL,
    is_sub_parent        BIT NULL,
    order_by             INT NULL,
    CONSTRAINT FK_system_menus_user_access_types
        FOREIGN KEY (user_access_type_id) REFERENCES user_access_types (id)
);

IF OBJECT_ID('system_settings', 'U') IS NULL
CREATE TABLE system_settings (
    id                 INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_system_settings PRIMARY KEY,
    setting_key        NVARCHAR(100) NOT NULL,
    setting_value      NVARCHAR(MAX) NULL,
    description        NVARCHAR(500) NULL,
    updated_at         DATETIME NOT NULL,
    updated_by_user_id INT NULL
);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_system_settings_setting_key')
CREATE UNIQUE INDEX UX_system_settings_setting_key ON system_settings (setting_key);

IF OBJECT_ID('audit_logs', 'U') IS NULL
CREATE TABLE audit_logs (
    id              INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_audit_logs PRIMARY KEY,
    user_id         INT NULL,
    action          NVARCHAR(50) NOT NULL,
    entity_name     NVARCHAR(100) NOT NULL,
    entity_id       INT NULL,
    old_value_json  NVARCHAR(MAX) NULL,
    new_value_json  NVARCHAR(MAX) NULL,
    ip_address      NVARCHAR(45) NULL,
    created_at      DATETIME NOT NULL
);

-- Baseline access types.
IF NOT EXISTS (SELECT 1 FROM user_access_types WHERE access_type = 'Administrator')
    INSERT INTO user_access_types (access_type, is_active) VALUES ('Administrator', 1);
IF NOT EXISTS (SELECT 1 FROM user_access_types WHERE access_type = 'User')
    INSERT INTO user_access_types (access_type, is_active) VALUES ('User', 1);

-- Example: grant a user administrator access. Replace 0 with a real login_credentials.id.
-- This stays commented out: only the deploying developer knows the real user id to grant,
-- and inserting a row with a placeholder id would silently create a phantom grant.
-- INSERT INTO user_access (id, user_id, user_access_id, is_active, created_by, created_date)
-- VALUES (0, 0, (SELECT id FROM user_access_types WHERE access_type = 'Administrator'), 1, 0, GETDATE());
