-- AttendanceRecords
CREATE TABLE [cas.coretrack].pev.AttendanceRecords (
  AttendanceRecordId INT IDENTITY
 ,EvaluationId INT NOT NULL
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

CREATE INDEX IX_AttendanceRecords_EvaluationId
ON [cas.coretrack].pev.AttendanceRecords (EvaluationId, ShiftDate)
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].pev.AttendanceRecords
ADD CONSTRAINT FK_AttendanceRecords_Evaluations FOREIGN KEY (EvaluationId) REFERENCES pev.Evaluations (EvaluationId)
GO

-- Criteria
CREATE TABLE [cas.coretrack].pev.Criteria (
  CriterionId INT IDENTITY
 ,SectionId INT NOT NULL
 ,CriterionName NVARCHAR(500) NOT NULL
 ,Description NVARCHAR(MAX) NULL
 ,DisplayOrder INT NOT NULL CONSTRAINT DF_Criteria_DisplayOrder DEFAULT (0)
 ,IsActive BIT NOT NULL CONSTRAINT DF_Criteria_IsActive DEFAULT (1)
 ,CreatedBy INT NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_Criteria_CreatedAt DEFAULT (GETDATE())
 ,UpdatedBy INT NULL
 ,UpdatedAt DATETIME NULL
 ,CONSTRAINT PK_Criteria PRIMARY KEY CLUSTERED (CriterionId)
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO

CREATE INDEX IX_Criteria_SectionId
ON [cas.coretrack].pev.Criteria (SectionId)
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].pev.Criteria
ADD CONSTRAINT FK_Criteria_Sections FOREIGN KEY (SectionId) REFERENCES pev.Sections (SectionId)
GO

-- DepartmentTemplateMap
CREATE TABLE [cas.coretrack].pev.DepartmentTemplateMap (
  MapId INT IDENTITY
 ,DepartmentId INT NOT NULL
 ,TemplateId INT NOT NULL
 ,CONSTRAINT PK_DepartmentTemplateMap PRIMARY KEY CLUSTERED (MapId)
 ,CONSTRAINT UQ_DepartmentTemplateMap_Department_Template UNIQUE (DepartmentId, TemplateId)
) ON [PRIMARY]
GO

CREATE INDEX IX_DepartmentTemplateMap_TemplateId
ON [cas.coretrack].pev.DepartmentTemplateMap (TemplateId)
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].pev.DepartmentTemplateMap
ADD CONSTRAINT FK_DepartmentTemplateMap_Templates FOREIGN KEY (TemplateId) REFERENCES pev.Templates (TemplateId)
GO

-- Evaluations
CREATE TABLE [cas.coretrack].pev.Evaluations (
  EvaluationId INT IDENTITY
 ,TemplateId INT NOT NULL
 ,EmployeeId INT NOT NULL
 ,EmployeePosition NVARCHAR(300) NULL
 ,DepartmentId INT NULL
 ,DepartmentName NVARCHAR(300) NULL
 ,EvaluatorId INT NOT NULL
 ,PeriodStartDate DATE NOT NULL
 ,PeriodEndDate DATE NOT NULL
 ,EvaluationDate DATE NOT NULL
 ,OverallScore DECIMAL(6, 3) NULL
 ,RatingId INT NULL
 ,RatingLabel NVARCHAR(100) NULL
 ,Strengths NVARCHAR(MAX) NULL
 ,AreasForImprovement NVARCHAR(MAX) NULL
 ,AdditionalRemarks NVARCHAR(MAX) NULL
 ,Status NVARCHAR(50) NOT NULL CONSTRAINT DF_Evaluations_Status DEFAULT (N'Pending')
 ,SnapshotAt DATETIME NULL
 ,IsDeleted BIT NOT NULL CONSTRAINT DF_Evaluations_IsDeleted DEFAULT (0)
 ,CreatedBy INT NOT NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_Evaluations_CreatedAt DEFAULT (GETDATE())
 ,UpdatedBy INT NULL
 ,UpdatedAt DATETIME NULL
 ,HasSfr3MetricsCard BIT NOT NULL
 ,HasSfr3AggregateCard BIT NOT NULL
 ,CONSTRAINT PK_Evaluations PRIMARY KEY CLUSTERED (EvaluationId)
 ,CONSTRAINT CK_Evaluations_Period CHECK ([PeriodEndDate] >= [PeriodStartDate])
 ,CONSTRAINT CK_Evaluations_Status CHECK ([Status] = N'Completed' OR [Status] = N'Pending')
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO

CREATE INDEX IX_Evaluations_DepartmentId
ON [cas.coretrack].pev.Evaluations (DepartmentId)
ON [PRIMARY]
GO

CREATE INDEX IX_Evaluations_EmployeeId
ON [cas.coretrack].pev.Evaluations (EmployeeId)
ON [PRIMARY]
GO

CREATE INDEX IX_Evaluations_EvaluatorId
ON [cas.coretrack].pev.Evaluations (EvaluatorId)
ON [PRIMARY]
GO

CREATE INDEX IX_Evaluations_TemplateId
ON [cas.coretrack].pev.Evaluations (TemplateId)
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].pev.Evaluations
ADD CONSTRAINT FK_Evaluations_RatingScales FOREIGN KEY (RatingId) REFERENCES pev.RatingScales (RatingId)
GO

