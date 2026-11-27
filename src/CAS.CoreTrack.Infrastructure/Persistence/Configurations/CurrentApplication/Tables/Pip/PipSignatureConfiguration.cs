using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pip;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Pip;

public class PipSignatureConfiguration : IEntityTypeConfiguration<PipSignature>
{
	public void Configure(EntityTypeBuilder<PipSignature> builder)
	{
		builder.ToTable("Signatures", "pip", t =>
			t.HasCheckConstraint("CK_Signatures_Role", "[Role] = N'Employee' OR [Role] = N'Supervisor'"));
		builder.HasKey(e => e.SignatureId).HasName("PK_Signatures");
		builder.Property(e => e.SignatureId).HasColumnName("SignatureId").ValueGeneratedOnAdd();
		builder.Property(e => e.SessionId).HasColumnName("SessionId");
		builder.Property(e => e.Role).HasColumnName("Role").HasMaxLength(300).IsRequired();
		builder.Property(e => e.SignedByEmployeeId).HasColumnName("SignedByEmployeeId");
		builder.Property(e => e.Signature).HasColumnName("Signature").HasColumnType("nvarchar(max)").IsRequired();
		// The service stamps SignedAt from IDateTimeProvider (D6); the GETDATE() default is never used.
		builder.Property(e => e.SignedAt).HasColumnName("SignedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();

		// One signature per role per PIP (BR-SIG-006). Unique constraint in SQL; not filtered: no IsDeleted.
		// Also serves "a PIP's signatures" and the FK to Sessions.
		builder.HasIndex(e => new { e.SessionId, e.Role }).IsUnique().HasDatabaseName("UQ_Signatures_Session_Role");

		builder.HasOne(d => d.Session).WithMany(p => p.Signatures)
			.HasForeignKey(d => d.SessionId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_Signatures_Sessions");
	}
}
