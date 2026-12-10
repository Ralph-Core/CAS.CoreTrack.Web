-- ActivityLog
CREATE TABLE [cas.coretrack].fmg.ActivityLog (
  ActivityId BIGINT IDENTITY
 ,FileId INT NULL
 ,FolderId INT NULL
 ,Action NVARCHAR(30) NOT NULL
 ,OldValue NVARCHAR(1000) NULL
 ,NewValue NVARCHAR(1000) NULL
 ,PerformedBy INT NOT NULL
 ,PerformedAt DATETIME NOT NULL CONSTRAINT DF_ActivityLog_PerformedAt DEFAULT (GETDATE())
 ,CONSTRAINT PK_ActivityLog PRIMARY KEY CLUSTERED (ActivityId)
 ,CONSTRAINT CK_ActivityLog_Action CHECK ([Action] = N'PERMISSION_CHANGE' OR [Action] = N'DOWNLOAD' OR [Action] = N'VIEW' OR [Action] = N'PURGE' OR [Action] = N'RESTORE' OR [Action] = N'DELETE' OR [Action] = N'EDIT' OR [Action] = N'MOVE' OR [Action] = N'RENAME' OR [Action] = N'UPLOAD' OR [Action] = N'CREATE')
 ,CONSTRAINT CK_ActivityLog_OneTarget CHECK ([FileId] IS NOT NULL AND [FolderId] IS NULL OR [FileId] IS NULL AND [FolderId] IS NOT NULL)
) ON [PRIMARY]
GO

CREATE INDEX IX_ActivityLog_FileId
ON [cas.coretrack].fmg.ActivityLog (FileId, PerformedAt)
WHERE ([FileId] IS NOT NULL)
ON [PRIMARY]
GO

CREATE INDEX IX_ActivityLog_FolderId
ON [cas.coretrack].fmg.ActivityLog (FolderId, PerformedAt)
WHERE ([FolderId] IS NOT NULL)
ON [PRIMARY]
GO

CREATE INDEX IX_ActivityLog_PerformedBy
ON [cas.coretrack].fmg.ActivityLog (PerformedBy, PerformedAt)
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].fmg.ActivityLog
ADD CONSTRAINT FK_ActivityLog_Files FOREIGN KEY (FileId) REFERENCES fmg.Files (FileId)
GO

ALTER TABLE [cas.coretrack].fmg.ActivityLog
ADD CONSTRAINT FK_ActivityLog_Folders FOREIGN KEY (FolderId) REFERENCES fmg.Folders (FolderId)
GO

-- AllowedFileTypes
CREATE TABLE [cas.coretrack].fmg.AllowedFileTypes (
  FileTypeId INT IDENTITY
 ,Extension NVARCHAR(20) NOT NULL
 ,ContentType NVARCHAR(200) NOT NULL
 ,Category NVARCHAR(50) NOT NULL
 ,AllowInlineView BIT NOT NULL CONSTRAINT DF_AllowedFileTypes_AllowInlineView DEFAULT (0)
 ,MaxSizeMb INT NULL
 ,IsActive BIT NOT NULL CONSTRAINT DF_AllowedFileTypes_IsActive DEFAULT (1)
 ,CreatedBy INT NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_AllowedFileTypes_CreatedAt DEFAULT (GETDATE())
 ,UpdatedBy INT NULL
 ,UpdatedAt DATETIME NULL
 ,CONSTRAINT PK_AllowedFileTypes PRIMARY KEY CLUSTERED (FileTypeId)
 ,CONSTRAINT UQ_AllowedFileTypes_Extension UNIQUE (Extension)
 ,CONSTRAINT CK_AllowedFileTypes_Extension CHECK ([Extension] LIKE N'.%')
 ,CONSTRAINT CK_AllowedFileTypes_MaxSizeMb CHECK ([MaxSizeMb] IS NULL OR [MaxSizeMb] > (0))
) ON [PRIMARY]
GO

