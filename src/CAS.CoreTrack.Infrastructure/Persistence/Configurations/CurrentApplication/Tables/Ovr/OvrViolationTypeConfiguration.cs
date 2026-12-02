using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Ovr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Ovr;

public class OvrViolationTypeConfiguration : IEntityTypeConfiguration<OvrViolationType>
{
	public void Configure(EntityTypeBuilder<OvrViolationType> builder)
	{
		builder.ToTable("ViolationTypes", "ovr");
		builder.HasKey(e => e.ViolationTypeId).HasName("PK_ViolationTypes");
		builder.Property(e => e.ViolationTypeId).HasColumnName("ViolationTypeId").ValueGeneratedOnAdd();
		builder.Property(e => e.ViolationTypeCode).HasColumnName("ViolationTypeCode").HasMaxLength(300).IsRequired();
		builder.Property(e => e.ViolationName).HasColumnName("ViolationName").HasMaxLength(300).IsRequired();
		builder.Property(e => e.Description).HasColumnName("Description").HasColumnType("nvarchar(max)");
		builder.Property(e => e.RequiresExplanation).HasColumnName("RequiresExplanation")
			.HasDefaultValue(false).ValueGeneratedNever();
		builder.Property(e => e.DisplayOrder).HasColumnName("DisplayOrder");
		builder.Property(e => e.IsActive).HasColumnName("IsActive").HasDefaultValue(true).ValueGeneratedNever();
		builder.Property(e => e.CreatedBy).HasColumnName("CreatedBy");
		// Stamped by AuditableEntityInterceptor in Manila time (ADR 0009); the GETDATE() default is never used.
		builder.Property(e => e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();
		builder.Property(e => e.UpdatedBy).HasColumnName("UpdatedBy");
		builder.Property(e => e.UpdatedAt).HasColumnName("UpdatedAt").HasColumnType("datetime");

		// Unique constraint in SQL (not filtered): codes are unique. Serves the settings "code already used" check.
		builder.HasIndex(e => e.ViolationTypeCode).IsUnique().HasDatabaseName("UQ_ViolationTypes_ViolationTypeCode");
	}
}
