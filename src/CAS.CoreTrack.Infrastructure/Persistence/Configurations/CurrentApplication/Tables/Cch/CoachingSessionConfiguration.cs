using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Cch;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Cch;

public class CoachingSessionConfiguration : IEntityTypeConfiguration<CoachingSession>
{
	public void Configure(EntityTypeBuilder<CoachingSession> builder)
	{
		builder.ToTable("Sessions", "cch", t =>
			// Same values as RecordStatus (Application): Pending, Completed. Manual/cch_align_1_SessionStatus.sql.
			t.HasCheckConstraint("CK_Sessions_Status", "[Status] = N'Completed' OR [Status] = N'Pending'"));
		builder.HasKey(e => e.CoachingId).HasName("PK_Sessions");
		builder.Property(e => e.CoachingId).HasColumnName("CoachingId").ValueGeneratedOnAdd();
		builder.Property(e => e.EmployeeId).HasColumnName("EmployeeId");
		builder.Property(e => e.DepartmentId).HasColumnName("DepartmentId");
		builder.Property(e => e.DepartmentName).HasColumnName("DepartmentName").HasMaxLength(300);
		builder.Property(e => e.PerfConcerns).HasColumnName("PerfConcerns").HasColumnType("nvarchar(max)");
		builder.Property(e => e.StartDoing).HasColumnName("StartDoing").HasColumnType("nvarchar(max)");
		builder.Property(e => e.StopDoing).HasColumnName("StopDoing").HasColumnType("nvarchar(max)");
		builder.Property(e => e.ContinueDoing).HasColumnName("ContinueDoing").HasColumnType("nvarchar(max)");
		builder.Property(e => e.SupervisorNotes).HasColumnName("SupervisorNotes").HasColumnType("nvarchar(max)");
		builder.Property(e => e.EmployeeResponse).HasColumnName("EmployeeResponse").HasColumnType("nvarchar(max)");
		builder.Property(e => e.EmployeeCommitment).HasColumnName("EmployeeCommitment").HasColumnType("nvarchar(max)");
		builder.Property(e => e.DistributionEmployee).HasColumnName("DistributionEmployee")
			.HasDefaultValue(false).ValueGeneratedNever();
		builder.Property(e => e.DistributionSupervisor).HasColumnName("DistributionSupervisor")
			.HasDefaultValue(false).ValueGeneratedNever();
		builder.Property(e => e.DistributionDepartment).HasColumnName("DistributionDepartment")
			.HasDefaultValue(false).ValueGeneratedNever();
		builder.Property(e => e.AttachmentFileName).HasColumnName("AttachmentFileName").HasMaxLength(500);
		builder.Property(e => e.Status).HasColumnName("Status").HasMaxLength(50).IsRequired()
			.HasDefaultValue("Pending").ValueGeneratedNever()
			// Race guard: UPDATE ... WHERE Status = <value read>. A second acknowledgement or an edit after
			// signing loses with DbUpdateConcurrencyException (mapped to 409).
			.IsConcurrencyToken();
		builder.Property(e => e.IsDeleted).HasColumnName("IsDeleted").HasDefaultValue(false).ValueGeneratedNever()
			// Race guard: an acknowledgement or edit loaded before a delete commits loses (409).
			.IsConcurrencyToken();
		// INT NOT NULL: a save with no signed-in user is refused by AuditableEntityInterceptor.
		builder.Property(e => e.CreatedBy).HasColumnName("CreatedBy").IsRequired();
		builder.Property(e => e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();
		builder.Property(e => e.UpdatedBy).HasColumnName("UpdatedBy");
		builder.Property(e => e.UpdatedAt).HasColumnName("UpdatedAt").HasColumnType("datetime")
			// Race guard (Plan 04 SEC L1 / M4): every edit, acknowledgement and delete moves UpdatedAt (the audit
			// interceptor), so UPDATE ... WHERE UpdatedAt = <value read> loses (409) when another of them committed in
			// between: two edits adding files past the cap, or an edit landing between an acknowledgement's read and
			// its save. A never-edited log reads NULL and compares IS NULL; DATETIME round-trips exactly. cch only.
			.IsConcurrencyToken();

		// Serves "logs about an employee" (My records, the employee list, the record scope filter).
		builder.HasIndex(e => e.EmployeeId).HasDatabaseName("IX_Sessions_EmployeeId");
		// Serves "logs a supervisor wrote" (own edit/delete scope).
		builder.HasIndex(e => e.CreatedBy).HasDatabaseName("IX_Sessions_CreatedBy");
		// Serves department scope.
		builder.HasIndex(e => e.DepartmentId).HasDatabaseName("IX_Sessions_DepartmentId");
	}
}
