-- Issues
CREATE TABLE [cas.coretrack].pip.Issues (
  IssueId INT IDENTITY
 ,SessionId INT NOT NULL
 ,Issue NVARCHAR(MAX) NOT NULL
 ,IssueDetails NVARCHAR(MAX) NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_Issues_CreatedAt DEFAULT (GETDATE())
 ,CONSTRAINT PK_Issues PRIMARY KEY CLUSTERED (IssueId)
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO

CREATE INDEX IX_Issues_SessionId
ON [cas.coretrack].pip.Issues (SessionId)
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].pip.Issues
ADD CONSTRAINT FK_Issues_Sessions FOREIGN KEY (SessionId) REFERENCES pip.Sessions (SessionId)
GO

-- ReviewObjectiveRecords
CREATE TABLE [cas.coretrack].pip.ReviewObjectiveRecords (
  ObjectiveRecordId INT IDENTITY
 ,SessionId INT NOT NULL
 ,WeeklyCheckInId INT NOT NULL
 ,ObjectiveId INT NOT NULL
 ,Notes NVARCHAR(MAX) NULL
 ,CreatedBy INT NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_ReviewObjectiveRecords_CreatedAt DEFAULT (GETDATE())
 ,ObjectiveName NVARCHAR(500) NULL
 ,UpdatedBy INT NULL
 ,UpdatedAt DATETIME NULL
 ,CONSTRAINT PK_ReviewObjectiveRecords PRIMARY KEY CLUSTERED (ObjectiveRecordId)
 ,CONSTRAINT UQ_ReviewObjectiveRecords_CheckIn_Objective UNIQUE (WeeklyCheckInId, ObjectiveId)
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO

CREATE INDEX IX_ReviewObjectiveRecords_ObjectiveId
ON [cas.coretrack].pip.ReviewObjectiveRecords (ObjectiveId)
ON [PRIMARY]
GO

CREATE INDEX IX_ReviewObjectiveRecords_SessionId
ON [cas.coretrack].pip.ReviewObjectiveRecords (SessionId)
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].pip.ReviewObjectiveRecords
ADD CONSTRAINT FK_ReviewObjectiveRecords_ReviewObjectives FOREIGN KEY (ObjectiveId) REFERENCES pip.ReviewObjectives (ObjectiveId)
GO

ALTER TABLE [cas.coretrack].pip.ReviewObjectiveRecords
ADD CONSTRAINT FK_ReviewObjectiveRecords_Sessions FOREIGN KEY (SessionId) REFERENCES pip.Sessions (SessionId)
GO

ALTER TABLE [cas.coretrack].pip.ReviewObjectiveRecords
ADD CONSTRAINT FK_ReviewObjectiveRecords_WeeklyCheckInLogs FOREIGN KEY (WeeklyCheckInId, SessionId) REFERENCES pip.WeeklyCheckInLogs (WeeklyCheckInId, SessionId)
GO

