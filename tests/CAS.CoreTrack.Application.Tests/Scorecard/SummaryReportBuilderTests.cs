using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Features.Shared.SummaryReport;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Scr;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Sfr3;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Views.Hris;
using NSubstitute;

namespace CAS.CoreTrack.Application.Tests.Scorecard;

/// <summary>BR-SCR-002 / BR-SCR-003 (Summary Report). Rules run on in-memory rows; the builder on stubbed repositories.</summary>
public class SummaryReportBuilderTests
{
	private static readonly DateOnly Start = new(2026, 10, 1);
	private static readonly DateOnly End = new(2026, 10, 31);
	private const int Emp = 7;

	private static VwStaffing Row(string tag, DateTime shiftDate, TimeSpan? late = null, int id = 1) =>
		new() { Id = id, EmployeeId = Emp, ShiftDate = shiftDate, Tag = tag, Late = late };

	// ---- BR-SCR-002 ----

	[Fact]
	public void BR_SCR_002_late_under_one_minute_is_dropped()
	{
		var day = new DateTime(2026, 10, 10);
		var rows = new[]
		{
			Row("LATE", day, TimeSpan.FromSeconds(45), 1),                  // dropped
			Row("LATE", day.AddDays(1), TimeSpan.FromMinutes(1), 2),        // exactly 00:01:00 kept
			Row("LATE", day.AddDays(2), null, 3),                           // null duration kept (old portal; open question (o))
			Row("UNDERTIME", day.AddDays(3), TimeSpan.FromSeconds(10), 4),  // grace applies to LATE only
			Row("ABSENT", day.AddDays(4), null, 5),
			Row("PRESENT", day.AddDays(5), null, 6),                        // other tags never listed
		};

		var result = AttendanceRules.Count(rows, Start, End);

		Assert.Equal([day.AddDays(1), day.AddDays(2), day.AddDays(3), day.AddDays(4)], result.Select(r => r.ShiftDate.ToDateTime(TimeOnly.MinValue)));
		var report = new SummaryReportDto(result, []);
		Assert.Equal(1, report.AbsenceCount);
		Assert.Equal(2, report.LateCount);
	}

	[Fact]
	public void BR_SCR_002_period_is_inclusive()
	{
		var rows = new[]
		{
			Row("ABSENT", new DateTime(2026, 9, 30), id: 1),            // one day before: out
			Row("ABSENT", new DateTime(2026, 10, 1), id: 2),            // start day: in
			Row("ABSENT", new DateTime(2026, 10, 31, 14, 0, 0), id: 3), // end day, any time: in
			Row("ABSENT", new DateTime(2026, 11, 1), id: 4),            // one day after: out
		};

		var result = AttendanceRules.Count(rows.Reverse(), Start, End);

		Assert.Equal([Start, End], result.Select(r => r.ShiftDate)); // ordered by shift date
	}

	[Fact]
	public void BR_SCR_002_tags_match_ignoring_case_and_store_the_canonical_remark()
	{
		var result = AttendanceRules.Count(
			[Row("absent", new DateTime(2026, 10, 3)), Row("Late", new DateTime(2026, 10, 4), TimeSpan.FromMinutes(5))], Start, End);

		Assert.Equal(["ABSENT", "LATE"], result.Select(r => r.AttendanceRemarks));
	}

	[Fact]
	public async Task BR_SCR_002_builder_fetches_only_listed_tags()
	{
		var f = new Fixture();
		f.Staffings.Add(Row("PRESENT", new DateTime(2026, 10, 6), id: 2));

		var report = await f.Build().BuildAsync(Emp, f.DepartmentId, Start, End);

		Assert.Single(report.Attendance); // the PRESENT row is filtered out in the query
	}

	// ---- BR-SCR-003 ----

	private static PerformanceMetric Metric(int id, DateOnly start, bool current = true, int? emp = Emp) =>
		new() { MetricId = id, EmployeeId = emp, StartOfPeriod = start, IsCurrent = current, PerformanceScore = 90, Team = "T", SystemName = "x", Cadence = "Weekly" };

	private static ScorecardAggregate Aggregate(int id, DateOnly month, bool current = true) =>
		new() { AggregateId = id, EmployeeId = Emp, Month = month, IsCurrent = current, PerformanceScore = 80, Team = "T", SystemName = "x", ScorecardCadence = "Monthly" };

