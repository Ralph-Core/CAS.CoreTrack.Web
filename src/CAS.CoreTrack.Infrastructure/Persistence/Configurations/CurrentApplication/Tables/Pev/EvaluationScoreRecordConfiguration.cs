using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pev;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Pev;

public class EvaluationScoreRecordConfiguration : IEntityTypeConfiguration<EvaluationScoreRecord>
{
	public void Configure(EntityTypeBuilder<EvaluationScoreRecord> builder)
	{
		builder.ToTable("ScoreRecords", "pev");
		builder.HasKey(e => e.ScoreRecordId).HasName("PK_ScoreRecords");
		builder.Property(e => e.ScoreRecordId).HasColumnName("ScoreRecordId").ValueGeneratedOnAdd();
		builder.Property(e => e.EvaluationId).HasColumnName("EvaluationId");
		builder.Property(e => e.ScoreSourceId).HasColumnName("ScoreSourceId");
		builder.Property(e => e.SourceRecordId).HasColumnName("SourceRecordId");
		builder.Property(e => e.PeriodStartDate).HasColumnName("PeriodStartDate").HasColumnType("date");
		builder.Property(e => e.Cadence).HasColumnName("Cadence").HasMaxLength(100);
		builder.Property(e => e.PerformanceScore).HasColumnName("PerformanceScore").HasColumnType("decimal(6,3)");
		builder.Property(e => e.Color).HasColumnName("Color").HasMaxLength(50);
		builder.Property(e => e.Notes).HasColumnName("Notes").HasColumnType("nvarchar(max)");
		builder.Property(e => e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();

		// Serves "an evaluation's scores by source and period" and the FK to Evaluations.
		builder.HasIndex(e => new { e.EvaluationId, e.ScoreSourceId, e.PeriodStartDate })
			.HasDatabaseName("IX_ScoreRecords_EvaluationId");
		// Serves the FK to scr.ScoreSources.
		builder.HasIndex(e => e.ScoreSourceId).HasDatabaseName("IX_ScoreRecords_ScoreSourceId");

		builder.HasOne(d => d.Evaluation).WithMany(p => p.ScoreRecords)
			.HasForeignKey(d => d.EvaluationId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_ScoreRecords_Evaluations");
		builder.HasOne(d => d.ScoreSource).WithMany()
			.HasForeignKey(d => d.ScoreSourceId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_ScoreRecords_ScoreSources");
	}
}
