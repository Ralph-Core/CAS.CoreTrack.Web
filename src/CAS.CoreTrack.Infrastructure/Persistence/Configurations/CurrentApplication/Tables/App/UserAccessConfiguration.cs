using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.App;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.App;

public class UserAccessConfiguration : IEntityTypeConfiguration<UserAccess>
{
	public void Configure(EntityTypeBuilder<UserAccess> builder)
	{
		builder.ToTable("UserAccess", "app");
		builder.HasKey(e => e.UserAccessId).HasName("PK_UserAccess");
		builder.Property(e => e.UserAccessId).HasColumnName("UserAccessId").ValueGeneratedOnAdd();
		// No FK to the user table until the cross-schema pass.
		builder.Property(e => e.UserId).HasColumnName("UserId");
		builder.Property(e => e.UserAccessTypeId).HasColumnName("UserAccessTypeId");
		builder.Property(e => e.IsActive).HasColumnName("IsActive").HasDefaultValue(true).ValueGeneratedNever();
		builder.Property(e => e.CreatedBy).HasColumnName("CreatedBy");
		builder.Property(e => e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();
		builder.Property(e => e.UpdatedBy).HasColumnName("UpdatedBy");
		builder.Property(e => e.UpdatedAt).HasColumnName("UpdatedAt").HasColumnType("datetime");

		// Unique constraint in SQL: a user holds each access type once; also serves "a user's types" by UserId.
		builder.HasIndex(e => new { e.UserId, e.UserAccessTypeId }).IsUnique().HasDatabaseName("UQ_UserAccess_User_Type");
		// Serves the FK and "who holds this access type".
		builder.HasIndex(e => e.UserAccessTypeId).HasDatabaseName("IX_UserAccess_UserAccessTypeId");

		builder.HasOne(d => d.UserAccessType).WithMany(p => p.UserAccesses)
			.HasForeignKey(d => d.UserAccessTypeId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_UserAccess_UserAccessTypes");
	}
}
