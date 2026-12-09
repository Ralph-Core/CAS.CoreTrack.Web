using System.Linq.Expressions;
using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Records;
using CAS.CoreTrack.Application.Features.Dashboard;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Ovr;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Views.Hris;

namespace CAS.CoreTrack.Application.Features.Ovr;

/// <summary>
/// Home "awaiting your signature" for OVR (BR-ACC-007, BR-OVR-004). The base adds "about me". A report waits on the
/// employee while it is Pending and carries no Employee signature; Pending with the employee signed and the Supervisor
/// not is waiting on the Supervisor, so it is not counted here.
/// </summary>
public sealed class OvrAwaitingSource(ICurrentUser currentUser, IQueryExecutor executor, IUnitOfWork unitOfWork)
	: AwaitingSignatureSource<OvrViolationReport>(currentUser, executor)
{
	public override string ModuleKey => DashboardModuleKeys.Ovr;

	/// <summary>ADR 0002: available reports only (ovr.ViolationReports has no query filter).</summary>
	protected override IQueryable<OvrViolationReport> Query() =>
		unitOfWork.Repository<OvrViolationReport>().Query().Where(r => !r.IsDeleted);

	protected override Expression<Func<OvrViolationReport, int>> SubjectEmployeeId => r => r.EmployeeId;

	/// <summary>BR-ACC-007 / BR-OVR-004: Pending and no Employee signature.</summary>
	protected override Expression<Func<OvrViolationReport, bool>> AwaitingEmployeeSignature =>
		r => r.Status == RecordStatus.Pending && !r.Signatures.Any(g => g.Role == OvrSigning.Employee);
}

/// <summary>
/// Home "recent activity" for OVR (BR-ACC-008). The base scopes, orders and limits in SQL. The subject's own last write
/// is the acknowledgement ("{employee} acknowledged OVR #id", no actor); any other last writer "created" or "updated" it.
/// </summary>
public sealed class OvrRecentSource(IRecordScope scope, IQueryExecutor executor, IUnitOfWork unitOfWork)
	: RecentActivitySource<OvrViolationReport>(scope, executor)
{
	public override string ModuleKey => DashboardModuleKeys.Ovr;

	protected override ScopePolicy Policy => OvrReader.Policy;

	protected override IQueryable<OvrViolationReport> Query() =>
		unitOfWork.Repository<OvrViolationReport>().Query().Where(r => !r.IsDeleted);

	protected override Expression<Func<OvrViolationReport, int>> SubjectEmployeeId => r => r.EmployeeId;

	protected override Expression<Func<OvrViolationReport, RecentActivityRow>> Project
	{
		get
		{
			// Names by correlated subquery, in SQL (the view may repeat an employee, so no join).
			var employees = unitOfWork.Repository<VwOperationEmployee>().Query();
			return r => new RecentActivityRow
			{
				RecordId = r.ReportId,
				SubjectName = employees.Where(x => x.EmployeeId == r.EmployeeId)
					.OrderByDescending(x => x.IsActive).Select(x => x.FirstName + " " + x.LastName).FirstOrDefault() ?? string.Empty,
				Action = r.UpdatedBy == r.EmployeeId ? "acknowledged" : r.UpdatedAt != null ? "updated" : "created",
				// The subject acknowledged it: no actor. Otherwise the last writer (ADR 0010: *By is the EmployeeId).
				ActorName = r.UpdatedBy == r.EmployeeId
					? null
					: employees.Where(x => x.EmployeeId == (r.UpdatedBy ?? r.CreatedBy))
						.OrderByDescending(x => x.IsActive).Select(x => x.FirstName + " " + x.LastName).FirstOrDefault(),
				At = r.UpdatedAt ?? r.CreatedAt
			};
		}
	}
}

/// <summary>
/// Home's "Violations, 30 days" tile (BR-ACC-009): the OVRs in the caller's scope created within the window. The date
/// is <c>CreatedAt</c> (the table has no report-date column; the list's ReportDate is CreatedAt too). The window opens
/// at Manila midnight 30 days before today (<see cref="IDateTimeProvider.Now"/>), inclusive. Hint = the employees'
/// Team Roster team ("Business Unit", ADR 0011 section 6, as the dashboard's filter) of those OVRs,
/// most frequent first (ties by name), at most two, joined " · "; null when the value is 0 or no team is known.
/// </summary>
public sealed class OvrViolationsTileSource(IRecordScope scope, IQueryExecutor executor, IUnitOfWork unitOfWork, IDateTimeProvider clock)
	: IHomeTileSource
{
	public const int WindowDays = 30;
	public const int HintUnits = 2;

	public string TileKey => DashboardTileKeys.Violations30Days;

	public async Task<HomeTileValue> GetAsync(CancellationToken ct = default)
	{
		var since = clock.Now.Date.AddDays(-WindowDays);

		// ADR 0002 (available only) and BR-ACC-009 / BR-ACC-005: scope before counting; one scoped query feeds both figures.
		var inWindow = await scope.ApplyAsync(
			unitOfWork.Repository<OvrViolationReport>().Query().Where(r => !r.IsDeleted && r.CreatedAt >= since),
			OvrReader.Policy, r => r.EmployeeId, ct);

		var value = await executor.CountAsync(inWindow, ct);
		if (value == 0) return new HomeTileValue(0, null);

		// One query for the roster team names of the window's employees, then each report counts under its subject's team.
		var subjects = await executor.ToListAsync(inWindow.Select(r => r.EmployeeId), ct);
		var names = await Shared.Roster.RosterTeamNames.CurrentTeamNamesAsync(unitOfWork, executor, subjects, ct);
		var units = subjects.Select(id => names.GetValueOrDefault(id));

		var top = units.Where(u => !string.IsNullOrWhiteSpace(u)).GroupBy(u => u!)
			.OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal)
			.Take(HintUnits).Select(g => g.Key).ToList();

		return new HomeTileValue(value, top.Count == 0 ? null : string.Join(" · ", top));
	}
}
