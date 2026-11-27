using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pip;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Pip;

public class PipStatusConfiguration : IEntityTypeConfiguration<PipStatus>
{
	public void Configure(EntityTypeBuilder<PipStatus> builder)
	{
		builder.ToTable("Statuses", "pip");
		builder.HasKey(e => e.StatusId).HasName("PK_Statuses");
		builder.Property(e => e.StatusId).HasColumnName("StatusId").ValueGeneratedOnAdd();
		builder.Property(e => e.StatusCode).HasColumnName("StatusCode").HasMaxLength(100).IsRequired();
		builder.Property(e => e.StatusName).HasColumnName("StatusName").HasMaxLength(300).IsRequired();
		builder.Property(e => e.Description).HasColumnName("Description").HasMaxLength(500);
		builder.Property(e => e.DisplayOrder).HasColumnName("DisplayOrder");
		builder.Property(e => e.IsActive).HasColumnName("IsActive").HasDefaultValue(true).ValueGeneratedNever();
		builder.Property(e => e.CreatedBy).HasColumnName("CreatedBy");
		builder.Property(e => e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();
		builder.Property(e => e.UpdatedBy).HasColumnName("UpdatedBy");
		builder.Property(e => e.UpdatedAt).HasColumnName("UpdatedAt").HasColumnType("datetime");

		// Unique constraint in SQL (not filtered, as deployed): a status code is used once.
		builder.HasIndex(e => e.StatusCode).IsUnique().HasDatabaseName("UQ_Statuses_StatusCode");
	}
}
