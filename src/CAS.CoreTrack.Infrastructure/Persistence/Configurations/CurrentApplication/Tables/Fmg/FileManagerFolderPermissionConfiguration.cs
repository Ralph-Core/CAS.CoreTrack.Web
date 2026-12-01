using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Fmg;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Fmg;

public class FileManagerFolderPermissionConfiguration : IEntityTypeConfiguration<FileManagerFolderPermission>
{
	public void Configure(EntityTypeBuilder<FileManagerFolderPermission> builder)
	{
		builder.ToTable("FolderPermissions", "fmg");
		builder.HasKey(e => e.PermissionId).HasName("PK_FolderPermissions");
		builder.Property(e => e.PermissionId).HasColumnName("PermissionId").ValueGeneratedOnAdd();
		builder.Property(e => e.FolderId).HasColumnName("FolderId");
		builder.Property(e => e.DepartmentId).HasColumnName("DepartmentId");
		builder.Property(e => e.TeamId).HasColumnName("TeamId");
		builder.Property(e => e.EmployeeId).HasColumnName("EmployeeId");
		// Persisted computed column: read-only, never written (EF omits it from INSERT / UPDATE).
		builder.Property(e => e.ScopeLevel).HasColumnName("ScopeLevel")
			.HasComputedColumnSql(
				"(CASE WHEN [EmployeeId] IS NOT NULL THEN N'EMPLOYEE' WHEN [TeamId] IS NOT NULL THEN N'TEAM' ELSE N'DEPARTMENT' END)",
				stored: true);
		builder.Property(e => e.CanView).HasColumnName("CanView").HasDefaultValue(true).ValueGeneratedNever();
		builder.Property(e => e.CanUpload).HasColumnName("CanUpload").HasDefaultValue(false).ValueGeneratedNever();
		builder.Property(e => e.CanEdit).HasColumnName("CanEdit").HasDefaultValue(false).ValueGeneratedNever();
		builder.Property(e => e.CanDelete).HasColumnName("CanDelete").HasDefaultValue(false).ValueGeneratedNever();
		// INT NOT NULL: a save with no signed-in user is refused by AuditableEntityInterceptor.
		builder.Property(e => e.CreatedBy).HasColumnName("CreatedBy").IsRequired();
		builder.Property(e => e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();
		builder.Property(e => e.UpdatedBy).HasColumnName("UpdatedBy");
		builder.Property(e => e.UpdatedAt).HasColumnName("UpdatedAt").HasColumnType("datetime");

		// Unique constraint in SQL: a target is added once per folder. Also serves "the access rows of a folder".
		builder.HasIndex(e => new { e.FolderId, e.DepartmentId, e.TeamId, e.EmployeeId }).IsUnique()
			.HasDatabaseName("UQ_FolderPermissions_Folder_Scope");
		// Serves "the folders a department / team can reach".
		builder.HasIndex(e => new { e.DepartmentId, e.TeamId }).HasDatabaseName("IX_FolderPermissions_DepartmentId_TeamId");
		// Serves "the folders an employee can reach".
		builder.HasIndex(e => e.EmployeeId).HasDatabaseName("IX_FolderPermissions_EmployeeId");

		builder.HasOne(d => d.Folder).WithMany(p => p.Permissions)
			.HasForeignKey(d => d.FolderId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_FolderPermissions_Folders");
	}
}
