using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pol;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Pol;

public class PolicyDocumentRoleMapConfiguration : IEntityTypeConfiguration<PolicyDocumentRoleMap>
{
	public void Configure(EntityTypeBuilder<PolicyDocumentRoleMap> builder)
	{
		builder.ToTable("DocumentManagementRoleMap", "pol");
		builder.HasKey(e => e.MapId).HasName("PK_DocumentManagementRoleMap");
		builder.Property(e => e.MapId).HasColumnName("MapId").ValueGeneratedOnAdd();
		builder.Property(e => e.DocumentId).HasColumnName("DocumentId");
		builder.Property(e => e.ManagementRoleId).HasColumnName("ManagementRoleId");

		// Unique constraint in SQL: a role is required once per document. Also serves "the signers of a document".
		builder.HasIndex(e => new { e.DocumentId, e.ManagementRoleId }).IsUnique()
			.HasDatabaseName("UQ_DocumentManagementRoleMap_Document_Role");
		// Serves the FK to ManagementRoles.
		builder.HasIndex(e => e.ManagementRoleId).HasDatabaseName("IX_DocumentManagementRoleMap_ManagementRoleId");

		builder.HasOne(d => d.Document).WithMany(p => p.RoleMaps)
			.HasForeignKey(d => d.DocumentId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_DocumentManagementRoleMap_Documents");
		builder.HasOne(d => d.ManagementRole).WithMany(p => p.DocumentMaps)
			.HasForeignKey(d => d.ManagementRoleId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_DocumentManagementRoleMap_ManagementRoles");
	}
}
