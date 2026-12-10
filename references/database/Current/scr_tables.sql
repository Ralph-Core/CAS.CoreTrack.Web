-- AttendanceRecords
CREATE TABLE [cas.coretrack].scr.AttendanceRecords (
  AttendanceRecordId INT IDENTITY
 ,ScorecardId INT NOT NULL
 ,ShiftDate DATE NOT NULL
 ,ShiftStart DATETIME NULL
 ,ShiftEnd DATETIME NULL
 ,ClockIn DATETIME NULL
 ,ClockOut DATETIME NULL
 ,AttendanceRemarks NVARCHAR(50) NOT NULL
 ,Late TIME(0) NULL
 ,Undertime TIME(0) NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_AttendanceRecords_CreatedAt DEFAULT (GETDATE())
 ,CONSTRAINT PK_AttendanceRecords PRIMARY KEY CLUSTERED (AttendanceRecordId)
 ,CONSTRAINT CK_AttendanceRecords_AttendanceRemarks CHECK ([AttendanceRemarks] = N'UNDERTIME' OR [AttendanceRemarks] = N'LATE' OR [AttendanceRemarks] = N'ABSENT')
) ON [PRIMARY]
GO

CREATE INDEX IX_AttendanceRecords_ScorecardId
ON [cas.coretrack].scr.AttendanceRecords (ScorecardId, ShiftDate)
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].scr.AttendanceRecords
ADD CONSTRAINT FK_AttendanceRecords_Scorecards FOREIGN KEY (ScorecardId) REFERENCES scr.Scorecards (ScorecardId)
GO

-- DepartmentScoreSourceMap
CREATE TABLE [cas.coretrack].scr.DepartmentScoreSourceMap (
  MapId INT IDENTITY
 ,DepartmentId INT NOT NULL
 ,ScoreSourceId INT NOT NULL
 ,CONSTRAINT PK_DepartmentScoreSourceMap PRIMARY KEY CLUSTERED (MapId)
 ,CONSTRAINT UQ_DepartmentScoreSourceMap_Department_Source UNIQUE (DepartmentId, ScoreSourceId)
) ON [PRIMARY]
GO

CREATE INDEX IX_DepartmentScoreSourceMap_ScoreSourceId
ON [cas.coretrack].scr.DepartmentScoreSourceMap (ScoreSourceId)
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].scr.DepartmentScoreSourceMap
ADD CONSTRAINT FK_DepartmentScoreSourceMap_ScoreSources FOREIGN KEY (ScoreSourceId) REFERENCES scr.ScoreSources (ScoreSourceId)
GO

