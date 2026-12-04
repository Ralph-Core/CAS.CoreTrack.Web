using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pol;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Pol;

public class PolicyManagementRoleConfiguration : IEntityTypeConfiguration<PolicyManagementRole>
{
	public void Configure(EntityTypeBuilder<PolicyManagementRole> builder)
	{
		builder.ToTable("ManagementRoles", "pol");
		builder.HasKey(e => e.ManagementRoleId).HasName("PK_ManagementRoles");
		builder.Property(e => e.ManagementRoleId).HasColumnName("ManagementRoleId").ValueGeneratedOnAdd();
		builder.Property(e => e.RoleCode).HasColumnName("RoleCode").HasMaxLength(100).IsRequired();
		builder.Property(e => e.RoleLabel).HasColumnName("RoleLabel").HasMaxLength(300).IsRequired();
		builder.Property(e => e.TemplatePlaceholder).HasColumnName("TemplatePlaceholder").HasMaxLength(150).IsRequired();
		builder.Property(e => e.DisplayOrder).HasColumnName("DisplayOrder");
		builder.Property(e => e.IsActive).HasColumnName("IsActive").HasDefaultValue(true).ValueGeneratedNever();
		builder.Property(e => e.CreatedBy).HasColumnName("CreatedBy");
		builder.Property(e => e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();
		builder.Property(e => e.UpdatedBy).HasColumnName("UpdatedBy");
		builder.Property(e => e.UpdatedAt).HasColumnName("UpdatedAt").HasColumnType("datetime");

		// Unique constraints in SQL (not filtered, as deployed): a role code and a template token are used once.
		builder.HasIndex(e => e.RoleCode).IsUnique().HasDatabaseName("UQ_ManagementRoles_RoleCode");
		builder.HasIndex(e => e.TemplatePlaceholder).IsUnique().HasDatabaseName("UQ_ManagementRoles_TemplatePlaceholder");
	}
}
