using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Cch;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Cch;

public class CoachingCategoryItemMapConfiguration : IEntityTypeConfiguration<CoachingCategoryItemMap>
{
	public void Configure(EntityTypeBuilder<CoachingCategoryItemMap> builder)
	{
		builder.ToTable("CategoryItemMap", "cch");
		builder.HasKey(e => e.MapId).HasName("PK_CategoryItemMap");
		builder.Property(e => e.MapId).HasColumnName("MapId").ValueGeneratedOnAdd();
		builder.Property(e => e.CoachingCategoryId).HasColumnName("CoachingCategoryId");
		builder.Property(e => e.CoachingItemId).HasColumnName("CoachingItemId");
		builder.Property(e => e.DisplayOrder).HasColumnName("DisplayOrder");

		// Unique constraint in SQL: an item sits in a category once. Also serves "the items of a category".
		builder.HasIndex(e => new { e.CoachingCategoryId, e.CoachingItemId }).IsUnique()
			.HasDatabaseName("UQ_CategoryItemMap_Category_Item");
		// Serves the FK to Items ("the categories of an item").
		builder.HasIndex(e => e.CoachingItemId).HasDatabaseName("IX_CategoryItemMap_CoachingItemId");

		builder.HasOne(d => d.Category).WithMany(p => p.ItemMaps)
			.HasForeignKey(d => d.CoachingCategoryId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_CategoryItemMap_Categories");
		builder.HasOne(d => d.Item).WithMany(p => p.CategoryMaps)
			.HasForeignKey(d => d.CoachingItemId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_CategoryItemMap_Items");
	}
}
