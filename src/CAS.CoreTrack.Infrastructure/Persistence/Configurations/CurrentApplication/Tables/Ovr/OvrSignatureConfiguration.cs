using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Ovr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Ovr;

public class OvrSignatureConfiguration : IEntityTypeConfiguration<OvrSignature>
{
	public void Configure(EntityTypeBuilder<OvrSignature> builder)
	{
		builder.ToTable("Signatures", "ovr", t =>
			t.HasCheckConstraint("CK_Signatures_Role", "[Role] = N'Employee' OR [Role] = N'Supervisor'"));
		builder.HasKey(e => e.SignatureId).HasName("PK_Signatures");
		builder.Property(e => e.SignatureId).HasColumnName("SignatureId").ValueGeneratedOnAdd();
		builder.Property(e => e.ReportId).HasColumnName("ReportId");
		builder.Property(e => e.SignedByEmployeeId).HasColumnName("SignedByEmployeeId");
		builder.Property(e => e.Role).HasColumnName("Role").HasMaxLength(300).IsRequired();
		builder.Property(e => e.Signature).HasColumnName("Signature").HasColumnType("nvarchar(max)").IsRequired();
		// The lifecycle stamps SignedAt from IDateTimeProvider; the GETDATE() default is never used.
		builder.Property(e => e.SignedAt).HasColumnName("SignedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();

		// One signature per role per report (BR-SIG-006). Unique constraint in SQL; not filtered: no IsDeleted.
		// Also serves "a report's signatures" and the FK to ViolationReports.
		builder.HasIndex(e => new { e.ReportId, e.Role }).IsUnique().HasDatabaseName("UQ_Signatures_Report_Role");

		builder.HasOne(d => d.Report).WithMany(p => p.Signatures)
			.HasForeignKey(d => d.ReportId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_Signatures_ViolationReports");
	}
}
