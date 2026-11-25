using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pev;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Pev;

public class EvaluationRatingScaleConfiguration : IEntityTypeConfiguration<EvaluationRatingScale>
{
	public void Configure(EntityTypeBuilder<EvaluationRatingScale> builder)
	{
		builder.ToTable("RatingScales", "pev", t =>
			t.HasCheckConstraint("CK_RatingScales_Range", "[MaxScoreInclusive] IS NULL OR [MaxScoreInclusive] >= [MinScoreInclusive]"));
		builder.HasKey(e => e.RatingId).HasName("PK_RatingScales");
		builder.Property(e => e.RatingId).HasColumnName("RatingId").ValueGeneratedOnAdd();
		builder.Property(e => e.TemplateId).HasColumnName("TemplateId");
		builder.Property(e => e.Label).HasColumnName("Label").HasMaxLength(100).IsRequired();
		builder.Property(e => e.MinScoreInclusive).HasColumnName("MinScoreInclusive").HasColumnType("decimal(6,3)");
		builder.Property(e => e.MaxScoreInclusive).HasColumnName("MaxScoreInclusive").HasColumnType("decimal(6,3)");
		builder.Property(e => e.DisplayOrder).HasColumnName("DisplayOrder");
		builder.Property(e => e.IsActive).HasColumnName("IsActive").HasDefaultValue(true).ValueGeneratedNever();
		builder.Property(e => e.CreatedBy).HasColumnName("CreatedBy");
		builder.Property(e => e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();
		builder.Property(e => e.UpdatedBy).HasColumnName("UpdatedBy");
		builder.Property(e => e.UpdatedAt).HasColumnName("UpdatedAt").HasColumnType("datetime");

		// Serves the band lookup: a template's bands by minimum score (highest minimum reached, BR-PEV-004).
		builder.HasIndex(e => new { e.TemplateId, e.MinScoreInclusive }).HasDatabaseName("IX_RatingScales_TemplateId_Min");

		builder.HasOne(d => d.Template).WithMany(p => p.RatingScales)
			.HasForeignKey(d => d.TemplateId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_RatingScales_Templates");
	}
}
