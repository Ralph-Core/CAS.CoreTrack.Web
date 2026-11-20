using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables;

public class ItemConfiguration : IEntityTypeConfiguration<Item>
{
	public void Configure(EntityTypeBuilder<Item> builder)
	{
		builder.ToTable("items");
		builder.HasKey(e => e.Id);

		builder.Property(e => e.Id).HasColumnName("id");
		builder.Property(e => e.Name).IsRequired().HasMaxLength(200).HasColumnName("name");
		builder.Property(e => e.Description).HasMaxLength(1000).HasColumnName("description");
		builder.Property(e => e.CategoryId).HasColumnName("category_id");
		builder.Property(e => e.UnitPrice).HasColumnType("decimal(18,2)").HasColumnName("unit_price");
		builder.Property(e => e.Quantity).HasColumnName("quantity");
		builder.Property(e => e.Status).HasConversion<int>().HasColumnName("status");
		builder.Property(e => e.IsActive).HasColumnName("is_active");
		builder.Property(e => e.CreatedAt).HasColumnType("datetime").HasColumnName("created_at");
		// INT since the IAuditableRecord merge (ADR 0005). The template dbo script still declares these
		// NVARCHAR(50); the sample module is removed in Task 12 rather than migrated.
		builder.Property(e => e.CreatedBy).HasColumnName("created_by");
		builder.Property(e => e.UpdatedAt).HasColumnType("datetime").HasColumnName("updated_at");
		builder.Property(e => e.UpdatedBy).HasColumnName("updated_by");

		builder.HasOne(e => e.Category)
			.WithMany(c => c.Items)
			.HasForeignKey(e => e.CategoryId)
			.OnDelete(DeleteBehavior.Restrict)
			.HasConstraintName("FK_items_categories");
	}
}
