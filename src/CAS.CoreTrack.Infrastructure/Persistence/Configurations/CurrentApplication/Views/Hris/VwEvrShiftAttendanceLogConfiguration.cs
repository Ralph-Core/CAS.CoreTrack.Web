using CAS.CoreTrack.Domain.Entities.CurrentApplication.Views.Hris;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Views.Hris;

public class VwEvrShiftAttendanceLogConfiguration : IEntityTypeConfiguration<VwEvrShiftAttendanceLog>
{
	public void Configure(EntityTypeBuilder<VwEvrShiftAttendanceLog> builder)
	{
		// Deployed on the dev server as app.ShiftAttendanceLogsView with snake_case columns
		// (references/database/Current/app_views.sql).
		builder.HasNoKey().ToView("ShiftAttendanceLogsView", "app");

		builder.Property(e => e.Id).HasColumnName("id");
		builder.Property(e => e.EmployeeId).HasColumnName("employee_id");
		builder.Property(e => e.ShiftDate).HasColumnName("shift_date");
		builder.Property(e => e.MnlShiftDate).HasColumnName("mnl_shift_date");
		builder.Property(e => e.MnlScheduledStart).HasColumnType("datetime").HasColumnName("mnl_scheduled_start");
		builder.Property(e => e.MnlActualClockIn).HasColumnType("datetime").HasColumnName("mnl_actual_clock_in");
		builder.Property(e => e.MnlShiftChangeStart).HasColumnType("datetime").HasColumnName("mnl_shift_change_start");
		builder.Property(e => e.ScheduleTagId).HasColumnName("schedule_tag_id");
		builder.Property(e => e.ScheduleTagName).HasColumnName("schedule_tag_name");
		builder.Property(e => e.ScheduleTagGroupId).HasColumnName("schedule_tag_group_id");
		builder.Property(e => e.IsExcuse).HasColumnName("is_excuse");
	}
}