	[Fact]
	public void BR_SCR_003_metrics_end_is_exclusive_and_aggregates_end_is_inclusive()
	{
		var metrics = Sfr3Rules.Metrics(
			[Metric(1, Start.AddDays(-1)), Metric(2, Start), Metric(3, End.AddDays(-1)), Metric(4, End), Metric(7, End.AddDays(1)),
			 Metric(5, Start.AddDays(3), current: false), Metric(6, Start.AddDays(3), emp: 99)], Emp, Start, End);
		Assert.Equal([2, 3], metrics.Select(m => m.MetricId)); // StartOfPeriod == period end (4) is EXCLUDED, as in the old portal

		var aggregates = Sfr3Rules.Aggregates(
			[Aggregate(1, new DateOnly(2026, 9, 30)), Aggregate(2, Start), Aggregate(3, End), Aggregate(4, new DateOnly(2026, 11, 1)),
			 Aggregate(5, Start, current: false)], Emp, Start, End);
		// the aggregate in the end month (3) is INCLUDED
		Assert.Equal([2, 3], aggregates.Select(a => a.AggregateId));
	}

	private sealed class Fixture
	{
		public List<VwStaffing> Staffings { get; } = [new() { Id = 1, EmployeeId = Emp, ShiftDate = new DateTime(2026, 10, 5), Tag = "ABSENT" }];
		public List<PerformanceMetric> Metrics { get; } = [Metric(11, new DateOnly(2026, 10, 6))];
		public List<ScorecardAggregate> Aggregates { get; } = [Aggregate(21, Start)];
		/// <summary>The department the caller passes to BuildAsync (FR I4: the builder never looks it up).</summary>
		public int? DepartmentId { get; private set; }
		public IUnitOfWork UnitOfWork { get; } = Substitute.For<IUnitOfWork>();
		public List<ScoreSource> Sources { get; } =
		[
			new() { ScoreSourceId = 1, SourceCode = ScoreSourceCodes.Sfr3PerformanceMetric, SourceName = "m", IsActive = true },
			new() { ScoreSourceId = 2, SourceCode = ScoreSourceCodes.Sfr3ScorecardAggregate, SourceName = "a", IsActive = true },
		];
		public List<DepartmentScoreSourceMap> Maps { get; } = [];

		public SummaryReportBuilder Build()
		{
			var uow = UnitOfWork;
			uow.Repository<VwStaffing>().Query().Returns(_ => Staffings.AsQueryable());
			uow.Repository<PerformanceMetric>().Query().Returns(_ => Metrics.AsQueryable());
			uow.Repository<ScorecardAggregate>().Query().Returns(_ => Aggregates.AsQueryable());
			uow.Repository<ScoreSource>().Query().Returns(_ => Sources.AsQueryable());
			uow.Repository<DepartmentScoreSourceMap>().Query().Returns(_ => Maps.AsQueryable());
			var exec = Substitute.For<IQueryExecutor>();
			exec.ToListAsync(Arg.Any<IQueryable<VwStaffing>>(), Arg.Any<CancellationToken>()).Returns(c => c.Arg<IQueryable<VwStaffing>>().ToList());
			exec.ToListAsync(Arg.Any<IQueryable<PerformanceMetric>>(), Arg.Any<CancellationToken>()).Returns(c => c.Arg<IQueryable<PerformanceMetric>>().ToList());
			exec.ToListAsync(Arg.Any<IQueryable<ScorecardAggregate>>(), Arg.Any<CancellationToken>()).Returns(c => c.Arg<IQueryable<ScorecardAggregate>>().ToList());
			exec.ToListAsync(Arg.Any<IQueryable<ScoreSource>>(), Arg.Any<CancellationToken>()).Returns(c => c.Arg<IQueryable<ScoreSource>>().ToList());
			exec.ToListAsync(Arg.Any<IQueryable<DepartmentScoreSourceMap>>(), Arg.Any<CancellationToken>()).Returns(c => c.Arg<IQueryable<DepartmentScoreSourceMap>>().ToList());
			uow.ClearReceivedCalls();
			return new SummaryReportBuilder(uow, exec);
		}

		public Fixture InDepartment(int? departmentId)
		{
			DepartmentId = departmentId;
			return this;
		}
	}

	[Fact]
	public async Task BR_SCR_003_the_cards_follow_the_department_passed_in_and_hris_is_never_read()
	{
		var f = new Fixture();

		var report = await f.Build().BuildAsync(Emp, 19, Start, End);

		Assert.Equal(new Sfr3Cards(1, 2), report.Cards);
		f.UnitOfWork.DidNotReceive().Repository<VwOperationEmployee>(); // FR I4: no lookup of its own
	}

