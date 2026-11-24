using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Scr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Scr;

public class ScoreSourceConfiguration : IEntityTypeConfiguration<ScoreSource>
{
	public void Configure(EntityTypeBuilder<ScoreSource> builder)
	{
		builder.ToTable("ScoreSources", "scr");
		builder.HasKey(e => e.ScoreSourceId).HasName("PK_ScoreSources");
		builder.Property(e => e.ScoreSourceId).HasColumnName("ScoreSourceId").ValueGeneratedOnAdd();
		builder.Property(e => e.SourceCode).HasColumnName("SourceCode").HasMaxLength(100).IsRequired();
		builder.Property(e => e.SourceName).HasColumnName("SourceName").HasMaxLength(300).IsRequired();
		builder.Property(e => e.Description).HasColumnName("Description").HasColumnType("nvarchar(max)");
		builder.Property(e => e.DisplayOrder).HasColumnName("DisplayOrder");
		builder.Property(e => e.IsActive).HasColumnName("IsActive").HasDefaultValue(true).ValueGeneratedNever();
		builder.Property(e => e.CreatedBy).HasColumnName("CreatedBy");
		builder.Property(e => e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();
		builder.Property(e => e.UpdatedBy).HasColumnName("UpdatedBy");
		builder.Property(e => e.UpdatedAt).HasColumnName("UpdatedAt").HasColumnType("datetime");

		// Unique constraint in SQL (not filtered, as deployed): a source code appears once.
		builder.HasIndex(e => e.SourceCode).IsUnique().HasDatabaseName("UQ_ScoreSources_SourceCode");
	}
}
