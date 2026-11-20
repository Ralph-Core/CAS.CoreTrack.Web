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

	/// <summary>BR-ACC-003: records about these types are visible only to higher ranks, Admin and HR.</summary>
	public static readonly IReadOnlySet<string> SeniorStaff = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
	{
		OperationsManager, BusinessProcessManager, SeniorTeamLead
	};
}
