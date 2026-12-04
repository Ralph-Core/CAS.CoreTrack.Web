using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pol;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Pol;

public class PolicyEmployeeAdminSignatureConfiguration : IEntityTypeConfiguration<PolicyEmployeeAdminSignature>
{
	public void Configure(EntityTypeBuilder<PolicyEmployeeAdminSignature> builder)
	{
		builder.ToTable("EmployeeAdminSignatures", "pol");
		builder.HasKey(e => e.AdminSignatureId).HasName("PK_EmployeeAdminSignatures");
		builder.Property(e => e.AdminSignatureId).HasColumnName("AdminSignatureId").ValueGeneratedOnAdd();
		builder.Property(e => e.DocumentId).HasColumnName("DocumentId");
		builder.Property(e => e.EmployeeId).HasColumnName("EmployeeId");
		builder.Property(e => e.SignedByUserId).HasColumnName("SignedByUserId");
		builder.Property(e => e.SignedByEmployeeId).HasColumnName("SignedByEmployeeId");
		builder.Property(e => e.SignedByName).HasColumnName("SignedByName").HasMaxLength(300);
		builder.Property(e => e.Signature).HasColumnName("Signature").HasColumnType("nvarchar(max)").IsRequired();
		// The service stamps SignedAt from IDateTimeProvider (D6); the GETDATE() default is never used.
		builder.Property(e => e.SignedAt).HasColumnName("SignedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();
		builder.Property(e => e.IsDeleted).HasColumnName("IsDeleted").HasDefaultValue(false).ValueGeneratedNever();

		// One ACTIVE copy signature per employee per document. Filtered to available rows (ADR 0002), same filter as
		// the SQL. Also serves "the copy signatures of a document".
		builder.HasIndex(e => new { e.DocumentId, e.EmployeeId }).IsUnique().HasFilter("[IsDeleted] = 0")
			.HasDatabaseName("UX_EmployeeAdminSignatures_Document_Employee_Active");
		// Serves "the copy signatures on an employee's copies".
		builder.HasIndex(e => e.EmployeeId).HasDatabaseName("IX_EmployeeAdminSignatures_EmployeeId");

		builder.HasOne(d => d.Document).WithMany(p => p.EmployeeAdminSignatures)
			.HasForeignKey(d => d.DocumentId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_EmployeeAdminSignatures_Documents");
	}
}
