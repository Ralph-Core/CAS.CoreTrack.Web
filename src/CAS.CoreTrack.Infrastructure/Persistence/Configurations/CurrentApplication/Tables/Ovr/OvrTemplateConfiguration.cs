using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Ovr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Ovr;

public class OvrTemplateConfiguration : IEntityTypeConfiguration<OvrTemplate>
{
	public void Configure(EntityTypeBuilder<OvrTemplate> builder)
	{
		builder.ToTable("Templates", "ovr");
		builder.HasKey(e => e.TemplateId).HasName("PK_Templates");
		builder.Property(e => e.TemplateId).HasColumnName("TemplateId").ValueGeneratedOnAdd();
		builder.Property(e => e.TemplateName).HasColumnName("TemplateName").HasMaxLength(300).IsRequired();
		builder.Property(e => e.IsActive).HasColumnName("IsActive").HasDefaultValue(true).ValueGeneratedNever();
		builder.Property(e => e.CreatedBy).HasColumnName("CreatedBy");
		builder.Property(e => e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();
	}
}
