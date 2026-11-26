using System.Linq.Expressions;
using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Records;
using CAS.CoreTrack.Application.Features.Dashboard;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Cch;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Views.Hris;

namespace CAS.CoreTrack.Application.Features.Coaching;

/// <summary>Home "awaiting your signature" for Coaching (BR-ACC-007, ruling R14). The base adds "about me".</summary>
public sealed class CoachingAwaitingSource(ICurrentUser currentUser, IQueryExecutor executor, IUnitOfWork unitOfWork)
	: AwaitingSignatureSource<CoachingSession>(currentUser, executor)
{
	public override string ModuleKey => DashboardModuleKeys.Coaching;

	/// <summary>ADR 0002: available logs only (cch.Sessions has no query filter).</summary>
	protected override IQueryable<CoachingSession> Query() => unitOfWork.Repository<CoachingSession>().Query().Where(s => !s.IsDeleted);

	protected override Expression<Func<CoachingSession, int>> SubjectEmployeeId => s => s.EmployeeId;

	/// <summary>BR-ACC-007: Pending and no employee signature (cch.Signatures has no IsDeleted; ToLower: migrated roles vary in case).</summary>
	protected override Expression<Func<CoachingSession, bool>> AwaitingEmployeeSignature =>
		s => s.Status == RecordStatus.Pending
			&& !s.Signatures.Any(g => g.Role.ToLower() == CoachingSigning.Employee);
}

/// <summary>
/// Home "recent activity" for Coaching (BR-ACC-008, ruling R14). The base scopes, orders and limits in SQL. A Completed
/// log reads "{employee} acknowledged Coaching #id"; otherwise the last writer "created" or "updated" it.
/// </summary>
public sealed class CoachingRecentSource(IRecordScope scope, IQueryExecutor executor, IUnitOfWork unitOfWork)
	: RecentActivitySource<CoachingSession>(scope, executor)
{
	public override string ModuleKey => DashboardModuleKeys.Coaching;

	protected override ScopePolicy Policy => ScopePolicies.EmployeeRecord;

	protected override IQueryable<CoachingSession> Query() => unitOfWork.Repository<CoachingSession>().Query().Where(s => !s.IsDeleted);

	protected override Expression<Func<CoachingSession, int>> SubjectEmployeeId => s => s.EmployeeId;

	protected override Expression<Func<CoachingSession, RecentActivityRow>> Project
	{
		get
		{
			// Names by correlated subquery, in SQL (the view may repeat an employee, so no join).
			var employees = unitOfWork.Repository<VwOperationEmployee>().Query();
			return s => new RecentActivityRow
			{
				RecordId = s.CoachingId,
				SubjectName = employees.Where(x => x.EmployeeId == s.EmployeeId)
					.OrderByDescending(x => x.IsActive).Select(x => x.FirstName + " " + x.LastName).FirstOrDefault() ?? string.Empty,
				Action = s.Status == RecordStatus.Completed ? "acknowledged" : s.UpdatedAt != null ? "updated" : "created",
				// The subject acknowledged it: no actor. Otherwise the last writer (ADR 0010: *By is the EmployeeId).
				ActorName = s.Status == RecordStatus.Completed
					? null
					: employees.Where(x => x.EmployeeId == (s.UpdatedBy ?? s.CreatedBy))
						.OrderByDescending(x => x.IsActive).Select(x => x.FirstName + " " + x.LastName).FirstOrDefault(),
				At = s.UpdatedAt ?? s.CreatedAt
			};
		}
	}
}
