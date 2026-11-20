using CAS.CoreTrack.Domain.Entities.CurrentApplication.Views.Hris;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Views.Hris;

public class VwEvrTraineeEmployeeConfiguration : IEntityTypeConfiguration<VwEvrTraineeEmployee>
{
	public void Configure(EntityTypeBuilder<VwEvrTraineeEmployee> builder)
	{
		// Read-only view, no key: uniqueness of EmployeeId is not guaranteed by a constraint.
		builder.HasNoKey().ToView("vw_evr_trainee_employees", "app");

		builder.Property(e => e.EmployeeId).HasColumnName("EmployeeId");
		builder.Property(e => e.Eid).HasColumnName("Eid");
		builder.Property(e => e.FirstName).HasColumnName("FirstName");
		builder.Property(e => e.LastName).HasColumnName("LastName");
		builder.Property(e => e.EmploymentStatus).HasColumnName("EmploymentStatus");
		builder.Property(e => e.DateHired).HasColumnName("DateHired");
		builder.Property(e => e.DepartmentId).HasColumnName("DepartmentId");
		builder.Property(e => e.DepartmentName).HasColumnName("DepartmentName");
		builder.Property(e => e.DepartmentGroupId).HasColumnName("DepartmentGroupId");
		builder.Property(e => e.CoreServiceId).HasColumnName("CoreServiceId");
		builder.Property(e => e.TeamId).HasColumnName("TeamId");
		builder.Property(e => e.TeamName).HasColumnName("TeamName");
		builder.Property(e => e.ImmediateSuperiorId).HasColumnName("ImmediateSuperiorId");
		builder.Property(e => e.CompanyEmail).HasColumnName("CompanyEmail");
		builder.Property(e => e.IsActive).HasColumnName("IsActive");
		builder.Property(e => e.Position).HasColumnName("Position");
		builder.Property(e => e.RegularizationDate).HasColumnName("RegularizationDate");
	}
}
