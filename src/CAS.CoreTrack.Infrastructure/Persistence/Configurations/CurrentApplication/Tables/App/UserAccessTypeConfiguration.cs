using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.App;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.App;

public class UserAccessTypeConfiguration : IEntityTypeConfiguration<UserAccessType>
{
	public void Configure(EntityTypeBuilder<UserAccessType> builder)
	{
		builder.ToTable("UserAccessTypes", "app");
		builder.HasKey(e => e.UserAccessTypeId).HasName("PK_UserAccessTypes");
		builder.Property(e => e.UserAccessTypeId).HasColumnName("UserAccessTypeId").ValueGeneratedOnAdd();
		builder.Property(e => e.AccessTypeCode).HasColumnName("AccessTypeCode").HasMaxLength(50).IsRequired();
		builder.Property(e => e.AccessTypeName).HasColumnName("AccessTypeName").HasMaxLength(50).IsRequired();
		builder.Property(e => e.DisplayOrder).HasColumnName("DisplayOrder");
		builder.Property(e => e.IsActive).HasColumnName("IsActive").HasDefaultValue(true).ValueGeneratedNever();
		builder.Property(e => e.CreatedBy).HasColumnName("CreatedBy");
		builder.Property(e => e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();
		builder.Property(e => e.UpdatedBy).HasColumnName("UpdatedBy");
		builder.Property(e => e.UpdatedAt).HasColumnName("UpdatedAt").HasColumnType("datetime");

		// Unique constraint in SQL: codes are required and unique (code, not name, drives access checks).
		builder.HasIndex(e => e.AccessTypeCode).IsUnique().HasDatabaseName("UQ_UserAccessTypes_AccessTypeCode");
	}
}
