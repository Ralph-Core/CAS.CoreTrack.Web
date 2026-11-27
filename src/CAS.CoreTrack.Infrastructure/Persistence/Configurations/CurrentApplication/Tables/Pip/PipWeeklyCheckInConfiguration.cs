using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pip;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Pip;

public class PipWeeklyCheckInConfiguration : IEntityTypeConfiguration<PipWeeklyCheckIn>
{
	public void Configure(EntityTypeBuilder<PipWeeklyCheckIn> builder)
	{
		builder.ToTable("WeeklyCheckInLogs", "pip", t =>
			t.HasCheckConstraint("CK_WeeklyCheckInLogs_Evaluation",
				"[EvaluationEnd] IS NULL OR [EvaluationStart] IS NULL OR [EvaluationEnd] >= [EvaluationStart]"));
		builder.HasKey(e => e.WeeklyCheckInId).HasName("PK_WeeklyCheckInLogs");
		// UNIQUE (WeeklyCheckInId, SessionId): the principal key of the composite FK from ReviewObjectiveRecords.
		builder.HasAlternateKey(e => new { e.WeeklyCheckInId, e.SessionId })
			.HasName("UQ_WeeklyCheckInLogs_CheckIn_Session");
		builder.Property(e => e.WeeklyCheckInId).HasColumnName("WeeklyCheckInId").ValueGeneratedOnAdd();
		builder.Property(e => e.SessionId).HasColumnName("SessionId");
		builder.Property(e => e.EmployeeId).HasColumnName("EmployeeId");
		builder.Property(e => e.ManagerId).HasColumnName("ManagerId");
		builder.Property(e => e.EvaluationStart).HasColumnName("EvaluationStart").HasColumnType("datetime");
		builder.Property(e => e.EvaluationEnd).HasColumnName("EvaluationEnd").HasColumnType("datetime");
		builder.Property(e => e.CheckInDate).HasColumnName("CheckInDate").HasColumnType("datetime");
		builder.Property(e => e.WeeklyCheckoutDate).HasColumnName("WeeklyCheckoutDate").HasColumnType("datetime");
		builder.Property(e => e.IsDeleted).HasColumnName("IsDeleted").HasDefaultValue(false).ValueGeneratedNever();
		builder.Property(e => e.CreatedBy).HasColumnName("CreatedBy");
		builder.Property(e => e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();
		builder.Property(e => e.UpdatedBy).HasColumnName("UpdatedBy");
		builder.Property(e => e.UpdatedAt).HasColumnName("UpdatedAt").HasColumnType("datetime")
			// Race guard (Plan 05 R2): every edit, acknowledgement and delete moves UpdatedAt, so
			// UPDATE ... WHERE UpdatedAt = <value read> loses (409) when another of them committed in between.
			.IsConcurrencyToken();

		// Serves "a PIP's check-ins" and the FK to Sessions.
		builder.HasIndex(e => e.SessionId).HasDatabaseName("IX_WeeklyCheckInLogs_SessionId");

		builder.HasOne(d => d.Session).WithMany(p => p.CheckIns)
			.HasForeignKey(d => d.SessionId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_WeeklyCheckInLogs_Sessions");
	}
}
