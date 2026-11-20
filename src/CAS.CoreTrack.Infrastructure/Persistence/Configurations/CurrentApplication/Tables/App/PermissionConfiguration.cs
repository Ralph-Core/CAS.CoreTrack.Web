using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.App;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.App;

public class PermissionConfiguration : IEntityTypeConfiguration<Permission>
{
	public void Configure(EntityTypeBuilder<Permission> builder)
	{
		builder.ToTable("Permissions", "app");
		builder.HasKey(e => e.PermissionId).HasName("PK_Permissions");
		builder.Property(e => e.PermissionId).HasColumnName("PermissionId").ValueGeneratedOnAdd();
		builder.Property(e => e.PermissionCode).HasColumnName("PermissionCode").HasMaxLength(100).IsRequired();
		builder.Property(e => e.Description).HasColumnName("Description").HasMaxLength(500);
		builder.Property(e => e.IsActive).HasColumnName("IsActive").HasDefaultValue(true).ValueGeneratedNever();
		builder.Property(e => e.CreatedBy).HasColumnName("CreatedBy");
		builder.Property(e => e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();
		builder.Property(e => e.UpdatedBy).HasColumnName("UpdatedBy");
		builder.Property(e => e.UpdatedAt).HasColumnName("UpdatedAt").HasColumnType("datetime");

		// Unique constraint in SQL: permission codes ('coaching.view', ...) are unique.
		builder.HasIndex(e => e.PermissionCode).IsUnique().HasDatabaseName("UQ_Permissions_PermissionCode");
	}
}
