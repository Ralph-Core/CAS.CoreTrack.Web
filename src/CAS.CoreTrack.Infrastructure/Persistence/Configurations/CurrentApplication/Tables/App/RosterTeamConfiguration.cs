using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.App;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.App;

public class RosterTeamConfiguration : IEntityTypeConfiguration<RosterTeam>
{
	public void Configure(EntityTypeBuilder<RosterTeam> builder)
	{
		builder.ToTable("RosterTeams", "app");
		builder.HasKey(e => e.TeamId).HasName("PK_RosterTeams");
		builder.Property(e => e.TeamId).HasColumnName("TeamId").ValueGeneratedOnAdd();
		builder.Property(e => e.TeamName).HasColumnName("TeamName").HasMaxLength(100).IsRequired();
		// No FK to departments / employees until the cross-schema pass.
		builder.Property(e => e.DepartmentId).HasColumnName("DepartmentId");
		builder.Property(e => e.DefaultTeamLeadId).HasColumnName("DefaultTeamLeadId");
		builder.Property(e => e.IsActive).HasColumnName("IsActive").HasDefaultValue(true).ValueGeneratedNever();
		// INT NOT NULL: IsRequired() makes the model non-nullable even though the property is int?
		// (IAuditableRecord); AuditableEntityInterceptor reads this to refuse a save with no user.
		builder.Property(e => e.CreatedBy).HasColumnName("CreatedBy").IsRequired();
		builder.Property(e => e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();
		builder.Property(e => e.UpdatedBy).HasColumnName("UpdatedBy");
		builder.Property(e => e.UpdatedAt).HasColumnName("UpdatedAt").HasColumnType("datetime");

		// Active team names are unique (the "team name already exists" check).
		builder.HasIndex(e => e.TeamName).IsUnique().HasDatabaseName("UX_RosterTeams_TeamName_Active")
			.HasFilter("[IsActive] = 1");
		// Serves "teams of a department".
		builder.HasIndex(e => e.DepartmentId).HasDatabaseName("IX_RosterTeams_DepartmentId");
	}
}
