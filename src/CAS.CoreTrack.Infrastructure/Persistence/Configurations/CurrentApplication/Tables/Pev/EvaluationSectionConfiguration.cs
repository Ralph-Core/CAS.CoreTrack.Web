using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pev;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Pev;

public class EvaluationSectionConfiguration : IEntityTypeConfiguration<EvaluationSection>
{
	public void Configure(EntityTypeBuilder<EvaluationSection> builder)
	{
		builder.ToTable("Sections", "pev", t =>
			t.HasCheckConstraint("CK_Sections_Percentage", "[Percentage] >= 0 AND [Percentage] <= 100"));
		builder.HasKey(e => e.SectionId).HasName("PK_Sections");
		builder.Property(e => e.SectionId).HasColumnName("SectionId").ValueGeneratedOnAdd();
		builder.Property(e => e.TemplateId).HasColumnName("TemplateId");
		builder.Property(e => e.Title).HasColumnName("Title").HasMaxLength(500).IsRequired();
		builder.Property(e => e.Description).HasColumnName("Description").HasColumnType("nvarchar(max)");
		builder.Property(e => e.Percentage).HasColumnName("Percentage").HasColumnType("decimal(5,2)");
		builder.Property(e => e.DisplayOrder).HasColumnName("DisplayOrder");
		builder.Property(e => e.IsActive).HasColumnName("IsActive").HasDefaultValue(true).ValueGeneratedNever();
		builder.Property(e => e.CreatedBy).HasColumnName("CreatedBy");
		builder.Property(e => e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();
		builder.Property(e => e.UpdatedBy).HasColumnName("UpdatedBy");
		builder.Property(e => e.UpdatedAt).HasColumnName("UpdatedAt").HasColumnType("datetime");

		// Serves "a template's sections" and the FK to Templates.
		builder.HasIndex(e => e.TemplateId).HasDatabaseName("IX_Sections_TemplateId");

		builder.HasOne(d => d.Template).WithMany(p => p.Sections)
			.HasForeignKey(d => d.TemplateId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_Sections_Templates");
	}
}
