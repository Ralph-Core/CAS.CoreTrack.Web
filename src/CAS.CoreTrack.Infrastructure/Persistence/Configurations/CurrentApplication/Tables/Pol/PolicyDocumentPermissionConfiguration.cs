using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pol;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Pol;

public class PolicyDocumentPermissionConfiguration : IEntityTypeConfiguration<PolicyDocumentPermission>
{
	public void Configure(EntityTypeBuilder<PolicyDocumentPermission> builder)
	{
		builder.ToTable("DocumentPermissions", "pol");
		builder.HasKey(e => e.PermissionId).HasName("PK_DocumentPermissions");
		builder.Property(e => e.PermissionId).HasColumnName("PermissionId").ValueGeneratedOnAdd();
		builder.Property(e => e.DocumentId).HasColumnName("DocumentId");
		builder.Property(e => e.DepartmentId).HasColumnName("DepartmentId");
		builder.Property(e => e.TeamId).HasColumnName("TeamId");
		builder.Property(e => e.EmployeeId).HasColumnName("EmployeeId");
		// Persisted computed column: read-only, never written (EF omits it from INSERT / UPDATE).
		builder.Property(e => e.ScopeLevel).HasColumnName("ScopeLevel")
			.HasComputedColumnSql(
				"(CASE WHEN [EmployeeId] IS NOT NULL THEN N'EMPLOYEE' WHEN [TeamId] IS NOT NULL THEN N'TEAM' ELSE N'DEPARTMENT' END)",
				stored: true);
		// INT NOT NULL: stamped by AuditableEntityInterceptor (it has an INT CreatedBy column).
		builder.Property(e => e.CreatedBy).HasColumnName("CreatedBy");
		// The service sets CreatedAt from IDateTimeProvider (ADR 0009); the GETDATE() default is never used.
		builder.Property(e => e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();

		// Unique constraint in SQL: a target is added once per document. Also serves "who a document is assigned to".
		builder.HasIndex(e => new { e.DocumentId, e.DepartmentId, e.TeamId, e.EmployeeId }).IsUnique()
			.HasDatabaseName("UQ_DocumentPermissions_Document_Scope");
		// Serves the Department Lead manage reach and the required-set join by department / team.
		builder.HasIndex(e => new { e.DepartmentId, e.TeamId }).HasDatabaseName("IX_DocumentPermissions_DepartmentId_TeamId");
		// Serves "the documents assigned to an employee" (My Records, Home awaiting).
		builder.HasIndex(e => e.EmployeeId).HasDatabaseName("IX_DocumentPermissions_EmployeeId");

		builder.HasOne(d => d.Document).WithMany(p => p.Permissions)
			.HasForeignKey(d => d.DocumentId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_DocumentPermissions_Documents");
	}
}
