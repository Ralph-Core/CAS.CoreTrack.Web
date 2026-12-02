namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Ovr;

/// <summary>
/// ovr.ViolationOffenseLevelSanctionMap - sanctions offered for a violation + level. The (ViolationTypeId,
/// OffenseLevelId) pair must exist in ViolationOffenseLevelMap (composite FK); one row per sanction per pair
/// (UQ_ViolationOffenseLevelSanctionMap_Violation_Level_Sanction). No audit columns, no IsActive.
/// </summary>
public class OvrViolationOffenseLevelSanctionMap
{
	public int MapId { get; set; }
	public int ViolationTypeId { get; set; }
	public int OffenseLevelId { get; set; }
	public int SanctionTypeId { get; set; }

	public OvrViolationOffenseLevelMap LevelMap { get; set; } = null!;
	public OvrSanctionType SanctionType { get; set; } = null!;
}
