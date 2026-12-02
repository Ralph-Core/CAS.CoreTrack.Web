using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Ovr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Ovr;

public class OvrViolationOffenseLevelMapConfiguration : IEntityTypeConfiguration<OvrViolationOffenseLevelMap>
{
	public void Configure(EntityTypeBuilder<OvrViolationOffenseLevelMap> builder)
	{
		builder.ToTable("ViolationOffenseLevelMap", "ovr");
		builder.HasKey(e => e.MapId).HasName("PK_ViolationOffenseLevelMap");
		// UNIQUE (ViolationTypeId, OffenseLevelId): the principal key of the composite FKs from OffenseItems and
		// ViolationOffenseLevelSanctionMap (the form cascade). Not filtered: the table has no IsActive / IsDeleted.
		builder.HasAlternateKey(e => new { e.ViolationTypeId, e.OffenseLevelId })
			.HasName("UQ_ViolationOffenseLevelMap_Violation_Level");
		builder.Property(e => e.MapId).HasColumnName("MapId").ValueGeneratedOnAdd();
		builder.Property(e => e.ViolationTypeId).HasColumnName("ViolationTypeId");
		builder.Property(e => e.OffenseLevelId).HasColumnName("OffenseLevelId");

		// Serves the FK to OffenseLevels ("which violations offer a level").
		builder.HasIndex(e => e.OffenseLevelId).HasDatabaseName("IX_ViolationOffenseLevelMap_OffenseLevelId");

		builder.HasOne(d => d.ViolationType).WithMany(p => p.LevelMaps)
			.HasForeignKey(d => d.ViolationTypeId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_ViolationOffenseLevelMap_ViolationTypes");
		builder.HasOne(d => d.OffenseLevel).WithMany()
			.HasForeignKey(d => d.OffenseLevelId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_ViolationOffenseLevelMap_OffenseLevels");
	}
}
