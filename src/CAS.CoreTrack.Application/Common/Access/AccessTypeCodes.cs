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

	/// <summary>The rank an employee with no ranked code has (no access row = Agent).</summary>
	public const int AgentRank = 5;

	// BR-ACC-003 ranks (controller ruling 4, 2026-11-20): lower is more senior; OM and BPM are
	// peers. HR_PERSONNEL is outside the ranks.
	private static readonly IReadOnlyDictionary<string, int> Ranks =
		new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
		{
			[Admin] = 0,
			[OperationsManager] = 1,
			[BusinessProcessManager] = 1,
			[DepartmentLead] = 2,
			[SeniorTeamLead] = 3,
			[TeamLead] = 4,
			[Agent] = AgentRank
		};

	/// <summary>The BR-ACC-003 rank of one code (0 = Admin … 5 = Agent), or null for HR and unknown codes.</summary>
	public static int? RankOf(string code) => Ranks.TryGetValue(code, out var rank) ? rank : null;

	/// <summary>
	/// The best (lowest) rank among <paramref name="codes"/>. Codes outside the ranks (HR) are
	/// ignored; no ranked code at all ranks as Agent, as "no row = Agent".
	/// </summary>
	public static int BestRank(IEnumerable<string> codes) =>
		codes.Select(RankOf).Where(r => r is not null).Select(r => r!.Value).DefaultIfEmpty(AgentRank).Min();

	/// <summary>
	/// BR-ACC-003: the employee's best code is OM, BPM or STL, so records about them fall under the
	/// senior-staff overlay. An Admin who is also an OM, or a DL who is also an STL, is not covered:
	/// the overlay follows the best code (ruling 4).
	/// </summary>
	public static bool IsOverlaySubject(IEnumerable<string> codes)
	{
		var best = BestRank(codes);
		return SeniorStaff.Any(code => Ranks[code] == best);
	}
}
