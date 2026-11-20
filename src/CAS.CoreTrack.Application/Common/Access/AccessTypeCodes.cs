namespace CAS.CoreTrack.Application.Common.Access;

/// <summary>
/// app.UserAccessTypes.AccessTypeCode values (App_Schema.sql 6.1). Rules compare codes, never
/// display names (design D1).
/// </summary>
public static class AccessTypeCodes
{
	public const string Admin = "ADMIN";
	public const string OperationsManager = "OPERATIONS_MANAGER";
	public const string BusinessProcessManager = "BUSINESS_PROCESS_MANAGER";
	public const string HrPersonnel = "HR_PERSONNEL";
	public const string DepartmentLead = "DEPARTMENT_LEAD";
	public const string SeniorTeamLead = "SENIOR_TEAM_LEAD";
	public const string TeamLead = "TEAM_LEAD";
	public const string Agent = "AGENT";

	/// <summary>Every seeded code, highest rank first, HR last.</summary>
	public static readonly IReadOnlyList<string> All =
	[
		Admin, OperationsManager, BusinessProcessManager, DepartmentLead, SeniorTeamLead, TeamLead, Agent, HrPersonnel
	];

	/// <summary>BR-ACC-003: records about these types are visible only to higher ranks, Admin and HR.</summary>
	public static readonly IReadOnlySet<string> SeniorStaff = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
	{
		OperationsManager, BusinessProcessManager, SeniorTeamLead
	};

	// BR-ACC-003 ranks (decided 2026-11-20 with the record scope, ADR 0006): lower is more senior;
	// OM and BPM are peers. HR_PERSONNEL is outside the ranks.
	private static readonly IReadOnlyDictionary<string, int> Ranks =
		new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
		{
			[Admin] = 0,
			[OperationsManager] = 1,
			[BusinessProcessManager] = 1,
			[DepartmentLead] = 2,
			[SeniorTeamLead] = 3,
			[TeamLead] = 4,
			[Agent] = 5
		};

	/// <summary>The BR-ACC-003 rank of one code (0 = Admin … 5 = Agent), or null for HR and unknown codes.</summary>
	public static int? RankOf(string code) => Ranks.TryGetValue(code, out var rank) ? rank : null;

	/// <summary>
	/// BR-ACC-003: the best (lowest) rank among the employee's SENIOR codes (OM = BPM 1, STL 3), or
	/// null when they hold none. Anyone holding OM, BPM or STL is an overlay subject whatever else
	/// they hold, so an Admin who is also an OM ranks 1 here and a DL who is also an STL ranks 3.
	/// </summary>
	public static int? BestSeniorRank(IEnumerable<string> codes) =>
		codes.Where(SeniorStaff.Contains).Select(code => (int?)Ranks[code]).Min();
}
