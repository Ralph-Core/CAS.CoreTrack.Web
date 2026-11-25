using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pev;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Pev;

public class EvaluationTemplateConfiguration : IEntityTypeConfiguration<EvaluationTemplate>
{
	public void Configure(EntityTypeBuilder<EvaluationTemplate> builder)
	{
		builder.ToTable("Templates", "pev");
		builder.HasKey(e => e.TemplateId).HasName("PK_Templates");
		builder.Property(e => e.TemplateId).HasColumnName("TemplateId").ValueGeneratedOnAdd();
		builder.Property(e => e.TemplateName).HasColumnName("TemplateName").HasMaxLength(500).IsRequired();
		builder.Property(e => e.Description).HasColumnName("Description").HasColumnType("nvarchar(max)");
		builder.Property(e => e.IsActive).HasColumnName("IsActive").HasDefaultValue(true).ValueGeneratedNever();
		builder.Property(e => e.CreatedBy).HasColumnName("CreatedBy");
		builder.Property(e => e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();
		builder.Property(e => e.UpdatedBy).HasColumnName("UpdatedBy");
		builder.Property(e => e.UpdatedAt).HasColumnName("UpdatedAt").HasColumnType("datetime");
	}
}
