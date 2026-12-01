using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Fmg;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Fmg;

public class FileManagerAllowedFileTypeConfiguration : IEntityTypeConfiguration<FileManagerAllowedFileType>
{
	public void Configure(EntityTypeBuilder<FileManagerAllowedFileType> builder)
	{
		builder.ToTable("AllowedFileTypes", "fmg", t =>
		{
			t.HasCheckConstraint("CK_AllowedFileTypes_Extension", "[Extension] LIKE N'.%'");
			t.HasCheckConstraint("CK_AllowedFileTypes_MaxSizeMb", "[MaxSizeMb] IS NULL OR [MaxSizeMb] > (0)");
		});
		builder.HasKey(e => e.FileTypeId).HasName("PK_AllowedFileTypes");
		builder.Property(e => e.FileTypeId).HasColumnName("FileTypeId").ValueGeneratedOnAdd();
		builder.Property(e => e.Extension).HasColumnName("Extension").HasMaxLength(20).IsRequired();
		builder.Property(e => e.ContentType).HasColumnName("ContentType").HasMaxLength(200).IsRequired();
		builder.Property(e => e.Category).HasColumnName("Category").HasMaxLength(50).IsRequired();
		builder.Property(e => e.AllowInlineView).HasColumnName("AllowInlineView").HasDefaultValue(false).ValueGeneratedNever();
		builder.Property(e => e.MaxSizeMb).HasColumnName("MaxSizeMb");
		builder.Property(e => e.IsActive).HasColumnName("IsActive").HasDefaultValue(true).ValueGeneratedNever();
		builder.Property(e => e.CreatedBy).HasColumnName("CreatedBy");
		builder.Property(e => e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();
		builder.Property(e => e.UpdatedBy).HasColumnName("UpdatedBy");
		builder.Property(e => e.UpdatedAt).HasColumnName("UpdatedAt").HasColumnType("datetime");

		// Unique constraint in SQL (not filtered, as deployed): an extension is listed once.
		builder.HasIndex(e => e.Extension).IsUnique().HasDatabaseName("UQ_AllowedFileTypes_Extension");
	}
}
