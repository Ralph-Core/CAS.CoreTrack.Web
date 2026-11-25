using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pev;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Pev;

public class EvaluationConfiguration : IEntityTypeConfiguration<Evaluation>
{
	public void Configure(EntityTypeBuilder<Evaluation> builder)
	{
		builder.ToTable("Evaluations", "pev", t =>
		{
			// Same values as RecordStatus (Application): Pending, Completed.
			t.HasCheckConstraint("CK_Evaluations_Status", "[Status] IN (N'Pending', N'Completed')");
			t.HasCheckConstraint("CK_Evaluations_Period", "[PeriodEndDate] >= [PeriodStartDate]");
		});
		builder.HasKey(e => e.EvaluationId).HasName("PK_Evaluations");
		builder.Property(e => e.EvaluationId).HasColumnName("EvaluationId").ValueGeneratedOnAdd();
		builder.Property(e => e.TemplateId).HasColumnName("TemplateId");
		builder.Property(e => e.EmployeeId).HasColumnName("EmployeeId");
		builder.Property(e => e.EmployeePosition).HasColumnName("EmployeePosition").HasMaxLength(300);
		builder.Property(e => e.DepartmentId).HasColumnName("DepartmentId");
		builder.Property(e => e.DepartmentName).HasColumnName("DepartmentName").HasMaxLength(300);
		builder.Property(e => e.EvaluatorId).HasColumnName("EvaluatorId");
		builder.Property(e => e.PeriodStartDate).HasColumnName("PeriodStartDate").HasColumnType("date");
		builder.Property(e => e.PeriodEndDate).HasColumnName("PeriodEndDate").HasColumnType("date");
		builder.Property(e => e.EvaluationDate).HasColumnName("EvaluationDate").HasColumnType("date");
		builder.Property(e => e.OverallScore).HasColumnName("OverallScore").HasColumnType("decimal(6,3)");
		builder.Property(e => e.RatingId).HasColumnName("RatingId");
		builder.Property(e => e.RatingLabel).HasColumnName("RatingLabel").HasMaxLength(100);
		builder.Property(e => e.Strengths).HasColumnName("Strengths").HasColumnType("nvarchar(max)");
		builder.Property(e => e.AreasForImprovement).HasColumnName("AreasForImprovement").HasColumnType("nvarchar(max)");
		builder.Property(e => e.AdditionalRemarks).HasColumnName("AdditionalRemarks").HasColumnType("nvarchar(max)");
		builder.Property(e => e.Status).HasColumnName("Status").HasMaxLength(50).IsRequired()
			.HasDefaultValue("Pending").ValueGeneratedNever()
			// Race guard: UPDATE ... WHERE Status = <value read>. A second acknowledgement or an edit after
			// signing loses with DbUpdateConcurrencyException (mapped to 409).
			.IsConcurrencyToken();
		builder.Property(e => e.SnapshotAt).HasColumnName("SnapshotAt").HasColumnType("datetime");
		// Frozen SFR3 card flags: BIT NOT NULL with no default, the service always sets them (D6).
		// Manual/pev_align_1_Sfr3CardFlags.sql.
		builder.Property(e => e.HasSfr3MetricsCard).HasColumnName("HasSfr3MetricsCard").ValueGeneratedNever();
		builder.Property(e => e.HasSfr3AggregateCard).HasColumnName("HasSfr3AggregateCard").ValueGeneratedNever();
		builder.Property(e => e.IsDeleted).HasColumnName("IsDeleted").HasDefaultValue(false).ValueGeneratedNever()
			// Race guard: UPDATE ... WHERE IsDeleted = <value read>. An acknowledgement or edit loaded
			// before a delete commits loses with DbUpdateConcurrencyException (409).
			.IsConcurrencyToken();
		// INT NOT NULL: a save with no signed-in user is refused by AuditableEntityInterceptor.
		builder.Property(e => e.CreatedBy).HasColumnName("CreatedBy").IsRequired();
		builder.Property(e => e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();
		builder.Property(e => e.UpdatedBy).HasColumnName("UpdatedBy");
		builder.Property(e => e.UpdatedAt).HasColumnName("UpdatedAt").HasColumnType("datetime");

		// Serves "evaluations about an employee" (My records, the employee list, the record scope filter).
		builder.HasIndex(e => e.EmployeeId).HasDatabaseName("IX_Evaluations_EmployeeId");
		// Serves "evaluations a supervisor wrote".
		builder.HasIndex(e => e.EvaluatorId).HasDatabaseName("IX_Evaluations_EvaluatorId");
		// Serves department scope and the HR (SFR3 department) scope.
		builder.HasIndex(e => e.DepartmentId).HasDatabaseName("IX_Evaluations_DepartmentId");
		// Serves the FK to Templates ("evaluations that used a template").
		builder.HasIndex(e => e.TemplateId).HasDatabaseName("IX_Evaluations_TemplateId");

		builder.HasOne(d => d.Template).WithMany(p => p.Evaluations)
			.HasForeignKey(d => d.TemplateId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_Evaluations_Templates");
		builder.HasOne(d => d.Rating).WithMany()
			.HasForeignKey(d => d.RatingId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_Evaluations_RatingScales");
	}
}
