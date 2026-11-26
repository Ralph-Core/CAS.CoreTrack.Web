using CAS.CoreTrack.Application.Features.Dashboard;
using CAS.CoreTrack.Application.Features.PerformanceEvaluations;
using CAS.CoreTrack.Application.Tests.Scorecard;
using Microsoft.Extensions.DependencyInjection;
using static CAS.CoreTrack.Application.Tests.PerformanceEvaluation.EvaluationDb;
using static CAS.CoreTrack.Application.Tests.Scorecard.ScorecardDb;

namespace CAS.CoreTrack.Application.Tests.PerformanceEvaluation;

/// <summary>
/// The two Performance Evaluation Home sources on SQLite (docs/ADDING-A-MODULE.md, "Sources"): SQLite throws on
/// anything it cannot translate, so a passing test proves the query runs in the database.
/// </summary>
public sealed class EvaluationRelationalTests : IDisposable
{
	private const string Png = Records.TestPngs.DataUrl;

	private readonly EvaluationDb _pev = new();
	private ScorecardDb Db => _pev.Db;

	public void Dispose() => _pev.Dispose();

	private async Task<int> CreateAsync(int creator, int employeeId)
	{
		await using var request = Db.Request(creator);
		var created = await request.ServiceProvider.GetRequiredService<IPerformanceEvaluationService>().CreateAsync(new CreateEvaluationRequest
		{
			DepartmentId = Sfr3Department, EmployeeId = employeeId, EvaluationDate = new DateOnly(2026, 12, 3),
			PeriodStartDate = new DateOnly(2026, 11, 1), PeriodEndDate = new DateOnly(2026, 11, 30),
			Responses = [.. SkillsCriteria.Concat(QuantityCriteria).Concat(ApproachCriteria)
				.Select(id => new EvaluationScoreRequest { CriterionId = id, Score = 3 })],
			Strengths = "S", AreasForImprovement = "A", SupervisorSignature = Png
		});
		return created.Data!.Id;
	}

	private async Task AcknowledgeAsync(int employeeId, int id)
	{
		await using var request = Db.Request(employeeId);
		await request.ServiceProvider.GetRequiredService<IPerformanceEvaluationService>()
			.AcknowledgeAsync(id, new AcknowledgeEvaluationRequest { Signature = Png, Version = Db.EvaluationVersion(id) });
	}

	[Fact]
	public async Task BR_ACC_007_evaluation_awaiting_counts_only_my_pending_unsigned_records()
	{
		await CreateAsync(TlA, Agent10);                    // counts
		var signed = await CreateAsync(TlA, Agent10);       // signed: no
		var deleted = await CreateAsync(TlA, Agent10);      // deleted: no
		var migrated = await CreateAsync(TlA, Agent10);     // Pending but a migrated 'Employee' signature: no
		await CreateAsync(TlA, Agent11);                    // someone else's: no
		await AcknowledgeAsync(Agent10, signed);
		Db.Exec($"UPDATE pev.Evaluations SET IsDeleted = 1 WHERE EvaluationId = {deleted}");
		Db.Exec($"INSERT INTO pev.Signatures (EvaluationId, Role, SignedByEmployeeId, Signature, SignedAt) " +
			$"VALUES ({migrated}, 'Employee', {Agent10}, '{Png}', '2025-01-01 00:00:00')");

		await using var request = Db.Request(Agent10);
		var source = request.ServiceProvider.GetServices<IAwaitingSignatureSource>()
			.Single(s => s.ModuleKey == DashboardModuleKeys.PerformanceEvaluation);

		Assert.Equal(1, await source.CountAsync());
	}

	[Fact]
	public async Task BR_ACC_008_evaluation_recent_is_scoped_and_projects_in_sql()
	{
		var mine = await CreateAsync(TlA, Agent10);
		var acknowledged = await CreateAsync(TlA, Agent11);
		await CreateAsync(TlB, Agent20); // another team: never listed for TlA
		await AcknowledgeAsync(Agent11, acknowledged);

		await using var request = Db.Request(TlA);
		var source = request.ServiceProvider.GetServices<IRecentActivitySource>()
			.Single(s => s.ModuleKey == DashboardModuleKeys.PerformanceEvaluation);
		var rows = await source.GetRecentAsync(HomeService.RecentLimit);

		Assert.Equal([acknowledged, mine], rows.Select(r => r.RecordId));
		Assert.Equal(("First11 Last11", "acknowledged", (string?)null), (rows[0].SubjectName, rows[0].Action, rows[0].ActorName));
		Assert.Equal(("First10 Last10", "created", "First2 Last2"), (rows[1].SubjectName, rows[1].Action, rows[1].ActorName));
		var sql = Db.Executor.Sql.Last();
		Assert.Contains("ORDER BY", sql);
		Assert.Contains("LIMIT", sql);
		Assert.Contains("OperationEmployeeView", sql);
	}

	[Fact]
	public async Task BR_PEV_011_hr_recent_activity_lists_sfr3_evaluations_only()
	{
		var sfr3 = await CreateAsync(TlA, Agent10); // stored department 19
		await CreateAsync(TlB, Agent20);            // stored department 7

		await using var request = Db.Request(Hr);
		var source = request.ServiceProvider.GetServices<IRecentActivitySource>()
			.Single(s => s.ModuleKey == DashboardModuleKeys.PerformanceEvaluation);

		Assert.Equal([sfr3], (await source.GetRecentAsync(HomeService.RecentLimit)).Select(r => r.RecordId));
		Assert.Contains("\"DepartmentId\" IN (", Db.Executor.Sql.Last()); // the SFR3 narrowing runs in SQL
	}
}
