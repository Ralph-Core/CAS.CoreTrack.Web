using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pev;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Pev;

public class EvaluationSignatureConfiguration : IEntityTypeConfiguration<EvaluationSignature>
{
	public void Configure(EntityTypeBuilder<EvaluationSignature> builder)
	{
		builder.ToTable("Signatures", "pev");
		builder.HasKey(e => e.EvaluationSignatureId).HasName("PK_Signatures");
		builder.Property(e => e.EvaluationSignatureId).HasColumnName("EvaluationSignatureId").ValueGeneratedOnAdd();
		builder.Property(e => e.EvaluationId).HasColumnName("EvaluationId");
		builder.Property(e => e.Role).HasColumnName("Role").HasMaxLength(100).IsRequired();
		builder.Property(e => e.SignedByEmployeeId).HasColumnName("SignedByEmployeeId");
		builder.Property(e => e.Signature).HasColumnName("Signature").HasColumnType("nvarchar(max)").IsRequired();
		// The lifecycle stamps SignedAt from IDateTimeProvider (D6); the GETDATE() default is never used.
		builder.Property(e => e.SignedAt).HasColumnName("SignedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();

		// Serves "an evaluation's signatures" and the FK to Evaluations.
		builder.HasIndex(e => e.EvaluationId).HasDatabaseName("IX_Signatures_EvaluationId");
		// One signature per role per evaluation (BR-SIG-006; Manual/pev_align_2_SignatureRoleUnique.sql).
		// Not filtered: pev.Signatures has no IsDeleted, so every row is live.
		builder.HasIndex(e => new { e.EvaluationId, e.Role }).IsUnique()
			.HasDatabaseName("UX_Signatures_EvaluationId_Role");

		builder.HasOne(d => d.Evaluation).WithMany(p => p.Signatures)
			.HasForeignKey(d => d.EvaluationId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_Signatures_Evaluations");
	}
}
