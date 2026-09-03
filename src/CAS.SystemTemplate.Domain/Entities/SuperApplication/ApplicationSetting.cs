namespace CAS.SystemTemplate.Domain.Entities.SuperApplication;

public class ApplicationSetting
{
	public int Id { get; set; }
	public string Name { get; set; } = null!;
	public string Value { get; set; } = null!;
	public bool IsActive { get; set; }
}