ALTER TABLE [cas.coretrack].pev.Evaluations
ADD CONSTRAINT FK_Evaluations_Templates FOREIGN KEY (TemplateId) REFERENCES pev.Templates (TemplateId)
GO

-- RatingScales
CREATE TABLE [cas.coretrack].pev.RatingScales (
  RatingId INT IDENTITY
 ,TemplateId INT NULL
 ,Label NVARCHAR(100) NOT NULL
 ,MinScoreInclusive DECIMAL(6, 3) NOT NULL
 ,MaxScoreInclusive DECIMAL(6, 3) NULL
 ,DisplayOrder INT NULL
 ,IsActive BIT NOT NULL CONSTRAINT DF_RatingScales_IsActive DEFAULT (1)
 ,CreatedBy INT NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_RatingScales_CreatedAt DEFAULT (GETDATE())
 ,UpdatedBy INT NULL
 ,UpdatedAt DATETIME NULL
 ,CONSTRAINT PK_RatingScales PRIMARY KEY CLUSTERED (RatingId)
 ,CONSTRAINT CK_RatingScales_Range CHECK ([MaxScoreInclusive] IS NULL OR [MaxScoreInclusive] >= [MinScoreInclusive])
) ON [PRIMARY]
GO

CREATE INDEX IX_RatingScales_TemplateId_Min
ON [cas.coretrack].pev.RatingScales (TemplateId, MinScoreInclusive)
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].pev.RatingScales
ADD CONSTRAINT FK_RatingScales_Templates FOREIGN KEY (TemplateId) REFERENCES pev.Templates (TemplateId)
GO

-- Responses
CREATE TABLE [cas.coretrack].pev.Responses (
  EvaluationResponseId INT IDENTITY
 ,EvaluationId INT NOT NULL
 ,SectionId INT NOT NULL
 ,SectionPercentage DECIMAL(5, 2) NOT NULL
 ,CriterionId INT NOT NULL
 ,Score DECIMAL(4, 2) NOT NULL
 ,Comment NVARCHAR(MAX) NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_Responses_CreatedAt DEFAULT (GETDATE())
 ,UpdatedAt DATETIME NULL
 ,CONSTRAINT PK_Responses PRIMARY KEY CLUSTERED (EvaluationResponseId)
 ,CONSTRAINT UQ_Responses_Evaluation_Criterion UNIQUE (EvaluationId, CriterionId)
 ,CONSTRAINT CK_Responses_Score CHECK ([Score] >= (0))
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO

CREATE INDEX IX_Responses_CriterionId
ON [cas.coretrack].pev.Responses (CriterionId)
ON [PRIMARY]
GO

CREATE INDEX IX_Responses_SectionId
ON [cas.coretrack].pev.Responses (SectionId)
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].pev.Responses
ADD CONSTRAINT FK_Responses_Criteria FOREIGN KEY (CriterionId) REFERENCES pev.Criteria (CriterionId)
GO

ALTER TABLE [cas.coretrack].pev.Responses
ADD CONSTRAINT FK_Responses_Evaluations FOREIGN KEY (EvaluationId) REFERENCES pev.Evaluations (EvaluationId)
GO

