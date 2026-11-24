using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Sfr3;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Sfr3;

public class PerformanceMetricConfiguration : IEntityTypeConfiguration<PerformanceMetric>
{
	public void Configure(EntityTypeBuilder<PerformanceMetric> builder)
	{
		builder.ToTable("PerformanceMetrics", "sfr3");
		builder.HasKey(e => e.MetricId).HasName("PK_PerformanceMetrics");
		builder.Property(e => e.MetricId).HasColumnName("MetricId").ValueGeneratedOnAdd();
		builder.Property(e => e.ImportBatchId).HasColumnName("ImportBatchId");
		builder.Property(e => e.SystemName).HasColumnName("SystemName").HasMaxLength(300).IsRequired();
		builder.Property(e => e.EmployeeId).HasColumnName("EmployeeId");
		builder.Property(e => e.Team).HasColumnName("Team").HasMaxLength(500).IsRequired();
		builder.Property(e => e.SubTeam).HasColumnName("SubTeam").HasMaxLength(500);
		builder.Property(e => e.StartOfPeriod).HasColumnName("StartOfPeriod").HasColumnType("date");
		builder.Property(e => e.Cadence).HasColumnName("Cadence").HasMaxLength(100).IsRequired();
		builder.Property(e => e.PerformanceScore).HasColumnName("PerformanceScore").HasColumnType("decimal(6,3)");
		builder.Property(e => e.Notes).HasColumnName("Notes").HasColumnType("nvarchar(max)");
		builder.Property(e => e.IsCurrent).HasColumnName("IsCurrent").HasDefaultValue(true).ValueGeneratedNever();
		builder.Property(e => e.CreatedBy).HasColumnName("CreatedBy");
		builder.Property(e => e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();
		builder.Property(e => e.UpdatedBy).HasColumnName("UpdatedBy");
		builder.Property(e => e.UpdatedAt).HasColumnName("UpdatedAt").HasColumnType("datetime");

		// One CURRENT copy per person + period + cadence; older uploads stay with IsCurrent = 0.
		builder.HasIndex(e => new { e.SystemName, e.StartOfPeriod, e.Cadence }).IsUnique()
			.HasDatabaseName("UX_PerformanceMetrics_Current_SystemName_Period_Cadence")
			.HasFilter("[IsCurrent] = 1");
		// Serves the Scorecard / Performance Evaluation summaries (an employee's scores in a period).
		builder.HasIndex(e => new { e.EmployeeId, e.StartOfPeriod }).HasDatabaseName("IX_PerformanceMetrics_EmployeeId_Period");
		// Serves the dashboard filters (period + cadence).
		builder.HasIndex(e => new { e.StartOfPeriod, e.Cadence }).HasDatabaseName("IX_PerformanceMetrics_Period_Cadence");
		// Serves the FK to ImportBatches.
		builder.HasIndex(e => e.ImportBatchId).HasDatabaseName("IX_PerformanceMetrics_ImportBatchId");

		builder.HasOne(d => d.ImportBatch).WithMany(p => p.PerformanceMetrics)
			.HasForeignKey(d => d.ImportBatchId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_PerformanceMetrics_ImportBatches");
	}
}
