-- CertificationSummaries
CREATE TABLE [cas.coretrack].evr.CertificationSummaries (
  CertificationSummaryId INT IDENTITY
 ,EnrolmentId INT NOT NULL
 ,EmployeeId INT NOT NULL
 ,Eid NVARCHAR(20) NULL
 ,TraineeName NVARCHAR(200) NOT NULL
 ,Position NVARCHAR(200) NULL
 ,DepartmentId INT NOT NULL
 ,DepartmentName NVARCHAR(200) NULL
 ,TeamId INT NULL
 ,TeamName NVARCHAR(200) NULL
 ,WindowStart DATE NOT NULL
 ,WindowEnd DATE NOT NULL
 ,PeriodEnd DATE NOT NULL
 ,EndType NVARCHAR(20) NOT NULL
 ,EndReason NVARCHAR(200) NULL
 ,RuleSetId INT NOT NULL
 ,RuleSetVersion INT NOT NULL
 ,FinalLevel INT NOT NULL
 ,SanctionName NVARCHAR(200) NULL
 ,ScorePercent DECIMAL(5, 2) NULL
 ,ScorePoints DECIMAL(5, 2) NULL
 ,AbsenceCount INT NOT NULL
 ,LateCount INT NOT NULL
 ,LateMinutesTotal INT NOT NULL
 ,TriggerCounters NVARCHAR(100) NULL
 ,EvaluatedThrough DATE NOT NULL
 ,FinalisedAt DATETIME NOT NULL CONSTRAINT DF_CertificationSummaries_FinalisedAt DEFAULT (GETDATE())
 ,FinalisedRunId INT NULL
 ,RecomputeCount INT NOT NULL CONSTRAINT DF_CertificationSummaries_RecomputeCount DEFAULT (0)
 ,LastRecomputedBy INT NULL
 ,LastRecomputedAt DATETIME NULL
 ,LastRecomputeReason NVARCHAR(500) NULL
 ,RowVersion TIMESTAMP
 ,CONSTRAINT PK_CertificationSummaries PRIMARY KEY CLUSTERED (CertificationSummaryId)
 ,CONSTRAINT UQ_CertificationSummaries_EnrolmentId UNIQUE (EnrolmentId)
 ,CONSTRAINT CK_CertificationSummaries_EndType CHECK ([EndType] = N'Ended early' OR [EndType] = N'Completed')
) ON [PRIMARY]
GO

CREATE INDEX IX_CertificationSummaries_PeriodEnd_Department
ON [cas.coretrack].evr.CertificationSummaries (PeriodEnd, DepartmentId)
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].evr.CertificationSummaries
ADD CONSTRAINT FK_CertificationSummaries_DetectionRuns FOREIGN KEY (FinalisedRunId) REFERENCES evr.DetectionRuns (DetectionRunId)
GO

ALTER TABLE [cas.coretrack].evr.CertificationSummaries
ADD CONSTRAINT FK_CertificationSummaries_Enrolments FOREIGN KEY (EnrolmentId) REFERENCES evr.Enrolments (EnrolmentId)
GO

ALTER TABLE [cas.coretrack].evr.CertificationSummaries
ADD CONSTRAINT FK_CertificationSummaries_RuleSets FOREIGN KEY (RuleSetId) REFERENCES evr.RuleSets (RuleSetId)
GO

-- DepartmentRuleSetMap
CREATE TABLE [cas.coretrack].evr.DepartmentRuleSetMap (
  MapId INT IDENTITY
 ,DepartmentId INT NOT NULL
 ,RuleSetId INT NOT NULL
 ,CONSTRAINT PK_DepartmentRuleSetMap PRIMARY KEY CLUSTERED (MapId)
 ,CONSTRAINT UQ_DepartmentRuleSetMap_Department_RuleSet UNIQUE (DepartmentId, RuleSetId)
) ON [PRIMARY]
GO

