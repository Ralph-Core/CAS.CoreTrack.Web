using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Scr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Scr;

public class ScorecardSignatureConfiguration : IEntityTypeConfiguration<ScorecardSignature>
{
	public void Configure(EntityTypeBuilder<ScorecardSignature> builder)
	{
		builder.ToTable("Signatures", "scr");
		builder.HasKey(e => e.ScorecardSignatureId).HasName("PK_Signatures");
		builder.Property(e => e.ScorecardSignatureId).HasColumnName("ScorecardSignatureId").ValueGeneratedOnAdd();
		builder.Property(e => e.ScorecardId).HasColumnName("ScorecardId");
		builder.Property(e => e.Role).HasColumnName("Role").HasMaxLength(100).IsRequired();
		builder.Property(e => e.SignedByEmployeeId).HasColumnName("SignedByEmployeeId");
		builder.Property(e => e.Signature).HasColumnName("Signature").HasColumnType("nvarchar(max)").IsRequired();
		// The lifecycle stamps SignedAt from IDateTimeProvider (D6); the GETDATE() default is never used.
		builder.Property(e => e.SignedAt).HasColumnName("SignedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();
		builder.Property(e => e.IsDeleted).HasColumnName("IsDeleted").HasDefaultValue(false).ValueGeneratedNever();

		// Serves "a scorecard's signatures" and the FK to Scorecards.
		builder.HasIndex(e => e.ScorecardId).HasDatabaseName("IX_Signatures_ScorecardId");
		// One live signature per role per scorecard (BR-SIG-006; Manual/scr_align_2_SignatureRoleUnique.sql).
		builder.HasIndex(e => new { e.ScorecardId, e.Role }).IsUnique()
			.HasFilter("([IsDeleted]=(0))").HasDatabaseName("UX_Signatures_ScorecardId_Role_Live");

		builder.HasOne(d => d.Scorecard).WithMany(p => p.Signatures)
			.HasForeignKey(d => d.ScorecardId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_Signatures_Scorecards");
	}
}
