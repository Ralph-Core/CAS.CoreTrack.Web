using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pev;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Pev;

public class EvaluationCriterionConfiguration : IEntityTypeConfiguration<EvaluationCriterion>
{
	public void Configure(EntityTypeBuilder<EvaluationCriterion> builder)
	{
		builder.ToTable("Criteria", "pev");
		builder.HasKey(e => e.CriterionId).HasName("PK_Criteria");
		builder.Property(e => e.CriterionId).HasColumnName("CriterionId").ValueGeneratedOnAdd();
		builder.Property(e => e.SectionId).HasColumnName("SectionId");
		builder.Property(e => e.CriterionName).HasColumnName("CriterionName").HasMaxLength(500).IsRequired();
		builder.Property(e => e.Description).HasColumnName("Description").HasColumnType("nvarchar(max)");
		builder.Property(e => e.DisplayOrder).HasColumnName("DisplayOrder");
		builder.Property(e => e.IsActive).HasColumnName("IsActive").HasDefaultValue(true).ValueGeneratedNever();
		builder.Property(e => e.CreatedBy).HasColumnName("CreatedBy");
		builder.Property(e => e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();
		builder.Property(e => e.UpdatedBy).HasColumnName("UpdatedBy");
		builder.Property(e => e.UpdatedAt).HasColumnName("UpdatedAt").HasColumnType("datetime");

		// Serves "a section's criteria" and the FK to Sections.
		builder.HasIndex(e => e.SectionId).HasDatabaseName("IX_Criteria_SectionId");

		builder.HasOne(d => d.Section).WithMany(p => p.Criteria)
			.HasForeignKey(d => d.SectionId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_Criteria_Sections");
	}
}
