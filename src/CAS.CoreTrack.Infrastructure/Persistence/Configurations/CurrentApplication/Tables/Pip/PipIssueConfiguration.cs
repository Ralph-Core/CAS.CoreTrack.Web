using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pip;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CAS.CoreTrack.Infrastructure.Persistence.Configurations.CurrentApplication.Tables.Pip;

public class PipIssueConfiguration : IEntityTypeConfiguration<PipIssue>
{
	public void Configure(EntityTypeBuilder<PipIssue> builder)
	{
		builder.ToTable("Issues", "pip");
		builder.HasKey(e => e.IssueId).HasName("PK_Issues");
		builder.Property(e => e.IssueId).HasColumnName("IssueId").ValueGeneratedOnAdd();
		builder.Property(e => e.SessionId).HasColumnName("SessionId");
		builder.Property(e => e.Issue).HasColumnName("Issue").HasColumnType("nvarchar(max)").IsRequired();
		builder.Property(e => e.IssueDetails).HasColumnName("IssueDetails").HasColumnType("nvarchar(max)");
		// The service stamps CreatedAt from IDateTimeProvider (D6); the GETDATE() default is never used.
		builder.Property(e => e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime")
			.HasDefaultValueSql("(GETDATE())").ValueGeneratedNever();

		// Serves "a PIP's issues" and the FK to Sessions.
		builder.HasIndex(e => e.SessionId).HasDatabaseName("IX_Issues_SessionId");

		builder.HasOne(d => d.Session).WithMany(p => p.Issues)
			.HasForeignKey(d => d.SessionId)
			.OnDelete(DeleteBehavior.ClientSetNull)
			.HasConstraintName("FK_Issues_Sessions");
	}
}
