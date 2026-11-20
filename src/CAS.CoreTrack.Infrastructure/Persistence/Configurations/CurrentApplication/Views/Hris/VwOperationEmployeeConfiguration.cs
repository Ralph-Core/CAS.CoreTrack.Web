using CAS.CoreTrack.Domain.Entities.CurrentApplication.Views.Hris;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Views.Hris;

public class VwOperationEmployeeConfiguration : IEntityTypeConfiguration<VwOperationEmployee>
{
	public void Configure(EntityTypeBuilder<VwOperationEmployee> builder)
	{
		// No key: the old portal keyed on EmployeeId, but the migration scripts 06/07 warn that an
		// employee can appear with more than one department in this view.
		builder.HasNoKey().ToView("vw_operation_employees", "app");

		builder.Property(e => e.IsActive).HasColumnName("IsActive");
		builder.Property(e => e.EmployeeId).HasColumnName("EmployeeId");
		builder.Property(e => e.FirstName).IsRequired().HasMaxLength(500).HasColumnName("FirstName");
		builder.Property(e => e.LastName).IsRequired().HasMaxLength(500).HasColumnName("LastName");
		builder.Property(e => e.DepartmentId).HasColumnName("DepartmentId");
		builder.Property(e => e.DepartmentGroupId).HasColumnName("DepartmentGroupId");
		builder.Property(e => e.CoreServiceId).HasColumnName("CoreServiceId");
		builder.Property(e => e.TeamId).HasColumnName("TeamId");
		builder.Property(e => e.DepartmentName).HasColumnName("DepartmentName");
		builder.Property(e => e.TeamName).HasColumnName("TeamName");
		builder.Property(e => e.Position).HasColumnName("Position");
		builder.Property(e => e.CompanyEmail).HasColumnName("CompanyEmail");
	}
}
