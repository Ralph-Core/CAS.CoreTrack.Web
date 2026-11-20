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
	/// the wrong signer is 409; a second signature by the same role is 409 (BR-SIG-006; the module's
	/// unique index is the backstop). <paramref name="employeeRole"/> is the module's role string for
	/// the subject ('Employee', EVR 'Trainee'); it maps to <see cref="SignerRole.Employee"/>, every
	/// other role to <see cref="SignerRole.Supervisor"/>. <paramref name="signerEmployeeId"/> comes from
	/// <c>IEmployeeDirectory.CurrentEmployeeIdAsync</c>. The signing time is <c>IDateTimeProvider.Now</c>.
	/// </summary>
	Task<TSignature> AddSignatureAsync<TSignature>(ScopePolicy policy, RecordRef reference,
		ISignedRecord<TSignature>? record, string role, string employeeRole, int signerEmployeeId,
		string image, CancellationToken ct = default) where TSignature : class, ISignature, new();

	/// <summary>
	/// BR-SIG-005: when every role of <paramref name="rule"/> has signed, stores
	/// <see cref="RecordStatus.Completed"/> and returns true; otherwise leaves the record Pending and
	/// returns false. Call it after <see cref="AddSignatureAsync{TSignature}"/>, before the one save.
	/// </summary>
	bool Complete<TSignature>(ISignedRecord<TSignature> record, CompletionRule rule)
		where TSignature : class, ISignature, new();
}

public sealed class RecordLifecycle(IRecordScope scope, IDateTimeProvider clock) : IRecordLifecycle
{
	public async Task<TSignature> AddSignatureAsync<TSignature>(ScopePolicy policy, RecordRef reference,
		ISignedRecord<TSignature>? record, string role, string employeeRole, int signerEmployeeId,
		string image, CancellationToken ct = default) where TSignature : class, ISignature, new()
	{
		await scope.EnsureCanSignAsync(policy, reference, record,
			role == employeeRole ? SignerRole.Employee : SignerRole.Supervisor, ct);

		// BR-SIG-006: one signature per role per record.
		if (record.Signatures.Any(s => s.Role == role))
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
		// BR-SIG-005: stored, set in the same unit of work as the completing signature.
		if (!rule.RequiredRoles.All(r => record.Signatures.Any(s => s.Role == r)))
			return false;

		record.Status = RecordStatus.Completed;
		return true;
	}
}
