using static CAS.CoreTrack.Application.Common.Access.AccessTypeCodes;

namespace CAS.CoreTrack.Application.Common.Access;

/// <summary>The record-scope policies, one per RBAC matrix (ADR 0006). Later plans add Policies, SFR3 and EVR.</summary>
public static class ScopePolicies
{
	/// <summary>
	/// Scorecard, Performance Evaluation, Coaching, PIP and OVR (business-rules-reference §0,
	/// RBAC matrix of 2026-10-14; BR-ACC-001…006, BR-SIG-002).
	/// </summary>
	public static readonly ScopePolicy EmployeeRecord = new()
	{
		// BR-ACC-001: STL reach is own team + sub-team, decided by Ralph 2026-11-20.
		Reach = new Dictionary<string, RecordReach>
		{
			[Admin] = RecordReach.All,
			[OperationsManager] = RecordReach.All,
			[BusinessProcessManager] = RecordReach.All,
			[HrPersonnel] = RecordReach.All,
			[DepartmentLead] = RecordReach.Department,
			[SeniorTeamLead] = RecordReach.TeamAndSubTeam,
			[TeamLead] = RecordReach.Team,
			[Agent] = RecordReach.Own
		},
		// BR-ACC-001: HR Personnel views all, read-only.
		ReadOnlyTypes = ScopePolicy.Types(HrPersonnel),
		// BR-ACC-003
		SeniorStaffOverlay = true,
		// BR-ACC-004
		NoSelfRecords = true,
		// BR-ACC-001: create is Admin, OM, BPM, DL, STL and TL.
		CreateTypes = ScopePolicy.Types(Admin, OperationsManager, BusinessProcessManager,
			DepartmentLead, SeniorTeamLead, TeamLead),
		// BR-SIG-002: edit any until signed / own until signed.
		EditUntilSignedTypes = ScopePolicy.Types(Admin, OperationsManager, BusinessProcessManager),
		EditOwnUntilSignedTypes = ScopePolicy.Types(DepartmentLead, SeniorTeamLead, TeamLead),
		// BR-SIG-002: delete any even signed / own unsigned only.
		DeleteSignedTypes = ScopePolicy.Types(Admin, OperationsManager, BusinessProcessManager),
		DeleteOwnUnsignedTypes = ScopePolicy.Types(DepartmentLead, SeniorTeamLead, TeamLead)
	};

	/// <summary>
	/// Performance Evaluation: <see cref="EmployeeRecord"/>'s matrix, except that HR Personnel reaches
	/// only evaluations whose STORED department is SFR3-mapped (BR-PEV-011; decision #2 / design D2),
	/// read-only, Pending included (decision #5). One policy with the HR narrowing inside (the plan's
	/// <c>PerformanceEvaluationHr</c>): a real HR_PERSONNEL holder, an HR-list email and an Admin
	/// previewing HR all hold the same code, so they all get it. Lists must name the department column
	/// (<c>ApplyAsync(query, policy, e =&gt; e.EmployeeId, e =&gt; e.DepartmentId)</c>).
	/// </summary>
	public static readonly ScopePolicy PerformanceEvaluation = EmployeeRecord with
	{
		DepartmentLimits = new Dictionary<string, RecordDepartmentSet>
		{
			// BR-PEV-011: HR sees SFR3 evaluations only.
			[HrPersonnel] = RecordDepartmentSet.Sfr3Metrics
		}
	};
}
