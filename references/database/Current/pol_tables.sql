-- Acknowledgments
CREATE TABLE [cas.coretrack].pol.Acknowledgments (
  AcknowledgmentId INT IDENTITY
 ,DocumentId INT NOT NULL
 ,EmployeeId INT NOT NULL
 ,EmployeeSignature NVARCHAR(MAX) NOT NULL
 ,SignedAt DATETIME NOT NULL CONSTRAINT DF_Acknowledgments_SignedAt DEFAULT (GETDATE())
 ,CONSTRAINT PK_Acknowledgments PRIMARY KEY CLUSTERED (AcknowledgmentId)
 ,CONSTRAINT UQ_Acknowledgments_Document_Employee UNIQUE (DocumentId, EmployeeId)
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO

CREATE INDEX IX_Acknowledgments_EmployeeId
ON [cas.coretrack].pol.Acknowledgments (EmployeeId)
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].pol.Acknowledgments
ADD CONSTRAINT FK_Acknowledgments_Documents FOREIGN KEY (DocumentId) REFERENCES pol.Documents (DocumentId)
GO

-- DocumentManagementRoleMap
CREATE TABLE [cas.coretrack].pol.DocumentManagementRoleMap (
  MapId INT IDENTITY
 ,DocumentId INT NOT NULL
 ,ManagementRoleId INT NOT NULL
 ,CONSTRAINT PK_DocumentManagementRoleMap PRIMARY KEY CLUSTERED (MapId)
 ,CONSTRAINT UQ_DocumentManagementRoleMap_Document_Role UNIQUE (DocumentId, ManagementRoleId)
) ON [PRIMARY]
GO

CREATE INDEX IX_DocumentManagementRoleMap_ManagementRoleId
ON [cas.coretrack].pol.DocumentManagementRoleMap (ManagementRoleId)
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].pol.DocumentManagementRoleMap
ADD CONSTRAINT FK_DocumentManagementRoleMap_Documents FOREIGN KEY (DocumentId) REFERENCES pol.Documents (DocumentId)
GO

ALTER TABLE [cas.coretrack].pol.DocumentManagementRoleMap
ADD CONSTRAINT FK_DocumentManagementRoleMap_ManagementRoles FOREIGN KEY (ManagementRoleId) REFERENCES pol.ManagementRoles (ManagementRoleId)
GO

-- DocumentPermissions
CREATE TABLE [cas.coretrack].pol.DocumentPermissions (
  PermissionId INT IDENTITY
 ,DocumentId INT NOT NULL
 ,DepartmentId INT NOT NULL
 ,TeamId INT NULL
 ,EmployeeId INT NULL
 ,ScopeLevel AS (CASE
    WHEN [EmployeeId] IS NOT NULL THEN N'EMPLOYEE'
    WHEN [TeamId] IS NOT NULL THEN N'TEAM'
    ELSE N'DEPARTMENT'
  END) PERSISTED NOT NULL
 ,CreatedBy INT NOT NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_DocumentPermissions_CreatedAt DEFAULT (GETDATE())
 ,CONSTRAINT PK_DocumentPermissions PRIMARY KEY CLUSTERED (PermissionId)
 ,CONSTRAINT UQ_DocumentPermissions_Document_Scope UNIQUE (DocumentId, DepartmentId, TeamId, EmployeeId)
) ON [PRIMARY]
GO

CREATE INDEX IX_DocumentPermissions_DepartmentId_TeamId
ON [cas.coretrack].pol.DocumentPermissions (DepartmentId, TeamId)
ON [PRIMARY]
GO

CREATE INDEX IX_DocumentPermissions_EmployeeId
ON [cas.coretrack].pol.DocumentPermissions (EmployeeId)
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].pol.DocumentPermissions
ADD CONSTRAINT FK_DocumentPermissions_Documents FOREIGN KEY (DocumentId) REFERENCES pol.Documents (DocumentId)
GO

-- Documents
CREATE TABLE [cas.coretrack].pol.Documents (
  DocumentId INT IDENTITY
 ,DocumentName NVARCHAR(550) NOT NULL
 ,FileName NVARCHAR(500) NOT NULL
 ,StoredFileName NVARCHAR(100) NULL
 ,IsDeleted BIT NOT NULL CONSTRAINT DF_Documents_IsDeleted DEFAULT (0)
 ,CreatedBy INT NOT NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_Documents_CreatedAt DEFAULT (GETDATE())
 ,UpdatedBy INT NULL
 ,UpdatedAt DATETIME NULL
 ,CONSTRAINT PK_Documents PRIMARY KEY CLUSTERED (DocumentId)
) ON [PRIMARY]
GO

