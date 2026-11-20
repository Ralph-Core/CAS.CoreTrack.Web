-- ovr.OffenseItems
CREATE TABLE [cas.coretrack].ovr.OffenseItems (
  OffenseItemId INT IDENTITY
 ,ViolationTypeId INT NULL
 ,OffenseLevelId INT NULL
 ,OffenseCode NVARCHAR(300) NULL
 ,OffenseName NVARCHAR(300) NULL
 ,Description NVARCHAR(MAX) NULL
 ,RequiresExplanation BIT NULL
 ,DisplayOrder INT NULL
 ,IsActive BIT NULL
 ,CreatedBy INT NULL
 ,CreatedDate DATETIME NULL
 ,CONSTRAINT PK_OffenseItems_OffenseItemId PRIMARY KEY CLUSTERED (OffenseItemId)
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO

-- ovr.OffenseLevels
CREATE TABLE [cas.coretrack].ovr.OffenseLevels (
  OffenseLevelId INT IDENTITY
 ,OffenseLevelCode NVARCHAR(300) NULL
 ,OffenseLevelName NVARCHAR(300) NULL
 ,DisplayOrder INT NULL
 ,IsActive BIT NULL
 ,CreatedBy INT NULL
 ,CreatedDate DATETIME NULL
 ,CONSTRAINT PK_OffenseLevels_OffenseLevelId PRIMARY KEY CLUSTERED (OffenseLevelId)
) ON [PRIMARY]
GO

-- ovr.OffenseRecords
CREATE TABLE [cas.coretrack].ovr.OffenseRecords (
  OffenseRecordId INT IDENTITY
 ,OvrId INT NULL
 ,OffenseItemId INT NULL
 ,Specifics NVARCHAR(300) NULL
 ,CreatedBy INT NULL
 ,CreatedDate DATETIME NULL
 ,CONSTRAINT PK_OffenseRecords_OffenseRecordId PRIMARY KEY CLUSTERED (OffenseRecordId)
) ON [PRIMARY]
GO

-- ovr.SanctionRecords
CREATE TABLE [cas.coretrack].ovr.SanctionRecords (
  SanctionRecordId INT IDENTITY
 ,OvrId INT NULL
 ,SanctionTypeId INT NULL
 ,CreatedBy INT NULL
 ,CreatedDate DATETIME NULL
 ,CONSTRAINT PK_SanctionRecords_SanctionRecordId PRIMARY KEY CLUSTERED (SanctionRecordId)
) ON [PRIMARY]
GO

-- ovr.SanctionTypes
CREATE TABLE [cas.coretrack].ovr.SanctionTypes (
  SanctionTypeId INT IDENTITY
 ,SanctionCode NVARCHAR(300) NULL
 ,SanctionName NVARCHAR(300) NULL
 ,Description NVARCHAR(500) NULL
 ,DisplayOrder INT NULL
 ,IsActive BIT NULL
 ,CreatedBy INT NULL
 ,CreatedDate DATETIME NULL
 ,CONSTRAINT PK_SanctionTypes_SanctionTypeId PRIMARY KEY CLUSTERED (SanctionTypeId)
) ON [PRIMARY]
GO

-- ovr.Signatures
CREATE TABLE [cas.coretrack].ovr.Signatures (
  SignatureId INT IDENTITY
 ,OvrId INT NULL
 ,EmployeeId INT NULL
 ,Role NVARCHAR(300) NULL
 ,Signature NVARCHAR(MAX) NULL
 ,SignedAt DATETIME NULL
 ,CONSTRAINT PK_Signatures_SignatureId PRIMARY KEY CLUSTERED (SignatureId)
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO

-- ovr.Templates
CREATE TABLE [cas.coretrack].ovr.Templates (
  TemplateId INT IDENTITY
 ,TemplateName NVARCHAR(300) NULL
 ,IsActive BIT NULL
 ,CreatedBy INT NULL
 ,CreatedAt DATETIME NULL
 ,CONSTRAINT PK_Templates_TemplateId PRIMARY KEY CLUSTERED (TemplateId)
) ON [PRIMARY]
GO

-- ovr.ViolationOffenseLevelMap
CREATE TABLE [cas.coretrack].ovr.ViolationOffenseLevelMap (
  MapId INT IDENTITY
 ,ViolationTypeId INT NOT NULL
 ,OffenseLevelId INT NOT NULL
 ,CONSTRAINT PK_ViolationOffenseLevelMap_MapId PRIMARY KEY CLUSTERED (MapId)
) ON [PRIMARY]
GO

-- ovr.ViolationOffenseLevelSanctionMap
CREATE TABLE [cas.coretrack].ovr.ViolationOffenseLevelSanctionMap (
  MapId INT IDENTITY
 ,ViolationTypeId INT NOT NULL
 ,OffenseLevelId INT NOT NULL
 ,SanctionTypeId INT NOT NULL
 ,CONSTRAINT PK_ViolationOffenseLevelSanctionMap_MapId PRIMARY KEY CLUSTERED (MapId)
) ON [PRIMARY]
GO

-- ovr.ViolationRecords
CREATE TABLE [cas.coretrack].ovr.ViolationRecords (
  ViolationRecordId INT IDENTITY
 ,OvrId INT NULL
 ,ViolationTypeId INT NULL
 ,Specifics NVARCHAR(500) NULL
 ,CreatedBy INT NOT NULL
 ,CreatedDate DATETIME NOT NULL
 ,CONSTRAINT PK_ViolationRecords_ViolationRecordId PRIMARY KEY CLUSTERED (ViolationRecordId)
) ON [PRIMARY]
GO

-- ovr.ViolationReports
CREATE TABLE [cas.coretrack].ovr.ViolationReports (
  ReportId INT IDENTITY
 ,EmployeeId INT NULL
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
 ,CreatedBy INT NULL
 ,CreatedDate DATETIME NULL
 ,IsDeleted BIT NULL
 ,CONSTRAINT PK_ViolationReports_ReportId PRIMARY KEY CLUSTERED (ReportId)
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO

-- ovr.ViolationTypes
CREATE TABLE [cas.coretrack].ovr.ViolationTypes (
  ViolationTypeId INT IDENTITY
 ,ViolationTypeCode NVARCHAR(300) NULL
 ,ViolationName NVARCHAR(300) NULL
 ,Description NVARCHAR(MAX) NULL
 ,RequiresExplanation BIT NULL
 ,DisplayOrder INT NULL
 ,IsActive BIT NULL
 ,CreatedBy INT NULL
 ,CreatedDate DATETIME NULL
 ,CONSTRAINT PK_ViolationTypes_ViolationTypeId PRIMARY KEY CLUSTERED (ViolationTypeId)
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO