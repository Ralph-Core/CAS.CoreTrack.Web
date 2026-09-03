using CAS.SystemTemplate.Domain.Entities.SuperApplication;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.SystemTemplate.Infrastructure.Persistence.Configurations.SuperApplication;

public class UserTypeConfiguration : IEntityTypeConfiguration<UserType>
{
	public void Configure(EntityTypeBuilder<UserType> builder)
	{
		builder.ToTable("user_types");
		builder.HasKey(e => e.Id);
		builder.Property(e => e.Id).HasColumnName("id");
		builder.Property(e => e.UserTypeName).IsRequired().HasMaxLength(50).HasColumnName("user_type_name");
	}
}
