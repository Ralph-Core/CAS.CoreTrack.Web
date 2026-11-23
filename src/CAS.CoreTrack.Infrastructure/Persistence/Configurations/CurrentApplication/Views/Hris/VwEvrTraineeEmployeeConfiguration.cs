using CAS.CoreTrack.Domain.Entities.CurrentApplication.Views.Hris;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Views.Hris;

public class VwEvrTraineeEmployeeConfiguration : IEntityTypeConfiguration<VwEvrTraineeEmployee>
{
	public void Configure(EntityTypeBuilder<VwEvrTraineeEmployee> builder)
	{
		// Read-only view, no key: uniqueness of EmployeeId is not guaranteed by a constraint.
		// Deployed on the dev server as app.TraineeEmployeeView with snake_case columns
		// (references/database/Current/app_views.sql).
		builder.HasNoKey().ToView("TraineeEmployeeView", "app");

		builder.Property(e => e.EmployeeId).HasColumnName("employee_id");
		builder.Property(e => e.Eid).HasColumnName("eid");
		builder.Property(e => e.FirstName).HasColumnName("first_name");
		builder.Property(e => e.LastName).HasColumnName("last_name");
		builder.Property(e => e.EmploymentStatus).HasColumnName("employment_status");
		builder.Property(e => e.DateHired).HasColumnName("date_hired");
		builder.Property(e => e.DepartmentId).HasColumnName("department_id");
		builder.Property(e => e.DepartmentName).HasColumnName("department_name");
		builder.Property(e => e.DepartmentGroupId).HasColumnName("department_group_id");
		builder.Property(e => e.CoreServiceId).HasColumnName("core_service_id");
		builder.Property(e => e.TeamId).HasColumnName("team_id");
		builder.Property(e => e.TeamName).HasColumnName("team_name");
		builder.Property(e => e.ImmediateSuperiorId).HasColumnName("immediate_superior_id");
		builder.Property(e => e.CompanyEmail).HasColumnName("company_email");
		builder.Property(e => e.IsActive).HasColumnName("is_active");
		builder.Property(e => e.Position).HasColumnName("position");
		builder.Property(e => e.RegularizationDate).HasColumnName("regularization_date");
	}
}
