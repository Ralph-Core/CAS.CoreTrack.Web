using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Ovr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Ovr;

public class OvrViolationReportConfiguration : IEntityTypeConfiguration<OvrViolationReport>
{
	public void Configure(EntityTypeBuilder<OvrViolationReport> builder)
	{
		builder.ToTable("ViolationReports", "ovr", t =>
			// Same values as RecordStatus (Application): Pending, Completed.
			t.HasCheckConstraint("CK_ViolationReports_Status", "[Status] = N'Completed' OR [Status] = N'Pending'"));
		builder.HasKey(e => e.ReportId).HasName("PK_ViolationReports");
		builder.Property(e => e.ReportId).HasColumnName("ReportId").ValueGeneratedOnAdd();
		builder.Property(e => e.EmployeeId).HasColumnName("EmployeeId");
		builder.Property(e => e.EmployeeFullName).HasColumnName("EmployeeFullName").HasMaxLength(500);
		builder.Property(e => e.PositionTitle).HasColumnName("PositionTitle").HasMaxLength(200);
		builder.Property(e => e.DepartmentId).HasColumnName("DepartmentId");
		builder.Property(e => e.DepartmentName).HasColumnName("DepartmentName").HasMaxLength(300);
		builder.Property(e => e.TeamLead1Id).HasColumnName("TeamLead1Id");
		builder.Property(e => e.TeamLead2Id).HasColumnName("TeamLead2Id");
		builder.Property(e => e.DiscussionSummary).HasColumnName("DiscussionSummary").HasColumnType("nvarchar(max)");
		builder.Property(e => e.ViolationSummary).HasColumnName("ViolationSummary").HasColumnType("nvarchar(max)");
		builder.Property(e => e.EmployeeCommentsCommitments).HasColumnName("EmployeeCommentsCommitments")
			.HasColumnType("nvarchar(max)");
		builder.Property(e => e.SupervisorCommentsCommitments).HasColumnName("SupervisorCommentsCommitments")
			.HasColumnType("nvarchar(max)");
		builder.Property(e => e.AdditionalNotes).HasColumnName("AdditionalNotes").HasColumnType("nvarchar(max)");
		builder.Property(e => e.Status).HasColumnName("Status").HasMaxLength(50).IsRequired()
			.HasDefaultValue("Pending").ValueGeneratedNever();
		builder.Property(e => e.IsDeleted).HasColumnName("IsDeleted").HasDefaultValue(false).ValueGeneratedNever();
		// INT NOT NULL: a save with no signed-in user is refused by AuditableEntityInterceptor.
		builder.Property(e => e.CreatedBy).HasColumnName("CreatedBy").IsRequired();
		builder.Property(e => e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();
		builder.Property(e => e.UpdatedBy).HasColumnName("UpdatedBy");
		builder.Property(e => e.UpdatedAt).HasColumnName("UpdatedAt").HasColumnType("datetime")
			// Race guard (as PIP's Plan 05 R2; EF only, no schema change: the table has no rowversion): every edit,
			// acknowledgement, supervisor signature and delete writes the report row and moves UpdatedAt, so
			// UPDATE ... WHERE UpdatedAt = <value read> loses (DbUpdateConcurrencyException, mapped to 409) when another
			// of them committed in between. A never-edited report reads NULL and compares IS NULL.
			.IsConcurrencyToken();

		// Serves "reports about an employee" (My records, the employee list, the record scope filter).
		builder.HasIndex(e => e.EmployeeId).HasDatabaseName("IX_ViolationReports_EmployeeId");
		// Serves "reports a supervisor wrote" (own edit/delete scope).
		builder.HasIndex(e => e.CreatedBy).HasDatabaseName("IX_ViolationReports_CreatedBy");
		// Serves department scope.
		builder.HasIndex(e => e.DepartmentId).HasDatabaseName("IX_ViolationReports_DepartmentId");
	}
}
