-- EmployeeRosters
CREATE TABLE [cas.coretrack].app.EmployeeRosters (
  EmployeeRosterId INT IDENTITY
 ,EmployeeId INT NOT NULL
 ,EmployeeName NVARCHAR(500) NOT NULL
 ,EmployeeSystemName NVARCHAR(500) NULL
 ,TeamId INT NOT NULL
 ,TeamLeadId INT NULL
 ,IsActive BIT NOT NULL CONSTRAINT DF_EmployeeRosters_IsActive DEFAULT (1)
 ,CreatedBy INT NOT NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_EmployeeRosters_CreatedAt DEFAULT (GETDATE())
 ,UpdatedBy INT NULL
 ,UpdatedAt DATETIME NULL
 ,CONSTRAINT PK_EmployeeRosters PRIMARY KEY CLUSTERED (EmployeeRosterId)
) ON [PRIMARY]
GO

CREATE INDEX IX_EmployeeRosters_TeamId_Active
ON [cas.coretrack].app.EmployeeRosters (TeamId)
WHERE ([IsActive] = (1))
ON [PRIMARY]
GO

CREATE INDEX IX_EmployeeRosters_TeamLeadId
ON [cas.coretrack].app.EmployeeRosters (TeamLeadId)
ON [PRIMARY]
GO

CREATE UNIQUE INDEX UX_EmployeeRosters_EmployeeId_Active
ON [cas.coretrack].app.EmployeeRosters (EmployeeId)
WHERE ([IsActive] = (1))
ON [PRIMARY]
GO

-- One active roster row per SFR3 system name (Manual/app_align_2_EmployeeSystemName.sql, 2026-11-24).
CREATE UNIQUE INDEX UX_EmployeeRosters_EmployeeSystemName_Active
ON [cas.coretrack].app.EmployeeRosters (EmployeeSystemName)
WHERE ([IsActive] = (1) AND [EmployeeSystemName] IS NOT NULL)
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].app.EmployeeRosters
ADD CONSTRAINT FK_EmployeeRosters_RosterTeams FOREIGN KEY (TeamId) REFERENCES app.RosterTeams (TeamId)
GO

