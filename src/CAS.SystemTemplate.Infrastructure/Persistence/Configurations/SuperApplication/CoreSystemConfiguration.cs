using CAS.SystemTemplate.Domain.Entities.SuperApplication;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.SystemTemplate.Infrastructure.Persistence.Configurations.SuperApplication;

public class CoreSystemConfiguration : IEntityTypeConfiguration<CoreSystem>
{
	public void Configure(EntityTypeBuilder<CoreSystem> builder)
	{
		builder.ToTable("core_systems");
		builder.HasKey(e => e.SystemId);
		builder.Property(e => e.SystemId).HasColumnName("system_id");
		builder.Property(e => e.SystemName).IsRequired().HasMaxLength(200).HasColumnName("system_name");
		builder.Property(e => e.Description).HasColumnName("description");
		builder.Property(e => e.SystemUrl).HasColumnName("system_url");
		builder.Property(e => e.SystemIcon).HasColumnName("system_icon");
		builder.Property(e => e.CreatedBy).IsRequired().HasMaxLength(50).HasColumnName("created_by");
		builder.Property(e => e.CreatedDate).HasColumnType("datetime").HasColumnName("created_date");
	}
}