CREATE UNIQUE INDEX UX_Documents_StoredFileName
ON [cas.coretrack].pol.Documents (StoredFileName)
WHERE ([StoredFileName] IS NOT NULL)
ON [PRIMARY]
GO

-- EmployeeAdminSignatures
CREATE TABLE [cas.coretrack].pol.EmployeeAdminSignatures (
  AdminSignatureId INT IDENTITY
 ,DocumentId INT NOT NULL
 ,EmployeeId INT NOT NULL
 ,SignedByUserId INT NOT NULL
 ,SignedByEmployeeId INT NULL
 ,SignedByName NVARCHAR(300) NULL
 ,Signature NVARCHAR(MAX) NOT NULL
 ,SignedAt DATETIME NOT NULL CONSTRAINT DF_EmployeeAdminSignatures_SignedAt DEFAULT (GETDATE())
 ,IsDeleted BIT NOT NULL CONSTRAINT DF_EmployeeAdminSignatures_IsDeleted DEFAULT (0)
 ,CONSTRAINT PK_EmployeeAdminSignatures PRIMARY KEY CLUSTERED (AdminSignatureId)
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO

CREATE INDEX IX_EmployeeAdminSignatures_EmployeeId
ON [cas.coretrack].pol.EmployeeAdminSignatures (EmployeeId)
ON [PRIMARY]
GO

CREATE UNIQUE INDEX UX_EmployeeAdminSignatures_Document_Employee_Active
ON [cas.coretrack].pol.EmployeeAdminSignatures (DocumentId, EmployeeId)
WHERE ([IsDeleted] = (0))
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].pol.EmployeeAdminSignatures
ADD CONSTRAINT FK_EmployeeAdminSignatures_Documents FOREIGN KEY (DocumentId) REFERENCES pol.Documents (DocumentId)
GO

-- ManagementRoles
CREATE TABLE [cas.coretrack].pol.ManagementRoles (
  ManagementRoleId INT IDENTITY
 ,RoleCode NVARCHAR(100) NOT NULL
 ,RoleLabel NVARCHAR(300) NOT NULL
 ,TemplatePlaceholder NVARCHAR(150) NOT NULL
 ,DisplayOrder INT NULL
 ,IsActive BIT NOT NULL CONSTRAINT DF_ManagementRoles_IsActive DEFAULT (1)
 ,CreatedBy INT NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_ManagementRoles_CreatedAt DEFAULT (GETDATE())
 ,UpdatedBy INT NULL
 ,UpdatedAt DATETIME NULL
 ,CONSTRAINT PK_ManagementRoles PRIMARY KEY CLUSTERED (ManagementRoleId)
 ,CONSTRAINT UQ_ManagementRoles_RoleCode UNIQUE (RoleCode)
 ,CONSTRAINT UQ_ManagementRoles_TemplatePlaceholder UNIQUE (TemplatePlaceholder)
) ON [PRIMARY]
GO

-- ManagementSignatures
CREATE TABLE [cas.coretrack].pol.ManagementSignatures (
  ManagementSignatureId INT IDENTITY
 ,DocumentId INT NOT NULL
 ,ManagementRoleId INT NOT NULL
 ,SignedByUserId INT NOT NULL
 ,SignedByEmployeeId INT NULL
 ,SignedByName NVARCHAR(300) NULL
 ,Signature NVARCHAR(MAX) NOT NULL
 ,SignedAt DATETIME NOT NULL CONSTRAINT DF_ManagementSignatures_SignedAt DEFAULT (GETDATE())
 ,IsDeleted BIT NOT NULL CONSTRAINT DF_ManagementSignatures_IsDeleted DEFAULT (0)
 ,CONSTRAINT PK_ManagementSignatures PRIMARY KEY CLUSTERED (ManagementSignatureId)
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO

CREATE INDEX IX_ManagementSignatures_ManagementRoleId
ON [cas.coretrack].pol.ManagementSignatures (ManagementRoleId)
ON [PRIMARY]
GO

CREATE UNIQUE INDEX UX_ManagementSignatures_Document_Role_Active
ON [cas.coretrack].pol.ManagementSignatures (DocumentId, ManagementRoleId)
WHERE ([IsDeleted] = (0))
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].pol.ManagementSignatures
ADD CONSTRAINT FK_ManagementSignatures_Documents FOREIGN KEY (DocumentId) REFERENCES pol.Documents (DocumentId)
GO

ALTER TABLE [cas.coretrack].pol.ManagementSignatures
ADD CONSTRAINT FK_ManagementSignatures_ManagementRoles FOREIGN KEY (ManagementRoleId) REFERENCES pol.ManagementRoles (ManagementRoleId)
GO
