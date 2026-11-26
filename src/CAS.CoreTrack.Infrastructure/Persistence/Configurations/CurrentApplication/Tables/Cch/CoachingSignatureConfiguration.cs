using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Cch;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Cch;

public class CoachingSignatureConfiguration : IEntityTypeConfiguration<CoachingSignature>
{
	public void Configure(EntityTypeBuilder<CoachingSignature> builder)
	{
		builder.ToTable("Signatures", "cch");
		builder.HasKey(e => e.CoachingSignatureId).HasName("PK_Signatures");
		builder.Property(e => e.CoachingSignatureId).HasColumnName("CoachingSignatureId").ValueGeneratedOnAdd();
		builder.Property(e => e.CoachingId).HasColumnName("CoachingId");
		builder.Property(e => e.Role).HasColumnName("Role").HasMaxLength(100).IsRequired();
		builder.Property(e => e.SignedByEmployeeId).HasColumnName("SignedByEmployeeId");
		builder.Property(e => e.Signature).HasColumnName("Signature").HasColumnType("nvarchar(max)").IsRequired();
		// The lifecycle stamps SignedAt from IDateTimeProvider (D6); the GETDATE() default is never used.
		builder.Property(e => e.SignedAt).HasColumnName("SignedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();

		// Serves "a log's signatures" and the FK to Sessions.
		builder.HasIndex(e => e.CoachingId).HasDatabaseName("IX_Signatures_CoachingId");
		// One signature per role per log (BR-SIG-006; Manual/cch_align_2_SignatureRoleUnique.sql).
		// Not filtered: cch.Signatures has no IsDeleted, so every row is live.
		builder.HasIndex(e => new { e.CoachingId, e.Role }).IsUnique()
			.HasDatabaseName("UX_Signatures_CoachingId_Role");

		builder.HasOne(d => d.Session).WithMany(p => p.Signatures)
			.HasForeignKey(d => d.CoachingId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_Signatures_Sessions");
	}
}
