using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Ovr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Ovr;

public class OvrSanctionRecordConfiguration : IEntityTypeConfiguration<OvrSanctionRecord>
{
	public void Configure(EntityTypeBuilder<OvrSanctionRecord> builder)
	{
		builder.ToTable("SanctionRecords", "ovr");
		builder.HasKey(e => e.SanctionRecordId).HasName("PK_SanctionRecords");
		builder.Property(e => e.SanctionRecordId).HasColumnName("SanctionRecordId").ValueGeneratedOnAdd();
		builder.Property(e => e.ReportId).HasColumnName("ReportId");
		builder.Property(e => e.SanctionTypeId).HasColumnName("SanctionTypeId");
		builder.Property(e => e.CreatedBy).HasColumnName("CreatedBy");
		builder.Property(e => e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();
		builder.Property(e => e.SanctionName).HasColumnName("SanctionName").HasMaxLength(300);

		// Unique constraint in SQL: one row per (report, sanction). Also serves "a report's sanctions".
		builder.HasIndex(e => new { e.ReportId, e.SanctionTypeId }).IsUnique()
			.HasDatabaseName("UQ_SanctionRecords_Report_Sanction");
		// Serves the FK to SanctionTypes.
		builder.HasIndex(e => e.SanctionTypeId).HasDatabaseName("IX_SanctionRecords_SanctionTypeId");

		builder.HasOne(d => d.Report).WithMany(p => p.SanctionRecords)
			.HasForeignKey(d => d.ReportId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_SanctionRecords_ViolationReports");
		builder.HasOne(d => d.SanctionType).WithMany()
			.HasForeignKey(d => d.SanctionTypeId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_SanctionRecords_SanctionTypes");
	}
}
