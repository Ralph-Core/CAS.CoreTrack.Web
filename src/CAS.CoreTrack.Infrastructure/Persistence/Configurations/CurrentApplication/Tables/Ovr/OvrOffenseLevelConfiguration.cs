using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Ovr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Ovr;

public class OvrOffenseLevelConfiguration : IEntityTypeConfiguration<OvrOffenseLevel>
{
	public void Configure(EntityTypeBuilder<OvrOffenseLevel> builder)
	{
		builder.ToTable("OffenseLevels", "ovr");
		builder.HasKey(e => e.OffenseLevelId).HasName("PK_OffenseLevels");
		builder.Property(e => e.OffenseLevelId).HasColumnName("OffenseLevelId").ValueGeneratedOnAdd();
		builder.Property(e => e.OffenseLevelCode).HasColumnName("OffenseLevelCode").HasMaxLength(300).IsRequired();
		builder.Property(e => e.OffenseLevelName).HasColumnName("OffenseLevelName").HasMaxLength(300).IsRequired();
		builder.Property(e => e.DisplayOrder).HasColumnName("DisplayOrder");
		builder.Property(e => e.IsActive).HasColumnName("IsActive").HasDefaultValue(true).ValueGeneratedNever();
		builder.Property(e => e.CreatedBy).HasColumnName("CreatedBy");
		builder.Property(e => e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();
		builder.Property(e => e.UpdatedBy).HasColumnName("UpdatedBy");
		builder.Property(e => e.UpdatedAt).HasColumnName("UpdatedAt").HasColumnType("datetime");

		// Unique constraint in SQL (not filtered): codes are unique.
		builder.HasIndex(e => e.OffenseLevelCode).IsUnique().HasDatabaseName("UQ_OffenseLevels_OffenseLevelCode");
	}
}
