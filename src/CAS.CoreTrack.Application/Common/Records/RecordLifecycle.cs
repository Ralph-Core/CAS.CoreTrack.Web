using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Interfaces;

namespace CAS.CoreTrack.Application.Common.Records;

/// <summary>
/// The Pending -> Completed lifecycle shared by every signed record module. It changes the loaded
/// entity only and saves NOTHING: the module's single <c>SaveChangesAsync</c> after
/// <see cref="AddSignatureAsync{TSignature}"/> and <see cref="Complete{TSignature}"/> commits the
/// signature and the status in one unit of work (BR-SIG-005).
/// <para>The record must be loaded TRACKED WITH its signatures
/// (<c>IGenericRepository&lt;T&gt;.GetTrackedAsync(where, ct, r =&gt; r.Signatures)</c>); otherwise the
/// duplicate check and completion see no earlier signatures.</para>
/// </summary>
public interface IRecordLifecycle
{
	/// <summary>
	/// Adds a signature after the scope check (<c>IRecordScope.EnsureCanSignAsync</c>, so it cannot be
	/// forgotten): pass the lookup result straight in, null included. Out of scope or missing is 404;
	/// the wrong signer is 409; a Completed record is locked (409, BR-SIG-001); a bad image is a
	/// ValidationException (400); a second live signature by the same role is 409 (BR-SIG-006). The
	/// database backstop, a unique index on the module's signatures table, is pending Ralph's align script
	/// (scr.Signatures: not deployed yet); meanwhile the guard against a concurrent second signature or a
	/// concurrent delete is the record's concurrency tokens (scr.Scorecards: Status and IsDeleted), which
	/// turn the losing save into a 409.
	/// <para><paramref name="role"/> must be one of the module's declared <paramref name="roles"/>
	/// (case-insensitive; a role outside them is an <see cref="ArgumentException"/>, i.e. a programmer
	/// error) and never comes from a request body. <see cref="SignatureRoles.EmployeeRole"/> maps to
	/// <see cref="SignerRole.Employee"/>, every other declared role to <see cref="SignerRole.Supervisor"/>.
	/// The stored role is the declared spelling. The signer is resolved from the session. The signing
	/// time is <c>IDateTimeProvider.Now</c>.</para>
	/// </summary>
	Task<TSignature> AddSignatureAsync<TSignature>(ScopePolicy policy, RecordRef reference,
		ISignedRecord<TSignature>? record, string role, SignatureRoles roles,
		string image, CancellationToken ct = default) where TSignature : class, ISignature, new();

	/// <summary>
	/// BR-SIG-005: when every role of <paramref name="rule"/> has signed (roles compared
	/// case-insensitively), stores <see cref="RecordStatus.Completed"/> and returns true; otherwise
	/// leaves the record Pending and returns false. Call it after
	/// <see cref="AddSignatureAsync{TSignature}"/>, before the one save.
	/// </summary>
	bool Complete<TSignature>(ISignedRecord<TSignature> record, CompletionRule rule)
		where TSignature : class, ISignature, new();
}

public sealed class RecordLifecycle(IRecordScope scope, IEmployeeDirectory directory, IDateTimeProvider clock) : IRecordLifecycle
{
	public async Task<TSignature> AddSignatureAsync<TSignature>(ScopePolicy policy, RecordRef reference,
		ISignedRecord<TSignature>? record, string role, SignatureRoles roles,
		string image, CancellationToken ct = default) where TSignature : class, ISignature, new()
	{
		ArgumentNullException.ThrowIfNull(roles);
		// Audit L3: the module declares its roles; anything else is a programmer error, refused
		// before any lookup. The declared spelling is what gets stored.
		var declared = roles.Resolve(role);

		// D5: a bad image is a 400 whatever the record is, so it reveals nothing about it.
		var imageError = SignatureImage.Validate(image);
		if (imageError is not null)
			throw new ValidationException(new Dictionary<string, string[]> { ["signature"] = [imageError] });

		await scope.EnsureCanSignAsync(policy, reference, record,
			roles.IsEmployee(declared) ? SignerRole.Employee : SignerRole.Supervisor, ct);

		// BR-SIG-001: the signed lock. After the scope check, so a hidden record is still a 404.
		if (record.Status == RecordStatus.Completed)
			throw new ConflictException("This record is completed and can no longer be signed.");

		// The signer is the session employee, never a caller value.
		var signerEmployeeId = await directory.CurrentEmployeeIdAsync(ct)
			?? throw new ConflictException("Only an employee can sign; this login is not linked to an employee.");

		// BR-SIG-006: one live signature per role per record (ADR 0002: deleted ones are history).
		// Case-insensitive: migrated rows store 'employee' as well as 'Employee' (audit L3).
		if (record.Signatures.Any(s => SignatureRoles.Same(s.Role, declared) && !s.IsDeleted))
			throw new ConflictException($"This record has already been signed as {declared}.");
		var signature = new TSignature
		{
			Role = declared,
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
		// BR-SIG-005 (deleted signatures ignored, ADR 0002; roles case-insensitive, audit L3): stored,
		// set in the same unit of work as the completing signature.
		if (!rule.RequiredRoles.All(r => record.Signatures.Any(s => SignatureRoles.Same(s.Role, r) && !s.IsDeleted)))
			return false;

		record.Status = RecordStatus.Completed;
		return true;
	}
}
