using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pip;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Pip;

public class PipReviewObjectiveConfiguration : IEntityTypeConfiguration<PipReviewObjective>
{
	public void Configure(EntityTypeBuilder<PipReviewObjective> builder)
	{
		builder.ToTable("ReviewObjectives", "pip");
		builder.HasKey(e => e.ObjectiveId).HasName("PK_ReviewObjectives");
		builder.Property(e => e.ObjectiveId).HasColumnName("ObjectiveId").ValueGeneratedOnAdd();
		builder.Property(e => e.ObjectiveName).HasColumnName("ObjectiveName").HasMaxLength(500).IsRequired();
		builder.Property(e => e.Description).HasColumnName("Description").HasColumnType("nvarchar(max)");
		builder.Property(e => e.DisplayOrder).HasColumnName("DisplayOrder");
		builder.Property(e => e.IsActive).HasColumnName("IsActive").HasDefaultValue(true).ValueGeneratedNever();
		builder.Property(e => e.CreatedBy).HasColumnName("CreatedBy");
		builder.Property(e => e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();
		builder.Property(e => e.UpdatedBy).HasColumnName("UpdatedBy");
		builder.Property(e => e.UpdatedAt).HasColumnName("UpdatedAt").HasColumnType("datetime");
	}
}
