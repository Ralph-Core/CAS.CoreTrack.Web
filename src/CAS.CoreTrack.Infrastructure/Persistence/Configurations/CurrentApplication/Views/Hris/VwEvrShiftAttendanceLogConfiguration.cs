using CAS.CoreTrack.Domain.Entities.CurrentApplication.Views.Hris;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Views.Hris;

public class VwEvrShiftAttendanceLogConfiguration : IEntityTypeConfiguration<VwEvrShiftAttendanceLog>
{
	public void Configure(EntityTypeBuilder<VwEvrShiftAttendanceLog> builder)
	{
		builder.HasNoKey().ToView("vw_evr_shift_attendance_logs", "app");

		builder.Property(e => e.Id).HasColumnName("Id");
		builder.Property(e => e.EmployeeId).HasColumnName("EmployeeId");
		builder.Property(e => e.ShiftDate).HasColumnName("ShiftDate");
		builder.Property(e => e.MnlShiftDate).HasColumnName("MnlShiftDate");
		builder.Property(e => e.MnlScheduledStart).HasColumnType("datetime").HasColumnName("MnlScheduledStart");
		builder.Property(e => e.MnlActualClockIn).HasColumnType("datetime").HasColumnName("MnlActualClockIn");
		builder.Property(e => e.MnlShiftChangeStart).HasColumnType("datetime").HasColumnName("MnlShiftChangeStart");
		builder.Property(e => e.ScheduleTagId).HasColumnName("ScheduleTagId");
		builder.Property(e => e.ScheduleTagName).HasColumnName("ScheduleTagName");
		builder.Property(e => e.ScheduleTagGroupId).HasColumnName("ScheduleTagGroupId");
		builder.Property(e => e.IsExcuse).HasColumnName("IsExcuse");
	}
}
