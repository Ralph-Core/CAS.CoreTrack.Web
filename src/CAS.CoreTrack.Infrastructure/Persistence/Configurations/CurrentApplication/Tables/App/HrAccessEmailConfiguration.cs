using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.App;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.App;

public class HrAccessEmailConfiguration : IEntityTypeConfiguration<HrAccessEmail>
{
	public void Configure(EntityTypeBuilder<HrAccessEmail> builder)
	{
		// Values of HrAccessScopes.
		builder.ToTable("HrAccessEmails", "app", t =>
			t.HasCheckConstraint("CK_HrAccessEmails_Scope", "[Scope] IN (N'SFR3_PEV')"));
		builder.HasKey(e => e.HrAccessEmailId).HasName("PK_HrAccessEmails");
		builder.Property(e => e.HrAccessEmailId).HasColumnName("HrAccessEmailId").ValueGeneratedOnAdd();
		// Explicit case-insensitive collation, so the unique index does not depend on the database default
		// (Manual/app_align_3_HrAccessEmails.sql). The caller's email is a column of another collation, so
		// CurrentUser.HrAccessListMatch states this collation on BOTH sides of the match (SEC H1, error 468).
		builder.Property(e => e.Email).HasColumnName("Email").HasMaxLength(320).IsRequired()
			.UseCollation("Latin1_General_CI_AS");
		builder.Property(e => e.Scope).HasColumnName("Scope").HasMaxLength(50).IsRequired();
		builder.Property(e => e.IsDeleted).HasColumnName("IsDeleted").HasDefaultValue(false).ValueGeneratedNever();
		builder.Property(e => e.CreatedBy).HasColumnName("CreatedBy");
		// No DB default: the service stamps CreatedAt from IDateTimeProvider (ADR 0009).
		builder.Property(e => e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime").ValueGeneratedNever();
		builder.Property(e => e.UpdatedBy).HasColumnName("UpdatedBy");
		builder.Property(e => e.UpdatedAt).HasColumnName("UpdatedAt").HasColumnType("datetime");

		// Serves "is the caller's email on the live list?" and refuses a duplicate live email (ADR 0002 filter).
		builder.HasIndex(e => e.Email).IsUnique().HasFilter("[IsDeleted] = 0")
			.HasDatabaseName("UX_HrAccessEmails_Email_Live");
	}
}
