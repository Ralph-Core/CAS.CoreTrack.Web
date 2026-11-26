using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Cch;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Cch;

public class CoachingDepartmentItemMapConfiguration : IEntityTypeConfiguration<CoachingDepartmentItemMap>
{
	public void Configure(EntityTypeBuilder<CoachingDepartmentItemMap> builder)
	{
		builder.ToTable("DepartmentItemMap", "cch");
		builder.HasKey(e => e.MapId).HasName("PK_DepartmentItemMap");
		builder.Property(e => e.MapId).HasColumnName("MapId").ValueGeneratedOnAdd();
		builder.Property(e => e.DepartmentId).HasColumnName("DepartmentId");
		builder.Property(e => e.CoachingItemId).HasColumnName("CoachingItemId");

		// Unique constraint in SQL: a department maps to an item once. Also serves "the items of a department" (form).
		builder.HasIndex(e => new { e.DepartmentId, e.CoachingItemId }).IsUnique()
			.HasDatabaseName("UQ_DepartmentItemMap_Department_Item");
		// Serves the FK to Items ("does this item have department rows?").
		builder.HasIndex(e => e.CoachingItemId).HasDatabaseName("IX_DepartmentItemMap_CoachingItemId");

		builder.HasOne(d => d.Item).WithMany(p => p.DepartmentMaps)
			.HasForeignKey(d => d.CoachingItemId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_DepartmentItemMap_Items");
	}
}
