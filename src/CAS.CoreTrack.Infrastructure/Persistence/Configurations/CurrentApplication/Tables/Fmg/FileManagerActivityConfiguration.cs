using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Fmg;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Fmg;

public class FileManagerActivityConfiguration : IEntityTypeConfiguration<FileManagerActivity>
{
	public void Configure(EntityTypeBuilder<FileManagerActivity> builder)
	{
		builder.ToTable("ActivityLog", "fmg", t =>
		{
			t.HasCheckConstraint("CK_ActivityLog_Action",
				"[Action] = N'PERMISSION_CHANGE' OR [Action] = N'DOWNLOAD' OR [Action] = N'VIEW' OR [Action] = N'PURGE' OR " +
				"[Action] = N'RESTORE' OR [Action] = N'DELETE' OR [Action] = N'EDIT' OR [Action] = N'MOVE' OR " +
				"[Action] = N'RENAME' OR [Action] = N'UPLOAD' OR [Action] = N'CREATE'");
			t.HasCheckConstraint("CK_ActivityLog_OneTarget",
				"[FileId] IS NOT NULL AND [FolderId] IS NULL OR [FileId] IS NULL AND [FolderId] IS NOT NULL");
		});
		builder.HasKey(e => e.ActivityId).HasName("PK_ActivityLog");
		builder.Property(e => e.ActivityId).HasColumnName("ActivityId").HasColumnType("bigint").ValueGeneratedOnAdd();
		builder.Property(e => e.FileId).HasColumnName("FileId");
		builder.Property(e => e.FolderId).HasColumnName("FolderId");
		builder.Property(e => e.Action).HasColumnName("Action").HasMaxLength(30).IsRequired();
		builder.Property(e => e.OldValue).HasColumnName("OldValue").HasMaxLength(1000);
		builder.Property(e => e.NewValue).HasColumnName("NewValue").HasMaxLength(1000);
		builder.Property(e => e.PerformedBy).HasColumnName("PerformedBy");
		// The service sets PerformedAt from IDateTimeProvider (ADR 0009); the GETDATE() default is never used.
		builder.Property(e => e.PerformedAt).HasColumnName("PerformedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();

		// Serves "the history of a file" and the FK to Files.
		builder.HasIndex(e => new { e.FileId, e.PerformedAt }).HasFilter("[FileId] IS NOT NULL")
			.HasDatabaseName("IX_ActivityLog_FileId");
		// Serves "the history of a folder" and the FK to Folders.
		builder.HasIndex(e => new { e.FolderId, e.PerformedAt }).HasFilter("[FolderId] IS NOT NULL")
			.HasDatabaseName("IX_ActivityLog_FolderId");
		// Serves "what a person did".
		builder.HasIndex(e => new { e.PerformedBy, e.PerformedAt }).HasDatabaseName("IX_ActivityLog_PerformedBy");

		builder.HasOne(d => d.File).WithMany(p => p.Activities)
			.HasForeignKey(d => d.FileId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_ActivityLog_Files");
		builder.HasOne(d => d.Folder).WithMany()
			.HasForeignKey(d => d.FolderId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_ActivityLog_Folders");
	}
}
