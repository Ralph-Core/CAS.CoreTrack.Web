using CAS.SystemTemplate.Domain.Entities.CurrentApplication.Tables;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.SystemTemplate.Infrastructure.Persistence.Configurations.CurrentApplication.Tables;

public class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
	public void Configure(EntityTypeBuilder<Category> builder)
	{
		builder.ToTable("categories");
		builder.HasKey(e => e.Id);

		builder.Property(e => e.Id).HasColumnName("id");
		builder.Property(e => e.Name).IsRequired().HasMaxLength(150).HasColumnName("name");
		builder.Property(e => e.Description).HasMaxLength(500).HasColumnName("description");
		builder.Property(e => e.IsActive).HasDefaultValue(true).HasColumnName("is_active");
		builder.Property(e => e.CreatedAt).HasColumnType("datetime").HasColumnName("created_at");
		builder.Property(e => e.CreatedBy).HasMaxLength(50).HasColumnName("created_by");
		builder.Property(e => e.UpdatedAt).HasColumnType("datetime").HasColumnName("updated_at");
		builder.Property(e => e.UpdatedBy).HasMaxLength(50).HasColumnName("updated_by");

		builder.HasIndex(e => e.Name).IsUnique().HasDatabaseName("UX_categories_name");
	}
}
