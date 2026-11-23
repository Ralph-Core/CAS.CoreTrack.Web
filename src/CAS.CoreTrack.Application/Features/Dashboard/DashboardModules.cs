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

/// <summary>One Home module row before counts: its key, display title and link.</summary>
public sealed record DashboardModule(string Key, string Title, string Route);

/// <summary>
/// The seven Home rows, in prototype order (v34 §2). Routes are the module's sidebar dashboard
/// path, provisional pending Ralph (open question (k) in docs/BUSINESS-RULES.md).
/// </summary>
public static class DashboardModuleCatalog
{
	public static readonly IReadOnlyList<DashboardModule> All =
	[
		new(DashboardModuleKeys.Scorecard, "Scorecard", "/scorecards"),
		new(DashboardModuleKeys.PerformanceEvaluation, "Performance Evaluation", "/performance-evaluations"),
		new(DashboardModuleKeys.Coaching, "Coaching", "/coaching"),
		new(DashboardModuleKeys.Pip, "PIP", "/pips"),
		new(DashboardModuleKeys.Ovr, "Violation", "/violation-reports"),
		new(DashboardModuleKeys.Evr, "Attendance EVR", "/trainee-attendance/my-evrs"),
		new(DashboardModuleKeys.Policy, "Policy Documents", "/policies")
	];
}
