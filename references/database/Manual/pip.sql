-- pip.Issues
CREATE TABLE [cas.coretrack].pip.Issues (
  IssueId INT IDENTITY
 ,PipSessionId INT NULL
 ,PipIssue NVARCHAR(MAX) NULL
 ,PipIssueDetails NVARCHAR(MAX) NULL
 ,CreatedDate DATETIME NULL
 ,CONSTRAINT PK_Issues_IssueId PRIMARY KEY CLUSTERED (IssueId)
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO

-- pip.ReviewObjectiveRecords
CREATE TABLE [cas.coretrack].pip.ReviewObjectiveRecords (
  ObjectiveRecordId INT IDENTITY
 ,PipSessionId INT NULL
 ,WeeklyCheckInId INT NULL
 ,ObjectiveId INT NULL
 ,Notes NVARCHAR(MAX) NULL
 ,CreatedBy INT NULL
 ,CreatedDate DATETIME NULL
 ,CONSTRAINT PK_ReviewObjectiveRecords_ObjectiveRecordId PRIMARY KEY CLUSTERED (ObjectiveRecordId)
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO

-- pip.ReviewObjectives
CREATE TABLE [cas.coretrack].pip.ReviewObjectives (
  ObjectiveId INT IDENTITY
 ,ObjectiveName NVARCHAR(500) NULL
 ,Description INT NULL
 ,OrderBy INT NULL
 ,CreatedBy INT NULL
 ,CreatedDate DATETIME NULL
 ,IsActive BIT NULL
 ,CONSTRAINT PK_ReviewObjectives_ObjectiveId PRIMARY KEY CLUSTERED (ObjectiveId)
) ON [PRIMARY]
GO

-- pip.Sessions
CREATE TABLE [cas.coretrack].pip.Sessions (
  SessionId INT IDENTITY
 ,EmployeeId INT NULL
 ,PositionTitle NVARCHAR(500) NULL
 ,Department NVARCHAR(500) NULL
 ,L1ManagerId INT NULL
 ,L1PositionTitle NVARCHAR(500) NULL
 ,L2ManagerId INT NULL
 ,L2PositionTitle NVARCHAR(500) NULL
 ,StatusId INT NULL
 ,PipPeriodStart DATE NULL
 ,PipPeriodEnd DATE NULL
 ,PipReviewLength DECIMAL NULL
 ,PipDurationStart DATE NULL
 ,PipDurationEnd DATE NULL
 ,FirstMonthEndReview DATE NULL
 ,SecondMonthEndReview DATE NULL
 ,AttachmentFileName NVARCHAR(MAX) NULL
 ,CreatedBy INT NULL
 ,CreatedDate DATETIME NULL
 ,IsDeleted BIT NULL DEFAULT (0)
 ,CONSTRAINT PK_Sessions_SessionId PRIMARY KEY CLUSTERED (SessionId)
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO

-- pip.Signatures
CREATE TABLE [cas.coretrack].pip.Signatures (
  SignatureId INT IDENTITY
 ,PipSessionId INT NULL
 ,EmployeeId INT NULL
 ,Role NVARCHAR(300) NULL
 ,Signature NVARCHAR(MAX) NULL
 ,SignedAt DATETIME NULL
 ,CONSTRAINT PK_Signatures_SignatureId PRIMARY KEY CLUSTERED (SignatureId)
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO

-- pip.Statuses
CREATE TABLE [cas.coretrack].pip.Statuses (
  StatusId INT IDENTITY
 ,StatusName NVARCHAR(300) NULL
 ,Description NVARCHAR(500) NULL
 ,CreatedBy INT NULL
 ,CreatedDate DATETIME NULL
 ,CONSTRAINT PK_Statuses_StatusId PRIMARY KEY CLUSTERED (StatusId)
) ON [PRIMARY]
GO

-- pip.Templates
CREATE TABLE [cas.coretrack].pip.Templates (
  TemplateId INT IDENTITY
 ,TemplateName NVARCHAR(500) NULL
 ,IsActive BIT NULL
 ,CreatedBy INT NULL
 ,CreatedAt DATETIME NULL
 ,CONSTRAINT PK_Templates_TemplateId PRIMARY KEY CLUSTERED (TemplateId)
) ON [PRIMARY]
GO

-- pip.WeeklyCheckInLogs
CREATE TABLE [cas.coretrack].pip.WeeklyCheckInLogs (
  LogId INT IDENTITY
 ,PipSessionId INT NULL
 ,EvaluationStart DATETIME NULL
 ,EvaluationEnd DATETIME NULL
 ,CheckInDate DATETIME NULL
 ,WeeklyCheckoutDate DATETIME NULL
 ,EmployeeId INT NULL
 ,EmployeeSignature NVARCHAR(MAX) NULL
 ,EmployeeSignatureDate DATETIME NULL
 ,SupervisorId INT NULL
 ,SupervisorSignature NVARCHAR(MAX) NULL
 ,SupervisorSignatureDate DATETIME NULL
 ,ManagerId INT NULL
 ,ManagerSignature VARCHAR(MAX) NULL
 ,ManagerSignatureDate DATETIME NULL
 ,CreatedBy INT NULL
 ,CreatedDate DATETIME NULL
 ,IsDeleted BIT NULL DEFAULT (0)
 ,CONSTRAINT PK_WeeklyCheckInLogs_LogId PRIMARY KEY CLUSTERED (LogId)
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO