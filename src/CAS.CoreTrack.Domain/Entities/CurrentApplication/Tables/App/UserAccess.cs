using CAS.CoreTrack.Domain.Common;

namespace CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.App;

/// <summary>app.UserAccess - the access types a user holds (can be several).</summary>
public class UserAccess : IAuditableRecord
{
	public int UserAccessId { get; set; }
	public int UserId { get; set; }
	public int UserAccessTypeId { get; set; }
	public bool IsActive { get; set; } = true;
	public int? CreatedBy { get; set; }
	public DateTime CreatedAt { get; set; }
	public int? UpdatedBy { get; set; }
	public DateTime? UpdatedAt { get; set; }

	public UserAccessType UserAccessType { get; set; } = null!;
}
