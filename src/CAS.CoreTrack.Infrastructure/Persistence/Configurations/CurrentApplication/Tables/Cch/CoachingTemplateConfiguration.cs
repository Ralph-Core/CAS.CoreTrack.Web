using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Cch;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Cch;

public class CoachingTemplateConfiguration : IEntityTypeConfiguration<CoachingTemplate>
{
	public void Configure(EntityTypeBuilder<CoachingTemplate> builder)
	{
		builder.ToTable("Templates", "cch");
		builder.HasKey(e => e.TemplateId).HasName("PK_Templates");
		builder.Property(e => e.TemplateId).HasColumnName("TemplateId").ValueGeneratedOnAdd();
		builder.Property(e => e.FileName).HasColumnName("FileName").HasMaxLength(500).IsRequired();
		builder.Property(e => e.IsActive).HasColumnName("IsActive").HasDefaultValue(true).ValueGeneratedNever();
		builder.Property(e => e.CreatedBy).HasColumnName("CreatedBy");
		builder.Property(e => e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();
	}
}
