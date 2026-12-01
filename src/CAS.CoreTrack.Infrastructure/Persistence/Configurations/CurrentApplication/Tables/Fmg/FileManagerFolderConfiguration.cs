using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Fmg;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Fmg;

public class FileManagerFolderConfiguration : IEntityTypeConfiguration<FileManagerFolder>
{
	public void Configure(EntityTypeBuilder<FileManagerFolder> builder)
	{
		builder.ToTable("Folders", "fmg", t =>
			t.HasCheckConstraint("CK_Folders_NotOwnParent", "[ParentFolderId] IS NULL OR [ParentFolderId] <> [FolderId]"));
		builder.HasKey(e => e.FolderId).HasName("PK_Folders");
		builder.Property(e => e.FolderId).HasColumnName("FolderId").ValueGeneratedOnAdd();
		builder.Property(e => e.ParentFolderId).HasColumnName("ParentFolderId");
		builder.Property(e => e.FolderName).HasColumnName("FolderName").HasMaxLength(255).IsRequired();
		builder.Property(e => e.Description).HasColumnName("Description").HasColumnType("nvarchar(max)");
		builder.Property(e => e.IsDeleted).HasColumnName("IsDeleted").HasDefaultValue(false).ValueGeneratedNever();
		builder.Property(e => e.DeletedBy).HasColumnName("DeletedBy");
		builder.Property(e => e.DeletedAt).HasColumnName("DeletedAt").HasColumnType("datetime");
		// INT NOT NULL: a save with no signed-in user is refused by AuditableEntityInterceptor.
		builder.Property(e => e.CreatedBy).HasColumnName("CreatedBy").IsRequired();
		builder.Property(e => e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();
		builder.Property(e => e.UpdatedBy).HasColumnName("UpdatedBy");
		builder.Property(e => e.UpdatedAt).HasColumnName("UpdatedAt").HasColumnType("datetime");

		// Live sibling folder names are unique (BR-FMG-003). Filtered to available rows (ADR 0002), same filter as
		// the SQL. Also serves "the sub-folders of a folder" and the FK to the parent.
		builder.HasIndex(e => new { e.ParentFolderId, e.FolderName }).IsUnique().HasFilter("[IsDeleted] = 0")
			.HasDatabaseName("UX_Folders_Parent_Name_Active");

		builder.HasOne(d => d.ParentFolder).WithMany(p => p.Children)
			.HasForeignKey(d => d.ParentFolderId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_Folders_ParentFolder");
	}
}
