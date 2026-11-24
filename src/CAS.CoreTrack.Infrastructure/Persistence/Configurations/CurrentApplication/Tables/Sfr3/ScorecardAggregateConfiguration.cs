using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Sfr3;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Sfr3;

public class ScorecardAggregateConfiguration : IEntityTypeConfiguration<ScorecardAggregate>
{
	public void Configure(EntityTypeBuilder<ScorecardAggregate> builder)
	{
		builder.ToTable("ScorecardAggregates", "sfr3");
		builder.HasKey(e => e.AggregateId).HasName("PK_ScorecardAggregates");
		builder.Property(e => e.AggregateId).HasColumnName("AggregateId").ValueGeneratedOnAdd();
		builder.Property(e => e.ImportBatchId).HasColumnName("ImportBatchId");
		builder.Property(e => e.SystemName).HasColumnName("SystemName").HasMaxLength(300).IsRequired();
		builder.Property(e => e.EmployeeId).HasColumnName("EmployeeId");
		builder.Property(e => e.Team).HasColumnName("Team").HasMaxLength(500).IsRequired();
		builder.Property(e => e.SubTeam).HasColumnName("SubTeam").HasMaxLength(500);
		builder.Property(e => e.Month).HasColumnName("Month").HasColumnType("date");
		builder.Property(e => e.ScorecardCadence).HasColumnName("ScorecardCadence").HasMaxLength(100).IsRequired();
		builder.Property(e => e.PerformanceScore).HasColumnName("PerformanceScore").HasColumnType("decimal(6,3)");
		builder.Property(e => e.Color).HasColumnName("Color").HasMaxLength(50);
		builder.Property(e => e.IsCurrent).HasColumnName("IsCurrent").HasDefaultValue(true).ValueGeneratedNever();
		builder.Property(e => e.CreatedBy).HasColumnName("CreatedBy");
		builder.Property(e => e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();
		builder.Property(e => e.UpdatedBy).HasColumnName("UpdatedBy");
		builder.Property(e => e.UpdatedAt).HasColumnName("UpdatedAt").HasColumnType("datetime");

		// One CURRENT copy per person + month + cadence; older uploads stay with IsCurrent = 0.
		builder.HasIndex(e => new { e.SystemName, e.Month, e.ScorecardCadence }).IsUnique()
			.HasDatabaseName("UX_ScorecardAggregates_Current_SystemName_Month_Cadence")
			.HasFilter("[IsCurrent] = 1");
		// Serves the Scorecard / Performance Evaluation summaries (an employee's monthly scores).
		builder.HasIndex(e => new { e.EmployeeId, e.Month }).HasDatabaseName("IX_ScorecardAggregates_EmployeeId_Month");
		// Serves the dashboard filters (month + cadence).
		builder.HasIndex(e => new { e.Month, e.ScorecardCadence }).HasDatabaseName("IX_ScorecardAggregates_Month_Cadence");
		// Serves the FK to ImportBatches.
		builder.HasIndex(e => e.ImportBatchId).HasDatabaseName("IX_ScorecardAggregates_ImportBatchId");

		builder.HasOne(d => d.ImportBatch).WithMany(p => p.ScorecardAggregates)
			.HasForeignKey(d => d.ImportBatchId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_ScorecardAggregates_ImportBatches");
	}
}