CREATE INDEX IX_DepartmentRuleSetMap_RuleSetId
ON [cas.coretrack].evr.DepartmentRuleSetMap (RuleSetId)
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].evr.DepartmentRuleSetMap
ADD CONSTRAINT FK_DepartmentRuleSetMap_RuleSets FOREIGN KEY (RuleSetId) REFERENCES evr.RuleSets (RuleSetId)
GO

-- DetectionRuns
CREATE TABLE [cas.coretrack].evr.DetectionRuns (
  DetectionRunId INT IDENTITY
 ,TriggerType NVARCHAR(20) NOT NULL
 ,RangeStart DATE NOT NULL
 ,RangeEnd DATE NOT NULL
 ,DepartmentId INT NULL
 ,TeamId INT NULL
 ,Status NVARCHAR(30) NOT NULL
 ,StartedBy INT NULL
 ,StartedAt DATETIME NOT NULL CONSTRAINT DF_DetectionRuns_StartedAt DEFAULT (GETDATE())
 ,FinishedAt DATETIME NULL
 ,TraineesProcessed INT NOT NULL CONSTRAINT DF_DetectionRuns_TraineesProcessed DEFAULT (0)
 ,TraineesFinalised INT NOT NULL CONSTRAINT DF_DetectionRuns_TraineesFinalised DEFAULT (0)
 ,EventsCreated INT NOT NULL CONSTRAINT DF_DetectionRuns_EventsCreated DEFAULT (0)
 ,EventsFlagged INT NOT NULL CONSTRAINT DF_DetectionRuns_EventsFlagged DEFAULT (0)
 ,EventsWithdrawn INT NOT NULL CONSTRAINT DF_DetectionRuns_EventsWithdrawn DEFAULT (0)
 ,DraftsCreated INT NOT NULL CONSTRAINT DF_DetectionRuns_DraftsCreated DEFAULT (0)
 ,DraftsUpdated INT NOT NULL CONSTRAINT DF_DetectionRuns_DraftsUpdated DEFAULT (0)
 ,DraftsRemoved INT NOT NULL CONSTRAINT DF_DetectionRuns_DraftsRemoved DEFAULT (0)
 ,DraftsSuperseded INT NOT NULL CONSTRAINT DF_DetectionRuns_DraftsSuperseded DEFAULT (0)
 ,ErrorsJson NVARCHAR(MAX) NULL
 ,CONSTRAINT PK_DetectionRuns PRIMARY KEY CLUSTERED (DetectionRunId)
 ,CONSTRAINT CK_DetectionRuns_Range CHECK ([RangeEnd] >= [RangeStart])
 ,CONSTRAINT CK_DetectionRuns_Status CHECK ([Status] = N'Failed' OR [Status] = N'CompletedWithErrors' OR [Status] = N'Completed' OR [Status] = N'Running')
 ,CONSTRAINT CK_DetectionRuns_TriggerType CHECK ([TriggerType] = N'Manual' OR [TriggerType] = N'Scheduled')
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO

CREATE UNIQUE INDEX UX_DetectionRuns_SingleRunning
ON [cas.coretrack].evr.DetectionRuns (Status)
WHERE ([Status] = N'Running')
ON [PRIMARY]
GO

-- Enrolments
CREATE TABLE [cas.coretrack].evr.Enrolments (
  EnrolmentId INT IDENTITY
 ,EmployeeId INT NOT NULL
 ,WindowStart DATE NOT NULL
 ,WindowEnd DATE NOT NULL
 ,PeriodEndDate DATE NULL
 ,EndReason NVARCHAR(200) NULL
 ,RuleSetId INT NOT NULL
 ,Source NVARCHAR(20) NOT NULL
 ,Status NVARCHAR(20) NOT NULL
 ,Reason NVARCHAR(1000) NULL
 ,CreatedBy INT NOT NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_Enrolments_CreatedAt DEFAULT (GETDATE())
 ,UpdatedBy INT NULL
 ,UpdatedAt DATETIME NULL
 ,CONSTRAINT PK_Enrolments PRIMARY KEY CLUSTERED (EnrolmentId)
 ,CONSTRAINT UQ_Enrolments_Employee_WindowStart UNIQUE (EmployeeId, WindowStart)
 ,CONSTRAINT CK_Enrolments_Source CHECK ([Source] = N'Manual' OR [Source] = N'Auto')
 ,CONSTRAINT CK_Enrolments_Status CHECK ([Status] = N'Completed' OR [Status] = N'Excluded' OR [Status] = N'Active')
 ,CONSTRAINT CK_Enrolments_Window CHECK ([WindowEnd] >= [WindowStart])
) ON [PRIMARY]
GO

CREATE INDEX IX_Enrolments_RuleSetId
ON [cas.coretrack].evr.Enrolments (RuleSetId)
ON [PRIMARY]
GO

CREATE INDEX IX_Enrolments_Status
ON [cas.coretrack].evr.Enrolments (Status, WindowEnd)
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].evr.Enrolments
ADD CONSTRAINT FK_Enrolments_RuleSets FOREIGN KEY (RuleSetId) REFERENCES evr.RuleSets (RuleSetId)
GO

