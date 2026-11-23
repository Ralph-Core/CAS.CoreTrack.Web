namespace CAS.CoreTrack.Application.Features.Dashboard;

/// <summary>
/// The module keys Home knows. A module's <see cref="IAwaitingSignatureSource"/> and
/// <see cref="IRecentActivitySource"/> report one of these as their <c>ModuleKey</c>; the client
/// receives the same strings in <see cref="HomeModuleDto.Key"/> and <see cref="RecentActivityDto.Module"/>.
/// </summary>
public static class DashboardModuleKeys
{
	public const string Scorecard = "scorecard";
	public const string PerformanceEvaluation = "performance-evaluation";
	public const string Coaching = "coaching";
	public const string Pip = "pip";
	public const string Ovr = "ovr";
	public const string Evr = "evr";
	public const string Policy = "policy";
}

/// <summary>
/// One Home module row before counts: its key, short title (also Recent activity's module name),
/// the row heading (the module's "My records" page title) and that page's route.
/// </summary>
public sealed record DashboardModule(string Key, string Title, string RecordsTitle, string Route);

/// <summary>
/// The seven Home rows, in prototype order (v34 §2). Each row links to the module's "My records"
/// page, which lists only records about the signed-in employee, so a row's count and the page it
/// opens agree (open question (k), option 3, decided 2026-11-24). The module plans build the pages.
/// RecordsTitles are provisional: only "Scorecard Records" is visible in the prototype screenshot.
/// </summary>
public static class DashboardModuleCatalog
{
	public static readonly IReadOnlyList<DashboardModule> All =
	[
		new(DashboardModuleKeys.Scorecard, "Scorecard", "Scorecard Records", "/scorecards/my-records"),
		new(DashboardModuleKeys.PerformanceEvaluation, "Performance Evaluation", "Performance Evaluation Records", "/performance-evaluations/my-records"),
		new(DashboardModuleKeys.Coaching, "Coaching", "Coaching Records", "/coaching/my-records"),
		new(DashboardModuleKeys.Pip, "PIP", "PIP Records", "/pips/my-records"),
		new(DashboardModuleKeys.Ovr, "Violation", "Violation Records", "/violation-reports/my-records"),
		new(DashboardModuleKeys.Evr, "Attendance EVR", "Attendance EVR Records", "/trainee-attendance/my-evrs"),
		new(DashboardModuleKeys.Policy, "Policy Documents", "Policy Documents", "/policies/my-records")
	];
}
