using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pol;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Pol;

public class PolicyAcknowledgmentConfiguration : IEntityTypeConfiguration<PolicyAcknowledgment>
{
	public void Configure(EntityTypeBuilder<PolicyAcknowledgment> builder)
	{
		builder.ToTable("Acknowledgments", "pol");
		builder.HasKey(e => e.AcknowledgmentId).HasName("PK_Acknowledgments");
		builder.Property(e => e.AcknowledgmentId).HasColumnName("AcknowledgmentId").ValueGeneratedOnAdd();
		builder.Property(e => e.DocumentId).HasColumnName("DocumentId");
		builder.Property(e => e.EmployeeId).HasColumnName("EmployeeId");
		builder.Property(e => e.EmployeeSignature).HasColumnName("EmployeeSignature").HasColumnType("nvarchar(max)").IsRequired();
		// The service stamps SignedAt from IDateTimeProvider (D6); the GETDATE() default is never used.
		builder.Property(e => e.SignedAt).HasColumnName("SignedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();

		// One acknowledgement per employee per document (BR-POL-005). Unique constraint in SQL; not filtered: no
		// IsDeleted. Also serves "the acknowledgements of a document".
		builder.HasIndex(e => new { e.DocumentId, e.EmployeeId }).IsUnique()
			.HasDatabaseName("UQ_Acknowledgments_Document_Employee");
		// Serves "the documents an employee acknowledged" (My Records, Home awaiting).
		builder.HasIndex(e => e.EmployeeId).HasDatabaseName("IX_Acknowledgments_EmployeeId");

		builder.HasOne(d => d.Document).WithMany(p => p.Acknowledgments)
			.HasForeignKey(d => d.DocumentId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_Acknowledgments_Documents");
	}
}