-- Files
CREATE TABLE [cas.coretrack].fmg.Files (
  FileId INT IDENTITY
 ,FolderId INT NULL
 ,FileName NVARCHAR(255) NOT NULL
 ,Description NVARCHAR(MAX) NULL
 ,FileTypeId INT NULL
 ,Extension NVARCHAR(20) NOT NULL
 ,ContentType NVARCHAR(200) NOT NULL
 ,SizeBytes BIGINT NOT NULL
 ,Checksum CHAR(64) NULL
 ,StoragePath NVARCHAR(500) NOT NULL
 ,StoredFileName NVARCHAR(100) NOT NULL
 ,UploadedBy INT NOT NULL
 ,UploadedAt DATETIME NOT NULL CONSTRAINT DF_Files_UploadedAt DEFAULT (GETDATE())
 ,IsDeleted BIT NOT NULL CONSTRAINT DF_Files_IsDeleted DEFAULT (0)
 ,DeletedBy INT NULL
 ,DeletedAt DATETIME NULL
 ,UpdatedBy INT NULL
 ,UpdatedAt DATETIME NULL
 ,CONSTRAINT PK_Files PRIMARY KEY CLUSTERED (FileId)
 ,CONSTRAINT UQ_Files_StoredFileName UNIQUE (StoredFileName)
 ,CONSTRAINT CK_Files_SizeBytes CHECK ([SizeBytes] >= (0))
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO

CREATE INDEX IX_Files_Checksum
ON [cas.coretrack].fmg.Files (Checksum)
WHERE ([Checksum] IS NOT NULL)
ON [PRIMARY]
GO

CREATE INDEX IX_Files_UploadedBy
ON [cas.coretrack].fmg.Files (UploadedBy)
ON [PRIMARY]
GO

CREATE UNIQUE INDEX UX_Files_Folder_Name_Active
ON [cas.coretrack].fmg.Files (FolderId, FileName)
WHERE ([IsDeleted] = (0))
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].fmg.Files
ADD CONSTRAINT FK_Files_AllowedFileTypes FOREIGN KEY (FileTypeId) REFERENCES fmg.AllowedFileTypes (FileTypeId)
GO

ALTER TABLE [cas.coretrack].fmg.Files
ADD CONSTRAINT FK_Files_Folders FOREIGN KEY (FolderId) REFERENCES fmg.Folders (FolderId)
GO

-- FolderPermissions
CREATE TABLE [cas.coretrack].fmg.FolderPermissions (
  PermissionId INT IDENTITY
 ,FolderId INT NOT NULL
 ,DepartmentId INT NOT NULL
 ,TeamId INT NULL
 ,EmployeeId INT NULL
 ,ScopeLevel AS (CASE
    WHEN [EmployeeId] IS NOT NULL THEN N'EMPLOYEE'
    WHEN [TeamId] IS NOT NULL THEN N'TEAM'
    ELSE N'DEPARTMENT'
  END) PERSISTED NOT NULL
 ,CanView BIT NOT NULL CONSTRAINT DF_FolderPermissions_CanView DEFAULT (1)
 ,CanUpload BIT NOT NULL CONSTRAINT DF_FolderPermissions_CanUpload DEFAULT (0)
 ,CanEdit BIT NOT NULL CONSTRAINT DF_FolderPermissions_CanEdit DEFAULT (0)
 ,CanDelete BIT NOT NULL CONSTRAINT DF_FolderPermissions_CanDelete DEFAULT (0)
 ,CreatedBy INT NOT NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_FolderPermissions_CreatedAt DEFAULT (GETDATE())
 ,UpdatedBy INT NULL
 ,UpdatedAt DATETIME NULL
 ,CONSTRAINT PK_FolderPermissions PRIMARY KEY CLUSTERED (PermissionId)
 ,CONSTRAINT UQ_FolderPermissions_Folder_Scope UNIQUE (FolderId, DepartmentId, TeamId, EmployeeId)
) ON [PRIMARY]
GO

CREATE INDEX IX_FolderPermissions_DepartmentId_TeamId
ON [cas.coretrack].fmg.FolderPermissions (DepartmentId, TeamId)
ON [PRIMARY]
GO

CREATE INDEX IX_FolderPermissions_EmployeeId
ON [cas.coretrack].fmg.FolderPermissions (EmployeeId)
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].fmg.FolderPermissions
ADD CONSTRAINT FK_FolderPermissions_Folders FOREIGN KEY (FolderId) REFERENCES fmg.Folders (FolderId)
GO

-- Folders
CREATE TABLE [cas.coretrack].fmg.Folders (
  FolderId INT IDENTITY
 ,ParentFolderId INT NULL
 ,FolderName NVARCHAR(255) NOT NULL
 ,Description NVARCHAR(MAX) NULL
 ,IsDeleted BIT NOT NULL CONSTRAINT DF_Folders_IsDeleted DEFAULT (0)
 ,DeletedBy INT NULL
 ,DeletedAt DATETIME NULL
 ,CreatedBy INT NOT NULL
 ,CreatedAt DATETIME NOT NULL CONSTRAINT DF_Folders_CreatedAt DEFAULT (GETDATE())
 ,UpdatedBy INT NULL
 ,UpdatedAt DATETIME NULL
 ,CONSTRAINT PK_Folders PRIMARY KEY CLUSTERED (FolderId)
 ,CONSTRAINT CK_Folders_NotOwnParent CHECK ([ParentFolderId] IS NULL OR [ParentFolderId] <> [FolderId])
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO

CREATE UNIQUE INDEX UX_Folders_Parent_Name_Active
ON [cas.coretrack].fmg.Folders (ParentFolderId, FolderName)
WHERE ([IsDeleted] = (0))
ON [PRIMARY]
GO

ALTER TABLE [cas.coretrack].fmg.Folders
ADD CONSTRAINT FK_Folders_ParentFolder FOREIGN KEY (ParentFolderId) REFERENCES fmg.Folders (FolderId)
GO