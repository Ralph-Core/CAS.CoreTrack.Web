using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pev;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Pev;

public class DepartmentTemplateMapConfiguration : IEntityTypeConfiguration<DepartmentTemplateMap>
{
	public void Configure(EntityTypeBuilder<DepartmentTemplateMap> builder)
	{
		builder.ToTable("DepartmentTemplateMap", "pev");
		builder.HasKey(e => e.MapId).HasName("PK_DepartmentTemplateMap");
		builder.Property(e => e.MapId).HasColumnName("MapId").ValueGeneratedOnAdd();
		builder.Property(e => e.DepartmentId).HasColumnName("DepartmentId");
		builder.Property(e => e.TemplateId).HasColumnName("TemplateId");

		// Unique constraint in SQL (not filtered, as deployed): a department maps to a template once. Also
		// serves "the template for a department" (BR-PEV-009).
		builder.HasIndex(e => new { e.DepartmentId, e.TemplateId }).IsUnique()
			.HasDatabaseName("UQ_DepartmentTemplateMap_Department_Template");
		// Serves the FK to Templates.
		builder.HasIndex(e => e.TemplateId).HasDatabaseName("IX_DepartmentTemplateMap_TemplateId");

		builder.HasOne(d => d.Template).WithMany(p => p.DepartmentTemplateMaps)
			.HasForeignKey(d => d.TemplateId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_DepartmentTemplateMap_Templates");
	}
}
