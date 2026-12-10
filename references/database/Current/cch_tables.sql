-- Categories
CREATE TABLE [cas.coretrack].cch.Categories (
  CoachingCategoryId INT IDENTITY
 ,CategoryCode NVARCHAR(300) NOT NULL
 ,CategoryName NVARCHAR(300) NOT NULL
 ,Description NVARCHAR(MAX) NULL
 ,DisplayOrder INT NULL
 ,IsActive BIT NOT NULL CONSTRAINT DF_Categories_IsActive DEFAULT (1)
 ,CreatedBy INT NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_Categories_CreatedAt DEFAULT (GETDATE())
 ,UpdatedBy INT NULL
 ,UpdatedAt DATETIME NULL
 ,CONSTRAINT PK_Categories PRIMARY KEY CLUSTERED (CoachingCategoryId)
 ,CONSTRAINT UQ_Categories_CategoryCode UNIQUE (CategoryCode)
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO

-- CategoryItemMap
CREATE TABLE [cas.coretrack].cch.CategoryItemMap (
  MapId INT IDENTITY
 ,CoachingCategoryId INT NOT NULL
 ,CoachingItemId INT NOT NULL
 ,DisplayOrder INT NULL
 ,CONSTRAINT PK_CategoryItemMap PRIMARY KEY CLUSTERED (MapId)
 ,CONSTRAINT UQ_CategoryItemMap_Category_Item UNIQUE (CoachingCategoryId, CoachingItemId)
) ON [PRIMARY]
GO

CREATE INDEX IX_CategoryItemMap_CoachingItemId
ON [cas.coretrack].cch.CategoryItemMap (CoachingItemId)
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].cch.CategoryItemMap
ADD CONSTRAINT FK_CategoryItemMap_Categories FOREIGN KEY (CoachingCategoryId) REFERENCES cch.Categories (CoachingCategoryId)
GO

ALTER TABLE [cas.coretrack].cch.CategoryItemMap
ADD CONSTRAINT FK_CategoryItemMap_Items FOREIGN KEY (CoachingItemId) REFERENCES cch.Items (CoachingItemId)
GO

-- DepartmentItemMap
CREATE TABLE [cas.coretrack].cch.DepartmentItemMap (
  MapId INT IDENTITY
 ,DepartmentId INT NOT NULL
 ,CoachingItemId INT NOT NULL
 ,CONSTRAINT PK_DepartmentItemMap PRIMARY KEY CLUSTERED (MapId)
 ,CONSTRAINT UQ_DepartmentItemMap_Department_Item UNIQUE (DepartmentId, CoachingItemId)
) ON [PRIMARY]
GO

CREATE INDEX IX_DepartmentItemMap_CoachingItemId
ON [cas.coretrack].cch.DepartmentItemMap (CoachingItemId)
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].cch.DepartmentItemMap
ADD CONSTRAINT FK_DepartmentItemMap_Items FOREIGN KEY (CoachingItemId) REFERENCES cch.Items (CoachingItemId)
GO

-- ItemRecords
CREATE TABLE [cas.coretrack].cch.ItemRecords (
  CoachingItemRecordId INT IDENTITY
 ,CoachingId INT NOT NULL
 ,CoachingCategoryId INT NOT NULL
 ,CoachingItemId INT NOT NULL
 ,Specifics NVARCHAR(MAX) NULL
 ,CreatedBy INT NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_ItemRecords_CreatedAt DEFAULT (GETDATE())
 ,CONSTRAINT PK_ItemRecords PRIMARY KEY CLUSTERED (CoachingItemRecordId)
 ,CONSTRAINT UQ_ItemRecords_Session_Category_Item UNIQUE (CoachingId, CoachingCategoryId, CoachingItemId)
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO

CREATE INDEX IX_ItemRecords_CoachingCategoryId
ON [cas.coretrack].cch.ItemRecords (CoachingCategoryId)
ON [PRIMARY]
GO

CREATE INDEX IX_ItemRecords_CoachingItemId
ON [cas.coretrack].cch.ItemRecords (CoachingItemId)
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].cch.ItemRecords
ADD CONSTRAINT FK_ItemRecords_Categories FOREIGN KEY (CoachingCategoryId) REFERENCES cch.Categories (CoachingCategoryId)
GO

ALTER TABLE [cas.coretrack].cch.ItemRecords
ADD CONSTRAINT FK_ItemRecords_Items FOREIGN KEY (CoachingItemId) REFERENCES cch.Items (CoachingItemId)
GO

ALTER TABLE [cas.coretrack].cch.ItemRecords
ADD CONSTRAINT FK_ItemRecords_Sessions FOREIGN KEY (CoachingId) REFERENCES cch.Sessions (CoachingId)
GO

-- Items
CREATE TABLE [cas.coretrack].cch.Items (
  CoachingItemId INT IDENTITY
 ,CoachingCategoryId INT NULL
 ,ItemCode NVARCHAR(300) NOT NULL
 ,ItemName NVARCHAR(300) NOT NULL
 ,Description NVARCHAR(MAX) NULL
 ,RequiresExplanation BIT NOT NULL CONSTRAINT DF_Items_RequiresExplanation DEFAULT (0)
 ,DisplayOrder INT NULL
 ,IsActive BIT NOT NULL CONSTRAINT DF_Items_IsActive DEFAULT (1)
 ,CreatedBy INT NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_Items_CreatedAt DEFAULT (GETDATE())
 ,UpdatedBy INT NULL
 ,UpdatedAt DATETIME NULL
 ,CONSTRAINT PK_Items PRIMARY KEY CLUSTERED (CoachingItemId)
 ,CONSTRAINT UQ_Items_ItemCode UNIQUE (ItemCode)
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO

CREATE INDEX IX_Items_CoachingCategoryId
ON [cas.coretrack].cch.Items (CoachingCategoryId)
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].cch.Items
ADD CONSTRAINT FK_Items_Categories FOREIGN KEY (CoachingCategoryId) REFERENCES cch.Categories (CoachingCategoryId)
GO