-- Histories
CREATE TABLE [cas.coretrack].evr.Histories (
  HistoryId INT IDENTITY
 ,EntityType NVARCHAR(50) NOT NULL
 ,EntityId INT NOT NULL
 ,Action NVARCHAR(50) NOT NULL
 ,Detail NVARCHAR(MAX) NULL
 ,PerformedBy INT NULL
 ,PerformedAt DATETIME NOT NULL CONSTRAINT DF_Histories_PerformedAt DEFAULT (GETDATE())
 ,CONSTRAINT PK_Histories PRIMARY KEY CLUSTERED (HistoryId)
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO

CREATE INDEX IX_Histories_Entity
ON [cas.coretrack].evr.Histories (EntityType, EntityId, PerformedAt)
ON [PRIMARY]
GO

-- LevelEvents
CREATE TABLE [cas.coretrack].evr.LevelEvents (
  LevelEventId INT IDENTITY
 ,EnrolmentId INT NOT NULL
 ,Level INT NOT NULL
 ,PreviousLevel INT NOT NULL
 ,SkippedLevels NVARCHAR(20) NULL
 ,TriggerCounters NVARCHAR(100) NOT NULL
 ,AbsenceCount INT NOT NULL
 ,LateCount INT NOT NULL
 ,LateMinutesTotal INT NOT NULL
 ,OccurrenceDatesJson NVARCHAR(MAX) NOT NULL
 ,Status NVARCHAR(20) NOT NULL
 ,ConsumedByReportId INT NULL
 ,DetectedRunId INT NOT NULL
 ,AlertSentAt DATETIME NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_LevelEvents_CreatedAt DEFAULT (GETDATE())
 ,UpdatedAt DATETIME NULL
 ,CONSTRAINT PK_LevelEvents PRIMARY KEY CLUSTERED (LevelEventId)
 ,CONSTRAINT CK_LevelEvents_Status CHECK ([Status] = N'Withdrawn' OR [Status] = N'NeedsReview' OR [Status] = N'Consumed' OR [Status] = N'Pending')
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO

CREATE INDEX IX_LevelEvents_DetectedRunId
ON [cas.coretrack].evr.LevelEvents (DetectedRunId)
ON [PRIMARY]
GO

CREATE UNIQUE INDEX UX_LevelEvents_Enrolment_Level_Live
ON [cas.coretrack].evr.LevelEvents (EnrolmentId, Level)
WHERE ([Status] <> N'Withdrawn')
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].evr.LevelEvents
ADD CONSTRAINT FK_LevelEvents_DetectionRuns FOREIGN KEY (DetectedRunId) REFERENCES evr.DetectionRuns (DetectionRunId)
GO

ALTER TABLE [cas.coretrack].evr.LevelEvents
ADD CONSTRAINT FK_LevelEvents_Enrolments FOREIGN KEY (EnrolmentId) REFERENCES evr.Enrolments (EnrolmentId)
GO

ALTER TABLE [cas.coretrack].evr.LevelEvents
ADD CONSTRAINT FK_LevelEvents_Reports FOREIGN KEY (ConsumedByReportId) REFERENCES evr.Reports (ReportId)
GO

-- Occurrences
CREATE TABLE [cas.coretrack].evr.Occurrences (
  OccurrenceId INT IDENTITY
 ,EnrolmentId INT NOT NULL
 ,ShiftDate DATE NOT NULL
 ,MnlShiftDate DATE NULL
 ,SourceAttendanceLogId INT NOT NULL
 ,ScheduleTagId INT NULL
 ,OccurrenceType NVARCHAR(20) NOT NULL
 ,EffectiveStart DATETIME NULL
 ,ActualClockIn DATETIME NULL
 ,MinutesLate INT NULL
 ,CounterSequence INT NOT NULL
 ,LastDetectedRunId INT NOT NULL
 ,CONSTRAINT PK_Occurrences PRIMARY KEY CLUSTERED (OccurrenceId)
 ,CONSTRAINT UQ_Occurrences_Enrolment_ShiftDate UNIQUE (EnrolmentId, ShiftDate)
 ,CONSTRAINT CK_Occurrences_MinutesLate CHECK ([MinutesLate] IS NULL OR [MinutesLate] >= (0))
 ,CONSTRAINT CK_Occurrences_OccurrenceType CHECK ([OccurrenceType] = N'Late' OR [OccurrenceType] = N'Absence')
) ON [PRIMARY]
GO

CREATE INDEX IX_Occurrences_LastDetectedRunId
ON [cas.coretrack].evr.Occurrences (LastDetectedRunId)
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].evr.Occurrences
ADD CONSTRAINT FK_Occurrences_DetectionRuns FOREIGN KEY (LastDetectedRunId) REFERENCES evr.DetectionRuns (DetectionRunId)
GO

