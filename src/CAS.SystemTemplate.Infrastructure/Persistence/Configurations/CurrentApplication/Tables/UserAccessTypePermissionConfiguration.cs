using CAS.SystemTemplate.Domain.Entities.CurrentApplication.Tables;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.SystemTemplate.Infrastructure.Persistence.Configurations.CurrentApplication.Tables;

public class UserAccessTypePermissionConfiguration : IEntityTypeConfiguration<UserAccessTypePermission>
{
	public void Configure(EntityTypeBuilder<UserAccessTypePermission> builder)
	{
		builder.ToTable("user_access_type_permissions");
		builder.HasKey(e => e.Id);
		builder.Property(e => e.Id).HasColumnName("id");
		builder.Property(e => e.UserAccessTypeId).HasColumnName("user_access_type_id");
		builder.Property(e => e.PermissionId).HasColumnName("permission_id");
		builder.Property(e => e.IsActive).HasDefaultValue(true).HasColumnName("is_active");
		builder.HasIndex(e => new { e.UserAccessTypeId, e.PermissionId })
			.IsUnique().HasDatabaseName("UX_user_access_type_permissions");
		builder.HasOne(d => d.UserAccessType).WithMany()
			.HasForeignKey(d => d.UserAccessTypeId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_user_access_type_permissions_user_access_types");
		builder.HasOne(d => d.Permission).WithMany(p => p.UserAccessTypePermissions)
			.HasForeignKey(d => d.PermissionId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_user_access_type_permissions_permissions");
	}
}
