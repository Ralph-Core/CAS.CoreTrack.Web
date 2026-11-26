using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Cch;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Cch;

public class CoachingAttachmentConfiguration : IEntityTypeConfiguration<CoachingAttachment>
{
	public void Configure(EntityTypeBuilder<CoachingAttachment> builder)
	{
		// Manual/cch_align_3_Attachments.sql.
		builder.ToTable("Attachments", "cch", t => t.HasCheckConstraint("CK_Attachments_SizeBytes", "[SizeBytes] >= 0"));
		builder.HasKey(e => e.CoachingAttachmentId).HasName("PK_Attachments");
		builder.Property(e => e.CoachingAttachmentId).HasColumnName("CoachingAttachmentId").ValueGeneratedOnAdd();
		builder.Property(e => e.CoachingId).HasColumnName("CoachingId");
		builder.Property(e => e.FileName).HasColumnName("FileName").HasMaxLength(255).IsRequired();
		builder.Property(e => e.StoredFileName).HasColumnName("StoredFileName").HasMaxLength(100).IsRequired();
		builder.Property(e => e.ContentType).HasColumnName("ContentType").HasMaxLength(200).IsRequired();
		builder.Property(e => e.SizeBytes).HasColumnName("SizeBytes");
		builder.Property(e => e.Checksum).HasColumnName("Checksum").HasColumnType("char(64)").IsUnicode(false);
		builder.Property(e => e.IsDeleted).HasColumnName("IsDeleted").HasDefaultValue(false).ValueGeneratedNever();
		// INT NOT NULL: a save with no signed-in user is refused by AuditableEntityInterceptor.
		builder.Property(e => e.CreatedBy).HasColumnName("CreatedBy").IsRequired();
		// The service sets CreatedAt from IDateTimeProvider (ADR 0009); the GETDATE() default is never used.
		builder.Property(e => e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();
		builder.Property(e => e.UpdatedBy).HasColumnName("UpdatedBy");
		builder.Property(e => e.UpdatedAt).HasColumnName("UpdatedAt").HasColumnType("datetime");

		// Unique constraint in SQL: a stored name is used once (the file store key).
		builder.HasIndex(e => e.StoredFileName).IsUnique().HasDatabaseName("UQ_Attachments_StoredFileName");
		// Serves "the attachments of a log" (detail, download, the 5-file cap) and the FK to Sessions.
		builder.HasIndex(e => e.CoachingId).HasDatabaseName("IX_Attachments_CoachingId");

		builder.HasOne(d => d.Session).WithMany(p => p.Attachments)
			.HasForeignKey(d => d.CoachingId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_Attachments_Sessions");
	}
}
