using CAS.CoreTrack.Application.Features.Dashboard;
using CAS.CoreTrack.Application.Features.Scorecards;
using CAS.CoreTrack.Application.Features.Shared.SummaryReport;
using Microsoft.Extensions.DependencyInjection;
using static CAS.CoreTrack.Application.Tests.Scorecard.ScorecardDb;

namespace CAS.CoreTrack.Application.Tests.Scorecard;

/// <summary>
/// The scorecard queries that must translate to SQL: the Summary Report builder (Task 3, deferred
/// translation check, addendum ruling 6) and the two Home sources (docs/ADDING-A-MODULE.md, "Sources").
/// SQLite throws on anything it cannot translate; LINQ-to-objects would not.
/// </summary>
public sealed class ScorecardRelationalTests : IDisposable
{
	private const string Png = Records.TestPngs.DataUrl;
	private static readonly DateOnly Start = new(2026, 11, 1);
	private static readonly DateOnly End = new(2026, 11, 30);

	private readonly ScorecardDb _db = new();

	public void Dispose() => _db.Dispose();

	[Fact]
	public async Task BR_SCR_002_summary_report_builder_queries_translate_on_a_relational_provider()
	{
		_db.Staffing(Agent10, "2026-10-31", "ABSENT");          // the day before: out
		_db.Staffing(Agent10, "2026-11-01", "ABSENT");          // start: in
		_db.Staffing(Agent10, "2026-11-15", "PRESENT");         // not a listed tag: out (in SQL)
		_db.Staffing(Agent10, "2026-11-16", "LATE", "00:00:45"); // under the grace: out
		_db.Staffing(Agent10, "2026-11-17", "LATE", "00:01:00"); // exactly 1 minute: in
		_db.Staffing(Agent10, "2026-11-30", "UNDERTIME");       // end: in
		_db.Staffing(Agent10, "2026-12-01", "ABSENT");          // the day after: out
		_db.Staffing(Agent11, "2026-11-10", "ABSENT");          // someone else: out
		_db.Metric(1, Agent10, "2026-11-01", 90m);              // start: in
		_db.Metric(2, Agent10, "2026-11-30", 91m);              // end: out (metrics end exclusive, open question (p))
		_db.Metric(3, Agent10, "2026-11-08", 92m, current: false); // replaced by a re-upload: out
		_db.Aggregate(1, Agent10, "2026-11-01", 80m);           // in
		_db.Aggregate(2, Agent10, "2026-11-30", 81m);           // end: in (aggregates inclusive)
		_db.Aggregate(3, Agent10, "2026-12-01", 82m);           // after: out

		await using var request = _db.Request(TlA);
		var report = await request.ServiceProvider.GetRequiredService<ISummaryReportBuilder>().BuildAsync(Agent10, Sfr3Department, Start, End);

		Assert.Equal(
			[(new DateOnly(2026, 11, 1), "ABSENT"), (new DateOnly(2026, 11, 17), "LATE"), (new DateOnly(2026, 11, 30), "UNDERTIME")],
			report.Attendance.Select(a => (a.ShiftDate, a.AttendanceRemarks)));
		Assert.Equal(TimeSpan.FromMinutes(1), report.Attendance[1].Late);
		Assert.Equal([1], report.Scores.Where(s => s.ScoreSourceId == 1).Select(s => s.SourceRecordId));
		Assert.Equal([1, 2], report.Scores.Where(s => s.ScoreSourceId == 2).Select(s => s.SourceRecordId));
		Assert.Equal(new Sfr3Cards(1, 2), report.Cards);

		// The tag list and the date window are in the SQL, not applied after the fetch.
		var staffingSql = Assert.Single(_db.Executor.Sql, s => s.Contains("StaffingLogsView"));
		Assert.Contains("\"Tag\" IN (", staffingSql);
		Assert.Contains("\"ShiftDate\" >=", staffingSql);
		Assert.Contains("\"ShiftDate\" <", staffingSql);
		Assert.Contains(_db.Executor.Sql, s => s.Contains("PerformanceMetrics") && s.Contains("\"IsCurrent\"") && s.Contains("\"StartOfPeriod\" <"));
		Assert.Contains(_db.Executor.Sql, s => s.Contains("DepartmentScoreSourceMap") && s.Contains("\"ScoreSourceId\" IN ("));
	}

