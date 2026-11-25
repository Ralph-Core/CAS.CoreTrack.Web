namespace CAS.CoreTrack.Application.Common.Access;

/// <summary>
/// A named set of departments a <see cref="ScopePolicy.DepartmentLimits"/> entry narrows an access
/// type's reach to. The set itself is data (a setting), resolved per request by
/// <see cref="IRecordDepartmentSets"/>, so a policy stays a constant.
/// </summary>
public enum RecordDepartmentSet
{
	/// <summary>
	/// BR-PEV-011 / BR-SCR-003: the departments the SFR3 Performance Metrics card applies to under the
	/// current SFR3-metrics setting (scr.DepartmentScoreSourceMap; department 19 when nothing is mapped).
	/// </summary>
	Sfr3Metrics
}

/// <summary>Resolves a <see cref="RecordDepartmentSet"/> to department ids for the record scope (ADR 0006).</summary>
public interface IRecordDepartmentSets
{
	/// <summary>The department ids in the set now. Empty = the set reaches no record.</summary>
	Task<IReadOnlySet<int>> GetAsync(RecordDepartmentSet set, CancellationToken ct = default);
}
