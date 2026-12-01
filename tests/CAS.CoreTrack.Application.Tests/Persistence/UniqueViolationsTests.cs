using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Tests.Policies;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pol;
using CAS.CoreTrack.Infrastructure.Persistence.UnitOfWork;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CAS.CoreTrack.Application.Tests.Persistence;

/// <summary>
/// Plan 06 R5/R6: a save refused by a unique key or unique index is a 409 (<see cref="UniqueConstraintException"/>
/// naming the constraint) for every module, not a 500. SQL Server's message is parsed (InMemory cannot raise it, and a
/// <c>SqlException</c> cannot be built outside the provider); SQLite's is proved end to end over the real unit of work.
/// </summary>
public sealed class UniqueViolationsTests : IDisposable
{
	private readonly PolicyDb _pol = new();

	public void Dispose() => _pol.Dispose();

	[Theory]
	// 2627: UNIQUE KEY / PRIMARY KEY constraint.
	[InlineData("Violation of UNIQUE KEY constraint 'UQ_Acknowledgments_Document_Employee'. Cannot insert duplicate key in object 'pol.Acknowledgments'. The duplicate key value is (4, 10).",
		"UQ_Acknowledgments_Document_Employee")]
	[InlineData("Violation of PRIMARY KEY constraint 'PK_Documents'. Cannot insert duplicate key in object 'pol.Documents'. The duplicate key value is (1).",
		"PK_Documents")]
	// 2601: unique index (filtered or not).
	[InlineData("Cannot insert duplicate key row in object 'pol.ManagementSignatures' with unique index 'UX_ManagementSignatures_Document_Role_Active'. The duplicate key value is (4, 1).",
		"UX_ManagementSignatures_Document_Role_Active")]
	[InlineData("The statement has been terminated.", null)]
	public void SqlServer_messages_name_the_constraint(string message, string? name) =>
		Assert.Equal(name, UniqueViolations.ParseSqlServerName(message));

	[Fact]
	public void SqlServer_numbers_are_2601_and_2627() =>
		Assert.Equal([2601, 2627], UniqueViolations.SqlServerNumbers.Order());

	[Theory]
	[InlineData(2627, "Violation of UNIQUE KEY constraint 'UQ_Acknowledgments_Document_Employee'. Cannot insert duplicate key in object 'pol.Acknowledgments'. The duplicate key value is (4, 10).",
		true, "UQ_Acknowledgments_Document_Employee")]
	[InlineData(2601, "Cannot insert duplicate key row in object 'pol.ManagementSignatures' with unique index 'UX_ManagementSignatures_Document_Role_Active'. The duplicate key value is (4, 1).",
		true, "UX_ManagementSignatures_Document_Role_Active")]
	// Fix round 1: a PRIMARY KEY violation is a bug, not a user race: not recognised, so it stays a logged 500.
	[InlineData(2627, "Violation of PRIMARY KEY constraint 'PK_Documents'. Cannot insert duplicate key in object 'pol.Documents'. The duplicate key value is (1).",
		false, null)]
	[InlineData(2601, "Cannot insert duplicate key row in object 'pol.Documents' with unique index 'PK_Documents'. The duplicate key value is (1).",
		false, null)]
	// Not a unique violation at all (547: a foreign key / check conflict).
	[InlineData(547, "The INSERT statement conflicted with the FOREIGN KEY constraint 'FK_Acknowledgments_Documents'.", false, null)]
	public void SqlServer_unique_keys_map_and_primary_keys_stay_on_the_500_path(int number, string message, bool mapped, string? name)
	{
		Assert.Equal(mapped, UniqueViolations.TryReadSqlServer(number, message, out var read));
		Assert.Equal(name, read);
	}

	private async Task<UniqueConstraintException> DuplicateAsync<T>(Func<T> row) where T : class
	{
		await using (var first = _pol.Request(PolicyDb.Admin))
		{
			var unitOfWork = first.ServiceProvider.GetRequiredService<IUnitOfWork>();
			await unitOfWork.Repository<T>().AddAsync(row());
			await unitOfWork.SaveChangesAsync();
		}

		await using var second = _pol.Request(PolicyDb.Admin);
		var again = second.ServiceProvider.GetRequiredService<IUnitOfWork>();
		await again.Repository<T>().AddAsync(row());
		return await Assert.ThrowsAsync<UniqueConstraintException>(() => again.SaveChangesAsync());
	}

	private int Document()
	{
		_pol.Db.Exec("INSERT INTO pol.Documents (DocumentName, FileName, CreatedBy, CreatedAt) VALUES ('D', 'd.docx', 1, '2026-12-03 10:00:00')");
		return (int)_pol.Db.Scalar("SELECT MAX(DocumentId) FROM pol.Documents");
	}

