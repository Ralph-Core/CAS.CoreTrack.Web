using CAS.CoreTrack.Domain.Entities.CurrentApplication.Views.Hris;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Views.Hris;

public class VwStaffingConfiguration : IEntityTypeConfiguration<VwStaffing>
{
	public void Configure(EntityTypeBuilder<VwStaffing> builder)
	{
		// Deployed on the dev server as app.StaffingLogsView over [system_hris].dbo.Staffings
		// (references/database/Current/app_views.sql). Columns are PascalCase.
		builder.HasNoKey().ToView("StaffingLogsView", "app");

		builder.Property(e => e.Id).HasColumnName("Id");
		builder.Property(e => e.EmployeeId).HasColumnName("EmployeeId");
		builder.Property(e => e.ShiftDate).HasColumnType("datetime").HasColumnName("ShiftDate");
		builder.Property(e => e.ShiftStart).HasColumnType("datetime").HasColumnName("ShiftStart");
		builder.Property(e => e.ShiftEnd).HasColumnType("datetime").HasColumnName("ShiftEnd");
		builder.Property(e => e.ClockIn).HasColumnType("datetime").HasColumnName("ClockIn");
		builder.Property(e => e.ClockOut).HasColumnType("datetime").HasColumnName("ClockOut");
		builder.Property(e => e.Late).HasColumnName("Late");
		builder.Property(e => e.Undertime).HasColumnName("Undertime");
		builder.Property(e => e.Tag).HasMaxLength(500).HasColumnName("Tag");
	}
}
