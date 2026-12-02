using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Ovr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Ovr;

public class OvrSanctionTypeConfiguration : IEntityTypeConfiguration<OvrSanctionType>
{
	public void Configure(EntityTypeBuilder<OvrSanctionType> builder)
	{
		builder.ToTable("SanctionTypes", "ovr");
		builder.HasKey(e => e.SanctionTypeId).HasName("PK_SanctionTypes");
		builder.Property(e => e.SanctionTypeId).HasColumnName("SanctionTypeId").ValueGeneratedOnAdd();
		builder.Property(e => e.SanctionCode).HasColumnName("SanctionCode").HasMaxLength(300).IsRequired();
		builder.Property(e => e.SanctionName).HasColumnName("SanctionName").HasMaxLength(300).IsRequired();
		builder.Property(e => e.Description).HasColumnName("Description").HasMaxLength(500);
		builder.Property(e => e.DisplayOrder).HasColumnName("DisplayOrder");
		builder.Property(e => e.IsActive).HasColumnName("IsActive").HasDefaultValue(true).ValueGeneratedNever();
		builder.Property(e => e.CreatedBy).HasColumnName("CreatedBy");
		builder.Property(e => e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();
		builder.Property(e => e.UpdatedBy).HasColumnName("UpdatedBy");
		builder.Property(e => e.UpdatedAt).HasColumnName("UpdatedAt").HasColumnType("datetime");

		// Unique constraint in SQL (not filtered): codes are unique.
		builder.HasIndex(e => e.SanctionCode).IsUnique().HasDatabaseName("UQ_SanctionTypes_SanctionCode");
	}
}