-- EmployeeSavedSignatures
CREATE TABLE [cas.coretrack].app.EmployeeSavedSignatures (
  SavedSignatureId INT IDENTITY
 ,EmployeeId INT NOT NULL
 ,Signature NVARCHAR(MAX) NOT NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_EmployeeSavedSignatures_CreatedAt DEFAULT (GETDATE())
 ,IsDeleted BIT NOT NULL CONSTRAINT DF_EmployeeSavedSignatures_IsDeleted DEFAULT (0)
 ,DeletedAt DATETIME NULL
 ,CONSTRAINT PK_EmployeeSavedSignatures PRIMARY KEY CLUSTERED (SavedSignatureId)
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO

CREATE INDEX IX_EmployeeSavedSignatures_EmployeeId_Active
ON [cas.coretrack].app.EmployeeSavedSignatures (EmployeeId)
WHERE ([IsDeleted] = (0))
ON [PRIMARY]
GO

-- HrAccessEmails (Manual/app_align_3_HrAccessEmails.sql, 2026-11-26)
CREATE TABLE [cas.coretrack].app.HrAccessEmails (
  HrAccessEmailId INT IDENTITY
 ,Email NVARCHAR(320) COLLATE Latin1_General_CI_AS NOT NULL
 ,Scope NVARCHAR(50) NOT NULL
 ,IsDeleted BIT NOT NULL CONSTRAINT DF_HrAccessEmails_IsDeleted DEFAULT (0)
 ,CreatedBy INT NULL
 ,CreatedAt DATETIME NOT NULL
 ,UpdatedBy INT NULL
 ,UpdatedAt DATETIME NULL
 ,CONSTRAINT PK_HrAccessEmails PRIMARY KEY CLUSTERED (HrAccessEmailId)
 ,CONSTRAINT CK_HrAccessEmails_Scope CHECK ([Scope] = N'SFR3_PEV')
) ON [PRIMARY]
GO

CREATE UNIQUE INDEX UX_HrAccessEmails_Email_Live
ON [cas.coretrack].app.HrAccessEmails (Email)
WHERE ([IsDeleted] = (0))
ON [PRIMARY]
GO

-- Permissions
CREATE TABLE [cas.coretrack].app.PERMISSIONS (
  PermissionId INT IDENTITY
 ,PermissionCode NVARCHAR(100) NOT NULL
 ,Description NVARCHAR(500) NULL
 ,IsActive BIT NOT NULL CONSTRAINT DF_Permissions_IsActive DEFAULT (1)
 ,CreatedBy INT NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_Permissions_CreatedAt DEFAULT (GETDATE())
 ,UpdatedBy INT NULL
 ,UpdatedAt DATETIME NULL
 ,CONSTRAINT PK_Permissions PRIMARY KEY CLUSTERED (PermissionId)
 ,CONSTRAINT UQ_Permissions_PermissionCode UNIQUE (PermissionCode)
) ON [PRIMARY]
GO

-- RosterTeams
CREATE TABLE [cas.coretrack].app.RosterTeams (
  TeamId INT IDENTITY
 ,TeamName NVARCHAR(100) NOT NULL
 ,DepartmentId INT NULL
 ,DefaultTeamLeadId INT NULL
 ,IsActive BIT NOT NULL CONSTRAINT DF_RosterTeams_IsActive DEFAULT (1)
 ,CreatedBy INT NOT NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_RosterTeams_CreatedAt DEFAULT (GETDATE())
 ,UpdatedBy INT NULL
 ,UpdatedAt DATETIME NULL
 ,CONSTRAINT PK_RosterTeams PRIMARY KEY CLUSTERED (TeamId)
) ON [PRIMARY]
GO

CREATE INDEX IX_RosterTeams_DepartmentId
ON [cas.coretrack].app.RosterTeams (DepartmentId)
ON [PRIMARY]
GO

CREATE UNIQUE INDEX UX_RosterTeams_TeamName_Active
ON [cas.coretrack].app.RosterTeams (TeamName)
WHERE ([IsActive] = (1))
ON [PRIMARY]
GO

-- SystemMenus
CREATE TABLE [cas.coretrack].app.SystemMenus (
  MenuId INT IDENTITY
 ,MenuName NVARCHAR(100) NOT NULL
 ,MenuPath NVARCHAR(200) NOT NULL
 ,MenuIcon NVARCHAR(100) NULL
 ,ParentMenuId INT NULL
 ,IsParent BIT NOT NULL CONSTRAINT DF_SystemMenus_IsParent DEFAULT (0)
 ,IsSubParent BIT NOT NULL CONSTRAINT DF_SystemMenus_IsSubParent DEFAULT (0)
 ,DisplayOrder INT NULL
 ,IsActive BIT NOT NULL CONSTRAINT DF_SystemMenus_IsActive DEFAULT (1)
 ,CreatedBy INT NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_SystemMenus_CreatedAt DEFAULT (GETDATE())
 ,UpdatedBy INT NULL
 ,UpdatedAt DATETIME NULL
 ,CONSTRAINT PK_SystemMenus PRIMARY KEY CLUSTERED (MenuId)
 ,CONSTRAINT CK_SystemMenus_NotOwnParent CHECK ([ParentMenuId] IS NULL OR [ParentMenuId] <> [MenuId])
) ON [PRIMARY]
GO

CREATE INDEX IX_SystemMenus_ParentMenuId
ON [cas.coretrack].app.SystemMenus (ParentMenuId, DisplayOrder)
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].app.SystemMenus
ADD CONSTRAINT FK_SystemMenus_ParentMenu FOREIGN KEY (ParentMenuId) REFERENCES app.SystemMenus (MenuId)
GO

-- UserAccess
CREATE TABLE [cas.coretrack].app.UserAccess (
  UserAccessId INT IDENTITY
 ,UserId INT NOT NULL
 ,UserAccessTypeId INT NOT NULL
 ,IsActive BIT NOT NULL CONSTRAINT DF_UserAccess_IsActive DEFAULT (1)
 ,CreatedBy INT NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_UserAccess_CreatedAt DEFAULT (GETDATE())
 ,UpdatedBy INT NULL
 ,UpdatedAt DATETIME NULL
 ,CONSTRAINT PK_UserAccess PRIMARY KEY CLUSTERED (UserAccessId)
 ,CONSTRAINT UQ_UserAccess_User_Type UNIQUE (UserId, UserAccessTypeId)
) ON [PRIMARY]
GO