-- ReviewObjectives
CREATE TABLE [cas.coretrack].pip.ReviewObjectives (
  ObjectiveId INT IDENTITY
 ,ObjectiveName NVARCHAR(500) NOT NULL
 ,Description NVARCHAR(MAX) NULL
 ,DisplayOrder INT NULL
 ,CreatedBy INT NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_ReviewObjectives_CreatedAt DEFAULT (GETDATE())
 ,IsActive BIT NOT NULL CONSTRAINT DF_ReviewObjectives_IsActive DEFAULT (1)
 ,UpdatedBy INT NULL
 ,UpdatedAt DATETIME NULL
 ,CONSTRAINT PK_ReviewObjectives PRIMARY KEY CLUSTERED (ObjectiveId)
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO

-- Sessions
CREATE TABLE [cas.coretrack].pip.Sessions (
  SessionId INT IDENTITY
 ,EmployeeId INT NOT NULL
 ,PositionTitle NVARCHAR(500) NULL
 ,DepartmentName NVARCHAR(500) NULL
 ,L1ManagerId INT NULL
 ,L1PositionTitle NVARCHAR(500) NULL
 ,L2ManagerId INT NULL
 ,L2PositionTitle NVARCHAR(500) NULL
 ,StatusId INT NULL
 ,PeriodStart DATE NULL
 ,PeriodEnd DATE NULL
 ,ReviewLength DECIMAL(5, 2) NULL
 ,DurationStart DATE NULL
 ,DurationEnd DATE NULL
 ,FirstMonthEndReview DATE NULL
 ,SecondMonthEndReview DATE NULL
 ,AttachmentFileName NVARCHAR(MAX) NULL
 ,CreatedBy INT NOT NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_Sessions_CreatedAt DEFAULT (GETDATE())
 ,IsDeleted BIT NOT NULL CONSTRAINT DF_Sessions_IsDeleted DEFAULT (0)
 ,DepartmentId INT NULL
 ,UpdatedBy INT NULL
 ,UpdatedAt DATETIME NULL
 ,Status NVARCHAR(50) NOT NULL CONSTRAINT DF_Sessions_Status DEFAULT (N'Pending')
 ,CONSTRAINT PK_Sessions PRIMARY KEY CLUSTERED (SessionId)
 ,CONSTRAINT CK_Sessions_Duration CHECK ([DurationEnd] IS NULL OR [DurationStart] IS NULL OR [DurationEnd] >= [DurationStart])
 ,CONSTRAINT CK_Sessions_Period CHECK ([PeriodEnd] IS NULL OR [PeriodStart] IS NULL OR [PeriodEnd] >= [PeriodStart])
 ,CONSTRAINT CK_Sessions_ReviewLength CHECK ([ReviewLength] IS NULL OR [ReviewLength] >= (0))
 ,CONSTRAINT CK_Sessions_Status CHECK ([Status] = N'Completed' OR [Status] = N'Pending')
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO

CREATE INDEX IX_Sessions_CreatedBy
ON [cas.coretrack].pip.Sessions (CreatedBy)
ON [PRIMARY]
GO

CREATE INDEX IX_Sessions_DepartmentId
ON [cas.coretrack].pip.Sessions (DepartmentId)
ON [PRIMARY]
GO

CREATE INDEX IX_Sessions_EmployeeId
ON [cas.coretrack].pip.Sessions (EmployeeId)
ON [PRIMARY]
GO

CREATE INDEX IX_Sessions_StatusId
ON [cas.coretrack].pip.Sessions (StatusId)
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].pip.Sessions
ADD CONSTRAINT FK_Sessions_Statuses FOREIGN KEY (StatusId) REFERENCES pip.Statuses (StatusId)
GO

-- Signatures
CREATE TABLE [cas.coretrack].pip.Signatures (
  SignatureId INT IDENTITY
 ,SessionId INT NOT NULL
 ,SignedByEmployeeId INT NULL
 ,Role NVARCHAR(300) NOT NULL
 ,Signature NVARCHAR(MAX) NOT NULL
 ,SignedAt DATETIME NOT NULL CONSTRAINT DF_Signatures_SignedAt DEFAULT (GETDATE())
 ,CONSTRAINT PK_Signatures PRIMARY KEY CLUSTERED (SignatureId)
 ,CONSTRAINT UQ_Signatures_Session_Role UNIQUE (SessionId, Role)
 ,CONSTRAINT CK_Signatures_Role CHECK ([Role] = N'Employee' OR [Role] = N'Supervisor')
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].pip.Signatures
ADD CONSTRAINT FK_Signatures_Sessions FOREIGN KEY (SessionId) REFERENCES pip.Sessions (SessionId)
GO

-- Statuses
CREATE TABLE [cas.coretrack].pip.Statuses (
  StatusId INT IDENTITY
 ,StatusName NVARCHAR(300) NOT NULL
 ,Description NVARCHAR(500) NULL
 ,CreatedBy INT NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_Statuses_CreatedAt DEFAULT (GETDATE())
 ,StatusCode NVARCHAR(100) NOT NULL
 ,DisplayOrder INT NULL
 ,IsActive BIT NOT NULL CONSTRAINT DF_Statuses_IsActive DEFAULT (1)
 ,UpdatedBy INT NULL
 ,UpdatedAt DATETIME NULL
 ,CONSTRAINT PK_Statuses PRIMARY KEY CLUSTERED (StatusId)
 ,CONSTRAINT UQ_Statuses_StatusCode UNIQUE (StatusCode)
) ON [PRIMARY]
GO

-- Templates
CREATE TABLE [cas.coretrack].pip.Templates (
  TemplateId INT IDENTITY
 ,TemplateName NVARCHAR(500) NOT NULL
 ,IsActive BIT NOT NULL CONSTRAINT DF_Templates_IsActive DEFAULT (1)
 ,CreatedBy INT NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_Templates_CreatedAt DEFAULT (GETDATE())
 ,CONSTRAINT PK_Templates PRIMARY KEY CLUSTERED (TemplateId)
) ON [PRIMARY]
GO

-- WeeklyCheckInLogs
CREATE TABLE [cas.coretrack].pip.WeeklyCheckInLogs (
  WeeklyCheckInId INT IDENTITY
 ,SessionId INT NOT NULL
 ,EvaluationStart DATETIME NULL
 ,EvaluationEnd DATETIME NULL
 ,CheckInDate DATETIME NULL
 ,WeeklyCheckoutDate DATETIME NULL
 ,EmployeeId INT NULL
 ,ManagerId INT NULL
 ,CreatedBy INT NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_WeeklyCheckInLogs_CreatedAt DEFAULT (GETDATE())
 ,IsDeleted BIT NOT NULL CONSTRAINT DF_WeeklyCheckInLogs_IsDeleted DEFAULT (0)
 ,UpdatedBy INT NULL
 ,UpdatedAt DATETIME NULL
 ,CONSTRAINT PK_WeeklyCheckInLogs PRIMARY KEY CLUSTERED (WeeklyCheckInId)
 ,CONSTRAINT UQ_WeeklyCheckInLogs_CheckIn_Session UNIQUE (WeeklyCheckInId, SessionId)
 ,CONSTRAINT CK_WeeklyCheckInLogs_Evaluation CHECK ([EvaluationEnd] IS NULL OR [EvaluationStart] IS NULL OR [EvaluationEnd] >= [EvaluationStart])
) ON [PRIMARY]
GO

CREATE INDEX IX_WeeklyCheckInLogs_SessionId
ON [cas.coretrack].pip.WeeklyCheckInLogs (SessionId)
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].pip.WeeklyCheckInLogs
ADD CONSTRAINT FK_WeeklyCheckInLogs_Sessions FOREIGN KEY (SessionId) REFERENCES pip.Sessions (SessionId)
GO

