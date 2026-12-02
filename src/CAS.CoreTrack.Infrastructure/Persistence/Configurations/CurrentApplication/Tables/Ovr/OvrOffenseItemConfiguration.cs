using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Ovr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Ovr;

public class OvrOffenseItemConfiguration : IEntityTypeConfiguration<OvrOffenseItem>
{
	public void Configure(EntityTypeBuilder<OvrOffenseItem> builder)
	{
		builder.ToTable("OffenseItems", "ovr");
		builder.HasKey(e => e.OffenseItemId).HasName("PK_OffenseItems");
		builder.Property(e => e.OffenseItemId).HasColumnName("OffenseItemId").ValueGeneratedOnAdd();
		builder.Property(e => e.ViolationTypeId).HasColumnName("ViolationTypeId");
		builder.Property(e => e.OffenseLevelId).HasColumnName("OffenseLevelId");
		builder.Property(e => e.OffenseCode).HasColumnName("OffenseCode").HasMaxLength(300).IsRequired();
		builder.Property(e => e.OffenseName).HasColumnName("OffenseName").HasMaxLength(300).IsRequired();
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

		// Unique constraint in SQL: one code per (violation, level). The two columns are nullable, and the SQL
		// Server provider would add an IS NOT NULL filter to a unique index over them; the constraint has none, so
		// the filter is cleared explicitly. Also serves "a violation + level's items" (the form cascade).
		builder.HasIndex(e => new { e.ViolationTypeId, e.OffenseLevelId, e.OffenseCode }).IsUnique()
			.HasFilter(null).HasDatabaseName("UQ_OffenseItems_Violation_Level_Code");
		// Serves the FK to OffenseLevels.
		builder.HasIndex(e => e.OffenseLevelId).HasDatabaseName("IX_OffenseItems_OffenseLevelId");

		builder.HasOne(d => d.OffenseLevel).WithMany()
			.HasForeignKey(d => d.OffenseLevelId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_OffenseItems_OffenseLevels");
		builder.HasOne(d => d.ViolationType).WithMany()
			.HasForeignKey(d => d.ViolationTypeId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_OffenseItems_ViolationTypes");
		// Composite FK: an item must sit on a pair the map allows (principal key = the map's unique pair). A NULL on
		// either column skips the check, as in the table.
		builder.HasOne(d => d.LevelMap).WithMany(p => p.OffenseItems)
			.HasForeignKey(d => new { d.ViolationTypeId, d.OffenseLevelId })
			.HasPrincipalKey(p => new { p.ViolationTypeId, p.OffenseLevelId })
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_OffenseItems_ViolationOffenseLevelMap");
	}
}
