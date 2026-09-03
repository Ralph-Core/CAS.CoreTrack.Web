using CAS.SystemTemplate.Domain.Entities.SuperApplication;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.SystemTemplate.Infrastructure.Persistence.Configurations.SuperApplication;

public class ClientInformationConfiguration : IEntityTypeConfiguration<ClientInformation>
{
	public void Configure(EntityTypeBuilder<ClientInformation> builder)
	{
		builder.ToTable("client_informations");
		builder.HasKey(e => e.Id);
		builder.Property(e => e.Id).HasColumnName("id");
		builder.Property(e => e.FirstName).IsRequired().HasMaxLength(200).HasColumnName("first_name");
		builder.Property(e => e.LastName).IsRequired().HasMaxLength(200).HasColumnName("last_name");
		builder.Property(e => e.EmailAddress).IsRequired().HasMaxLength(200).HasColumnName("email_address");
		builder.Property(e => e.ClientDepartment).HasColumnName("client_department");
		builder.Property(e => e.IsActive).HasDefaultValue(true).HasColumnName("is_active");
		builder.Property(e => e.CompanyName).IsRequired().HasMaxLength(200).HasColumnName("company_name");
	}
}
