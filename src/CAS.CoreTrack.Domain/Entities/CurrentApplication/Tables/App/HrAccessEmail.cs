using CAS.CoreTrack.Domain.Common;

namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.App;

/// <summary>
/// app.HrAccessEmails - the emails that count as HR for SFR3 Performance Evaluation (BR-PEV-011).
/// Email is unique among live rows and compared case-insensitively (the column carries
/// Latin1_General_CI_AS); the service trims it before saving. IsDeleted = removed from the list
/// (ADR 0002). CreatedAt has no DB default: the service sets it from IDateTimeProvider (ADR 0009).
/// </summary>
public class HrAccessEmail : IAuditableRecord
{
	public int HrAccessEmailId { get; set; }
	public string Email { get; set; } = null!;
	/// <summary>One of <see cref="HrAccessScopes"/> (CK_HrAccessEmails_Scope).</summary>
	public string Scope { get; set; } = null!;
	public bool IsDeleted { get; set; }
	public int? CreatedBy { get; set; }
	public DateTime CreatedAt { get; set; }
	public int? UpdatedBy { get; set; }
	public DateTime? UpdatedAt { get; set; }
}

/// <summary>The values CK_HrAccessEmails_Scope allows. Add here and to the CHECK together.</summary>
public static class HrAccessScopes
{
	public const string Sfr3Pev = "SFR3_PEV";
}
