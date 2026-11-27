using System.Linq.Expressions;
using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Records;
using CAS.CoreTrack.Application.Features.Dashboard;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pip;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Views.Hris;

namespace CAS.CoreTrack.Application.Features.Pips;

/// <summary>
/// Home "awaiting your signature" for PIP (BR-ACC-007, ruling R16). The base adds "about me". A PIP waits while it is
/// Pending and the employee has not signed the PIP itself OR a live check-in of it (the old
/// <c>SelectPipEmployeePendingCount</c>, PipSessionRepository.cs:175-192).
/// </summary>
public sealed class PipAwaitingSource(ICurrentUser currentUser, IQueryExecutor executor, IUnitOfWork unitOfWork)
	: AwaitingSignatureSource<PipSession>(currentUser, executor)
{
	public override string ModuleKey => DashboardModuleKeys.Pip;

	/// <summary>ADR 0002: available PIPs only (pip.Sessions has no query filter; the migration stamps Status on deleted ones).</summary>
	protected override IQueryable<PipSession> Query() => unitOfWork.Repository<PipSession>().Query().Where(s => !s.IsDeleted);

	protected override Expression<Func<PipSession, int>> SubjectEmployeeId => s => s.EmployeeId;

	/// <summary>BR-ACC-007 / ruling R16: Pending, and the PIP or a live check-in lacks the Employee signature.</summary>
	protected override Expression<Func<PipSession, bool>> AwaitingEmployeeSignature =>
		s => s.Status == RecordStatus.Pending
			&& (!s.Signatures.Any(g => g.Role == PipSigning.Employee)
				|| s.CheckIns.Any(c => !c.IsDeleted && !c.Signatures.Any(g => g.Role == PipSigning.Employee)));
}

/// <summary>
/// Home "recent activity" for PIP (BR-ACC-008, ruling R16), as Coaching's. The base scopes, orders and limits in SQL.
/// The subject's own last write reads "{employee} acknowledged PIP #id" when it completed the PIP, "signed" otherwise
/// (a check-in still open); any other last writer "created" or "updated" it (a check-in added, signed or deleted also
/// writes the PIP, ruling R2).
/// </summary>
public sealed class PipRecentSource(IRecordScope scope, IQueryExecutor executor, IUnitOfWork unitOfWork)
	: RecentActivitySource<PipSession>(scope, executor)
{
	public override string ModuleKey => DashboardModuleKeys.Pip;

	protected override ScopePolicy Policy => ScopePolicies.EmployeeRecord;

	protected override IQueryable<PipSession> Query() => unitOfWork.Repository<PipSession>().Query().Where(s => !s.IsDeleted);

	protected override Expression<Func<PipSession, int>> SubjectEmployeeId => s => s.EmployeeId;

	protected override Expression<Func<PipSession, RecentActivityRow>> Project
	{
		get
		{
			// Names by correlated subquery, in SQL (the view may repeat an employee, so no join).
			var employees = unitOfWork.Repository<VwOperationEmployee>().Query();
			return s => new RecentActivityRow
			{
				RecordId = s.SessionId,
				SubjectName = employees.Where(x => x.EmployeeId == s.EmployeeId)
					.OrderByDescending(x => x.IsActive).Select(x => x.FirstName + " " + x.LastName).FirstOrDefault() ?? string.Empty,
				Action = s.UpdatedBy == s.EmployeeId
					? (s.Status == RecordStatus.Completed ? "acknowledged" : "signed")
					: s.UpdatedAt != null ? "updated" : "created",
				// The subject signed it: no actor. Otherwise the last writer (ADR 0010: *By is the EmployeeId).
				ActorName = s.UpdatedBy == s.EmployeeId
					? null
					: employees.Where(x => x.EmployeeId == (s.UpdatedBy ?? s.CreatedBy))
						.OrderByDescending(x => x.IsActive).Select(x => x.FirstName + " " + x.LastName).FirstOrDefault(),
				At = s.UpdatedAt ?? s.CreatedAt
			};
		}
	}
}

/// <summary>
/// Home's "Open PIPs" tile (BR-ACC-009, plan Task 3): the PIPs in the caller's scope that are not Completed. Hint
/// "{n} waiting on employee signature", n = those of them without the Employee signature on the PIP ITSELF (check-ins
/// do not count); null when n = 0. Both figures come from the one scoped query.
/// </summary>
public sealed class PipOpenTileSource(IRecordScope scope, IQueryExecutor executor, IUnitOfWork unitOfWork) : IHomeTileSource
{
	public string TileKey => DashboardTileKeys.OpenPips;

	public async Task<HomeTileValue> GetAsync(CancellationToken ct = default)
	{
		// ADR 0002 (deleted PIPs carry a Status too) and BR-ACC-009 / BR-ACC-005: scope before counting.
		var open = await scope.ApplyAsync(
			unitOfWork.Repository<PipSession>().Query().Where(s => !s.IsDeleted && s.Status != RecordStatus.Completed),
			PipReader.Policy, s => s.EmployeeId, ct);

		var value = await executor.CountAsync(open, ct);
		var waiting = await executor.CountAsync(open.Where(s => !s.Signatures.Any(g => g.Role == PipSigning.Employee)), ct);

		return new HomeTileValue(value, waiting == 0 ? null : $"{waiting} waiting on employee signature");
	}
}