	[Fact]
	public async Task UnitOfWork_maps_a_unique_key_violation_to_409_naming_the_constraint()
	{
		var id = Document();
		var conflict = await DuplicateAsync(() => new PolicyAcknowledgment
		{
			DocumentId = id, EmployeeId = 10, EmployeeSignature = "x", SignedAt = DateTime.Today
		});

		Assert.Equal("UQ_Acknowledgments_Document_Employee", conflict.ConstraintName);
		Assert.True(conflict.Is("uq_acknowledgments_document_employee"));
		// The client sees the generic text only: no constraint, column or key value.
		Assert.Equal(UniqueConstraintException.DefaultMessage, conflict.Message);
		Assert.IsAssignableFrom<ConflictException>(conflict);
		Assert.IsAssignableFrom<DbUpdateException>(conflict.InnerException);
	}

	[Fact]
	public async Task UnitOfWork_maps_a_filtered_unique_index_violation_to_409_naming_the_index()
	{
		var id = Document();
		var management = await DuplicateAsync(() => new PolicyManagementSignature
		{
			DocumentId = id, ManagementRoleId = PolicyDb.ManagementRole, SignedByUserId = 1001, Signature = "x", SignedAt = DateTime.Today
		});
		var copy = await DuplicateAsync(() => new PolicyEmployeeAdminSignature
		{
			DocumentId = id, EmployeeId = 10, SignedByUserId = 1001, Signature = "x", SignedAt = DateTime.Today
		});

		Assert.Equal("UX_ManagementSignatures_Document_Role_Active", management.ConstraintName);
		Assert.Equal("UX_EmployeeAdminSignatures_Document_Employee_Active", copy.ConstraintName);
	}

	[Fact]
	public async Task UnitOfWork_logs_the_constraint_that_fired_without_key_values()
	{
		var id = Document();
		await DuplicateAsync(() => new PolicyAcknowledgment
		{
			DocumentId = id, EmployeeId = 10, EmployeeSignature = "secret-signature", SignedAt = DateTime.Today
		});

		// Fix round 1: the middleware logs a 409 with its generic text only, so the unit of work names the constraint.
		var entry = Assert.Single(_pol.Db.Logs.Entries, e => e.Category.EndsWith(".UnitOfWork", StringComparison.Ordinal));
		Assert.Equal(LogLevel.Warning, entry.Level);
		Assert.Contains("UQ_Acknowledgments_Document_Employee", entry.Message);
		Assert.DoesNotContain("secret-signature", entry.Message);
	}

	[Fact]
	public async Task UnitOfWork_leaves_a_primary_key_violation_on_the_500_path()
	{
		// An explicit duplicate DocumentId: the primary key refuses it. A bug, never a user race: no 409, no mapping.
		var id = Document();
		await using var request = _pol.Request(PolicyDb.Admin);
		var unitOfWork = request.ServiceProvider.GetRequiredService<IUnitOfWork>();
		await unitOfWork.Repository<PolicyDocument>().AddAsync(new PolicyDocument
		{
			DocumentId = id, DocumentName = "Duplicate", FileName = "d.docx", IsDeleted = false
		});

		var error = await Assert.ThrowsAnyAsync<Exception>(() => unitOfWork.SaveChangesAsync());
		Assert.IsNotAssignableFrom<ConflictException>(error);
		Assert.IsAssignableFrom<DbUpdateException>(error);
		Assert.DoesNotContain(_pol.Db.Logs.Entries, e => e.Category.EndsWith(".UnitOfWork", StringComparison.Ordinal));
	}

	[Fact]
	public async Task UnitOfWork_leaves_other_database_errors_alone()
	{
		// A foreign key failure (no such document) is not a unique violation: it stays a DbUpdateException (500).
		_pol.Db.Exec("PRAGMA foreign_keys = ON");
		await using var request = _pol.Request(PolicyDb.Admin);
		var unitOfWork = request.ServiceProvider.GetRequiredService<IUnitOfWork>();
		await unitOfWork.Repository<PolicyAcknowledgment>().AddAsync(new PolicyAcknowledgment
		{
			DocumentId = 9999, EmployeeId = 10, EmployeeSignature = "x", SignedAt = DateTime.Today
		});

		var error = await Assert.ThrowsAnyAsync<Exception>(() => unitOfWork.SaveChangesAsync());
		Assert.IsNotType<UniqueConstraintException>(error);
		Assert.IsAssignableFrom<DbUpdateException>(error);
	}
}
