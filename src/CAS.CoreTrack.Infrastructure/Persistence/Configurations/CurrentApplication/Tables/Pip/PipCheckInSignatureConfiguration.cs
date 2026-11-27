using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pip;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Pip;

public class PipCheckInSignatureConfiguration : IEntityTypeConfiguration<PipCheckInSignature>
{
	public void Configure(EntityTypeBuilder<PipCheckInSignature> builder)
	{
		builder.ToTable("WeeklyCheckInSignatures", "pip", t =>
			t.HasCheckConstraint("CK_WeeklyCheckInSignatures_Role", "[Role] = N'Manager' OR [Role] = N'Employee'"));
		builder.HasKey(e => e.WeeklyCheckInSignatureId).HasName("PK_WeeklyCheckInSignatures");
		builder.Property(e => e.WeeklyCheckInSignatureId).HasColumnName("WeeklyCheckInSignatureId")
			.ValueGeneratedOnAdd();
		builder.Property(e => e.WeeklyCheckInId).HasColumnName("WeeklyCheckInId");
		builder.Property(e => e.Role).HasColumnName("Role").HasMaxLength(50).IsRequired();
		builder.Property(e => e.SignedByEmployeeId).HasColumnName("SignedByEmployeeId");
		builder.Property(e => e.Signature).HasColumnName("Signature").HasColumnType("nvarchar(max)").IsRequired();
		// The service stamps SignedAt from IDateTimeProvider (D6); the GETDATE() default is never used.
		builder.Property(e => e.SignedAt).HasColumnName("SignedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();

		// One signature per role per check-in (BR-SIG-006). Unique constraint in SQL; not filtered: no IsDeleted.
		// Also serves "a check-in's signatures" and the FK to WeeklyCheckInLogs.
		builder.HasIndex(e => new { e.WeeklyCheckInId, e.Role }).IsUnique()
			.HasDatabaseName("UQ_WeeklyCheckInSignatures_CheckIn_Role");

		builder.HasOne(d => d.CheckIn).WithMany(p => p.Signatures)
			.HasForeignKey(d => d.WeeklyCheckInId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_WeeklyCheckInSignatures_WeeklyCheckInLogs");
	}
}
