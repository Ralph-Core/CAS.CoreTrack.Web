using CAS.SystemTemplate.Domain.Entities.SuperApplication;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.SystemTemplate.Infrastructure.Persistence.Configurations.SuperApplication;

public class CoreSystemAccessConfiguration : IEntityTypeConfiguration<CoreSystemAccess>
{
	public void Configure(EntityTypeBuilder<CoreSystemAccess> builder)
	{
		builder.ToTable("core_system_accesses");
		builder.HasKey(e => e.Id);
		builder.Property(e => e.Id).HasColumnName("id");
		builder.Property(e => e.SystemId).HasColumnName("system_id");
		builder.Property(e => e.UserId).HasColumnName("user_id");
		builder.Property(e => e.CreatedBy).IsRequired().HasMaxLength(50).HasColumnName("created_by");
		builder.Property(e => e.CreatedDate).HasColumnType("datetime").HasColumnName("created_date");
		builder.Property(e => e.IsActive).HasDefaultValue(true).HasColumnName("is_active");
		builder.HasOne(d => d.System).WithMany(p => p.CoreSystemAccesses).HasForeignKey(d => d.SystemId);
		builder.HasOne(d => d.User).WithMany(p => p.CoreSystemAccesses).HasForeignKey(d => d.UserId);
	}
}
