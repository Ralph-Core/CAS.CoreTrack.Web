-- OffenseItems
CREATE TABLE [cas.coretrack].ovr.OffenseItems (
  OffenseItemId INT IDENTITY
 ,ViolationTypeId INT NULL
 ,OffenseLevelId INT NULL
 ,OffenseCode NVARCHAR(300) NOT NULL
 ,OffenseName NVARCHAR(300) NOT NULL
 ,Description NVARCHAR(MAX) NULL
 ,RequiresExplanation BIT NOT NULL CONSTRAINT DF_OffenseItems_RequiresExplanation DEFAULT (0)
 ,DisplayOrder INT NULL
 ,IsActive BIT NOT NULL CONSTRAINT DF_OffenseItems_IsActive DEFAULT (1)
 ,CreatedBy INT NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_OffenseItems_CreatedAt DEFAULT (GETDATE())
 ,UpdatedBy INT NULL
 ,UpdatedAt DATETIME NULL
 ,CONSTRAINT PK_OffenseItems PRIMARY KEY CLUSTERED (OffenseItemId)
 ,CONSTRAINT UQ_OffenseItems_Violation_Level_Code UNIQUE (ViolationTypeId, OffenseLevelId, OffenseCode)
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO

CREATE INDEX IX_OffenseItems_OffenseLevelId
ON [cas.coretrack].ovr.OffenseItems (OffenseLevelId)
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].ovr.OffenseItems
ADD CONSTRAINT FK_OffenseItems_OffenseLevels FOREIGN KEY (OffenseLevelId) REFERENCES ovr.OffenseLevels (OffenseLevelId)
GO

ALTER TABLE [cas.coretrack].ovr.OffenseItems
ADD CONSTRAINT FK_OffenseItems_ViolationOffenseLevelMap FOREIGN KEY (ViolationTypeId, OffenseLevelId) REFERENCES ovr.ViolationOffenseLevelMap (ViolationTypeId, OffenseLevelId)
GO

ALTER TABLE [cas.coretrack].ovr.OffenseItems
ADD CONSTRAINT FK_OffenseItems_ViolationTypes FOREIGN KEY (ViolationTypeId) REFERENCES ovr.ViolationTypes (ViolationTypeId)
GO

-- OffenseLevels
CREATE TABLE [cas.coretrack].ovr.OffenseLevels (
  OffenseLevelId INT IDENTITY
 ,OffenseLevelCode NVARCHAR(300) NOT NULL
 ,OffenseLevelName NVARCHAR(300) NOT NULL
 ,DisplayOrder INT NULL
 ,IsActive BIT NOT NULL CONSTRAINT DF_OffenseLevels_IsActive DEFAULT (1)
 ,CreatedBy INT NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_OffenseLevels_CreatedAt DEFAULT (GETDATE())
 ,UpdatedBy INT NULL
 ,UpdatedAt DATETIME NULL
 ,CONSTRAINT PK_OffenseLevels PRIMARY KEY CLUSTERED (OffenseLevelId)
 ,CONSTRAINT UQ_OffenseLevels_OffenseLevelCode UNIQUE (OffenseLevelCode)
) ON [PRIMARY]
GO

-- OffenseRecords
CREATE TABLE [cas.coretrack].ovr.OffenseRecords (
  OffenseRecordId INT IDENTITY
 ,ReportId INT NOT NULL
 ,OffenseItemId INT NOT NULL
 ,Specifics NVARCHAR(300) NULL
 ,CreatedBy INT NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_OffenseRecords_CreatedAt DEFAULT (GETDATE())
 ,OffenseName NVARCHAR(300) NULL
 ,OffenseLevelId INT NULL
 ,OffenseLevelName NVARCHAR(300) NULL
 ,CONSTRAINT PK_OffenseRecords PRIMARY KEY CLUSTERED (OffenseRecordId)
 ,CONSTRAINT UQ_OffenseRecords_Report_OffenseItem UNIQUE (ReportId, OffenseItemId)
) ON [PRIMARY]
GO

