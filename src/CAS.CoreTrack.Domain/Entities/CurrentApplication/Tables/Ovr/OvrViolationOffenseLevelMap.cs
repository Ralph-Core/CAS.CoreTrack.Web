namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Ovr;

/// <summary>
/// ovr.ViolationOffenseLevelMap - which levels a violation offers. One row per (ViolationTypeId, OffenseLevelId)
/// (UQ_ViolationOffenseLevelMap_Violation_Level). That pair is also the principal (alternate) key of the composite
/// FKs from OffenseItems and ViolationOffenseLevelSanctionMap, so an item or a sanction rule can only sit on a pair
/// the map allows (the form cascade). No audit columns, no IsActive.
/// </summary>
public class OvrViolationOffenseLevelMap
{
	public int MapId { get; set; }
	public int ViolationTypeId { get; set; }
	public int OffenseLevelId { get; set; }

	public OvrViolationType ViolationType { get; set; } = null!;
	public OvrOffenseLevel OffenseLevel { get; set; } = null!;
	public ICollection<OvrOffenseItem> OffenseItems { get; set; } = new List<OvrOffenseItem>();
	public ICollection<OvrViolationOffenseLevelSanctionMap> SanctionMaps { get; set; } = new List<OvrViolationOffenseLevelSanctionMap>();
}
