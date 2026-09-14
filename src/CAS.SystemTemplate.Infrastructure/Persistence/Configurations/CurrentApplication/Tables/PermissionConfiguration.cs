using CAS.SystemTemplate.Domain.Entities.CurrentApplication.Tables;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.SystemTemplate.Infrastructure.Persistence.Configurations.CurrentApplication.Tables;

public class PermissionConfiguration : IEntityTypeConfiguration<Permission>
{
	public void Configure(EntityTypeBuilder<Permission> builder)
	{
		builder.ToTable("permissions");
		builder.HasKey(e => e.Id);
		builder.Property(e => e.Id).HasColumnName("id");
		// Mapped from "permission": the column keeps the table's noun, while the property
		// avoids reading as Permission.Permission at every call site.
		builder.Property(e => e.Name).IsRequired().HasMaxLength(100).HasColumnName("permission");
		builder.Property(e => e.Description).HasMaxLength(500).HasColumnName("description");
		builder.Property(e => e.IsActive).HasDefaultValue(true).HasColumnName("is_active");
		builder.HasIndex(e => e.Name).IsUnique().HasDatabaseName("UX_permissions_permission");
	}
}
