-- sfr3.PerformanceMetrics
CREATE TABLE [cas.coretrack].sfr3.PerformanceMetrics (
  MetricId INT IDENTITY
 ,EmployeeId INT NULL
 ,Name NVARCHAR(500) NULL
 ,Team NVARCHAR(500) NULL
 ,SubTeam NVARCHAR(500) NULL
 ,StartOfPeriod DATE NULL
 ,Cadence NVARCHAR(500) NULL
 ,PerformanceScore DECIMAL(6, 3) NULL
 ,Notes NVARCHAR(MAX) NULL
 ,CreatedBy INT NULL
 ,CreatedDate DATETIME NULL
 ,CONSTRAINT PK_PerformanceMetrics_MetricId PRIMARY KEY CLUSTERED (MetricId)
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO

-- sfr3.ScorecardAggregate
CREATE TABLE [cas.coretrack].sfr3.ScorecardAggregate (
  AggregateId INT IDENTITY
 ,EmployeeId INT NULL
 ,Name NVARCHAR(500) NULL
 ,Team NVARCHAR(500) NULL
 ,SubTeam NVARCHAR(500) NULL
 ,Month DATE NULL
 ,ScorecardCadence NVARCHAR(500) NULL
 ,PerformanceScore DECIMAL(6, 3) NULL
 ,Color NVARCHAR(500) NULL
 ,CreatedBy INT NULL
 ,CreatedDate VARCHAR(50) NULL
 ,CONSTRAINT PK_ScorecardAggregate_AggregateId PRIMARY KEY CLUSTERED (AggregateId)
) ON [PRIMARY]
GO