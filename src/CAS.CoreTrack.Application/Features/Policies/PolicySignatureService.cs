using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Models;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pol;

namespace CAS.CoreTrack.Application.Features.Policies;

/// <summary>The three signatures of Policies: the employee's acknowledgement, management and copy signatures.</summary>
public interface IPolicySignatureService
{
	/// <summary>BR-POL-005 / ruling R5: an assigned employee acknowledges once, with a signature.</summary>
	Task<ApiResponse> AcknowledgeAsync(int id, AcknowledgePolicyRequest request, CancellationToken ct = default);

	/// <summary>BR-POL-006 / ruling R6: sign or re-sign a managed document as one of its required roles (history kept).</summary>
	Task<ApiResponse> SignAsync(int id, SignPolicyRequest request, CancellationToken ct = default);

	/// <summary>BR-POL-006 / ruling R6 ("Sign Copy" / "Re-sign Copy"): sign an acknowledged employee's copy.</summary>
	Task<ApiResponse> SignCopyAsync(int id, int employeeId, SignPolicyCopyRequest request, CancellationToken ct = default);
}

/// <summary>
/// The Policies signatures. Every signing time is <see cref="IDateTimeProvider.Now"/> (ADR 0009: the GETDATE()
/// defaults never fill a column); the signer is the session, never a request value (ADR 0010). A unique-key race
/// (<see cref="UniqueConstraintException"/>) answers the rule's own 409 text.
/// </summary>
public sealed class PolicySignatureService(
	IUnitOfWork unitOfWork,
	IQueryExecutor executor,
	ICurrentUser currentUser,
	IEmployeeDirectory directory,
	IDateTimeProvider clock,
	IRecordScope scope) : IPolicySignatureService
{
	public const string AcknowledgmentUnique = "UQ_Acknowledgments_Document_Employee";
	public const string ManagementSignatureUnique = "UX_ManagementSignatures_Document_Role_Active";
	public const string CopySignatureUnique = "UX_EmployeeAdminSignatures_Document_Employee_Active";

	private readonly PolicyReader _reader = new(unitOfWork, executor);
	private PolicyAccess? _access;

	private PolicyAccess Access => _access ??= new PolicyAccess(currentUser, directory, _reader, executor, scope);

	public async Task<ApiResponse> AcknowledgeAsync(int id, AcknowledgePolicyRequest request, CancellationToken ct = default)
	{
		// BR-POL-005: not visible (or deleted) is 404. Already acknowledged is 409, also for someone who acknowledged and
		// has since left the audience (the document stays theirs, R10). Visible but not assigned is 409. A login with no
		// HRIS id is in no required set, so it is refused the same way.
		var document = await Access.VisibleAsync(id, ct);
		if (document.AcknowledgedByMe) throw new ConflictException(PolicyMessages.AlreadyAcknowledged);
		if (!document.Assigned) throw new ConflictException(PolicyMessages.NotAssigned);
		// Final fix wave (final review I3): nobody signs what they cannot read (a migrated document not copied yet).
		if (document.StoredFileName is null) throw new ConflictException(PolicyMessages.FileNotAvailable);
		var me = (await Access.CallerAsync(ct)).EmployeeId!.Value;

		// BR-POL-005: once per employee and document (review focus 1): the service check...
		if (await executor.CountAsync(_reader.Acknowledgments().Where(a => a.DocumentId == id && a.EmployeeId == me), ct) > 0)
			throw new ConflictException(PolicyMessages.AlreadyAcknowledged);

		// No gating on management signatures (old parity, BR-POL-005). The employee is the caller.
		await unitOfWork.Repository<PolicyAcknowledgment>().AddAsync(new PolicyAcknowledgment
		{
			DocumentId = id,
			EmployeeId = me,
			EmployeeSignature = request.Signature!,
			SignedAt = clock.Now // ADR 0009
		}, ct);

		try
		{
			await unitOfWork.SaveChangesAsync(ct);
		}
		catch (UniqueConstraintException race) when (race.Is(AcknowledgmentUnique))
		{
			// ...and the unique key when two requests race (BR-POL-005).
			throw new ConflictException(PolicyMessages.AlreadyAcknowledged, race);
		}

		return ApiResponses.Ok(PolicyMessages.Acknowledged);
	}

	public async Task<ApiResponse> SignAsync(int id, SignPolicyRequest request, CancellationToken ct = default)
	{
		// BR-POL-006 / ruling R6: manage reach (404), then the role must be one of the document's required signers (400).
		await Access.ManagedAsync(id, ct);
		var signers = (await _reader.SignersAsync([id], ct))[id];
		if (signers.All(s => s.ManagementRoleId != request.ManagementRoleId))
			throw PolicyService.Refused(nameof(SignPolicyRequest.ManagementRoleId), PolicyMessages.RoleNotRequired);
		// Final fix wave (security audit M2): a Department Lead signs for the whole document only when it is wholly theirs.
		await Access.EnsureWholeDocumentInMyDepartmentAsync(id, ct);
		var signer = await SignerAsync(ct);

		// BR-SIG-007: a re-sign keeps the old signature as history (the old portal overwrote it, OP§4a). The old row is
		// soft-deleted and saved BEFORE the new one is inserted, in one transaction, so the filtered unique index never
		// sees two active rows from this request.
		await SaveSignatureAsync(async () =>
		{
			var active = await unitOfWork.Repository<PolicyManagementSignature>().GetTrackedAsync(
				s => s.DocumentId == id && s.ManagementRoleId == request.ManagementRoleId && !s.IsDeleted, ct);
			if (active is not null)
			{
				active.IsDeleted = true;
				await unitOfWork.SaveChangesAsync(ct);
			}

			await unitOfWork.Repository<PolicyManagementSignature>().AddAsync(new PolicyManagementSignature
			{
				DocumentId = id,
				ManagementRoleId = request.ManagementRoleId,
				SignedByUserId = signer.UserId,
				SignedByEmployeeId = signer.EmployeeId,
				SignedByName = signer.Name,
				Signature = request.Signature!,
				SignedAt = clock.Now, // ADR 0009
				IsDeleted = false
			}, ct);
		}, ManagementSignatureUnique, ct);

		return ApiResponses.Ok(PolicyMessages.ManagementSigned);
	}

	public async Task<ApiResponse> SignCopyAsync(int id, int employeeId, SignPolicyCopyRequest request, CancellationToken ct = default)
	{
		// Ruling R6: manage reach (404), the employee in the caller's reach (final fix wave M2: a Department Lead's
		// other-department employee is 404 as a missing one), then the employee must have acknowledged (409, old DPS:564-574).
		await Access.ManagedAsync(id, ct);
		if (!await Access.EmployeeInReachAsync(employeeId, ct)) throw RecordRef.Employee(employeeId).NotFound();
		if (await executor.CountAsync(_reader.Acknowledgments().Where(a => a.DocumentId == id && a.EmployeeId == employeeId), ct) == 0)
			throw new ConflictException(PolicyMessages.NotAcknowledgedYet);
		var signer = await SignerAsync(ct);

		// BR-SIG-007: history kept, as the management signature.
		await SaveSignatureAsync(async () =>
		{
			var active = await unitOfWork.Repository<PolicyEmployeeAdminSignature>().GetTrackedAsync(
				s => s.DocumentId == id && s.EmployeeId == employeeId && !s.IsDeleted, ct);
			if (active is not null)
			{
				active.IsDeleted = true;
				await unitOfWork.SaveChangesAsync(ct);
			}

			await unitOfWork.Repository<PolicyEmployeeAdminSignature>().AddAsync(new PolicyEmployeeAdminSignature
			{
				DocumentId = id,
				EmployeeId = employeeId,
				SignedByUserId = signer.UserId,
				SignedByEmployeeId = signer.EmployeeId,
				SignedByName = signer.Name,
				Signature = request.Signature!,
				SignedAt = clock.Now, // ADR 0009
				IsDeleted = false
			}, ct);
		}, CopySignatureUnique, ct);

		return ApiResponses.Ok(PolicyMessages.CopySigned);
	}

	// ---- helpers ------------------------------------------------------------------------------

	private sealed record Signer(int UserId, int EmployeeId, string? Name);

	/// <summary>
	/// The who-columns (ruling R6): SignedByUserId = the LOGIN user id (the column says User), SignedByEmployeeId = the
	/// HRIS id (ADR 0010), SignedByName = a snapshot of the HRIS name. A login with no HRIS id is refused as
	/// <see cref="Common.Records.RecordLifecycle"/> refuses one (409).
	/// </summary>
	private async Task<Signer> SignerAsync(CancellationToken ct)
	{
		var employeeId = (await Access.CallerAsync(ct)).EmployeeId;
		if (employeeId is not { } me)
			throw new ConflictException(PolicyMessages.NotAnEmployeeSigner);
		// 3a M7: an HRIS employee whose session carries no login user id (SignedByUserId is NOT NULL) gets its own text.
		if (currentUser.UserId is not { } userId)
			throw new ConflictException(PolicyMessages.NoUserAccountSigner);

		var person = (await _reader.PeopleAsync([me], ct)).GetValueOrDefault(me);
		var name = person?.FullName;
		return new Signer(userId, me, name is { Length: > 300 } ? name[..300] : name);
	}

	/// <summary>One transaction; a unique-index race on <paramref name="constraint"/> answers 409 (ruling R6).</summary>
	private async Task SaveSignatureAsync(Func<Task> action, string constraint, CancellationToken ct)
	{
		try
		{
			await unitOfWork.ExecuteInTransactionAsync(action, ct);
		}
		catch (UniqueConstraintException race) when (race.Is(constraint))
		{
			throw new ConflictException(PolicyMessages.SignedConcurrently, race);
		}
	}
}
