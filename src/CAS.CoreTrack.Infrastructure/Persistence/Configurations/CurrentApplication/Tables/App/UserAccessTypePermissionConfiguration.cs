using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.App;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.App;

public class UserAccessTypePermissionConfiguration : IEntityTypeConfiguration<UserAccessTypePermission>
{
	public void Configure(EntityTypeBuilder<UserAccessTypePermission> builder)
	{
		builder.ToTable("UserAccessTypePermissions", "app");
		builder.HasKey(e => e.UserAccessTypePermissionId).HasName("PK_UserAccessTypePermissions");
		builder.Property(e => e.UserAccessTypePermissionId).HasColumnName("UserAccessTypePermissionId").ValueGeneratedOnAdd();
		builder.Property(e => e.UserAccessTypeId).HasColumnName("UserAccessTypeId");
		builder.Property(e => e.PermissionId).HasColumnName("PermissionId");
		builder.Property(e => e.IsActive).HasColumnName("IsActive").HasDefaultValue(true).ValueGeneratedNever();
		builder.Property(e => e.CreatedBy).HasColumnName("CreatedBy");
		builder.Property(e => e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();
		builder.Property(e => e.UpdatedBy).HasColumnName("UpdatedBy");
		builder.Property(e => e.UpdatedAt).HasColumnName("UpdatedAt").HasColumnType("datetime");

		// Unique constraint in SQL: a permission is granted once per type.
		builder.HasIndex(e => new { e.UserAccessTypeId, e.PermissionId }).IsUnique()
			.HasDatabaseName("UQ_UserAccessTypePermissions_Type_Permission");
		// Serves "which types hold this permission" and the FK to Permissions.
		builder.HasIndex(e => e.PermissionId).HasDatabaseName("IX_UserAccessTypePermissions_PermissionId");

		builder.HasOne(d => d.UserAccessType).WithMany(p => p.UserAccessTypePermissions)
			.HasForeignKey(d => d.UserAccessTypeId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_UserAccessTypePermissions_UserAccessTypes");
		builder.HasOne(d => d.Permission).WithMany(p => p.UserAccessTypePermissions)
			.HasForeignKey(d => d.PermissionId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_UserAccessTypePermissions_Permissions");
	}
}
