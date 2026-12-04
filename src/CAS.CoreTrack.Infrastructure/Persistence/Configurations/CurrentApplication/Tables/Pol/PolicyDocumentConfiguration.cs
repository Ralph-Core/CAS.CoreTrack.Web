using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pol;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Pol;

public class PolicyDocumentConfiguration : IEntityTypeConfiguration<PolicyDocument>
{
	public void Configure(EntityTypeBuilder<PolicyDocument> builder)
	{
		builder.ToTable("Documents", "pol");
		builder.HasKey(e => e.DocumentId).HasName("PK_Documents");
		builder.Property(e => e.DocumentId).HasColumnName("DocumentId").ValueGeneratedOnAdd();
		builder.Property(e => e.DocumentName).HasColumnName("DocumentName").HasMaxLength(550).IsRequired();
		builder.Property(e => e.FileName).HasColumnName("FileName").HasMaxLength(500).IsRequired();
		// Manual/pol_align_1_StoredFileName.sql. NULL for a migrated document whose file is not copied yet.
		builder.Property(e => e.StoredFileName).HasColumnName("StoredFileName").HasMaxLength(100);
		builder.Property(e => e.IsDeleted).HasColumnName("IsDeleted").HasDefaultValue(false).ValueGeneratedNever();
		// INT NOT NULL: a save with no signed-in user is refused by AuditableEntityInterceptor.
		builder.Property(e => e.CreatedBy).HasColumnName("CreatedBy").IsRequired();
		// AuditableEntityInterceptor stamps CreatedAt from IDateTimeProvider on insert (IAuditableRecord, ADR 0009); the
		// GETDATE() default is never used. The service does not set it.
		builder.Property(e => e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();
		builder.Property(e => e.UpdatedBy).HasColumnName("UpdatedBy");
		builder.Property(e => e.UpdatedAt).HasColumnName("UpdatedAt").HasColumnType("datetime");

		// Serves "the file store name of a document" and keeps one stored file per document (R7). Filtered:
		// migrated rows without a copied file have NULL.
		builder.HasIndex(e => e.StoredFileName).IsUnique().HasFilter("[StoredFileName] IS NOT NULL")
			.HasDatabaseName("UX_Documents_StoredFileName");
	}
}
