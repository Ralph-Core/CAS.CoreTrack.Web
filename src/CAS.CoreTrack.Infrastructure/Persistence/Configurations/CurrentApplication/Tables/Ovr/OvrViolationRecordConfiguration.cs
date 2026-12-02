using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Ovr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Ovr;

public class OvrViolationRecordConfiguration : IEntityTypeConfiguration<OvrViolationRecord>
{
	public void Configure(EntityTypeBuilder<OvrViolationRecord> builder)
	{
		builder.ToTable("ViolationRecords", "ovr");
		builder.HasKey(e => e.ViolationRecordId).HasName("PK_ViolationRecords");
		builder.Property(e => e.ViolationRecordId).HasColumnName("ViolationRecordId").ValueGeneratedOnAdd();
		builder.Property(e => e.ReportId).HasColumnName("ReportId");
		builder.Property(e => e.ViolationTypeId).HasColumnName("ViolationTypeId");
		builder.Property(e => e.Specifics).HasColumnName("Specifics").HasMaxLength(500);
		builder.Property(e => e.CreatedBy).HasColumnName("CreatedBy");
		// The service stamps CreatedAt (Manila time); the GETDATE() default is never used.
		builder.Property(e => e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();
		builder.Property(e => e.ViolationName).HasColumnName("ViolationName").HasMaxLength(300);

		// Unique constraint in SQL: one tick per (report, violation). Also serves "a report's violations".
		builder.HasIndex(e => new { e.ReportId, e.ViolationTypeId }).IsUnique()
			.HasDatabaseName("UQ_ViolationRecords_Report_Violation");
		// Serves the FK to ViolationTypes ("reports with violation X").
		builder.HasIndex(e => e.ViolationTypeId).HasDatabaseName("IX_ViolationRecords_ViolationTypeId");

		builder.HasOne(d => d.Report).WithMany(p => p.ViolationRecords)
			.HasForeignKey(d => d.ReportId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_ViolationRecords_ViolationReports");
		builder.HasOne(d => d.ViolationType).WithMany()
			.HasForeignKey(d => d.ViolationTypeId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_ViolationRecords_ViolationTypes");
	}
}