-- Scorecards
CREATE TABLE [cas.coretrack].scr.Scorecards (
  ScorecardId INT IDENTITY
 ,EmployeeId INT NOT NULL
 ,EmployeePosition NVARCHAR(300) NULL
 ,DepartmentId INT NULL
 ,DepartmentName NVARCHAR(300) NULL
 ,EvaluatorId INT NOT NULL
 ,PeriodStartDate DATE NOT NULL
 ,PeriodEndDate DATE NOT NULL
 ,EvaluationDate DATE NOT NULL
 ,SupervisorComments NVARCHAR(MAX) NULL
 ,AgentComments NVARCHAR(MAX) NULL
 ,Status NVARCHAR(50) NOT NULL CONSTRAINT DF_Scorecards_Status DEFAULT (N'Pending')
 ,SnapshotAt DATETIME NULL
 ,IsDeleted BIT NOT NULL CONSTRAINT DF_Scorecards_IsDeleted DEFAULT (0)
 ,CreatedBy INT NOT NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_Scorecards_CreatedAt DEFAULT (GETDATE())
 ,UpdatedBy INT NULL
 ,UpdatedAt DATETIME NULL
 ,HasSfr3MetricsCard BIT NOT NULL
 ,HasSfr3AggregateCard BIT NOT NULL
 ,CONSTRAINT PK_Scorecards PRIMARY KEY CLUSTERED (ScorecardId)
 ,CONSTRAINT CK_Scorecards_Period CHECK ([PeriodEndDate] >= [PeriodStartDate])
 ,CONSTRAINT CK_Scorecards_Status CHECK ([Status] = N'Completed' OR [Status] = N'Pending')
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO

CREATE INDEX IX_Scorecards_DepartmentId
ON [cas.coretrack].scr.Scorecards (DepartmentId)
ON [PRIMARY]
GO

CREATE INDEX IX_Scorecards_EmployeeId
ON [cas.coretrack].scr.Scorecards (EmployeeId)
ON [PRIMARY]
GO

CREATE INDEX IX_Scorecards_EvaluatorId
ON [cas.coretrack].scr.Scorecards (EvaluatorId)
ON [PRIMARY]
GO

-- ScoreRecords
CREATE TABLE [cas.coretrack].scr.ScoreRecords (
  ScoreRecordId INT IDENTITY
 ,ScorecardId INT NOT NULL
 ,ScoreSourceId INT NOT NULL
 ,SourceRecordId INT NULL
 ,PeriodStartDate DATE NOT NULL
 ,Cadence NVARCHAR(100) NULL
 ,PerformanceScore DECIMAL(6, 3) NULL
 ,Color NVARCHAR(50) NULL
 ,Notes NVARCHAR(MAX) NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_ScoreRecords_CreatedAt DEFAULT (GETDATE())
 ,CONSTRAINT PK_ScoreRecords PRIMARY KEY CLUSTERED (ScoreRecordId)
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO

CREATE INDEX IX_ScoreRecords_ScorecardId
ON [cas.coretrack].scr.ScoreRecords (ScorecardId, ScoreSourceId, PeriodStartDate)
ON [PRIMARY]
GO

CREATE INDEX IX_ScoreRecords_ScoreSourceId
ON [cas.coretrack].scr.ScoreRecords (ScoreSourceId)
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].scr.ScoreRecords
ADD CONSTRAINT FK_ScoreRecords_Scorecards FOREIGN KEY (ScorecardId) REFERENCES scr.Scorecards (ScorecardId)
GO

ALTER TABLE [cas.coretrack].scr.ScoreRecords
ADD CONSTRAINT FK_ScoreRecords_ScoreSources FOREIGN KEY (ScoreSourceId) REFERENCES scr.ScoreSources (ScoreSourceId)
GO

-- ScoreSources
CREATE TABLE [cas.coretrack].scr.ScoreSources (
  ScoreSourceId INT IDENTITY
 ,SourceCode NVARCHAR(100) NOT NULL
 ,SourceName NVARCHAR(300) NOT NULL
 ,Description NVARCHAR(MAX) NULL
 ,DisplayOrder INT NULL
 ,IsActive BIT NOT NULL CONSTRAINT DF_ScoreSources_IsActive DEFAULT (1)
 ,CreatedBy INT NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_ScoreSources_CreatedAt DEFAULT (GETDATE())
 ,UpdatedBy INT NULL
 ,UpdatedAt DATETIME NULL
 ,CONSTRAINT PK_ScoreSources PRIMARY KEY CLUSTERED (ScoreSourceId)
 ,CONSTRAINT UQ_ScoreSources_SourceCode UNIQUE (SourceCode)
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO

-- Signatures
CREATE TABLE [cas.coretrack].scr.Signatures (
  ScorecardSignatureId INT IDENTITY
 ,ScorecardId INT NOT NULL
 ,Role NVARCHAR(100) NOT NULL
 ,SignedByEmployeeId INT NOT NULL
 ,Signature NVARCHAR(MAX) NOT NULL
 ,SignedAt DATETIME NOT NULL CONSTRAINT DF_Signatures_SignedAt DEFAULT (GETDATE())
 ,IsDeleted BIT NOT NULL CONSTRAINT DF_Signatures_IsDeleted DEFAULT (0)
 ,CONSTRAINT PK_Signatures PRIMARY KEY CLUSTERED (ScorecardSignatureId)
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO

CREATE INDEX IX_Signatures_ScorecardId
ON [cas.coretrack].scr.Signatures (ScorecardId)
ON [PRIMARY]
GO

CREATE UNIQUE INDEX UX_Signatures_ScorecardId_Role_Live
ON [cas.coretrack].scr.Signatures (ScorecardId, Role)
WHERE ([IsDeleted]=(0))
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].scr.Signatures
ADD CONSTRAINT FK_Signatures_Scorecards FOREIGN KEY (ScorecardId) REFERENCES scr.Scorecards (ScorecardId)
GO