ALTER TABLE [cas.coretrack].evr.Occurrences
ADD CONSTRAINT FK_Occurrences_Enrolments FOREIGN KEY (EnrolmentId) REFERENCES evr.Enrolments (EnrolmentId)
GO

-- ReportNotes
CREATE TABLE [cas.coretrack].evr.ReportNotes (
  ReportNoteId INT IDENTITY
 ,ReportId INT NOT NULL
 ,Note NVARCHAR(2000) NOT NULL
 ,CreatedBy INT NOT NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_ReportNotes_CreatedAt DEFAULT (GETDATE())
 ,CONSTRAINT PK_ReportNotes PRIMARY KEY CLUSTERED (ReportNoteId)
) ON [PRIMARY]
GO

CREATE INDEX IX_ReportNotes_ReportId
ON [cas.coretrack].evr.ReportNotes (ReportId, CreatedAt)
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].evr.ReportNotes
ADD CONSTRAINT FK_ReportNotes_Reports FOREIGN KEY (ReportId) REFERENCES evr.Reports (ReportId) ON DELETE CASCADE
GO

-- Reports
CREATE TABLE [cas.coretrack].evr.Reports (
  ReportId INT IDENTITY
 ,EnrolmentId INT NOT NULL
 ,LevelEventId INT NULL
 ,ReferenceCode VARCHAR(20) NOT NULL
 ,EmployeeId INT NOT NULL
 ,EmployeePosition NVARCHAR(200) NULL
 ,DepartmentName NVARCHAR(200) NULL
 ,TeamName NVARCHAR(200) NULL
 ,Level INT NOT NULL
 ,PreviousLevel INT NOT NULL
 ,SkippedLevels NVARCHAR(20) NULL
 ,SupersededLevels NVARCHAR(20) NULL
 ,TriggerCounters NVARCHAR(100) NOT NULL
 ,AbsenceCount INT NOT NULL
 ,LateCount INT NOT NULL
 ,LateMinutesTotal INT NOT NULL
 ,ScorePercent DECIMAL(5, 2) NULL
 ,ScorePoints DECIMAL(5, 2) NULL
 ,OccurrenceDatesJson NVARCHAR(MAX) NOT NULL
 ,SanctionName NVARCHAR(200) NOT NULL
 ,PolicyBasis NVARCHAR(1000) NOT NULL
 ,SanctionOverride NVARCHAR(200) NULL
 ,PolicyBasisOverride NVARCHAR(1000) NULL
 ,OverrideReason NVARCHAR(1000) NULL
 ,IsManual BIT NOT NULL CONSTRAINT DF_Reports_IsManual DEFAULT (0)
 ,ManualJustification NVARCHAR(1000) NULL
 ,Status NVARCHAR(20) NOT NULL
 ,NeedsReview BIT NOT NULL CONSTRAINT DF_Reports_NeedsReview DEFAULT (0)
 ,ReviewedAt DATETIME NULL
 ,IssuedDate DATE NULL
 ,ApprovedBy INT NULL
 ,ApprovedAt DATETIME NULL
 ,CancelledBy INT NULL
 ,CancelledAt DATETIME NULL
 ,CancelReason NVARCHAR(1000) NULL
 ,MemoStatus NVARCHAR(20) NOT NULL CONSTRAINT DF_Reports_MemoStatus DEFAULT (N'None')
 ,MemoPdfPath NVARCHAR(500) NULL
 ,MemoDocxPath NVARCHAR(500) NULL
 ,MemoError NVARCHAR(1000) NULL
 ,CreatedBy INT NOT NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_Reports_CreatedAt DEFAULT (GETDATE())
 ,UpdatedBy INT NULL
 ,UpdatedAt DATETIME NULL
 ,RowVersion TIMESTAMP
 ,CONSTRAINT PK_Reports PRIMARY KEY CLUSTERED (ReportId)
 ,CONSTRAINT UQ_Reports_ReferenceCode UNIQUE (ReferenceCode)
 ,CONSTRAINT CK_Reports_MemoStatus CHECK ([MemoStatus] = N'Failed' OR [MemoStatus] = N'Generated' OR [MemoStatus] = N'None')
 ,CONSTRAINT CK_Reports_Status CHECK ([Status] = N'Cancelled' OR [Status] = N'Signed' OR [Status] = N'Issued' OR [Status] = N'Approved' OR [Status] = N'Draft Ready')
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO

CREATE INDEX IX_Reports_Employee_Status
ON [cas.coretrack].evr.Reports (EmployeeId, Status)
ON [PRIMARY]
GO

CREATE INDEX IX_Reports_Enrolment_Status
ON [cas.coretrack].evr.Reports (EnrolmentId, Status)
ON [PRIMARY]
GO

CREATE UNIQUE INDEX UX_Reports_LevelEventId
ON [cas.coretrack].evr.Reports (LevelEventId)
WHERE ([LevelEventId] IS NOT NULL)
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].evr.Reports
ADD CONSTRAINT FK_Reports_Enrolments FOREIGN KEY (EnrolmentId) REFERENCES evr.Enrolments (EnrolmentId)
GO