CREATE INDEX IX_OffenseRecords_OffenseItemId
ON [cas.coretrack].ovr.OffenseRecords (OffenseItemId)
ON [PRIMARY]
GO

CREATE INDEX IX_OffenseRecords_OffenseLevelId
ON [cas.coretrack].ovr.OffenseRecords (OffenseLevelId)
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].ovr.OffenseRecords
ADD CONSTRAINT FK_OffenseRecords_OffenseItems FOREIGN KEY (OffenseItemId) REFERENCES ovr.OffenseItems (OffenseItemId)
GO

ALTER TABLE [cas.coretrack].ovr.OffenseRecords
ADD CONSTRAINT FK_OffenseRecords_OffenseLevels FOREIGN KEY (OffenseLevelId) REFERENCES ovr.OffenseLevels (OffenseLevelId)
GO

ALTER TABLE [cas.coretrack].ovr.OffenseRecords
ADD CONSTRAINT FK_OffenseRecords_ViolationReports FOREIGN KEY (ReportId) REFERENCES ovr.ViolationReports (ReportId)
GO

-- SanctionRecords
CREATE TABLE [cas.coretrack].ovr.SanctionRecords (
  SanctionRecordId INT IDENTITY
 ,ReportId INT NOT NULL
 ,SanctionTypeId INT NOT NULL
 ,CreatedBy INT NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_SanctionRecords_CreatedAt DEFAULT (GETDATE())
 ,SanctionName NVARCHAR(300) NULL
 ,CONSTRAINT PK_SanctionRecords PRIMARY KEY CLUSTERED (SanctionRecordId)
 ,CONSTRAINT UQ_SanctionRecords_Report_Sanction UNIQUE (ReportId, SanctionTypeId)
) ON [PRIMARY]
GO

CREATE INDEX IX_SanctionRecords_SanctionTypeId
ON [cas.coretrack].ovr.SanctionRecords (SanctionTypeId)
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].ovr.SanctionRecords
ADD CONSTRAINT FK_SanctionRecords_SanctionTypes FOREIGN KEY (SanctionTypeId) REFERENCES ovr.SanctionTypes (SanctionTypeId)
GO

ALTER TABLE [cas.coretrack].ovr.SanctionRecords
ADD CONSTRAINT FK_SanctionRecords_ViolationReports FOREIGN KEY (ReportId) REFERENCES ovr.ViolationReports (ReportId)
GO

-- SanctionTypes
CREATE TABLE [cas.coretrack].ovr.SanctionTypes (
  SanctionTypeId INT IDENTITY
 ,SanctionCode NVARCHAR(300) NOT NULL
 ,SanctionName NVARCHAR(300) NOT NULL
 ,Description NVARCHAR(500) NULL
 ,DisplayOrder INT NULL
 ,IsActive BIT NOT NULL CONSTRAINT DF_SanctionTypes_IsActive DEFAULT (1)
 ,CreatedBy INT NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_SanctionTypes_CreatedAt DEFAULT (GETDATE())
 ,UpdatedBy INT NULL
 ,UpdatedAt DATETIME NULL
 ,CONSTRAINT PK_SanctionTypes PRIMARY KEY CLUSTERED (SanctionTypeId)
 ,CONSTRAINT UQ_SanctionTypes_SanctionCode UNIQUE (SanctionCode)
) ON [PRIMARY]
GO

-- Signatures
CREATE TABLE [cas.coretrack].ovr.Signatures (
  SignatureId INT IDENTITY
 ,ReportId INT NOT NULL
 ,SignedByEmployeeId INT NULL
 ,Role NVARCHAR(300) NOT NULL
 ,Signature NVARCHAR(MAX) NOT NULL
 ,SignedAt DATETIME NOT NULL CONSTRAINT DF_Signatures_SignedAt DEFAULT (GETDATE())
 ,CONSTRAINT PK_Signatures PRIMARY KEY CLUSTERED (SignatureId)
 ,CONSTRAINT UQ_Signatures_Report_Role UNIQUE (ReportId, Role)
 ,CONSTRAINT CK_Signatures_Role CHECK ([Role] = N'Employee' OR [Role] = N'Supervisor')
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].ovr.Signatures
ADD CONSTRAINT FK_Signatures_ViolationReports FOREIGN KEY (ReportId) REFERENCES ovr.ViolationReports (ReportId)
GO