-- Sessions
CREATE TABLE [cas.coretrack].cch.Sessions (
  CoachingId INT IDENTITY
 ,EmployeeId INT NOT NULL
 ,DepartmentId INT NULL
 ,DepartmentName NVARCHAR(300) NULL
 ,PerfConcerns NVARCHAR(MAX) NULL
 ,StartDoing NVARCHAR(MAX) NULL
 ,StopDoing NVARCHAR(MAX) NULL
 ,ContinueDoing NVARCHAR(MAX) NULL
 ,SupervisorNotes NVARCHAR(MAX) NULL
 ,EmployeeResponse NVARCHAR(MAX) NULL
 ,EmployeeCommitment NVARCHAR(MAX) NULL
 ,DistributionEmployee BIT NOT NULL CONSTRAINT DF_Sessions_DistributionEmployee DEFAULT (0)
 ,DistributionSupervisor BIT NOT NULL CONSTRAINT DF_Sessions_DistributionSupervisor DEFAULT (0)
 ,DistributionDepartment BIT NOT NULL CONSTRAINT DF_Sessions_DistributionDepartment DEFAULT (0)
 ,AttachmentFileName NVARCHAR(500) NULL
 ,Status NVARCHAR(50) NOT NULL CONSTRAINT DF_Sessions_Status DEFAULT (N'Pending')
 ,IsDeleted BIT NOT NULL CONSTRAINT DF_Sessions_IsDeleted DEFAULT (0)
 ,CreatedBy INT NOT NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_Sessions_CreatedAt DEFAULT (GETDATE())
 ,UpdatedBy INT NULL
 ,UpdatedAt DATETIME NULL
 ,CONSTRAINT PK_Sessions PRIMARY KEY CLUSTERED (CoachingId)
 ,CONSTRAINT CK_Sessions_Status CHECK ([Status] = N'Completed' OR [Status] = N'Pending')
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO

CREATE INDEX IX_Sessions_CreatedBy
ON [cas.coretrack].cch.Sessions (CreatedBy)
ON [PRIMARY]
GO

CREATE INDEX IX_Sessions_DepartmentId
ON [cas.coretrack].cch.Sessions (DepartmentId)
ON [PRIMARY]
GO

CREATE INDEX IX_Sessions_EmployeeId
ON [cas.coretrack].cch.Sessions (EmployeeId)
ON [PRIMARY]
GO

-- Signatures
CREATE TABLE [cas.coretrack].cch.Signatures (
  CoachingSignatureId INT IDENTITY
 ,CoachingId INT NOT NULL
 ,Role NVARCHAR(100) NOT NULL
 ,SignedByEmployeeId INT NOT NULL
 ,Signature NVARCHAR(MAX) NOT NULL
 ,SignedAt DATETIME NOT NULL CONSTRAINT DF_Signatures_SignedAt DEFAULT (GETDATE())
 ,CONSTRAINT PK_Signatures PRIMARY KEY CLUSTERED (CoachingSignatureId)
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO

CREATE INDEX IX_Signatures_CoachingId
ON [cas.coretrack].cch.Signatures (CoachingId)
ON [PRIMARY]
GO

CREATE UNIQUE INDEX UX_Signatures_CoachingId_Role
ON [cas.coretrack].cch.Signatures (CoachingId, Role)
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].cch.Signatures
ADD CONSTRAINT FK_Signatures_Sessions FOREIGN KEY (CoachingId) REFERENCES cch.Sessions (CoachingId)
GO

-- Attachments
CREATE TABLE [cas.coretrack].cch.Attachments (
  CoachingAttachmentId INT IDENTITY
 ,CoachingId INT NOT NULL
 ,FileName NVARCHAR(255) NOT NULL
 ,StoredFileName NVARCHAR(100) NOT NULL
 ,ContentType NVARCHAR(200) NOT NULL
 ,SizeBytes BIGINT NOT NULL
 ,Checksum CHAR(64) NULL
 ,IsDeleted BIT NOT NULL CONSTRAINT DF_Attachments_IsDeleted DEFAULT (0)
 ,CreatedBy INT NOT NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_Attachments_CreatedAt DEFAULT (GETDATE())
 ,UpdatedBy INT NULL
 ,UpdatedAt DATETIME NULL
 ,CONSTRAINT PK_Attachments PRIMARY KEY CLUSTERED (CoachingAttachmentId)
 ,CONSTRAINT UQ_Attachments_StoredFileName UNIQUE (StoredFileName)
 ,CONSTRAINT CK_Attachments_SizeBytes CHECK (SizeBytes >= 0)
) ON [PRIMARY]
GO

CREATE INDEX IX_Attachments_CoachingId
ON [cas.coretrack].cch.Attachments (CoachingId)
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].cch.Attachments
ADD CONSTRAINT FK_Attachments_Sessions FOREIGN KEY (CoachingId) REFERENCES cch.Sessions (CoachingId)
GO

-- Templates
CREATE TABLE [cas.coretrack].cch.Templates (
  TemplateId INT IDENTITY
 ,FileName NVARCHAR(500) NOT NULL
 ,IsActive BIT NOT NULL CONSTRAINT DF_Templates_IsActive DEFAULT (1)
 ,CreatedBy INT NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_Templates_CreatedAt DEFAULT (GETDATE())
 ,CONSTRAINT PK_Templates PRIMARY KEY CLUSTERED (TemplateId)
) ON [PRIMARY]
GO