ALTER TABLE [cas.coretrack].evr.Reports
ADD CONSTRAINT FK_Reports_LevelEvents FOREIGN KEY (LevelEventId) REFERENCES evr.LevelEvents (LevelEventId)
GO

-- ReportSignatures

CREATE TABLE [cas.coretrack].evr.ReportSignatures (
  ReportSignatureId INT IDENTITY
 ,ReportId INT NOT NULL
 ,SigningRequestId INT NULL
 ,Role NVARCHAR(20) NOT NULL
 ,SignedBy INT NULL
 ,SignerName NVARCHAR(200) NOT NULL
 ,Signature NVARCHAR(MAX) NOT NULL
 ,SignedAt DATETIME NOT NULL CONSTRAINT DF_ReportSignatures_SignedAt DEFAULT (GETDATE())
 ,Comment NVARCHAR(2000) NULL
 ,CONSTRAINT PK_ReportSignatures PRIMARY KEY CLUSTERED (ReportSignatureId)
 ,CONSTRAINT UQ_ReportSignatures_Report_Role UNIQUE (ReportId, Role)
 ,CONSTRAINT CK_ReportSignatures_Role CHECK ([Role] = N'Trainee' OR [Role] = N'Head' OR [Role] = N'Approver')
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO

CREATE INDEX IX_ReportSignatures_SigningRequestId
ON [cas.coretrack].evr.ReportSignatures (SigningRequestId)
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].evr.ReportSignatures
ADD CONSTRAINT FK_ReportSignatures_Reports FOREIGN KEY (ReportId) REFERENCES evr.Reports (ReportId) ON DELETE CASCADE
GO