	[Fact]
	public async Task BR_SCR_003_sfr3_cards_only_for_mapped_departments()
	{
		var f = new Fixture().InDepartment(30);
		f.Maps.Add(new() { MapId = 1, DepartmentId = 30, ScoreSourceId = 1 });   // 30 maps the metrics card only

		var report = await f.Build().BuildAsync(Emp, f.DepartmentId, Start, End);

		var score = Assert.Single(report.Scores);
		Assert.Equal((1, 11), (score.ScoreSourceId, score.SourceRecordId));
		Assert.Single(report.Attendance);

		var other = new Fixture().InDepartment(31);   // another department, same setting
		other.Maps.Add(new() { MapId = 1, DepartmentId = 30, ScoreSourceId = 1 });
		var otherReport = await other.Build().BuildAsync(Emp, other.DepartmentId, Start, End);
		Assert.Empty(otherReport.Scores);
		Assert.Single(otherReport.Attendance); // attendance is never gated
	}

	[Fact]
	public async Task BR_SCR_003_unmapped_settings_default_to_department_19()
	{
		Assert.Equal(19, Sfr3Rules.DefaultSfr3DepartmentId);

		var in19 = await new Fixture().Build().BuildAsync(Emp, 19, Start, End);
		Assert.Equal([1, 2], in19.Scores.Select(s => s.ScoreSourceId).Order());

		Assert.Empty((await new Fixture().Build().BuildAsync(Emp, 20, Start, End)).Scores);
		Assert.Empty((await new Fixture().Build().BuildAsync(Emp, null, Start, End)).Scores); // no department: no cards
	}

	[Fact]
	public async Task BR_SCR_003_inactive_source_gets_no_card()
	{
		var f = new Fixture().InDepartment(19);
		f.Sources[0].IsActive = false;

		var report = await f.Build().BuildAsync(Emp, f.DepartmentId, Start, End);

		Assert.Equal([2], report.Scores.Select(s => s.ScoreSourceId)); // metrics source inactive: no card
	}

	// ---- BR-PEV-011: the same setting as a department set (HR's reach in Performance Evaluation) ----

	[Fact]
	public async Task BR_PEV_011_sfr3_set_is_the_departments_mapped_to_the_metrics_source()
	{
		var f = new Fixture();
		f.Maps.Add(new() { MapId = 1, DepartmentId = 30, ScoreSourceId = 1 });
		f.Maps.Add(new() { MapId = 2, DepartmentId = 31, ScoreSourceId = 1 });
		f.Maps.Add(new() { MapId = 3, DepartmentId = 32, ScoreSourceId = 2 }); // aggregate card only: not in the set

		var set = await f.Build().Sfr3MetricsDepartmentIdsAsync();

		Assert.Equal([30, 31], set.Order());
	}

	[Fact]
	public async Task BR_PEV_011_sfr3_set_defaults_to_department_19_when_nothing_is_mapped()
	{
		var f = new Fixture();
		f.Maps.Add(new() { MapId = 1, DepartmentId = 32, ScoreSourceId = 2 }); // only the aggregate source is mapped

		Assert.Equal([Sfr3Rules.DefaultSfr3DepartmentId], await f.Build().Sfr3MetricsDepartmentIdsAsync());
	}

	[Fact]
	public async Task BR_PEV_011_sfr3_set_is_empty_when_the_metrics_source_is_inactive()
	{
		var f = new Fixture();
		f.Sources[0].IsActive = false;

		Assert.Empty(await f.Build().Sfr3MetricsDepartmentIdsAsync());
	}

	[Theory]
	[InlineData(new int[0], 19, true)]
	[InlineData(new int[0], 20, false)]
	[InlineData(new[] { 30 }, 30, true)]
	[InlineData(new[] { 30 }, 19, false)]
	public async Task BR_PEV_011_sfr3_set_agrees_with_the_metrics_card(int[] mapped, int department, bool expected)
	{
		var f = new Fixture();
		foreach (var (d, i) in mapped.Select((d, i) => (d, i))) f.Maps.Add(new() { MapId = i + 1, DepartmentId = d, ScoreSourceId = 1 });
		var builder = f.Build();

		Assert.Equal(expected, (await builder.Sfr3MetricsDepartmentIdsAsync()).Contains(department));
		Assert.Equal(expected, (await builder.Sfr3CardsAsync(department)).MetricsSourceId is not null);
	}

	[Fact]
	public async Task BR_PEV_011_record_department_sets_read_the_sfr3_set_from_the_summary_report()
	{
		var f = new Fixture();
		f.Maps.Add(new() { MapId = 1, DepartmentId = 30, ScoreSourceId = 1 });

		var set = await new RecordDepartmentSets(f.Build()).GetAsync(RecordDepartmentSet.Sfr3Metrics);

		Assert.Equal([30], set);
	}
}
