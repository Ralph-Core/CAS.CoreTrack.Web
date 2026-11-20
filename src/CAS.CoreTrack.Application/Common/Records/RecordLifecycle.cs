using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Interfaces;

namespace CAS.CoreTrack.Application.Common.Records;

/// <summary>
/// The Pending -> Completed lifecycle shared by every signed record module. It changes the loaded
/// entity only and saves NOTHING: the module's single <c>SaveChangesAsync</c> after
/// <see cref="AddSignatureAsync{TSignature}"/> and <see cref="Complete{TSignature}"/> commits the
/// signature and the status in one unit of work (BR-SIG-005).
/// </summary>
public interface IRecordLifecycle
{
	/// <summary>
	/// Adds a signature after the scope check (<c>IRecordScope.EnsureCanSignAsync</c>, so it cannot be
	/// forgotten): pass the lookup result straight in, null included. Out of scope or missing is 404;
	/// the wrong signer is 409; a Completed record is locked (409, BR-SIG-001); a bad image is a ValidationException (400); a second live signature by the same role is 409 (BR-SIG-006; the module's
	/// unique index is the backstop). <paramref name="employeeRole"/> is the module's role string for
	/// the subject ('Employee', EVR 'Trainee'); it maps to <see cref="SignerRole.Employee"/>, every
	/// other role to <see cref="SignerRole.Supervisor"/>. The signer is
	/// resolved from the session. The signing time is <c>IDateTimeProvider.Now</c>.
	/// </summary>
	Task<TSignature> AddSignatureAsync<TSignature>(ScopePolicy policy, RecordRef reference,
		ISignedRecord<TSignature>? record, string role, string employeeRole,
		string image, CancellationToken ct = default) where TSignature : class, ISignature, new();

	/// <summary>
	/// BR-SIG-005: when every role of <paramref name="rule"/> has signed, stores
	/// <see cref="RecordStatus.Completed"/> and returns true; otherwise leaves the record Pending and
	/// returns false. Call it after <see cref="AddSignatureAsync{TSignature}"/>, before the one save.
	/// </summary>
	bool Complete<TSignature>(ISignedRecord<TSignature> record, CompletionRule rule)
		where TSignature : class, ISignature, new();
}

public sealed class RecordLifecycle(IRecordScope scope, IEmployeeDirectory directory, IDateTimeProvider clock) : IRecordLifecycle
{
	public async Task<TSignature> AddSignatureAsync<TSignature>(ScopePolicy policy, RecordRef reference,
		ISignedRecord<TSignature>? record, string role, string employeeRole,
		string image, CancellationToken ct = default) where TSignature : class, ISignature, new()
	{
		// D5: a bad image is a 400 whatever the record is, so it reveals nothing about it.
		var imageError = SignatureImage.Validate(image);
		if (imageError is not null)
			throw new ValidationException(new Dictionary<string, string[]> { ["signature"] = [imageError] });

		await scope.EnsureCanSignAsync(policy, reference, record,
			role == employeeRole ? SignerRole.Employee : SignerRole.Supervisor, ct);

		// BR-SIG-001: the signed lock. After the scope check, so a hidden record is still a 404.
		if (record.Status == RecordStatus.Completed)
			throw new ConflictException("This record is completed and can no longer be signed.");

		// The signer is the session employee, never a caller value.
		var signerEmployeeId = await directory.CurrentEmployeeIdAsync(ct)
			?? throw new ConflictException("Only an employee can sign; this login is not linked to an employee.");

		// BR-SIG-006: one live signature per role per record (ADR 0002: deleted ones are history).
		if (record.Signatures.Any(s => s.Role == role && !s.IsDeleted))
			throw new ConflictException($"This record has already been signed as {role}.");
		var signature = new TSignature
		{
			Role = role,
			EmployeeId = signerEmployeeId,
			SignatureImage = image,
			SignedAt = clock.Now
		};
		record.Signatures.Add(signature);
		return signature;
	}

	public bool Complete<TSignature>(ISignedRecord<TSignature> record, CompletionRule rule)
		where TSignature : class, ISignature, new()
	{
		// BR-SIG-005 (deleted signatures ignored, ADR 0002): stored, set in the same unit of work as the completing signature.
		if (!rule.RequiredRoles.All(r => record.Signatures.Any(s => s.Role == r && !s.IsDeleted)))
			return false;

		record.Status = RecordStatus.Completed;
		return true;
	}
}
