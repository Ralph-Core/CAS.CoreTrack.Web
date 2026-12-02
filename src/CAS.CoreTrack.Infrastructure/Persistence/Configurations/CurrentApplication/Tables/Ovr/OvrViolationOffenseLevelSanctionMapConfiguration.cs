using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Ovr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Ovr;

public class OvrViolationOffenseLevelSanctionMapConfiguration : IEntityTypeConfiguration<OvrViolationOffenseLevelSanctionMap>
{
	public void Configure(EntityTypeBuilder<OvrViolationOffenseLevelSanctionMap> builder)
	{
		builder.ToTable("ViolationOffenseLevelSanctionMap", "ovr");
		builder.HasKey(e => e.MapId).HasName("PK_ViolationOffenseLevelSanctionMap");
		builder.Property(e => e.MapId).HasColumnName("MapId").ValueGeneratedOnAdd();
		builder.Property(e => e.ViolationTypeId).HasColumnName("ViolationTypeId");
		builder.Property(e => e.OffenseLevelId).HasColumnName("OffenseLevelId");
		builder.Property(e => e.SanctionTypeId).HasColumnName("SanctionTypeId");

		// Unique constraint in SQL (not filtered): a sanction once per (violation, level). Also serves "the
		// sanctions a violation + level offers" (the form cascade).
		builder.HasIndex(e => new { e.ViolationTypeId, e.OffenseLevelId, e.SanctionTypeId }).IsUnique()
			.HasDatabaseName("UQ_ViolationOffenseLevelSanctionMap_Violation_Level_Sanction");
		// Serves the FK to SanctionTypes.
		builder.HasIndex(e => e.SanctionTypeId).HasDatabaseName("IX_ViolationOffenseLevelSanctionMap_SanctionTypeId");

		// Composite FK to the map's unique pair.
		builder.HasOne(d => d.LevelMap).WithMany(p => p.SanctionMaps)
			.HasForeignKey(d => new { d.ViolationTypeId, d.OffenseLevelId })
			.HasPrincipalKey(p => new { p.ViolationTypeId, p.OffenseLevelId })
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_ViolationOffenseLevelSanctionMap_ViolationOffenseLevelMap");
		builder.HasOne(d => d.SanctionType).WithMany()
			.HasForeignKey(d => d.SanctionTypeId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_ViolationOffenseLevelSanctionMap_SanctionTypes");
	}
}
