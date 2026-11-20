using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.App;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.App;

public class SystemMenuConfiguration : IEntityTypeConfiguration<SystemMenu>
{
	public void Configure(EntityTypeBuilder<SystemMenu> builder)
	{
		builder.ToTable("SystemMenus", "app", t =>
			t.HasCheckConstraint("CK_SystemMenus_NotOwnParent", "[ParentMenuId] IS NULL OR [ParentMenuId] <> [MenuId]"));
		builder.HasKey(e => e.MenuId).HasName("PK_SystemMenus");
		builder.Property(e => e.MenuId).HasColumnName("MenuId").ValueGeneratedOnAdd();
		builder.Property(e => e.ParentMenuId).HasColumnName("ParentMenuId");
		builder.Property(e => e.MenuName).HasColumnName("MenuName").HasMaxLength(100).IsRequired();
		builder.Property(e => e.MenuPath).HasColumnName("MenuPath").HasMaxLength(200).IsRequired();
		builder.Property(e => e.MenuIcon).HasColumnName("MenuIcon").HasMaxLength(100);
		builder.Property(e => e.IsParent).HasColumnName("IsParent").HasDefaultValue(false);
		builder.Property(e => e.IsSubParent).HasColumnName("IsSubParent").HasDefaultValue(false);
		builder.Property(e => e.DisplayOrder).HasColumnName("DisplayOrder");
		builder.Property(e => e.IsActive).HasColumnName("IsActive").HasDefaultValue(true).ValueGeneratedNever();
		builder.Property(e => e.CreatedBy).HasColumnName("CreatedBy");
		builder.Property(e => e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();
		builder.Property(e => e.UpdatedBy).HasColumnName("UpdatedBy");
		builder.Property(e => e.UpdatedAt).HasColumnName("UpdatedAt").HasColumnType("datetime");

		// Serves "children of a menu in display order" (menu tree load) and the parent FK.
		builder.HasIndex(e => new { e.ParentMenuId, e.DisplayOrder }).HasDatabaseName("IX_SystemMenus_ParentMenuId");

		builder.HasOne(d => d.ParentMenu).WithMany(p => p.Children)
			.HasForeignKey(d => d.ParentMenuId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_SystemMenus_ParentMenu");
	}
}
