using CAS.CoreTrack.Domain.Entities.CurrentApplication.Views.Hris;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Views.Hris;

public class VwDepartmentConfiguration : IEntityTypeConfiguration<VwDepartment>
{
	public void Configure(EntityTypeBuilder<VwDepartment> builder)
	{
		// No key: a view. app.DepartmentsView selects id, Name, alias and three more columns from
		// [core.hris].dbo.Departments where IsActive = 1 (references/database/Current/app_views.sql).
		builder.HasNoKey().ToView("DepartmentsView", "app");

		builder.Property(e => e.Id).HasColumnName("id");
		builder.Property(e => e.Name).HasColumnName("Name");
		builder.Property(e => e.Alias).HasColumnName("alias");
		builder.Property(e => e.DepartmentStatusId).HasColumnName("DepartmentStatusId");
		builder.Property(e => e.DepartmentGroupId).HasColumnName("DepartmentGroupId");
		builder.Property(e => e.CoreServiceId).HasColumnName("CoreServiceId");
	}
}
