namespace CAS.SystemTemplate.Domain.Entities.SuperApplication;

public class UserType
{
	public int Id { get; set; }
	public string UserTypeName { get; set; } = null!;
	public ICollection<LoginCredential> LoginCredentials { get; set; } = [];
}