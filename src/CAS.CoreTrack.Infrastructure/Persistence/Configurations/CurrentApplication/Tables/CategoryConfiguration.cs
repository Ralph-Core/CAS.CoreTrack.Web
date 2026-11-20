using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables;

public class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
	public void Configure(EntityTypeBuilder<Category> builder)
	{
		builder.ToTable("categories");
		builder.HasKey(e => e.Id);

		builder.Property(e => e.Id).HasColumnName("id");
		builder.Property(e => e.Name).IsRequired().HasMaxLength(150).HasColumnName("name");
		builder.Property(e => e.Description).HasMaxLength(500).HasColumnName("description");
		builder.Property(e => e.IsActive).HasColumnName("is_active");
		builder.Property(e => e.CreatedAt).HasColumnType("datetime").HasColumnName("created_at");
		// INT since the IAuditableRecord merge (ADR 0005). The template dbo script still declares these
		// NVARCHAR(50); the sample module is removed in Task 12 rather than migrated.
		builder.Property(e => e.CreatedBy).HasColumnName("created_by");
		builder.Property(e => e.UpdatedAt).HasColumnType("datetime").HasColumnName("updated_at");
		builder.Property(e => e.UpdatedBy).HasColumnName("updated_by");

		// Filtered to active rows so a deactivated name can be reused; the guard in
		// CategoryService.CreateAsync/UpdateAsync is scoped to match.
		builder.HasIndex(e => e.Name)
			.IsUnique()
			.HasFilter("[is_active] = 1")
			.HasDatabaseName("UX_categories_name");
	}
}
