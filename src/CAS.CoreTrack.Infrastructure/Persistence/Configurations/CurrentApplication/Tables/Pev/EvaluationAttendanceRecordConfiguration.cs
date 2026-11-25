using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pev;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Pev;

public class EvaluationAttendanceRecordConfiguration : IEntityTypeConfiguration<EvaluationAttendanceRecord>
{
	public void Configure(EntityTypeBuilder<EvaluationAttendanceRecord> builder)
	{
		// Values of ScorecardAttendanceRemarks (Domain).
		builder.ToTable("AttendanceRecords", "pev", t =>
			t.HasCheckConstraint("CK_AttendanceRecords_AttendanceRemarks",
				"[AttendanceRemarks] IN (N'ABSENT', N'LATE', N'UNDERTIME')"));
		builder.HasKey(e => e.AttendanceRecordId).HasName("PK_AttendanceRecords");
		builder.Property(e => e.AttendanceRecordId).HasColumnName("AttendanceRecordId").ValueGeneratedOnAdd();
		builder.Property(e => e.EvaluationId).HasColumnName("EvaluationId");
		builder.Property(e => e.ShiftDate).HasColumnName("ShiftDate").HasColumnType("date");
		builder.Property(e => e.ShiftStart).HasColumnName("ShiftStart").HasColumnType("datetime");
		builder.Property(e => e.ShiftEnd).HasColumnName("ShiftEnd").HasColumnType("datetime");
		builder.Property(e => e.ClockIn).HasColumnName("ClockIn").HasColumnType("datetime");
		builder.Property(e => e.ClockOut).HasColumnName("ClockOut").HasColumnType("datetime");
		builder.Property(e => e.AttendanceRemarks).HasColumnName("AttendanceRemarks").HasMaxLength(50).IsRequired();
		builder.Property(e => e.Late).HasColumnName("Late").HasColumnType("time(0)");
		builder.Property(e => e.Undertime).HasColumnName("Undertime").HasColumnType("time(0)");
		builder.Property(e => e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();

		// Serves "an evaluation's attendance rows in shift order" and the remarks counts.
		builder.HasIndex(e => new { e.EvaluationId, e.ShiftDate }).HasDatabaseName("IX_AttendanceRecords_EvaluationId");

		builder.HasOne(d => d.Evaluation).WithMany(p => p.AttendanceRecords)
			.HasForeignKey(d => d.EvaluationId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_AttendanceRecords_Evaluations");
	}
}
