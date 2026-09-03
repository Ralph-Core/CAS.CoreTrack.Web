using CAS.SystemTemplate.Domain.Entities.SuperApplication;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.SystemTemplate.Infrastructure.Persistence.Configurations.SuperApplication;

public class DatabaseConnectionConfiguration : IEntityTypeConfiguration<DatabaseConnection>
{
	public void Configure(EntityTypeBuilder<DatabaseConnection> builder)
	{
		builder.ToTable("database_connections");
		builder.HasKey(e => e.Id);
		builder.Property(e => e.ConnectionName).IsRequired().HasMaxLength(200);
		builder.Property(e => e.EncryptedConnectionString).IsRequired();
		builder.Property(e => e.Environment).IsRequired().HasMaxLength(50);
		builder.Property(e => e.IsActive).HasDefaultValue(true);
	}
}
