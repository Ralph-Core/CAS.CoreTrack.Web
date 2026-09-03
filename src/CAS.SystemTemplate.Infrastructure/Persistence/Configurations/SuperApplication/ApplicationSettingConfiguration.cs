using CAS.SystemTemplate.Domain.Entities.SuperApplication;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.SystemTemplate.Infrastructure.Persistence.Configurations.SuperApplication;

public class ApplicationSettingConfiguration : IEntityTypeConfiguration<ApplicationSetting>
{
	public void Configure(EntityTypeBuilder<ApplicationSetting> builder)
	{
		builder.ToTable("application_settings");
		builder.HasKey(e => e.Id);
		builder.Property(e => e.Id).HasColumnName("id");
		builder.Property(e => e.Name).IsRequired().HasMaxLength(200).HasColumnName("name");
		builder.Property(e => e.Value).IsRequired().HasColumnName("value");
		builder.Property(e => e.IsActive).HasDefaultValue(true).HasColumnName("is_active");
	}
}
