using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Scr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Scr;

public class DepartmentScoreSourceMapConfiguration : IEntityTypeConfiguration<DepartmentScoreSourceMap>
{
	public void Configure(EntityTypeBuilder<DepartmentScoreSourceMap> builder)
	{
		builder.ToTable("DepartmentScoreSourceMap", "scr");
		builder.HasKey(e => e.MapId).HasName("PK_DepartmentScoreSourceMap");
		builder.Property(e => e.MapId).HasColumnName("MapId").ValueGeneratedOnAdd();
		builder.Property(e => e.DepartmentId).HasColumnName("DepartmentId");
		builder.Property(e => e.ScoreSourceId).HasColumnName("ScoreSourceId");

		// Unique constraint in SQL: a department pulls a source once. Its leading column also serves
		// "which sources apply to this department" (the summary report's settings lookup).
		builder.HasIndex(e => new { e.DepartmentId, e.ScoreSourceId }).IsUnique()
			.HasDatabaseName("UQ_DepartmentScoreSourceMap_Department_Source");
		// Serves the FK to ScoreSources.
		builder.HasIndex(e => e.ScoreSourceId).HasDatabaseName("IX_DepartmentScoreSourceMap_ScoreSourceId");

		builder.HasOne(d => d.ScoreSource).WithMany(p => p.DepartmentScoreSourceMaps)
			.HasForeignKey(d => d.ScoreSourceId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_DepartmentScoreSourceMap_ScoreSources");
	}
}
