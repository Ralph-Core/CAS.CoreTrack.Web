using System.Linq.Expressions;
using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Records;
using CAS.CoreTrack.Application.Features.Dashboard;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pev;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Views.Hris;

namespace CAS.CoreTrack.Application.Features.PerformanceEvaluations;

/// <summary>Home "awaiting your signature" for Performance Evaluation (BR-ACC-007). The base adds "about me".</summary>
public sealed class EvaluationAwaitingSource(ICurrentUser currentUser, IQueryExecutor executor, IUnitOfWork unitOfWork)
	: AwaitingSignatureSource<Evaluation>(currentUser, executor)
{
	public override string ModuleKey => DashboardModuleKeys.PerformanceEvaluation;

	/// <summary>ADR 0002: available evaluations only.</summary>
	protected override IQueryable<Evaluation> Query() => unitOfWork.Repository<Evaluation>().Query().Where(e => !e.IsDeleted);

	protected override Expression<Func<Evaluation, int>> SubjectEmployeeId => e => e.EmployeeId;

	/// <summary>BR-ACC-007: Pending and no employee signature (pev.Signatures has no IsDeleted; ToLower: migrated roles vary in case).</summary>
	protected override Expression<Func<Evaluation, bool>> AwaitingEmployeeSignature =>
		e => e.Status == RecordStatus.Pending
			&& !e.Signatures.Any(g => g.Role.ToLower() == EvaluationSigning.Employee);
}

/// <summary>
/// Home "recent activity" for Performance Evaluation (BR-ACC-008). The base scopes (with the STORED department,
/// so HR lists SFR3 evaluations only, BR-PEV-011), orders and limits in SQL. A Completed evaluation reads
/// "{employee} acknowledged Performance Evaluation #id"; otherwise the last writer "created" or "updated" it.
/// </summary>
public sealed class EvaluationRecentSource(IRecordScope scope, IQueryExecutor executor, IUnitOfWork unitOfWork)
	: RecentActivitySource<Evaluation>(scope, executor)
{
	public override string ModuleKey => DashboardModuleKeys.PerformanceEvaluation;

	protected override ScopePolicy Policy => ScopePolicies.PerformanceEvaluation;

	protected override IQueryable<Evaluation> Query() => unitOfWork.Repository<Evaluation>().Query().Where(e => !e.IsDeleted);

	protected override Expression<Func<Evaluation, int>> SubjectEmployeeId => e => e.EmployeeId;

	/// <summary>BR-PEV-011: the policy narrows HR by the record's stored department (4a seam).</summary>
	protected override Expression<Func<Evaluation, int?>> RecordDepartmentId => e => e.DepartmentId;

	protected override Expression<Func<Evaluation, RecentActivityRow>> Project
	{
		get
		{
			// Names by correlated subquery, in SQL (the view may repeat an employee, so no join).
			var employees = unitOfWork.Repository<VwOperationEmployee>().Query();
			return e => new RecentActivityRow
			{
				RecordId = e.EvaluationId,
				SubjectName = employees.Where(x => x.EmployeeId == e.EmployeeId)
					.OrderByDescending(x => x.IsActive).Select(x => x.FirstName + " " + x.LastName).FirstOrDefault() ?? string.Empty,
				Action = e.Status == RecordStatus.Completed ? "acknowledged" : e.UpdatedAt != null ? "updated" : "created",
				// The subject acknowledged it: no actor. Otherwise the last writer (ADR 0010: *By is the EmployeeId).
				ActorName = e.Status == RecordStatus.Completed
					? null
					: employees.Where(x => x.EmployeeId == (e.UpdatedBy ?? e.CreatedBy))
						.OrderByDescending(x => x.IsActive).Select(x => x.FirstName + " " + x.LastName).FirstOrDefault(),
				At = e.UpdatedAt ?? e.CreatedAt
			};
		}
	}
}
