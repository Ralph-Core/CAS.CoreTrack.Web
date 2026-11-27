namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pip;

/// <summary>
/// pip.Issues - a performance issue on a PIP; Issue and IssueDetails are sanitised rich text. No IsDeleted: on edit
/// the issue set is replaced. CreatedAt is set by the service (D6), never by the GETDATE() default.
/// </summary>
public class PipIssue
{
	public int IssueId { get; set; }
	public int SessionId { get; set; }

	// Issue
	public string Issue { get; set; } = null!;
	public string? IssueDetails { get; set; }

	public DateTime CreatedAt { get; set; }

	public PipSession Session { get; set; } = null!;
}
