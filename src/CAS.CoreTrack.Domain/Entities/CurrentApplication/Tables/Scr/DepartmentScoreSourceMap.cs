namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Scr;

/// <summary>
/// scr.DepartmentScoreSourceMap - which departments pull which score sources (seeded: department 19
/// pulls both SFR3 sources). No audit columns in the table. No FK on DepartmentId: department data
/// lives outside scr. With no rows for a department, no SFR3 scores are shown.
/// </summary>
public class DepartmentScoreSourceMap
{
	public int MapId { get; set; }
	public int DepartmentId { get; set; }
	public int ScoreSourceId { get; set; }

	public ScoreSource ScoreSource { get; set; } = null!;
}
