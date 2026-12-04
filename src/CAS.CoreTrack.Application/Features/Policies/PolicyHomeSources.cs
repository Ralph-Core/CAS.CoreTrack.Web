using System.Linq.Expressions;
using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Features.Dashboard;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pol;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Views.Hris;

namespace CAS.CoreTrack.Application.Features.Policies;

/// <summary>
/// Home "awaiting your signature" for Policy Documents (BR-ACC-007, ruling R11): live documents assigned to me (the
/// required set, BR-POL-004) with no acknowledgement of mine. The base's "subject == me" is the pair's EmployeeId, so
/// the required set (<see cref="PolicyReader.RequiredPairs"/>) is the query; File Manager is not part of it.
/// </summary>
public sealed class PolicyAwaitingSource(ICurrentUser currentUser, IQueryExecutor executor, IUnitOfWork unitOfWork)
	: AwaitingSignatureSource<PolicyRequiredPair>(currentUser, executor)
{
	private readonly PolicyReader _reader = new(unitOfWork, executor);

	public override string ModuleKey => DashboardModuleKeys.Policy;

	/// <summary>
	/// Pairs of LIVE documents only (ADR 0002; RequiredPairs filters IsDeleted and inactive employees) whose file is
	/// available: a migrated document not copied yet cannot be acknowledged, so it awaits nobody (final fix wave, final
	/// review I3 ruling).
	/// </summary>
	protected override IQueryable<PolicyRequiredPair> Query()
	{
		var readable = _reader.LiveDocuments().Where(d => d.StoredFileName != null);
		return _reader.RequiredPairs().Where(p => readable.Any(d => d.DocumentId == p.DocumentId));
	}

	protected override Expression<Func<PolicyRequiredPair, int>> SubjectEmployeeId => p => p.EmployeeId;

	/// <summary>BR-ACC-007 in Policies' terms: no acknowledgement of this document by this employee.</summary>
	protected override Expression<Func<PolicyRequiredPair, bool>> AwaitingEmployeeSignature
	{
		get
		{
			var acknowledgements = unitOfWork.Repository<PolicyAcknowledgment>().Query();
			return p => !acknowledgements.Any(a => a.DocumentId == p.DocumentId && a.EmployeeId == p.EmployeeId);
		}
	}
}

/// <summary>
/// Home "recent activity" for Policy Documents (BR-ACC-008, ruling R11): acknowledgements of live documents by
/// employees in the caller's <see cref="ScopePolicies.Policy"/> reach, "{employee} acknowledged Policy Documents #id"
/// (the document id; no actor). The base scopes, orders and limits in SQL.
/// </summary>
public sealed class PolicyRecentSource(IRecordScope scope, IQueryExecutor executor, IUnitOfWork unitOfWork)
	: RecentActivitySource<PolicyAcknowledgment>(scope, executor)
{
	public override string ModuleKey => DashboardModuleKeys.Policy;

	protected override ScopePolicy Policy => ScopePolicies.Policy;

	/// <summary>ADR 0002: acknowledgements of deleted documents are not shown.</summary>
	protected override IQueryable<PolicyAcknowledgment> Query() =>
		unitOfWork.Repository<PolicyAcknowledgment>().Query().Where(a => !a.Document.IsDeleted);

	protected override Expression<Func<PolicyAcknowledgment, int>> SubjectEmployeeId => a => a.EmployeeId;

	protected override Expression<Func<PolicyAcknowledgment, RecentActivityRow>> Project
	{
		get
		{
			// Names by correlated subquery, in SQL (the view may repeat an employee, so no join).
			var employees = unitOfWork.Repository<VwOperationEmployee>().Query();
			return a => new RecentActivityRow
			{
				RecordId = a.DocumentId,
				SubjectName = employees.Where(x => x.EmployeeId == a.EmployeeId)
					.OrderByDescending(x => x.IsActive).Select(x => x.FirstName + " " + x.LastName).FirstOrDefault() ?? string.Empty,
				Action = "acknowledged",
				ActorName = null, // the employee acknowledged it themselves
				At = a.SignedAt
			};
		}
	}
}

/// <summary>
/// Home's "Policy acknowledgement" tile (BR-ACC-009, ruling R12; open question (m) answered by Ralph's decision (b)):
/// required (live document, employee) pairs for employees in the caller's <see cref="ScopePolicies.Policy"/> reach;
/// given = those with an acknowledgement; value = round(given ÷ required × 100) away from zero; hint
/// "{given} of {required} signatures". Nothing required: 0 and no hint. Both figures come from the one scoped query.
/// </summary>
public sealed class PolicyAcknowledgementTileSource(IRecordScope scope, IQueryExecutor executor, IUnitOfWork unitOfWork)
	: IHomeTileSource
{
	private readonly PolicyReader _reader = new(unitOfWork, executor);

	public string TileKey => DashboardTileKeys.PolicyAcknowledgement;

	public async Task<HomeTileValue> GetAsync(CancellationToken ct = default)
	{
		// BR-ACC-009 / BR-ACC-005: scope before counting.
		var required = await scope.ApplyAsync(_reader.RequiredPairs(), ScopePolicies.Policy, p => p.EmployeeId, ct);

		var total = await executor.CountAsync(required, ct);
		if (total == 0) return new HomeTileValue(0, null);

		var given = await executor.CountAsync(required.Where(_reader.IsAcknowledged()), ct);
		return new HomeTileValue(PolicyRules.Progress(given, total), $"{given} of {total} signatures");
	}
}
