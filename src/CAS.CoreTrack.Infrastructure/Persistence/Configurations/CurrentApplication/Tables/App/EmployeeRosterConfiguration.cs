using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.App;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.App;

public class EmployeeRosterConfiguration : IEntityTypeConfiguration<EmployeeRoster>
{
	public void Configure(EntityTypeBuilder<EmployeeRoster> builder)
	{
		builder.ToTable("EmployeeRosters", "app");
		builder.HasKey(e => e.EmployeeRosterId).HasName("PK_EmployeeRosters");
		builder.Property(e => e.EmployeeRosterId).HasColumnName("EmployeeRosterId").ValueGeneratedOnAdd();
		builder.Property(e => e.EmployeeId).HasColumnName("EmployeeId");
		builder.Property(e => e.EmployeeName).HasColumnName("EmployeeName").HasMaxLength(500).IsRequired();
		builder.Property(e => e.EmployeeSystemName).HasColumnName("EmployeeSystemName").HasMaxLength(500);
		builder.Property(e => e.TeamId).HasColumnName("TeamId");
		builder.Property(e => e.TeamLeadId).HasColumnName("TeamLeadId");
		builder.Property(e => e.IsActive).HasColumnName("IsActive").HasDefaultValue(true).ValueGeneratedNever();
		// INT NOT NULL: see RosterTeamConfiguration.
		builder.Property(e => e.CreatedBy).HasColumnName("CreatedBy").IsRequired();
		builder.Property(e => e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();
		builder.Property(e => e.UpdatedBy).HasColumnName("UpdatedBy");
		builder.Property(e => e.UpdatedAt).HasColumnName("UpdatedAt").HasColumnType("datetime");

		// One active roster row per employee (the "already on a team" check).
		builder.HasIndex(e => e.EmployeeId).IsUnique().HasDatabaseName("UX_EmployeeRosters_EmployeeId_Active")
			.HasFilter("[IsActive] = 1");
		// Serves "active members of a team" and the FK to RosterTeams.
		builder.HasIndex(e => e.TeamId).HasDatabaseName("IX_EmployeeRosters_TeamId_Active")
			.HasFilter("[IsActive] = 1");
		// Serves "the employees a team lead leads".
		builder.HasIndex(e => e.TeamLeadId).HasDatabaseName("IX_EmployeeRosters_TeamLeadId");

		builder.HasOne(d => d.Team).WithMany(p => p.EmployeeRosters)
			.HasForeignKey(d => d.TeamId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_EmployeeRosters_RosterTeams");
	}
}
