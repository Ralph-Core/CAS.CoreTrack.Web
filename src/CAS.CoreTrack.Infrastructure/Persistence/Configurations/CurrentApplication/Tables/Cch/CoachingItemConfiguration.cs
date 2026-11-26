using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Cch;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Cch;

public class CoachingItemConfiguration : IEntityTypeConfiguration<CoachingItem>
{
	public void Configure(EntityTypeBuilder<CoachingItem> builder)
	{
		builder.ToTable("Items", "cch");
		builder.HasKey(e => e.CoachingItemId).HasName("PK_Items");
		builder.Property(e => e.CoachingItemId).HasColumnName("CoachingItemId").ValueGeneratedOnAdd();
		builder.Property(e => e.CoachingCategoryId).HasColumnName("CoachingCategoryId");
		builder.Property(e => e.ItemCode).HasColumnName("ItemCode").HasMaxLength(300).IsRequired();
		builder.Property(e => e.ItemName).HasColumnName("ItemName").HasMaxLength(300).IsRequired();
		builder.Property(e => e.Description).HasColumnName("Description").HasColumnType("nvarchar(max)");
		builder.Property(e => e.RequiresExplanation).HasColumnName("RequiresExplanation")
			.HasDefaultValue(false).ValueGeneratedNever();
		builder.Property(e => e.DisplayOrder).HasColumnName("DisplayOrder");
		builder.Property(e => e.IsActive).HasColumnName("IsActive").HasDefaultValue(true).ValueGeneratedNever();
		builder.Property(e => e.CreatedBy).HasColumnName("CreatedBy");
		builder.Property(e => e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();
		builder.Property(e => e.UpdatedBy).HasColumnName("UpdatedBy");
		builder.Property(e => e.UpdatedAt).HasColumnName("UpdatedAt").HasColumnType("datetime");

		// Unique constraint in SQL (not filtered, as deployed): an item code is used once.
		builder.HasIndex(e => e.ItemCode).IsUnique().HasDatabaseName("UQ_Items_ItemCode");
		// Serves the form ("the items of a category") and the FK to Categories.
		builder.HasIndex(e => e.CoachingCategoryId).HasDatabaseName("IX_Items_CoachingCategoryId");

		builder.HasOne(d => d.Category).WithMany(p => p.Items)
			.HasForeignKey(d => d.CoachingCategoryId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_Items_Categories");
	}
}