CREATE INDEX IX_UserAccess_UserAccessTypeId
ON [cas.coretrack].app.UserAccess (UserAccessTypeId)
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].app.UserAccess
ADD CONSTRAINT FK_UserAccess_UserAccessTypes FOREIGN KEY (UserAccessTypeId) REFERENCES app.UserAccessTypes (UserAccessTypeId)
GO

-- UserAccessTypeMenus
CREATE TABLE [cas.coretrack].app.UserAccessTypeMenus (
  UserAccessTypeMenuId INT IDENTITY
 ,UserAccessTypeId INT NOT NULL
 ,MenuId INT NOT NULL
 ,IsActive BIT NOT NULL CONSTRAINT DF_UserAccessTypeMenus_IsActive DEFAULT (1)
 ,CreatedBy INT NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_UserAccessTypeMenus_CreatedAt DEFAULT (GETDATE())
 ,CONSTRAINT PK_UserAccessTypeMenus PRIMARY KEY CLUSTERED (UserAccessTypeMenuId)
 ,CONSTRAINT UQ_UserAccessTypeMenus_Type_Menu UNIQUE (UserAccessTypeId, MenuId)
) ON [PRIMARY]
GO

CREATE INDEX IX_UserAccessTypeMenus_MenuId
ON [cas.coretrack].app.UserAccessTypeMenus (MenuId)
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].app.UserAccessTypeMenus
ADD CONSTRAINT FK_UserAccessTypeMenus_SystemMenus FOREIGN KEY (MenuId) REFERENCES app.SystemMenus (MenuId)
GO

ALTER TABLE [cas.coretrack].app.UserAccessTypeMenus
ADD CONSTRAINT FK_UserAccessTypeMenus_UserAccessTypes FOREIGN KEY (UserAccessTypeId) REFERENCES app.UserAccessTypes (UserAccessTypeId)
GO

-- UserAccessTypePermissions
CREATE TABLE [cas.coretrack].app.UserAccessTypePermissions (
  UserAccessTypePermissionId INT IDENTITY
 ,UserAccessTypeId INT NOT NULL
 ,PermissionId INT NOT NULL
 ,IsActive BIT NOT NULL CONSTRAINT DF_UserAccessTypePermissions_IsActive DEFAULT (1)
 ,CreatedBy INT NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_UserAccessTypePermissions_CreatedAt DEFAULT (GETDATE())
 ,UpdatedBy INT NULL
 ,UpdatedAt DATETIME NULL
 ,CONSTRAINT PK_UserAccessTypePermissions PRIMARY KEY CLUSTERED (UserAccessTypePermissionId)
 ,CONSTRAINT UQ_UserAccessTypePermissions_Type_Permission UNIQUE (UserAccessTypeId, PermissionId)
) ON [PRIMARY]
GO

CREATE INDEX IX_UserAccessTypePermissions_PermissionId
ON [cas.coretrack].app.UserAccessTypePermissions (PermissionId)
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].app.UserAccessTypePermissions
ADD CONSTRAINT FK_UserAccessTypePermissions_Permissions FOREIGN KEY (PermissionId) REFERENCES app.PERMISSIONS (PermissionId)
GO

ALTER TABLE [cas.coretrack].app.UserAccessTypePermissions
ADD CONSTRAINT FK_UserAccessTypePermissions_UserAccessTypes FOREIGN KEY (UserAccessTypeId) REFERENCES app.UserAccessTypes (UserAccessTypeId)
GO

-- UserAccessTypes
CREATE TABLE [cas.coretrack].app.UserAccessTypes (
  UserAccessTypeId INT IDENTITY
 ,AccessTypeName NVARCHAR(50) NOT NULL
 ,IsActive BIT NOT NULL CONSTRAINT DF_UserAccessTypes_IsActive DEFAULT (1)
 ,AccessTypeCode NVARCHAR(50) NOT NULL
 ,DisplayOrder INT NULL
 ,CreatedBy INT NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_UserAccessTypes_CreatedAt DEFAULT (GETDATE())
 ,UpdatedBy INT NULL
 ,UpdatedAt DATETIME NULL
 ,CONSTRAINT PK_UserAccessTypes PRIMARY KEY CLUSTERED (UserAccessTypeId)
 ,CONSTRAINT UQ_UserAccessTypes_AccessTypeCode UNIQUE (AccessTypeCode)
) ON [PRIMARY]
GO