-- Templates
CREATE TABLE [cas.coretrack].ovr.Templates (
  TemplateId INT IDENTITY
 ,TemplateName NVARCHAR(300) NOT NULL
 ,IsActive BIT NOT NULL CONSTRAINT DF_Templates_IsActive DEFAULT (1)
 ,CreatedBy INT NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_Templates_CreatedAt DEFAULT (GETDATE())
 ,CONSTRAINT PK_Templates PRIMARY KEY CLUSTERED (TemplateId)
) ON [PRIMARY]
GO

-- ViolationOffenseLevelMap
CREATE TABLE [cas.coretrack].ovr.ViolationOffenseLevelMap (
  MapId INT IDENTITY
 ,ViolationTypeId INT NOT NULL
 ,OffenseLevelId INT NOT NULL
 ,CONSTRAINT PK_ViolationOffenseLevelMap PRIMARY KEY CLUSTERED (MapId)
 ,CONSTRAINT UQ_ViolationOffenseLevelMap_Violation_Level UNIQUE (ViolationTypeId, OffenseLevelId)
) ON [PRIMARY]
GO

CREATE INDEX IX_ViolationOffenseLevelMap_OffenseLevelId
ON [cas.coretrack].ovr.ViolationOffenseLevelMap (OffenseLevelId)
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].ovr.ViolationOffenseLevelMap
ADD CONSTRAINT FK_ViolationOffenseLevelMap_OffenseLevels FOREIGN KEY (OffenseLevelId) REFERENCES ovr.OffenseLevels (OffenseLevelId)
GO

ALTER TABLE [cas.coretrack].ovr.ViolationOffenseLevelMap
ADD CONSTRAINT FK_ViolationOffenseLevelMap_ViolationTypes FOREIGN KEY (ViolationTypeId) REFERENCES ovr.ViolationTypes (ViolationTypeId)
GO

-- ViolationOffenseLevelSanctionMap
CREATE TABLE [cas.coretrack].ovr.ViolationOffenseLevelSanctionMap (
  MapId INT IDENTITY
 ,ViolationTypeId INT NOT NULL
 ,OffenseLevelId INT NOT NULL
 ,SanctionTypeId INT NOT NULL
 ,CONSTRAINT PK_ViolationOffenseLevelSanctionMap PRIMARY KEY CLUSTERED (MapId)
 ,CONSTRAINT UQ_ViolationOffenseLevelSanctionMap_Violation_Level_Sanction UNIQUE (ViolationTypeId, OffenseLevelId, SanctionTypeId)
) ON [PRIMARY]
GO

CREATE INDEX IX_ViolationOffenseLevelSanctionMap_SanctionTypeId
ON [cas.coretrack].ovr.ViolationOffenseLevelSanctionMap (SanctionTypeId)
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].ovr.ViolationOffenseLevelSanctionMap
ADD CONSTRAINT FK_ViolationOffenseLevelSanctionMap_SanctionTypes FOREIGN KEY (SanctionTypeId) REFERENCES ovr.SanctionTypes (SanctionTypeId)
GO

ALTER TABLE [cas.coretrack].ovr.ViolationOffenseLevelSanctionMap
ADD CONSTRAINT FK_ViolationOffenseLevelSanctionMap_ViolationOffenseLevelMap FOREIGN KEY (ViolationTypeId, OffenseLevelId) REFERENCES ovr.ViolationOffenseLevelMap (ViolationTypeId, OffenseLevelId)
GO

-- ViolationRecords
CREATE TABLE [cas.coretrack].ovr.ViolationRecords (
  ViolationRecordId INT IDENTITY
 ,ReportId INT NOT NULL
 ,ViolationTypeId INT NOT NULL
 ,Specifics NVARCHAR(500) NULL
 ,CreatedBy INT NOT NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_ViolationRecords_CreatedAt DEFAULT (GETDATE())
 ,ViolationName NVARCHAR(300) NULL
 ,CONSTRAINT PK_ViolationRecords PRIMARY KEY CLUSTERED (ViolationRecordId)
 ,CONSTRAINT UQ_ViolationRecords_Report_Violation UNIQUE (ReportId, ViolationTypeId)
) ON [PRIMARY]
GO