ALTER TABLE [cas.coretrack].evr.ReportSignatures
ADD CONSTRAINT FK_ReportSignatures_SigningRequests FOREIGN KEY (SigningRequestId) REFERENCES evr.SigningRequests (SigningRequestId)
GO

-- RuleLevels
CREATE TABLE [cas.coretrack].evr.RuleLevels (
  RuleLevelId INT IDENTITY
 ,RuleSetId INT NOT NULL
 ,Level INT NOT NULL
 ,MinAbsences INT NULL
 ,MinLateCount INT NULL
 ,MinLateMinutesExclusive INT NULL
 ,ScorePercent DECIMAL(5, 2) NULL
 ,SanctionName NVARCHAR(200) NOT NULL
 ,CertificationEffectText NVARCHAR(1000) NULL
 ,CONSTRAINT PK_RuleLevels PRIMARY KEY CLUSTERED (RuleLevelId)
 ,CONSTRAINT UQ_RuleLevels_RuleSet_Level UNIQUE (RuleSetId, Level)
 ,CONSTRAINT CK_RuleLevels_Level CHECK ([Level] >= (1))
 ,CONSTRAINT CK_RuleLevels_ScorePercent CHECK ([ScorePercent] IS NULL OR [ScorePercent] >= (0) AND [ScorePercent] <= (100))
) ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].evr.RuleLevels
ADD CONSTRAINT FK_RuleLevels_RuleSets FOREIGN KEY (RuleSetId) REFERENCES evr.RuleSets (RuleSetId)
GO

-- RuleSets
CREATE TABLE [cas.coretrack].evr.RuleSets (
  RuleSetId INT IDENTITY
 ,Version INT NOT NULL
 ,EffectiveDate DATE NOT NULL
 ,GraceMinutes INT NOT NULL
 ,SettlementDays INT NOT NULL
 ,ScoreWeightPercent DECIMAL(5, 2) NOT NULL
 ,DraftOnSameLevelOccurrence BIT NOT NULL CONSTRAINT DF_RuleSets_DraftOnSameLevelOccurrence DEFAULT (0)
 ,IsActive BIT NOT NULL CONSTRAINT DF_RuleSets_IsActive DEFAULT (1)
 ,CreatedBy INT NOT NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_RuleSets_CreatedAt DEFAULT (GETDATE())
 ,CONSTRAINT PK_RuleSets PRIMARY KEY CLUSTERED (RuleSetId)
 ,CONSTRAINT UQ_RuleSets_Version UNIQUE (Version)
 ,CONSTRAINT CK_RuleSets_GraceMinutes CHECK ([GraceMinutes] >= (0))
 ,CONSTRAINT CK_RuleSets_ScoreWeightPercent CHECK ([ScoreWeightPercent] >= (0) AND [ScoreWeightPercent] <= (100))
 ,CONSTRAINT CK_RuleSets_SettlementDays CHECK ([SettlementDays] >= (0))
) ON [PRIMARY]
GO

