using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Ovr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Ovr;

public class OvrOffenseRecordConfiguration : IEntityTypeConfiguration<OvrOffenseRecord>
{
	public void Configure(EntityTypeBuilder<OvrOffenseRecord> builder)
	{
		builder.ToTable("OffenseRecords", "ovr");
		builder.HasKey(e => e.OffenseRecordId).HasName("PK_OffenseRecords");
		builder.Property(e => e.OffenseRecordId).HasColumnName("OffenseRecordId").ValueGeneratedOnAdd();
		builder.Property(e => e.ReportId).HasColumnName("ReportId");
		builder.Property(e => e.OffenseItemId).HasColumnName("OffenseItemId");
		builder.Property(e => e.Specifics).HasColumnName("Specifics").HasMaxLength(300);
		builder.Property(e => e.CreatedBy).HasColumnName("CreatedBy");
		builder.Property(e => e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();
		builder.Property(e => e.OffenseName).HasColumnName("OffenseName").HasMaxLength(300);
		builder.Property(e => e.OffenseLevelId).HasColumnName("OffenseLevelId");
		builder.Property(e => e.OffenseLevelName).HasColumnName("OffenseLevelName").HasMaxLength(300);

		// Unique constraint in SQL: one tick per (report, offense item). Also serves "a report's offenses".
		builder.HasIndex(e => new { e.ReportId, e.OffenseItemId }).IsUnique()
			.HasDatabaseName("UQ_OffenseRecords_Report_OffenseItem");
		// Serves the FK to OffenseItems.
		builder.HasIndex(e => e.OffenseItemId).HasDatabaseName("IX_OffenseRecords_OffenseItemId");
		// Serves the FK to OffenseLevels (the level snapshot).
		builder.HasIndex(e => e.OffenseLevelId).HasDatabaseName("IX_OffenseRecords_OffenseLevelId");

		builder.HasOne(d => d.Report).WithMany(p => p.OffenseRecords)
			.HasForeignKey(d => d.ReportId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_OffenseRecords_ViolationReports");
		builder.HasOne(d => d.OffenseItem).WithMany()
			.HasForeignKey(d => d.OffenseItemId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_OffenseRecords_OffenseItems");
		builder.HasOne(d => d.OffenseLevel).WithMany()
			.HasForeignKey(d => d.OffenseLevelId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_OffenseRecords_OffenseLevels");
	}
}
