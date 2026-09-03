using CAS.SystemTemplate.Domain.Entities.CurrentApplication.Tables;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.SystemTemplate.Infrastructure.Persistence.Configurations.CurrentApplication.Tables;

public class SystemSettingConfiguration : IEntityTypeConfiguration<SystemSetting>
{
	public void Configure(EntityTypeBuilder<SystemSetting> builder)
	{
		builder.ToTable("system_settings");
		builder.HasKey(e => e.Id);
		builder.Property(e => e.Id).HasColumnName("id");
		builder.Property(e => e.SettingKey).IsRequired().HasMaxLength(100).HasColumnName("setting_key");
		builder.Property(e => e.SettingValue).HasColumnName("setting_value");
		builder.Property(e => e.Description).HasMaxLength(500).HasColumnName("description");
		builder.Property(e => e.UpdatedAt).HasColumnType("datetime").HasColumnName("updated_at");
		builder.Property(e => e.UpdatedByUserId).HasColumnName("updated_by_user_id");
		builder.HasIndex(e => e.SettingKey).IsUnique().HasDatabaseName("UX_system_settings_setting_key");
	}
}