-- SigningRequests
CREATE TABLE [cas.coretrack].evr.SigningRequests (
  SigningRequestId INT IDENTITY
 ,ReportId INT NOT NULL
 ,HeadEmployeeId INT NOT NULL
 ,HeadName NVARCHAR(200) NOT NULL
 ,HeadEmail NVARCHAR(200) NOT NULL
 ,CcEmails NVARCHAR(1000) NULL
 ,Status NVARCHAR(20) NOT NULL
 ,SentBy INT NOT NULL
 ,SentAt DATETIME NOT NULL CONSTRAINT DF_SigningRequests_SentAt DEFAULT (GETDATE())
 ,LastSentAt DATETIME NOT NULL CONSTRAINT DF_SigningRequests_LastSentAt DEFAULT (GETDATE())
 ,CompletedAt DATETIME NULL
 ,VoidedBy INT NULL
 ,VoidedAt DATETIME NULL
 ,VoidReason NVARCHAR(500) NULL
 ,RowVersion TIMESTAMP
 ,CONSTRAINT PK_SigningRequests PRIMARY KEY CLUSTERED (SigningRequestId)
 ,CONSTRAINT CK_SigningRequests_Status CHECK ([Status] = N'Voided' OR [Status] = N'Completed' OR [Status] = N'Active')
) ON [PRIMARY]
GO

CREATE INDEX IX_SigningRequests_Head_Status
ON [cas.coretrack].evr.SigningRequests (HeadEmployeeId, Status)
ON [PRIMARY]
GO

CREATE UNIQUE INDEX UX_SigningRequests_Report_Active
ON [cas.coretrack].evr.SigningRequests (ReportId)
WHERE ([Status] = N'Active')
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].evr.SigningRequests
ADD CONSTRAINT FK_SigningRequests_Reports FOREIGN KEY (ReportId) REFERENCES evr.Reports (ReportId) ON DELETE CASCADE
GO

-- TraineeRemarks
CREATE TABLE [cas.coretrack].evr.TraineeRemarks (
  TraineeRemarkId INT IDENTITY
 ,EnrolmentId INT NOT NULL
 ,Remark NVARCHAR(2000) NOT NULL
 ,CreatedBy INT NOT NULL
 ,CreatedByName NVARCHAR(200) NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_TraineeRemarks_CreatedAt DEFAULT (GETDATE())
 ,CONSTRAINT PK_TraineeRemarks PRIMARY KEY CLUSTERED (TraineeRemarkId)
) ON [PRIMARY]
GO

CREATE INDEX IX_TraineeRemarks_EnrolmentId
ON [cas.coretrack].evr.TraineeRemarks (EnrolmentId, CreatedAt DESC)
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].evr.TraineeRemarks
ADD CONSTRAINT FK_TraineeRemarks_Enrolments FOREIGN KEY (EnrolmentId) REFERENCES evr.Enrolments (EnrolmentId)
GO

-- TraineeStatuses
CREATE TABLE [cas.coretrack].evr.TraineeStatuses (
  EnrolmentId INT NOT NULL
 ,AbsenceCount INT NOT NULL
 ,LateCount INT NOT NULL
 ,LateMinutesTotal INT NOT NULL
 ,CurrentLevel INT NOT NULL
 ,HighestLevelReached INT NOT NULL
 ,ScorePercent DECIMAL(5, 2) NULL
 ,ScorePoints DECIMAL(5, 2) NULL
 ,EvaluatedThroughDate DATE NULL
 ,LastRunId INT NULL
 ,LastEvaluatedAt DATETIME NULL
 ,CONSTRAINT PK_TraineeStatuses PRIMARY KEY CLUSTERED (EnrolmentId)
 ,CONSTRAINT CK_TraineeStatuses_Counters CHECK ([AbsenceCount] >= (0) AND [LateCount] >= (0) AND [LateMinutesTotal] >= (0))
) ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].evr.TraineeStatuses
ADD CONSTRAINT FK_TraineeStatuses_DetectionRuns FOREIGN KEY (LastRunId) REFERENCES evr.DetectionRuns (DetectionRunId)
GO

ALTER TABLE [cas.coretrack].evr.TraineeStatuses
ADD CONSTRAINT FK_TraineeStatuses_Enrolments FOREIGN KEY (EnrolmentId) REFERENCES evr.Enrolments (EnrolmentId)
GO