using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Scr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Scr;

public class ScorecardConfiguration : IEntityTypeConfiguration<Scorecard>
{
	public void Configure(EntityTypeBuilder<Scorecard> builder)
	{
		builder.ToTable("Scorecards", "scr", t =>
		{
			// Same values as RecordStatus (Application): Pending, Completed.
			t.HasCheckConstraint("CK_Scorecards_Status", "[Status] IN (N'Pending', N'Completed')");
			t.HasCheckConstraint("CK_Scorecards_Period", "[PeriodEndDate] >= [PeriodStartDate]");
		});
		builder.HasKey(e => e.ScorecardId).HasName("PK_Scorecards");
		builder.Property(e => e.ScorecardId).HasColumnName("ScorecardId").ValueGeneratedOnAdd();
		builder.Property(e => e.EmployeeId).HasColumnName("EmployeeId");
		builder.Property(e => e.EmployeePosition).HasColumnName("EmployeePosition").HasMaxLength(300);
		builder.Property(e => e.DepartmentId).HasColumnName("DepartmentId");
		builder.Property(e => e.DepartmentName).HasColumnName("DepartmentName").HasMaxLength(300);
		builder.Property(e => e.EvaluatorId).HasColumnName("EvaluatorId");
		builder.Property(e => e.PeriodStartDate).HasColumnName("PeriodStartDate").HasColumnType("date");
		builder.Property(e => e.PeriodEndDate).HasColumnName("PeriodEndDate").HasColumnType("date");
		builder.Property(e => e.EvaluationDate).HasColumnName("EvaluationDate").HasColumnType("date");
		builder.Property(e => e.SupervisorComments).HasColumnName("SupervisorComments").HasColumnType("nvarchar(max)");
		builder.Property(e => e.AgentComments).HasColumnName("AgentComments").HasColumnType("nvarchar(max)");
		builder.Property(e => e.Status).HasColumnName("Status").HasMaxLength(50).IsRequired()
			.HasDefaultValue("Pending").ValueGeneratedNever()
			// Race guard: UPDATE ... WHERE Status = <value read>. A second acknowledgement or an edit after
			// signing loses with DbUpdateConcurrencyException (mapped to 409).
			.IsConcurrencyToken();
		builder.Property(e => e.SnapshotAt).HasColumnName("SnapshotAt").HasColumnType("datetime");
		// Frozen SFR3 card flags: BIT NOT NULL with no default, the service always sets them (D6).
		builder.Property(e => e.HasSfr3MetricsCard).HasColumnName("HasSfr3MetricsCard").ValueGeneratedNever();
		builder.Property(e => e.HasSfr3AggregateCard).HasColumnName("HasSfr3AggregateCard").ValueGeneratedNever();
		builder.Property(e => e.IsDeleted).HasColumnName("IsDeleted").HasDefaultValue(false).ValueGeneratedNever()
			// SEC L4 race guard (a mapping, no schema change): UPDATE ... WHERE IsDeleted = <value read>. An
			// acknowledgement or edit loaded before a delete commits loses with DbUpdateConcurrencyException (409).
			.IsConcurrencyToken();
		// INT NOT NULL: a save with no signed-in user is refused by AuditableEntityInterceptor.
		builder.Property(e => e.CreatedBy).HasColumnName("CreatedBy").IsRequired();
		builder.Property(e => e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();
		builder.Property(e => e.UpdatedBy).HasColumnName("UpdatedBy");
		builder.Property(e => e.UpdatedAt).HasColumnName("UpdatedAt").HasColumnType("datetime");

		// Serves "scorecards about an employee" (My records, the employee list, the record scope filter).
		builder.HasIndex(e => e.EmployeeId).HasDatabaseName("IX_Scorecards_EmployeeId");
		// Serves "scorecards a supervisor wrote".
		builder.HasIndex(e => e.EvaluatorId).HasDatabaseName("IX_Scorecards_EvaluatorId");
		// Serves department scope and the score-source lookup by department.
		builder.HasIndex(e => e.DepartmentId).HasDatabaseName("IX_Scorecards_DepartmentId");
	}
}