ALTER TABLE [cas.coretrack].pev.Responses
ADD CONSTRAINT FK_Responses_Sections FOREIGN KEY (SectionId) REFERENCES pev.Sections (SectionId)
GO

-- ScoreRecords
CREATE TABLE [cas.coretrack].pev.ScoreRecords (
  ScoreRecordId INT IDENTITY
 ,EvaluationId INT NOT NULL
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

CREATE INDEX IX_ScoreRecords_EvaluationId
ON [cas.coretrack].pev.ScoreRecords (EvaluationId, ScoreSourceId, PeriodStartDate)
ON [PRIMARY]
GO

CREATE INDEX IX_ScoreRecords_ScoreSourceId
ON [cas.coretrack].pev.ScoreRecords (ScoreSourceId)
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].pev.ScoreRecords
ADD CONSTRAINT FK_ScoreRecords_Evaluations FOREIGN KEY (EvaluationId) REFERENCES pev.Evaluations (EvaluationId)
GO

ALTER TABLE [cas.coretrack].pev.ScoreRecords
ADD CONSTRAINT FK_ScoreRecords_ScoreSources FOREIGN KEY (ScoreSourceId) REFERENCES scr.ScoreSources (ScoreSourceId)
GO

-- Sections
CREATE TABLE [cas.coretrack].pev.Sections (
  SectionId INT IDENTITY
 ,TemplateId INT NOT NULL
 ,Title NVARCHAR(500) NOT NULL
 ,Description NVARCHAR(MAX) NULL
 ,Percentage DECIMAL(5, 2) NOT NULL CONSTRAINT DF_Sections_Percentage DEFAULT (0)
 ,DisplayOrder INT NULL
 ,IsActive BIT NOT NULL CONSTRAINT DF_Sections_IsActive DEFAULT (1)
 ,CreatedBy INT NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_Sections_CreatedAt DEFAULT (GETDATE())
 ,UpdatedBy INT NULL
 ,UpdatedAt DATETIME NULL
 ,CONSTRAINT PK_Sections PRIMARY KEY CLUSTERED (SectionId)
 ,CONSTRAINT CK_Sections_Percentage CHECK ([Percentage] >= (0) AND [Percentage] <= (100))
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO

CREATE INDEX IX_Sections_TemplateId
ON [cas.coretrack].pev.Sections (TemplateId)
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].pev.Sections
ADD CONSTRAINT FK_Sections_Templates FOREIGN KEY (TemplateId) REFERENCES pev.Templates (TemplateId)
GO

-- Signatures
CREATE TABLE [cas.coretrack].pev.Signatures (
  EvaluationSignatureId INT IDENTITY
 ,EvaluationId INT NOT NULL
 ,Role NVARCHAR(100) NOT NULL
 ,SignedByEmployeeId INT NOT NULL
 ,Signature NVARCHAR(MAX) NOT NULL
 ,SignedAt DATETIME NOT NULL CONSTRAINT DF_Signatures_SignedAt DEFAULT (GETDATE())
 ,CONSTRAINT PK_Signatures PRIMARY KEY CLUSTERED (EvaluationSignatureId)
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO

CREATE INDEX IX_Signatures_EvaluationId
ON [cas.coretrack].pev.Signatures (EvaluationId)
ON [PRIMARY]
GO

-- One signature per role per evaluation (Manual/pev_align_2_SignatureRoleUnique.sql, 2026-11-26)
CREATE UNIQUE INDEX UX_Signatures_EvaluationId_Role
ON [cas.coretrack].pev.Signatures (EvaluationId, Role)
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].pev.Signatures
ADD CONSTRAINT FK_Signatures_Evaluations FOREIGN KEY (EvaluationId) REFERENCES pev.Evaluations (EvaluationId)
GO

-- Templates
CREATE TABLE [cas.coretrack].pev.Templates (
  TemplateId INT IDENTITY
 ,TemplateName NVARCHAR(500) NOT NULL
 ,Description NVARCHAR(MAX) NULL
 ,IsActive BIT NOT NULL CONSTRAINT DF_Templates_IsActive DEFAULT (1)
 ,CreatedBy INT NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_Templates_CreatedAt DEFAULT (GETDATE())
 ,UpdatedBy INT NULL
 ,UpdatedAt DATETIME NULL
 ,CONSTRAINT PK_Templates PRIMARY KEY CLUSTERED (TemplateId)
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO

