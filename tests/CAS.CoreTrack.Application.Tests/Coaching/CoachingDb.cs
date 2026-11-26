using CAS.CoreTrack.Application.Common.Files;
using CAS.CoreTrack.Application.Tests.Scorecard;
using CAS.CoreTrack.Infrastructure.Files;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NSubstitute;

namespace CAS.CoreTrack.Application.Tests.Coaching;

/// <summary>
/// <see cref="ScorecardDb"/> (the same org chart, HRIS views, real scope, lifecycle and fakes) plus the cch tables,
/// so the coaching services run on the real CurrentApplicationDbContext model over SQLite, and the REAL
/// <see cref="LocalFileStore"/> / <see cref="LocalFileReader"/> over a temporary <c>Files:Root</c>.
/// <para>Seed (Coaching_Schema.sql section 6): four categories FTC 1, OPC 2, HRV 3, PIP 4 and their 19 items, "Others"
/// last in each (RequiresExplanation = 1), every item mapped to its category in CategoryItemMap (seed 6.3); no
/// department limits. Templates: 1 active, 2 retired, 3 active.</para>
/// </summary>
public sealed class CoachingDb : IDisposable
{
	public const int Ftc = 1, Opc = 2, Hrv = 3, Pip = 4;

	// Items by category, in display order; the last of each is "Others".
	public const int FtcQualityAssurance = 1, FtcPeerCoaching = 2, FtcSideBySide = 3, FtcClientRequest = 4, FtcOthers = 5;
	public const int OpcMonthlyScorecard = 6, OpcMishandledCases = 7, OpcAuditError = 8, OpcClientEscalations = 9, OpcOthers = 10;
	public const int HrvOpsHouseRules = 11, HrvProgramSpecific = 12, HrvTrainingCoc = 13, HrvCoreCoc = 14, HrvOthers = 15;
	public const int PipQualityAssurance = 16, PipMonthlyScorecard = 17, PipOverallPerformance = 18, PipOthers = 19;

	public const int ActiveTemplate = 1, RetiredTemplate = 2, SecondTemplate = 3;

	public CoachingDb()
	{
		Directory.CreateDirectory(FilesRoot);
		Db = new ScorecardDb(services =>
		{
			var configuration = new ConfigurationBuilder()
				.AddInMemoryCollection(new Dictionary<string, string?> { ["Files:Root"] = FilesRoot }).Build();
			var environment = Substitute.For<IHostEnvironment>();
			environment.ContentRootPath.Returns(ContentRoot);
			services.AddScoped<IFileStore>(_ => new LocalFileStore(configuration, environment, new DenyAllFileTypePolicySource()));
			services.AddScoped<IFileReader>(_ => new LocalFileReader(configuration, environment));
		});

		Db.Exec("""
			-- EF's SQLite provider drops schemas, so a table name must be unique across the attached databases:
			-- the scorecard tables that share a name with cch's go (Signatures), with the ones that reference them.
			DROP TABLE scr.ScoreRecords;
			DROP TABLE scr.AttendanceRecords;
			DROP TABLE scr.Signatures;
			DROP TABLE scr.Scorecards;
			ATTACH DATABASE ':memory:' AS cch;
			CREATE TABLE cch.Categories (CoachingCategoryId INTEGER PRIMARY KEY, CategoryCode TEXT NOT NULL UNIQUE,
				CategoryName TEXT NOT NULL, Description TEXT, DisplayOrder INTEGER, IsActive INTEGER NOT NULL DEFAULT 1,
				CreatedBy INTEGER, CreatedAt TEXT NOT NULL DEFAULT '2026-01-01 00:00:00', UpdatedBy INTEGER, UpdatedAt TEXT);
			CREATE TABLE cch.Items (CoachingItemId INTEGER PRIMARY KEY, CoachingCategoryId INTEGER REFERENCES Categories (CoachingCategoryId),
				ItemCode TEXT NOT NULL UNIQUE, ItemName TEXT NOT NULL, Description TEXT, RequiresExplanation INTEGER NOT NULL DEFAULT 0,
				DisplayOrder INTEGER, IsActive INTEGER NOT NULL DEFAULT 1,
				CreatedBy INTEGER, CreatedAt TEXT NOT NULL DEFAULT '2026-01-01 00:00:00', UpdatedBy INTEGER, UpdatedAt TEXT);
			CREATE TABLE cch.CategoryItemMap (MapId INTEGER PRIMARY KEY AUTOINCREMENT,
				CoachingCategoryId INTEGER NOT NULL REFERENCES Categories (CoachingCategoryId),
				CoachingItemId INTEGER NOT NULL REFERENCES Items (CoachingItemId), DisplayOrder INTEGER,
				UNIQUE (CoachingCategoryId, CoachingItemId));
			CREATE TABLE cch.DepartmentItemMap (MapId INTEGER PRIMARY KEY AUTOINCREMENT, DepartmentId INTEGER NOT NULL,
				CoachingItemId INTEGER NOT NULL REFERENCES Items (CoachingItemId), UNIQUE (DepartmentId, CoachingItemId));
			CREATE TABLE cch.Sessions (CoachingId INTEGER PRIMARY KEY AUTOINCREMENT, EmployeeId INTEGER NOT NULL,
				DepartmentId INTEGER, DepartmentName TEXT, PerfConcerns TEXT, StartDoing TEXT, StopDoing TEXT, ContinueDoing TEXT,
				SupervisorNotes TEXT, EmployeeResponse TEXT, EmployeeCommitment TEXT,
				DistributionEmployee INTEGER NOT NULL DEFAULT 0, DistributionSupervisor INTEGER NOT NULL DEFAULT 0,
				DistributionDepartment INTEGER NOT NULL DEFAULT 0, AttachmentFileName TEXT,
				Status TEXT NOT NULL DEFAULT 'Pending' CHECK (Status IN ('Pending', 'Completed')),
				IsDeleted INTEGER NOT NULL DEFAULT 0, CreatedBy INTEGER NOT NULL, CreatedAt TEXT NOT NULL,
				UpdatedBy INTEGER, UpdatedAt TEXT);
			CREATE TABLE cch.ItemRecords (CoachingItemRecordId INTEGER PRIMARY KEY AUTOINCREMENT,
				CoachingId INTEGER NOT NULL REFERENCES Sessions (CoachingId),
				CoachingCategoryId INTEGER NOT NULL REFERENCES Categories (CoachingCategoryId),
				CoachingItemId INTEGER NOT NULL REFERENCES Items (CoachingItemId), Specifics TEXT,
				CreatedBy INTEGER, CreatedAt TEXT NOT NULL,
				UNIQUE (CoachingId, CoachingCategoryId, CoachingItemId));
			CREATE TABLE cch.Signatures (CoachingSignatureId INTEGER PRIMARY KEY AUTOINCREMENT,
				CoachingId INTEGER NOT NULL REFERENCES Sessions (CoachingId), Role TEXT NOT NULL,
				SignedByEmployeeId INTEGER NOT NULL, Signature TEXT NOT NULL, SignedAt TEXT NOT NULL,
				UNIQUE (CoachingId, Role));
			CREATE TABLE cch.Templates (TemplateId INTEGER PRIMARY KEY, FileName TEXT NOT NULL,
				IsActive INTEGER NOT NULL DEFAULT 1, CreatedBy INTEGER, CreatedAt TEXT NOT NULL DEFAULT '2026-01-01 00:00:00');
			CREATE TABLE cch.Attachments (CoachingAttachmentId INTEGER PRIMARY KEY AUTOINCREMENT,
				CoachingId INTEGER NOT NULL REFERENCES Sessions (CoachingId), FileName TEXT NOT NULL,
				StoredFileName TEXT NOT NULL UNIQUE, ContentType TEXT NOT NULL, SizeBytes INTEGER NOT NULL CHECK (SizeBytes >= 0),
				Checksum TEXT, IsDeleted INTEGER NOT NULL DEFAULT 0, CreatedBy INTEGER NOT NULL, CreatedAt TEXT NOT NULL,
				UpdatedBy INTEGER, UpdatedAt TEXT);

			INSERT INTO cch.Categories (CoachingCategoryId, CategoryCode, CategoryName, DisplayOrder) VALUES
				(1, 'FTC', 'Follow Through Coaching', 1),
				(2, 'OPC', 'Ops Performance Coaching', 2),
				(3, 'HRV', 'Ops House Rules Violation Coaching', 3),
				(4, 'PIP', 'Ops PIP Coaching', 4);
			INSERT INTO cch.Items (CoachingItemId, CoachingCategoryId, ItemCode, ItemName, RequiresExplanation, DisplayOrder) VALUES
				(1, 1, 'FTC_QUALITY_ASSURANCE', 'Quality Assurance', 0, 1),
				(2, 1, 'FTC_PEER_COACHING', 'Peer Coaching', 0, 2),
				(3, 1, 'FTC_SIDE_BY_SIDE_COACHING', 'Side-by-Side Coaching', 0, 3),
				(4, 1, 'FTC_CLIENT_REQUEST_COACHING', 'Client Request Coaching', 0, 4),
				(5, 1, 'FTC_OTHERS', 'Others', 1, 99),
				(6, 2, 'OPC_MONTHLY_SCORECARD', 'Monthly Scorecard', 0, 1),
				(7, 2, 'OPC_MISHANDLED_CASES', 'Mishandled Cases', 0, 2),
				(8, 2, 'OPC_AUDIT_ERROR', 'Audit Error', 0, 3),
				(9, 2, 'OPC_CLIENT_ESCALATIONS', 'Client Escalations/Concerns', 0, 4),
				(10, 2, 'OPC_OTHERS', 'Others', 1, 99),
				(11, 3, 'HRV_OPS_HOUSE_RULES', 'OPS House Rules', 0, 1),
				(12, 3, 'HRV_PROGRAM_SPECIFIC_RULES', 'Program Specific House Rules', 0, 2),
				(13, 3, 'HRV_TRAINING_COC', 'Training COC', 0, 3),
				(14, 3, 'HRV_CORE_COC_ATTENDANCE', 'CORE COC on Attendance', 0, 4),
				(15, 3, 'HRV_OTHERS', 'Others', 1, 99),
				(16, 4, 'PIP_QUALITY_ASSURANCE', 'Quality Assurance', 0, 1),
				(17, 4, 'PIP_MONTHLY_SCORECARD', 'Monthly Scorecard', 0, 2),
				(18, 4, 'PIP_OVERALL_PERFORMANCE', 'Overall Performance', 0, 3),
				(19, 4, 'PIP_OTHERS', 'Others', 1, 99);
			INSERT INTO cch.CategoryItemMap (CoachingCategoryId, CoachingItemId, DisplayOrder)
				SELECT CoachingCategoryId, CoachingItemId, DisplayOrder FROM cch.Items;
			INSERT INTO cch.Templates (TemplateId, FileName, IsActive) VALUES
				(1, 'OPS F002 2025 OPS Follow Through Coaching Template.docx', 1),
				(2, 'Retired Template.docx', 0),
				(3, 'Second Template.docx', 1);
			""");
	}

	public ScorecardDb Db { get; }

	public string FilesRoot { get; } = Path.Combine(Path.GetTempPath(), "ct-cch-files-" + Guid.NewGuid().ToString("N"));

	private string ContentRoot { get; } = Path.Combine(Path.GetTempPath(), "ct-cch-content-" + Guid.NewGuid().ToString("N"));

	/// <summary>The files written under the coaching purpose folder (the store's real disk).</summary>
	public string[] StoredFiles()
	{
		var folder = Path.Combine(FilesRoot, FilePurposes.Folder(FilePurpose.CoachingAttachment));
		return Directory.Exists(folder) ? Directory.GetFiles(folder) : [];
	}

	/// <summary>A log's acknowledge version as its detail carries it (UpdatedAt ?? CreatedAt), read past the scope.</summary>
	public DateTime Version(int id) =>
		DateTime.Parse(Db.Text($"SELECT COALESCE(UpdatedAt, CreatedAt) FROM cch.Sessions WHERE CoachingId = {id}")!);

	public void Dispose()
	{
		Db.Dispose();
		foreach (var dir in new[] { FilesRoot, ContentRoot })
			if (Directory.Exists(dir)) Directory.Delete(dir, true);
	}
}
