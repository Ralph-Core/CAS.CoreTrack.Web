using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pip;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Pip;

public class PipObjectiveRecordConfiguration : IEntityTypeConfiguration<PipObjectiveRecord>
{
	public void Configure(EntityTypeBuilder<PipObjectiveRecord> builder)
	{
		builder.ToTable("ReviewObjectiveRecords", "pip");
		builder.HasKey(e => e.ObjectiveRecordId).HasName("PK_ReviewObjectiveRecords");
		builder.Property(e => e.ObjectiveRecordId).HasColumnName("ObjectiveRecordId").ValueGeneratedOnAdd();
		builder.Property(e => e.SessionId).HasColumnName("SessionId");
		builder.Property(e => e.WeeklyCheckInId).HasColumnName("WeeklyCheckInId");
		builder.Property(e => e.ObjectiveId).HasColumnName("ObjectiveId");
		// Snapshot of the objective name at save (BR-PIP-003): a rename does not change printed check-ins.
		builder.Property(e => e.ObjectiveName).HasColumnName("ObjectiveName").HasMaxLength(500);
		builder.Property(e => e.Notes).HasColumnName("Notes").HasColumnType("nvarchar(max)");
		builder.Property(e => e.CreatedBy).HasColumnName("CreatedBy");
		builder.Property(e => e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();
		builder.Property(e => e.UpdatedBy).HasColumnName("UpdatedBy");
		builder.Property(e => e.UpdatedAt).HasColumnName("UpdatedAt").HasColumnType("datetime");

		// Unique constraint in SQL: one note per objective per check-in. Also serves "a check-in's notes".
		builder.HasIndex(e => new { e.WeeklyCheckInId, e.ObjectiveId }).IsUnique()
			.HasDatabaseName("UQ_ReviewObjectiveRecords_CheckIn_Objective");
		// Serves the FK to Sessions ("notes of a PIP").
		builder.HasIndex(e => e.SessionId).HasDatabaseName("IX_ReviewObjectiveRecords_SessionId");
		// Serves the FK to ReviewObjectives ("notes on an objective").
		builder.HasIndex(e => e.ObjectiveId).HasDatabaseName("IX_ReviewObjectiveRecords_ObjectiveId");

		builder.HasOne(d => d.Session).WithMany()
			.HasForeignKey(d => d.SessionId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_ReviewObjectiveRecords_Sessions");
		// Composite FK: a note must sit on a check-in of its own PIP (principal key = UQ_WeeklyCheckInLogs_CheckIn_Session).
		builder.HasOne(d => d.CheckIn).WithMany(p => p.ObjectiveRecords)
			.HasForeignKey(d => new { d.WeeklyCheckInId, d.SessionId })
			.HasPrincipalKey(p => new { p.WeeklyCheckInId, p.SessionId })
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_ReviewObjectiveRecords_WeeklyCheckInLogs");
		builder.HasOne(d => d.Objective).WithMany()
			.HasForeignKey(d => d.ObjectiveId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_ReviewObjectiveRecords_ReviewObjectives");
	}
}
