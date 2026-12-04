namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pol;

/// <summary>
/// pol.DocumentManagementRoleMap - the management signers a document requires. No rows: the single role
/// 'Management' applies (Plan 06 R6). One row per (document, role).
/// </summary>
public class PolicyDocumentRoleMap
{
	public int MapId { get; set; }
	public int DocumentId { get; set; }
	public int ManagementRoleId { get; set; }

	public PolicyDocument Document { get; set; } = null!;
	public PolicyManagementRole ManagementRole { get; set; } = null!;
}
