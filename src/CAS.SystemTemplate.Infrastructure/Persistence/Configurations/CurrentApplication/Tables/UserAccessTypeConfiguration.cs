using CAS.SystemTemplate.Domain.Entities.CurrentApplication.Tables;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.SystemTemplate.Infrastructure.Persistence.Configurations.CurrentApplication.Tables;

public class UserAccessTypeConfiguration : IEntityTypeConfiguration<UserAccessType>
{
	public void Configure(EntityTypeBuilder<UserAccessType> builder)
	{
		builder.ToTable("user_access_types");
		builder.HasKey(e => e.Id);
		builder.Property(e => e.Id).HasColumnName("id");
		builder.Property(e => e.AccessType).IsRequired().HasMaxLength(50).HasColumnName("access_type");
		builder.Property(e => e.IsActive).HasDefaultValue(true).HasColumnName("is_active");
	}
}
