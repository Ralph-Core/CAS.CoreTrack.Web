using CAS.SystemTemplate.Domain.Entities.CurrentApplication.Tables;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.SystemTemplate.Infrastructure.Persistence.Configurations.CurrentApplication.Tables;

public class UserAccessConfiguration : IEntityTypeConfiguration<UserAccess>
{
	public void Configure(EntityTypeBuilder<UserAccess> builder)
	{
		builder.ToTable("user_access");
		builder.HasKey(e => e.Id).HasName("PK_user_access_1");
		builder.Property(e => e.Id).ValueGeneratedNever().HasColumnName("id");
		builder.Property(e => e.UserId).HasColumnName("user_id");
		builder.Property(e => e.UserAccessId).HasColumnName("user_access_id");
		builder.Property(e => e.IsActive).HasDefaultValue(true).HasColumnName("is_active");
		builder.Property(e => e.CreatedBy).HasColumnName("created_by");
		builder.Property(e => e.CreatedDate).HasColumnName("created_date");
		builder.HasOne(d => d.UserAccessNavigation).WithMany(p => p.UserAccesses)
			.HasForeignKey(d => d.UserAccessId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_user_access_user_access_types");
	}
}
