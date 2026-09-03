using CAS.SystemTemplate.Domain.Entities.CurrentApplication.Tables;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.SystemTemplate.Infrastructure.Persistence.Configurations.CurrentApplication.Tables;

public class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
	public void Configure(EntityTypeBuilder<AuditLog> builder)
	{
		builder.ToTable("audit_logs");
		builder.HasKey(e => e.Id);
		builder.Property(e => e.Id).HasColumnName("id");
		builder.Property(e => e.UserId).HasColumnName("user_id");
		builder.Property(e => e.Action).IsRequired().HasMaxLength(50).HasColumnName("action");
		builder.Property(e => e.EntityName).IsRequired().HasMaxLength(100).HasColumnName("entity_name");
		builder.Property(e => e.EntityId).HasColumnName("entity_id");
		builder.Property(e => e.OldValueJson).HasColumnName("old_value_json");
		builder.Property(e => e.NewValueJson).HasColumnName("new_value_json");
		builder.Property(e => e.IpAddress).HasMaxLength(45).HasColumnName("ip_address");
		builder.Property(e => e.CreatedAt).HasColumnType("datetime").HasColumnName("created_at");
	}
}