	[Fact]
	public async Task BR_SCR_003_mapped_setting_replaces_the_default_department()
	{
		_db.Exec($"INSERT INTO scr.DepartmentScoreSourceMap (MapId, DepartmentId, ScoreSourceId) VALUES (1, {OtherDepartment}, 1)");

		await using var request = _db.Request(TlA);
		var builder = request.ServiceProvider.GetRequiredService<ISummaryReportBuilder>();

		Assert.Equal(new Sfr3Cards(1, null), await builder.Sfr3CardsAsync(OtherDepartment)); // metrics mapped; aggregates default 19
		Assert.Equal(new Sfr3Cards(null, 2), await builder.Sfr3CardsAsync(Sfr3Department));
		Assert.Equal(Sfr3Cards.None, await builder.Sfr3CardsAsync(null));
	}

	// ---- Home sources ----------------------------------------------------------------------

	private async Task<int> CreateAsync(int creator, int employeeId)
	{
		await using var request = _db.Request(creator);
		var created = await request.ServiceProvider.GetRequiredService<IScorecardService>().CreateAsync(new CreateScorecardRequest
		{
			DepartmentId = Sfr3Department, EmployeeId = employeeId, EvaluationDate = new DateOnly(2026, 12, 3),
			PeriodStartDate = Start, PeriodEndDate = End, SupervisorComments = "Comments", SupervisorSignature = Png
		});
		return created.Data!.Id;
	}

	private async Task AcknowledgeAsync(int employeeId, int id)
	{
		await using var request = _db.Request(employeeId);
		await request.ServiceProvider.GetRequiredService<IScorecardService>()
			.AcknowledgeAsync(id, new AcknowledgeScorecardRequest { AgentComments = "Noted", Signature = Png, Version = _db.ScorecardVersion(id) });
	}

	[Fact]
	public async Task BR_ACC_007_scorecard_awaiting_counts_only_my_pending_unsigned_records()
	{
		await CreateAsync(TlA, Agent10);                            // counts
		var signed = await CreateAsync(TlA, Agent10);               // signed: no
		var deleted = await CreateAsync(TlA, Agent10);              // deleted: no
		await CreateAsync(TlA, Agent11);                            // someone else's: no
		await AcknowledgeAsync(Agent10, signed);
		_db.Exec($"UPDATE scr.Scorecards SET IsDeleted = 1 WHERE ScorecardId = {deleted}");

		await using var request = _db.Request(Agent10);
		var source = request.ServiceProvider.GetServices<IAwaitingSignatureSource>()
			.Single(s => s.ModuleKey == DashboardModuleKeys.Scorecard);

		Assert.Equal(1, await source.CountAsync());
	}

	[Fact]
	public async Task BR_ACC_008_scorecard_recent_is_scoped_and_projects_in_sql()
	{
		var mine = await CreateAsync(TlA, Agent10);
		var acknowledged = await CreateAsync(TlA, Agent11);
		await CreateAsync(TlB, Agent20); // another team: never listed for TlA
		await AcknowledgeAsync(Agent11, acknowledged);

		await using var request = _db.Request(TlA);
		var source = request.ServiceProvider.GetServices<IRecentActivitySource>()
			.Single(s => s.ModuleKey == DashboardModuleKeys.Scorecard);
		var rows = await source.GetRecentAsync(HomeService.RecentLimit);

		Assert.Equal([acknowledged, mine], rows.Select(r => r.RecordId)); // equal At: newest id first
		Assert.Equal(("First11 Last11", "acknowledged", (string?)null), (rows[0].SubjectName, rows[0].Action, rows[0].ActorName));
		Assert.Equal(("First10 Last10", "created", "First2 Last2"), (rows[1].SubjectName, rows[1].Action, rows[1].ActorName));
		Assert.All(rows, r => Assert.Equal(Now, r.At));
		var sql = _db.Executor.Sql.Last();
		Assert.Contains("ORDER BY", sql);
		Assert.Contains("LIMIT", sql);
		Assert.Contains("OperationEmployeeView", sql); // names are joined in SQL
	}
}
