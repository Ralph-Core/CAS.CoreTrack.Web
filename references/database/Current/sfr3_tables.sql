-- ImportBatches
CREATE TABLE [cas.coretrack].sfr3.ImportBatches (
  ImportBatchId INT IDENTITY
 ,ImportType NVARCHAR(50) NOT NULL
 ,FileName NVARCHAR(500) NOT NULL
 ,RowsRead INT NOT NULL CONSTRAINT DF_ImportBatches_RowsRead DEFAULT (0)
 ,RowsImported INT NOT NULL CONSTRAINT DF_ImportBatches_RowsImported DEFAULT (0)
 ,RowsUpdated INT NOT NULL CONSTRAINT DF_ImportBatches_RowsUpdated DEFAULT (0)
 ,RowsUnmatched INT NOT NULL CONSTRAINT DF_ImportBatches_RowsUnmatched DEFAULT (0)
 ,RowsRejected INT NOT NULL CONSTRAINT DF_ImportBatches_RowsRejected DEFAULT (0)
 ,ErrorsJson NVARCHAR(MAX) NULL
 ,ImportedBy INT NOT NULL
 ,ImportedAt DATETIME NOT NULL CONSTRAINT DF_ImportBatches_ImportedAt DEFAULT (GETDATE())
 ,CONSTRAINT PK_ImportBatches PRIMARY KEY CLUSTERED (ImportBatchId)
 ,CONSTRAINT CK_ImportBatches_Counts CHECK ([RowsRead] >= (0) AND [RowsImported] >= (0) AND [RowsUpdated] >= (0) AND [RowsUnmatched] >= (0) AND [RowsRejected] >= (0))
 ,CONSTRAINT CK_ImportBatches_ImportType CHECK ([ImportType] = N'SCORECARD_AGGREGATES' OR [ImportType] = N'PERFORMANCE_METRICS')
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO

CREATE INDEX IX_ImportBatches_Type_ImportedAt
ON [cas.coretrack].sfr3.ImportBatches (ImportType, ImportedAt DESC)
ON [PRIMARY]
GO

-- PerformanceMetrics
CREATE TABLE [cas.coretrack].sfr3.PerformanceMetrics (
  MetricId INT IDENTITY
 ,EmployeeId INT NULL
 ,SystemName NVARCHAR(300) NOT NULL
 ,Team NVARCHAR(500) NOT NULL
 ,SubTeam NVARCHAR(500) NULL
 ,StartOfPeriod DATE NOT NULL
 ,Cadence NVARCHAR(100) NOT NULL
 ,PerformanceScore DECIMAL(6, 3) NULL
 ,Notes NVARCHAR(MAX) NULL
 ,CreatedBy INT NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_PerformanceMetrics_CreatedAt DEFAULT (GETDATE())
 ,ImportBatchId INT NULL
 ,UpdatedBy INT NULL
 ,UpdatedAt DATETIME NULL
 ,IsCurrent BIT NOT NULL CONSTRAINT DF_PerformanceMetrics_IsCurrent DEFAULT (1)
 ,CONSTRAINT PK_PerformanceMetrics PRIMARY KEY CLUSTERED (MetricId)
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO

-- One CURRENT copy per person + period + cadence; older uploads stay with IsCurrent = 0
-- (Manual/sfr3_align_2_IsCurrent.sql, applied on the dev server 2026-11-24).
CREATE UNIQUE INDEX UX_PerformanceMetrics_Current_SystemName_Period_Cadence
ON [cas.coretrack].sfr3.PerformanceMetrics (SystemName, StartOfPeriod, Cadence)
WHERE ([IsCurrent] = (1))
ON [PRIMARY]
GO

CREATE INDEX IX_PerformanceMetrics_EmployeeId_Period
ON [cas.coretrack].sfr3.PerformanceMetrics (EmployeeId, StartOfPeriod)
ON [PRIMARY]
GO

CREATE INDEX IX_PerformanceMetrics_ImportBatchId
ON [cas.coretrack].sfr3.PerformanceMetrics (ImportBatchId)
ON [PRIMARY]
GO

CREATE INDEX IX_PerformanceMetrics_Period_Cadence
ON [cas.coretrack].sfr3.PerformanceMetrics (StartOfPeriod, Cadence)
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].sfr3.PerformanceMetrics
ADD CONSTRAINT FK_PerformanceMetrics_ImportBatches FOREIGN KEY (ImportBatchId) REFERENCES sfr3.ImportBatches (ImportBatchId)
GO

-- ScorecardAggregates
CREATE TABLE [cas.coretrack].sfr3.ScorecardAggregates (
  AggregateId INT IDENTITY
 ,EmployeeId INT NULL
 ,SystemName NVARCHAR(300) NOT NULL
 ,Team NVARCHAR(500) NOT NULL
 ,SubTeam NVARCHAR(500) NULL
 ,Month DATE NOT NULL
 ,ScorecardCadence NVARCHAR(100) NOT NULL
 ,PerformanceScore DECIMAL(6, 3) NULL
 ,Color NVARCHAR(50) NULL
 ,CreatedBy INT NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_ScorecardAggregates_CreatedAt DEFAULT (GETDATE())
 ,ImportBatchId INT NULL
 ,UpdatedBy INT NULL
 ,UpdatedAt DATETIME NULL
 ,IsCurrent BIT NOT NULL CONSTRAINT DF_ScorecardAggregates_IsCurrent DEFAULT (1)
 ,CONSTRAINT PK_ScorecardAggregates PRIMARY KEY CLUSTERED (AggregateId)
) ON [PRIMARY]
GO

-- One CURRENT copy per person + month + cadence (Manual/sfr3_align_2_IsCurrent.sql, 2026-11-24).
CREATE UNIQUE INDEX UX_ScorecardAggregates_Current_SystemName_Month_Cadence
ON [cas.coretrack].sfr3.ScorecardAggregates (SystemName, Month, ScorecardCadence)
WHERE ([IsCurrent] = (1))
ON [PRIMARY]
GO

CREATE INDEX IX_ScorecardAggregates_EmployeeId_Month
ON [cas.coretrack].sfr3.ScorecardAggregates (EmployeeId, Month)
ON [PRIMARY]
GO

CREATE INDEX IX_ScorecardAggregates_ImportBatchId
ON [cas.coretrack].sfr3.ScorecardAggregates (ImportBatchId)
ON [PRIMARY]
GO

CREATE INDEX IX_ScorecardAggregates_Month_Cadence
ON [cas.coretrack].sfr3.ScorecardAggregates (Month, ScorecardCadence)
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].sfr3.ScorecardAggregates
ADD CONSTRAINT FK_ScorecardAggregates_ImportBatches FOREIGN KEY (ImportBatchId) REFERENCES sfr3.ImportBatches (ImportBatchId)
GO