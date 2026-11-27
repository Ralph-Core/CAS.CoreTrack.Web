using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pip;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Pip;

public class PipSessionConfiguration : IEntityTypeConfiguration<PipSession>
{
	public void Configure(EntityTypeBuilder<PipSession> builder)
	{
		builder.ToTable("Sessions", "pip", t =>
		{
			// Same values as RecordStatus (Application): Pending, Completed. Manual/pip_align_1_SessionStatus.sql.
			t.HasCheckConstraint("CK_Sessions_Status", "[Status] = N'Completed' OR [Status] = N'Pending'");
			t.HasCheckConstraint("CK_Sessions_Period",
				"[PeriodEnd] IS NULL OR [PeriodStart] IS NULL OR [PeriodEnd] >= [PeriodStart]");
			t.HasCheckConstraint("CK_Sessions_Duration",
				"[DurationEnd] IS NULL OR [DurationStart] IS NULL OR [DurationEnd] >= [DurationStart]");
			t.HasCheckConstraint("CK_Sessions_ReviewLength", "[ReviewLength] IS NULL OR [ReviewLength] >= (0)");
		});
		builder.HasKey(e => e.SessionId).HasName("PK_Sessions");
		builder.Property(e => e.SessionId).HasColumnName("SessionId").ValueGeneratedOnAdd();
		builder.Property(e => e.EmployeeId).HasColumnName("EmployeeId");
		builder.Property(e => e.PositionTitle).HasColumnName("PositionTitle").HasMaxLength(500);
		builder.Property(e => e.DepartmentId).HasColumnName("DepartmentId");
		builder.Property(e => e.DepartmentName).HasColumnName("DepartmentName").HasMaxLength(500);
		builder.Property(e => e.L1ManagerId).HasColumnName("L1ManagerId");
		builder.Property(e => e.L1PositionTitle).HasColumnName("L1PositionTitle").HasMaxLength(500);
		builder.Property(e => e.L2ManagerId).HasColumnName("L2ManagerId");
		builder.Property(e => e.L2PositionTitle).HasColumnName("L2PositionTitle").HasMaxLength(500);
		builder.Property(e => e.StatusId).HasColumnName("StatusId");
		builder.Property(e => e.Status).HasColumnName("Status").HasMaxLength(50).IsRequired()
			.HasDefaultValue("Pending").ValueGeneratedNever();
		builder.Property(e => e.PeriodStart).HasColumnName("PeriodStart").HasColumnType("date");
		builder.Property(e => e.PeriodEnd).HasColumnName("PeriodEnd").HasColumnType("date");
		builder.Property(e => e.ReviewLength).HasColumnName("ReviewLength").HasPrecision(5, 2);
		builder.Property(e => e.DurationStart).HasColumnName("DurationStart").HasColumnType("date");
		builder.Property(e => e.DurationEnd).HasColumnName("DurationEnd").HasColumnType("date");
		builder.Property(e => e.FirstMonthEndReview).HasColumnName("FirstMonthEndReview").HasColumnType("date");
		builder.Property(e => e.SecondMonthEndReview).HasColumnName("SecondMonthEndReview").HasColumnType("date");
		builder.Property(e => e.AttachmentFileName).HasColumnName("AttachmentFileName").HasColumnType("nvarchar(max)");
		builder.Property(e => e.IsDeleted).HasColumnName("IsDeleted").HasDefaultValue(false).ValueGeneratedNever();
		// INT NOT NULL: a save with no signed-in user is refused by AuditableEntityInterceptor.
		builder.Property(e => e.CreatedBy).HasColumnName("CreatedBy").IsRequired();
		builder.Property(e => e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();
		builder.Property(e => e.UpdatedBy).HasColumnName("UpdatedBy");
		builder.Property(e => e.UpdatedAt).HasColumnName("UpdatedAt").HasColumnType("datetime")
			// Race guard (Plan 05 R2): every edit, acknowledgement, check-in change and delete moves UpdatedAt, so
			// UPDATE ... WHERE UpdatedAt = <value read> loses (409) when another of them committed in between.
			// A never-edited PIP reads NULL and compares IS NULL; DATETIME round-trips exactly.
			.IsConcurrencyToken();

		// Serves "PIPs about an employee" (My records, the employee list, the record scope filter).
		builder.HasIndex(e => e.EmployeeId).HasDatabaseName("IX_Sessions_EmployeeId");
		// Serves "PIPs a supervisor wrote" (own edit/delete scope, the check-in creator rule).
		builder.HasIndex(e => e.CreatedBy).HasDatabaseName("IX_Sessions_CreatedBy");
		// Serves department scope.
		builder.HasIndex(e => e.DepartmentId).HasDatabaseName("IX_Sessions_DepartmentId");
		// Serves the FK to Statuses.
		builder.HasIndex(e => e.StatusId).HasDatabaseName("IX_Sessions_StatusId");

		builder.HasOne(d => d.LegacyStatus).WithMany()
			.HasForeignKey(d => d.StatusId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_Sessions_Statuses");
	}
}
