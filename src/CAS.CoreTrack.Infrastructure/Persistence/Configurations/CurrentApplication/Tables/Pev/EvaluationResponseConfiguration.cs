using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pev;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Pev;

public class EvaluationResponseConfiguration : IEntityTypeConfiguration<EvaluationResponse>
{
	public void Configure(EntityTypeBuilder<EvaluationResponse> builder)
	{
		builder.ToTable("Responses", "pev", t => t.HasCheckConstraint("CK_Responses_Score", "[Score] >= 0"));
		builder.HasKey(e => e.EvaluationResponseId).HasName("PK_Responses");
		builder.Property(e => e.EvaluationResponseId).HasColumnName("EvaluationResponseId").ValueGeneratedOnAdd();
		builder.Property(e => e.EvaluationId).HasColumnName("EvaluationId");
		builder.Property(e => e.SectionId).HasColumnName("SectionId");
		builder.Property(e => e.SectionPercentage).HasColumnName("SectionPercentage").HasColumnType("decimal(5,2)");
		builder.Property(e => e.CriterionId).HasColumnName("CriterionId");
		builder.Property(e => e.Score).HasColumnName("Score").HasColumnType("decimal(4,2)");
		builder.Property(e => e.Comment).HasColumnName("Comment").HasColumnType("nvarchar(max)");
		builder.Property(e => e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();
		builder.Property(e => e.UpdatedAt).HasColumnName("UpdatedAt").HasColumnType("datetime");

		// Unique constraint in SQL: one score per criterion per evaluation. Also serves "an evaluation's responses".
		builder.HasIndex(e => new { e.EvaluationId, e.CriterionId }).IsUnique()
			.HasDatabaseName("UQ_Responses_Evaluation_Criterion");
		// Serves the FK to Criteria.
		builder.HasIndex(e => e.CriterionId).HasDatabaseName("IX_Responses_CriterionId");
		// Serves the FK to Sections.
		builder.HasIndex(e => e.SectionId).HasDatabaseName("IX_Responses_SectionId");

		builder.HasOne(d => d.Evaluation).WithMany(p => p.Responses)
			.HasForeignKey(d => d.EvaluationId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_Responses_Evaluations");
		builder.HasOne(d => d.Section).WithMany()
			.HasForeignKey(d => d.SectionId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_Responses_Sections");
		builder.HasOne(d => d.Criterion).WithMany()
			.HasForeignKey(d => d.CriterionId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_Responses_Criteria");
	}
}
