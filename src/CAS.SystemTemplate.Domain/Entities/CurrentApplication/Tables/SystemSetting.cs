namespace CAS.SystemTemplate.Domain.Entities.CurrentApplication.Tables;

public class SystemSetting
{
	public int Id { get; set; }
	public string SettingKey { get; set; } = null!;
	public string? SettingValue { get; set; }
	public string? Description { get; set; }
	public DateTime UpdatedAt { get; set; }
	public int? UpdatedByUserId { get; set; }
}