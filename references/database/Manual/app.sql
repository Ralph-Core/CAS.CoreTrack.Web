-- app.EmployeeRoster
CREATE TABLE [cas.coretrack].app.EmployeeRoster (
  RosterId INT IDENTITY
 ,EmployeeId INT NOT NULL
 ,EmployeeName NVARCHAR(500) NOT NULL
 ,EmployeeSystemName NVARCHAR(500) NULL
 ,TeamId INT NOT NULL
 ,TeamLeadId INT NULL
 ,IsActive BIT NOT NULL CONSTRAINT DF_employee_rosters_is_active DEFAULT (1)
 ,CreatedBy INT NOT NULL
 ,CreatedDate DATETIME NOT NULL
 ,ModifiedBy INT NULL
 ,ModifiedDate DATETIME NULL
 ,CONSTRAINT PK_EmployeeRoster_RosterId PRIMARY KEY CLUSTERED (RosterId)
) ON [PRIMARY]
GO

-- app.EmployeeSavedSignatures
CREATE TABLE [cas.coretrack].app.EmployeeSavedSignatures (
  SignatureId INT IDENTITY
 ,EmployeeId INT NOT NULL
 ,Signature NVARCHAR(MAX) NOT NULL
 ,CreatedDate DATETIME NULL
 ,IsDeleted VARCHAR(50) NULL
 ,CONSTRAINT [PK_app.EmployeeSavedSignatures_SignatureId] PRIMARY KEY CLUSTERED (SignatureId)
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO

-- app.Permissions
CREATE TABLE [cas.coretrack].app.PERMISSIONS (
  PermissionId INT IDENTITY
 ,Permission NVARCHAR(100) NOT NULL
 ,Description NVARCHAR(500) NULL
 ,IsActive BIT NOT NULL CONSTRAINT DF_permissions_is_active DEFAULT (1)
 ,CONSTRAINT PK_Permissions_PermissionId PRIMARY KEY CLUSTERED (PermissionId)
) ON [PRIMARY]
GO

-- app.RosterTeams
CREATE TABLE [cas.coretrack].app.RosterTeams (
  TeamId INT IDENTITY
 ,TeamName NVARCHAR(100) NOT NULL
 ,DepartmentId INT NULL
 ,DefaultTeamLeadId INT NULL
 ,IsActive BIT NOT NULL CONSTRAINT DF_roster_teams_is_active DEFAULT (1)
 ,CreatedBy INT NOT NULL
 ,CreatedDate DATETIME NOT NULL
 ,ModifiedBy INT NULL
 ,ModifiedDate DATETIME NULL
 ,CONSTRAINT PK_RosterTeams_TeamId PRIMARY KEY CLUSTERED (TeamId)
) ON [PRIMARY]
GO

-- app.SystemMenus
CREATE TABLE [cas.coretrack].app.SystemMenus (
  MenuId INT IDENTITY
 ,UserAccessTypeId INT NOT NULL
 ,MenuName NVARCHAR(50) NOT NULL
 ,MenuPath NVARCHAR(50) NOT NULL
 ,MenuIcon NVARCHAR(50) NULL
 ,ParentId INT NULL
 ,IsParent BIT NULL
 ,IsSubParent BIT NULL
 ,OrderBy INT NULL
 ,CONSTRAINT PK_SystemMenus_MenuId PRIMARY KEY CLUSTERED (MenuId)
) ON [PRIMARY]
GO

-- app.UserAccess
CREATE TABLE [cas.coretrack].app.UserAccess (
  AccessId INT IDENTITY
 ,UserId INT NOT NULL
 ,UserAccessId INT NOT NULL
 ,IsActive BIT NOT NULL CONSTRAINT DF_user_access_is_active_1 DEFAULT (1)
 ,CreatedBy INT NULL
 ,CreatedDate DATETIME NULL
 ,CONSTRAINT PK_UserAccess_UserAccessId PRIMARY KEY CLUSTERED (AccessId)
) ON [PRIMARY]
GO

-- app.UserAccessTypePermissions
CREATE TABLE [cas.coretrack].app.UserAccessTypePermissions (
  AccessTypePermissionId INT IDENTITY
 ,UserAccessTypeId INT NOT NULL
 ,PermissionId INT NOT NULL
 ,IsActive BIT NOT NULL CONSTRAINT DF_user_access_type_permissions_is_active DEFAULT (1)
 ,CONSTRAINT PK_UserAccessTypePermissions_AccessTypePermissionId PRIMARY KEY CLUSTERED (AccessTypePermissionId)
) ON [PRIMARY]
GO

-- app.UserAccessTypes
CREATE TABLE [cas.coretrack].app.UserAccessTypes (
  AccessTypeId INT IDENTITY
 ,AccessType NVARCHAR(50) NOT NULL
 ,IsActive BIT NOT NULL CONSTRAINT DF_user_access_is_active DEFAULT (1)
 ,CONSTRAINT PK_UserAccessTypes_AccessTypeId PRIMARY KEY CLUSTERED (AccessTypeId)
) ON [PRIMARY]
GO