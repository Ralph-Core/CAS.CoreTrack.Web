namespace CAS.SystemTemplate.Application.Common.Interfaces;

public interface ICurrentUser
{
	int? UserId { get; }
	string? Email { get; }
	IReadOnlyCollection<string> Permissions { get; }
	bool HasPermission(string permission);
}