CREATE INDEX IX_ViolationRecords_ViolationTypeId
ON [cas.coretrack].ovr.ViolationRecords (ViolationTypeId)
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].ovr.ViolationRecords
ADD CONSTRAINT FK_ViolationRecords_ViolationReports FOREIGN KEY (ReportId) REFERENCES ovr.ViolationReports (ReportId)
GO

ALTER TABLE [cas.coretrack].ovr.ViolationRecords
ADD CONSTRAINT FK_ViolationRecords_ViolationTypes FOREIGN KEY (ViolationTypeId) REFERENCES ovr.ViolationTypes (ViolationTypeId)
GO

-- ViolationReports
CREATE TABLE [cas.coretrack].ovr.ViolationReports (
  ReportId INT IDENTITY
 ,EmployeeId INT NOT NULL
 ,EmployeeFullName NVARCHAR(500) NULL
 ,PositionTitle NVARCHAR(200) NULL
 ,DepartmentName NVARCHAR(300) NULL
 ,TeamLead1Id INT NULL
 ,TeamLead2Id INT NULL
 ,DiscussionSummary NVARCHAR(MAX) NULL
 ,ViolationSummary NVARCHAR(MAX) NULL
 ,EmployeeCommentsCommitments NVARCHAR(MAX) NULL
 ,SupervisorCommentsCommitments NVARCHAR(MAX) NULL
 ,AdditionalNotes NVARCHAR(MAX) NULL
 ,CreatedBy INT NOT NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_ViolationReports_CreatedAt DEFAULT (GETDATE())
 ,IsDeleted BIT NOT NULL CONSTRAINT DF_ViolationReports_IsDeleted DEFAULT (0)
 ,DepartmentId INT NULL
 ,Status NVARCHAR(50) NOT NULL CONSTRAINT DF_ViolationReports_Status DEFAULT (N'Pending')
 ,UpdatedBy INT NULL
 ,UpdatedAt DATETIME NULL
 ,CONSTRAINT PK_ViolationReports PRIMARY KEY CLUSTERED (ReportId)
 ,CONSTRAINT CK_ViolationReports_Status CHECK ([Status] = N'Completed' OR [Status] = N'Pending')
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO

CREATE INDEX IX_ViolationReports_CreatedBy
ON [cas.coretrack].ovr.ViolationReports (CreatedBy)
ON [PRIMARY]
GO

CREATE INDEX IX_ViolationReports_DepartmentId
ON [cas.coretrack].ovr.ViolationReports (DepartmentId)
ON [PRIMARY]
GO

CREATE INDEX IX_ViolationReports_EmployeeId
ON [cas.coretrack].ovr.ViolationReports (EmployeeId)
ON [PRIMARY]
GO

-- ViolationTypes
CREATE TABLE [cas.coretrack].ovr.ViolationTypes (
  ViolationTypeId INT IDENTITY
 ,ViolationTypeCode NVARCHAR(300) NOT NULL
 ,ViolationName NVARCHAR(300) NOT NULL
 ,Description NVARCHAR(MAX) NULL
 ,RequiresExplanation BIT NOT NULL CONSTRAINT DF_ViolationTypes_RequiresExplanation DEFAULT (0)
 ,DisplayOrder INT NULL
 ,IsActive BIT NOT NULL CONSTRAINT DF_ViolationTypes_IsActive DEFAULT (1)
 ,CreatedBy INT NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_ViolationTypes_CreatedAt DEFAULT (GETDATE())
 ,UpdatedBy INT NULL
 ,UpdatedAt DATETIME NULL
 ,CONSTRAINT PK_ViolationTypes PRIMARY KEY CLUSTERED (ViolationTypeId)
 ,CONSTRAINT UQ_ViolationTypes_ViolationTypeCode UNIQUE (ViolationTypeCode)
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO