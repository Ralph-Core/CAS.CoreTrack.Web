using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Scr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Scr;

public class ScorecardScoreRecordConfiguration : IEntityTypeConfiguration<ScorecardScoreRecord>
{
	public void Configure(EntityTypeBuilder<ScorecardScoreRecord> builder)
	{
		builder.ToTable("ScoreRecords", "scr");
		builder.HasKey(e => e.ScoreRecordId).HasName("PK_ScoreRecords");
		builder.Property(e => e.ScoreRecordId).HasColumnName("ScoreRecordId").ValueGeneratedOnAdd();
		builder.Property(e => e.ScorecardId).HasColumnName("ScorecardId");
		builder.Property(e => e.ScoreSourceId).HasColumnName("ScoreSourceId");
		builder.Property(e => e.SourceRecordId).HasColumnName("SourceRecordId");
		builder.Property(e => e.PeriodStartDate).HasColumnName("PeriodStartDate").HasColumnType("date");
		builder.Property(e => e.Cadence).HasColumnName("Cadence").HasMaxLength(100);
		builder.Property(e => e.PerformanceScore).HasColumnName("PerformanceScore").HasColumnType("decimal(6,3)");
		builder.Property(e => e.Color).HasColumnName("Color").HasMaxLength(50);
		builder.Property(e => e.Notes).HasColumnName("Notes").HasColumnType("nvarchar(max)");
		builder.Property(e => e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();

		// Serves "a scorecard's scores by source and period" and the FK to Scorecards.
		builder.HasIndex(e => new { e.ScorecardId, e.ScoreSourceId, e.PeriodStartDate })
			.HasDatabaseName("IX_ScoreRecords_ScorecardId");
		// Serves the FK to ScoreSources.
		builder.HasIndex(e => e.ScoreSourceId).HasDatabaseName("IX_ScoreRecords_ScoreSourceId");

		builder.HasOne(d => d.Scorecard).WithMany(p => p.ScoreRecords)
			.HasForeignKey(d => d.ScorecardId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_ScoreRecords_Scorecards");
		builder.HasOne(d => d.ScoreSource).WithMany(p => p.ScoreRecords)
			.HasForeignKey(d => d.ScoreSourceId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_ScoreRecords_ScoreSources");
	}
}
