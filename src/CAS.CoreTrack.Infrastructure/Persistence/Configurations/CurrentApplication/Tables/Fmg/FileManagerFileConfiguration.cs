using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Fmg;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Fmg;

public class FileManagerFileConfiguration : IEntityTypeConfiguration<FileManagerFile>
{
	public void Configure(EntityTypeBuilder<FileManagerFile> builder)
	{
		builder.ToTable("Files", "fmg", t => t.HasCheckConstraint("CK_Files_SizeBytes", "[SizeBytes] >= (0)"));
		builder.HasKey(e => e.FileId).HasName("PK_Files");
		builder.Property(e => e.FileId).HasColumnName("FileId").ValueGeneratedOnAdd();
		builder.Property(e => e.FolderId).HasColumnName("FolderId");
		builder.Property(e => e.FileName).HasColumnName("FileName").HasMaxLength(255).IsRequired();
		builder.Property(e => e.Description).HasColumnName("Description").HasColumnType("nvarchar(max)");
		builder.Property(e => e.FileTypeId).HasColumnName("FileTypeId");
		builder.Property(e => e.Extension).HasColumnName("Extension").HasMaxLength(20).IsRequired();
		builder.Property(e => e.ContentType).HasColumnName("ContentType").HasMaxLength(200).IsRequired();
		builder.Property(e => e.SizeBytes).HasColumnName("SizeBytes");
		builder.Property(e => e.Checksum).HasColumnName("Checksum").HasColumnType("char(64)").IsUnicode(false);
		builder.Property(e => e.StoragePath).HasColumnName("StoragePath").HasMaxLength(500).IsRequired();
		builder.Property(e => e.StoredFileName).HasColumnName("StoredFileName").HasMaxLength(100).IsRequired();
		builder.Property(e => e.UploadedBy).HasColumnName("UploadedBy");
		// The service sets UploadedAt from IDateTimeProvider (ADR 0009); the GETDATE() default is never used.
		builder.Property(e => e.UploadedAt).HasColumnName("UploadedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();
		builder.Property(e => e.IsDeleted).HasColumnName("IsDeleted").HasDefaultValue(false).ValueGeneratedNever();
		builder.Property(e => e.DeletedBy).HasColumnName("DeletedBy");
		builder.Property(e => e.DeletedAt).HasColumnName("DeletedAt").HasColumnType("datetime");
		builder.Property(e => e.UpdatedBy).HasColumnName("UpdatedBy");
		builder.Property(e => e.UpdatedAt).HasColumnName("UpdatedAt").HasColumnType("datetime");

		// Unique constraint in SQL: a stored name is used once (the file store key).
		builder.HasIndex(e => e.StoredFileName).IsUnique().HasDatabaseName("UQ_Files_StoredFileName");
		// Live file names are unique per folder (BR-FMG-003). Filtered to available rows (ADR 0002), same filter as
		// the SQL. Also serves "the files of a folder" and the FK to Folders.
		builder.HasIndex(e => new { e.FolderId, e.FileName }).IsUnique().HasFilter("[IsDeleted] = 0")
			.HasDatabaseName("UX_Files_Folder_Name_Active");
		// Serves duplicate detection by content.
		builder.HasIndex(e => e.Checksum).HasFilter("[Checksum] IS NOT NULL").HasDatabaseName("IX_Files_Checksum");
		// Serves "the files a person uploaded".
		builder.HasIndex(e => e.UploadedBy).HasDatabaseName("IX_Files_UploadedBy");

		builder.HasOne(d => d.Folder).WithMany(p => p.Files)
			.HasForeignKey(d => d.FolderId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_Files_Folders");
		builder.HasOne(d => d.FileType).WithMany(p => p.Files)
			.HasForeignKey(d => d.FileTypeId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_Files_AllowedFileTypes");
	}
}
