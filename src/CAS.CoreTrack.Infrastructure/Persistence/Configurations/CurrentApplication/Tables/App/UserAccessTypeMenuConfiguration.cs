using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.App;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.App;

public class UserAccessTypeMenuConfiguration : IEntityTypeConfiguration<UserAccessTypeMenu>
{
	public void Configure(EntityTypeBuilder<UserAccessTypeMenu> builder)
	{
		builder.ToTable("UserAccessTypeMenus", "app");
		builder.HasKey(e => e.UserAccessTypeMenuId).HasName("PK_UserAccessTypeMenus");
		builder.Property(e => e.UserAccessTypeMenuId).HasColumnName("UserAccessTypeMenuId").ValueGeneratedOnAdd();
		builder.Property(e => e.UserAccessTypeId).HasColumnName("UserAccessTypeId");
		builder.Property(e => e.MenuId).HasColumnName("MenuId");
		builder.Property(e => e.IsActive).HasColumnName("IsActive").HasDefaultValue(true).ValueGeneratedNever();
		builder.Property(e => e.CreatedBy).HasColumnName("CreatedBy");
		// Not IAuditableRecord, so SystemMenuService.NewGrant stamps CreatedAt with IDateTimeProvider.Now.
		// ValueGeneratedNever: EF always sends that value. The GETDATE() default runs in the server's
		// time zone (UTC-8), never Manila, so it must never fill the column (ADR 0008).
		builder.Property(e => e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();

		// Unique constraint in SQL: a menu is mapped once per type.
		builder.HasIndex(e => new { e.UserAccessTypeId, e.MenuId }).IsUnique().HasDatabaseName("UQ_UserAccessTypeMenus_Type_Menu");
		// Serves the FK and "which types see this menu".
		builder.HasIndex(e => e.MenuId).HasDatabaseName("IX_UserAccessTypeMenus_MenuId");

		builder.HasOne(d => d.UserAccessType).WithMany(p => p.UserAccessTypeMenus)
			.HasForeignKey(d => d.UserAccessTypeId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_UserAccessTypeMenus_UserAccessTypes");
		builder.HasOne(d => d.Menu).WithMany(p => p.UserAccessTypeMenus)
			.HasForeignKey(d => d.MenuId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_UserAccessTypeMenus_SystemMenus");
	}
}
