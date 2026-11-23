using CAS.CoreTrack.Domain.Entities.CurrentApplication.Views.Hris;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Views.Hris;

public class VwOperationEmployeeConfiguration : IEntityTypeConfiguration<VwOperationEmployee>
{
	public void Configure(EntityTypeBuilder<VwOperationEmployee> builder)
	{
		// No key: the old portal keyed on EmployeeId, but the migration scripts 06/07 warn that an
		// employee can appear more than once.
		// app.OperationEmployeeView, PascalCase columns (references/database/Current/app_views.sql).
		// It was created in dbo on the dev server; Ralph is moving it to app (2026-11-24).
		builder.HasNoKey().ToView("OperationEmployeeView", "app");

		builder.Property(e => e.IsActive).HasColumnName("IsActive");
		builder.Property(e => e.EmployeeId).HasColumnName("EmployeeId");
		builder.Property(e => e.FirstName).IsRequired().HasMaxLength(500).HasColumnName("FirstName");
		builder.Property(e => e.LastName).IsRequired().HasMaxLength(500).HasColumnName("LastName");
		builder.Property(e => e.Position).HasColumnName("Position");
		builder.Property(e => e.ImmediateSuperior).HasColumnName("ImmediateSuperior");
		builder.Property(e => e.DepartmentId).HasColumnName("DepartmentId");
		builder.Property(e => e.TeamId).HasColumnName("TeamId");
		builder.Property(e => e.DepartmentGroupId).HasColumnName("DepartmentGroupId");
		builder.Property(e => e.DepartmentName).HasColumnName("DepartmentName");
		builder.Property(e => e.TeamName).HasColumnName("TeamName");
		builder.Property(e => e.CompanyEmail).HasColumnName("CompanyEmail");
		builder.Property(e => e.CoreServiceId).HasColumnName("CoreServiceId");
	}
}
