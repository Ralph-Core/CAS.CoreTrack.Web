using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pip;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Pip;

public class PipTemplateConfiguration : IEntityTypeConfiguration<PipTemplate>
{
	public void Configure(EntityTypeBuilder<PipTemplate> builder)
	{
		builder.ToTable("Templates", "pip");
		builder.HasKey(e => e.TemplateId).HasName("PK_Templates");
		builder.Property(e => e.TemplateId).HasColumnName("TemplateId").ValueGeneratedOnAdd();
		builder.Property(e => e.TemplateName).HasColumnName("TemplateName").HasMaxLength(500).IsRequired();
		builder.Property(e => e.IsActive).HasColumnName("IsActive").HasDefaultValue(true).ValueGeneratedNever();
		builder.Property(e => e.CreatedBy).HasColumnName("CreatedBy");
		builder.Property(e => e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();
	}
}
