using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pol;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Pol;

public class PolicyManagementSignatureConfiguration : IEntityTypeConfiguration<PolicyManagementSignature>
{
	public void Configure(EntityTypeBuilder<PolicyManagementSignature> builder)
	{
		builder.ToTable("ManagementSignatures", "pol");
		builder.HasKey(e => e.ManagementSignatureId).HasName("PK_ManagementSignatures");
		builder.Property(e => e.ManagementSignatureId).HasColumnName("ManagementSignatureId").ValueGeneratedOnAdd();
		builder.Property(e => e.DocumentId).HasColumnName("DocumentId");
		builder.Property(e => e.ManagementRoleId).HasColumnName("ManagementRoleId");
		builder.Property(e => e.SignedByUserId).HasColumnName("SignedByUserId");
		builder.Property(e => e.SignedByEmployeeId).HasColumnName("SignedByEmployeeId");
		builder.Property(e => e.SignedByName).HasColumnName("SignedByName").HasMaxLength(300);
		builder.Property(e => e.Signature).HasColumnName("Signature").HasColumnType("nvarchar(max)").IsRequired();
		// The service stamps SignedAt from IDateTimeProvider (D6); the GETDATE() default is never used.
		builder.Property(e => e.SignedAt).HasColumnName("SignedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();
		builder.Property(e => e.IsDeleted).HasColumnName("IsDeleted").HasDefaultValue(false).ValueGeneratedNever();

		// One ACTIVE signature per role per document (BR-SIG-007: a re-sign supersedes). Filtered to available rows
		// (ADR 0002), same filter as the SQL. Also serves "the signatures of a document".
		builder.HasIndex(e => new { e.DocumentId, e.ManagementRoleId }).IsUnique().HasFilter("[IsDeleted] = 0")
			.HasDatabaseName("UX_ManagementSignatures_Document_Role_Active");
		// Serves the FK to ManagementRoles.
		builder.HasIndex(e => e.ManagementRoleId).HasDatabaseName("IX_ManagementSignatures_ManagementRoleId");

		builder.HasOne(d => d.Document).WithMany(p => p.ManagementSignatures)
			.HasForeignKey(d => d.DocumentId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_ManagementSignatures_Documents");
		builder.HasOne(d => d.ManagementRole).WithMany(p => p.Signatures)
			.HasForeignKey(d => d.ManagementRoleId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_ManagementSignatures_ManagementRoles");
	}
}
