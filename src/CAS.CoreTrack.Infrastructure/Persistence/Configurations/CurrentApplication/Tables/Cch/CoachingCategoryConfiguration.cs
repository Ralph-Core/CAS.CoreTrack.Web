using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Cch;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Cch;

public class CoachingCategoryConfiguration : IEntityTypeConfiguration<CoachingCategory>
{
	public void Configure(EntityTypeBuilder<CoachingCategory> builder)
	{
		builder.ToTable("Categories", "cch");
		builder.HasKey(e => e.CoachingCategoryId).HasName("PK_Categories");
		builder.Property(e => e.CoachingCategoryId).HasColumnName("CoachingCategoryId").ValueGeneratedOnAdd();
		builder.Property(e => e.CategoryCode).HasColumnName("CategoryCode").HasMaxLength(300).IsRequired();
		builder.Property(e => e.CategoryName).HasColumnName("CategoryName").HasMaxLength(300).IsRequired();
		builder.Property(e => e.Description).HasColumnName("Description").HasColumnType("nvarchar(max)");
		builder.Property(e => e.DisplayOrder).HasColumnName("DisplayOrder");
		builder.Property(e => e.IsActive).HasColumnName("IsActive").HasDefaultValue(true).ValueGeneratedNever();
		builder.Property(e => e.CreatedBy).HasColumnName("CreatedBy");
		builder.Property(e => e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();
		builder.Property(e => e.UpdatedBy).HasColumnName("UpdatedBy");
		builder.Property(e => e.UpdatedAt).HasColumnName("UpdatedAt").HasColumnType("datetime");

		// Unique constraint in SQL (not filtered, as deployed): a category code is used once. Serves "category by code".
		builder.HasIndex(e => e.CategoryCode).IsUnique().HasDatabaseName("UQ_Categories_CategoryCode");
	}
}
