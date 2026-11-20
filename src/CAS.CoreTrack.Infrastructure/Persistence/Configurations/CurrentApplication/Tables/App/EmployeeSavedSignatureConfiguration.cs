using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.App;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.App;

public class EmployeeSavedSignatureConfiguration : IEntityTypeConfiguration<EmployeeSavedSignature>
{
	public void Configure(EntityTypeBuilder<EmployeeSavedSignature> builder)
	{
		builder.ToTable("EmployeeSavedSignatures", "app");
		builder.HasKey(e => e.SavedSignatureId).HasName("PK_EmployeeSavedSignatures");
		builder.Property(e => e.SavedSignatureId).HasColumnName("SavedSignatureId").ValueGeneratedOnAdd();
		builder.Property(e => e.EmployeeId).HasColumnName("EmployeeId");
		builder.Property(e => e.Signature).HasColumnName("Signature").HasColumnType("nvarchar(max)").IsRequired();
		builder.Property(e => e.IsDeleted).HasColumnName("IsDeleted").HasDefaultValue(false).ValueGeneratedNever();
		builder.Property(e => e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())");
		builder.Property(e => e.DeletedAt).HasColumnName("DeletedAt").HasColumnType("datetime");

		// Serves "an employee's live saved signatures" (picker list and the 3-signature limit check).
		builder.HasIndex(e => e.EmployeeId).HasDatabaseName("IX_EmployeeSavedSignatures_EmployeeId_Active")
			.HasFilter("[IsDeleted] = 0");
	}
}