-- WeeklyCheckInSignatures
CREATE TABLE [cas.coretrack].pip.WeeklyCheckInSignatures (
  WeeklyCheckInSignatureId INT IDENTITY
 ,WeeklyCheckInId INT NOT NULL
 ,Role NVARCHAR(50) NOT NULL
 ,SignedByEmployeeId INT NULL
 ,Signature NVARCHAR(MAX) NOT NULL
 ,SignedAt DATETIME NOT NULL CONSTRAINT DF_WeeklyCheckInSignatures_SignedAt DEFAULT (GETDATE())
 ,CONSTRAINT PK_WeeklyCheckInSignatures PRIMARY KEY CLUSTERED (WeeklyCheckInSignatureId)
 ,CONSTRAINT UQ_WeeklyCheckInSignatures_CheckIn_Role UNIQUE (WeeklyCheckInId, Role)
 ,CONSTRAINT CK_WeeklyCheckInSignatures_Role CHECK ([Role] = N'Manager' OR [Role] = N'Employee')
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].pip.WeeklyCheckInSignatures
ADD CONSTRAINT FK_WeeklyCheckInSignatures_WeeklyCheckInLogs FOREIGN KEY (WeeklyCheckInId) REFERENCES pip.WeeklyCheckInLogs (WeeklyCheckInId)
GO