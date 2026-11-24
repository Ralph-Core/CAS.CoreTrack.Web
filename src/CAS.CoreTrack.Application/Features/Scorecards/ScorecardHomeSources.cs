using System.Linq.Expressions;
using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Records;
using CAS.CoreTrack.Application.Features.Dashboard;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Scr;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Views.Hris;

namespace CAS.CoreTrack.Application.Features.Scorecards;

/// <summary>Home "awaiting your signature" for Scorecard (BR-ACC-007). The base adds "about me".</summary>
public sealed class ScorecardAwaitingSource(ICurrentUser currentUser, IQueryExecutor executor, IUnitOfWork unitOfWork)
	: AwaitingSignatureSource<Scorecard>(currentUser, executor)
{
	public override string ModuleKey => DashboardModuleKeys.Scorecard;

	/// <summary>ADR 0002: available scorecards only.</summary>
	protected override IQueryable<Scorecard> Query() => unitOfWork.Repository<Scorecard>().Query().Where(s => !s.IsDeleted);

	protected override Expression<Func<Scorecard, int>> SubjectEmployeeId => s => s.EmployeeId;

	/// <summary>BR-ACC-007: Pending and no live employee signature (ToLower: migrated roles vary in case).</summary>
	protected override Expression<Func<Scorecard, bool>> AwaitingEmployeeSignature =>
		s => s.Status == RecordStatus.Pending
			&& !s.Signatures.Any(g => !g.IsDeleted && g.Role.ToLower() == ScorecardSigning.Employee);
}

/// <summary>
/// Home "recent activity" for Scorecard (BR-ACC-008). The base scopes, orders and limits in SQL. A
/// Completed scorecard reads "{employee} acknowledged Scorecard #id"; otherwise the last writer (the
/// creator, or whoever edited it) "created" or "updated" it for the employee.
/// </summary>
public sealed class ScorecardRecentSource(IRecordScope scope, IQueryExecutor executor, IUnitOfWork unitOfWork)
	: RecentActivitySource<Scorecard>(scope, executor)
{
	public override string ModuleKey => DashboardModuleKeys.Scorecard;

	protected override ScopePolicy Policy => ScopePolicies.EmployeeRecord;

	protected override IQueryable<Scorecard> Query() => unitOfWork.Repository<Scorecard>().Query().Where(s => !s.IsDeleted);

	protected override Expression<Func<Scorecard, int>> SubjectEmployeeId => s => s.EmployeeId;

	protected override Expression<Func<Scorecard, RecentActivityRow>> Project
	{
		get
		{
			// Names by correlated subquery, in SQL (the view may repeat an employee, so no join).
			var employees = unitOfWork.Repository<VwOperationEmployee>().Query();
			return s => new RecentActivityRow
			{
				RecordId = s.ScorecardId,
				SubjectName = employees.Where(e => e.EmployeeId == s.EmployeeId)
					.OrderByDescending(e => e.IsActive).Select(e => e.FirstName + " " + e.LastName).FirstOrDefault() ?? string.Empty,
				Action = s.Status == RecordStatus.Completed ? "acknowledged" : s.UpdatedAt != null ? "updated" : "created",
				// The subject acknowledged it: no actor. Otherwise the last writer (ADR 0010: *By is the EmployeeId).
				ActorName = s.Status == RecordStatus.Completed
					? null
					: employees.Where(e => e.EmployeeId == (s.UpdatedBy ?? s.CreatedBy))
						.OrderByDescending(e => e.IsActive).Select(e => e.FirstName + " " + e.LastName).FirstOrDefault(),
				At = s.UpdatedAt ?? s.CreatedAt
			};
		}
	}
}
