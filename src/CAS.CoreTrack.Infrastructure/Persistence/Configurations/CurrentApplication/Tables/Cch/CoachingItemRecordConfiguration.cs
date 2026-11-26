using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Cch;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Cch;

public class CoachingItemRecordConfiguration : IEntityTypeConfiguration<CoachingItemRecord>
{
	public void Configure(EntityTypeBuilder<CoachingItemRecord> builder)
	{
		builder.ToTable("ItemRecords", "cch");
		builder.HasKey(e => e.CoachingItemRecordId).HasName("PK_ItemRecords");
		builder.Property(e => e.CoachingItemRecordId).HasColumnName("CoachingItemRecordId").ValueGeneratedOnAdd();
		builder.Property(e => e.CoachingId).HasColumnName("CoachingId");
		builder.Property(e => e.CoachingCategoryId).HasColumnName("CoachingCategoryId");
		builder.Property(e => e.CoachingItemId).HasColumnName("CoachingItemId");
		builder.Property(e => e.Specifics).HasColumnName("Specifics").HasColumnType("nvarchar(max)");
		builder.Property(e => e.CreatedBy).HasColumnName("CreatedBy");
		// The service stamps CreatedAt from IDateTimeProvider (D6); the GETDATE() default is never used.
		builder.Property(e => e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();

		// Unique constraint in SQL: one tick per (log, category, item). Also serves "a log's ticks".
		builder.HasIndex(e => new { e.CoachingId, e.CoachingCategoryId, e.CoachingItemId }).IsUnique()
			.HasDatabaseName("UQ_ItemRecords_Session_Category_Item");
		// Serves the FK to Categories ("who was coached under a category").
		builder.HasIndex(e => e.CoachingCategoryId).HasDatabaseName("IX_ItemRecords_CoachingCategoryId");
		// Serves the FK to Items ("who was coached on X").
		builder.HasIndex(e => e.CoachingItemId).HasDatabaseName("IX_ItemRecords_CoachingItemId");

		builder.HasOne(d => d.Session).WithMany(p => p.ItemRecords)
			.HasForeignKey(d => d.CoachingId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_ItemRecords_Sessions");
		builder.HasOne(d => d.Category).WithMany()
			.HasForeignKey(d => d.CoachingCategoryId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_ItemRecords_Categories");
		builder.HasOne(d => d.Item).WithMany()
			.HasForeignKey(d => d.CoachingItemId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_ItemRecords_Items");
	}
}
