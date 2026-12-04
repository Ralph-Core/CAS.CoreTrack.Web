using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Files;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pol;
using Microsoft.Extensions.Logging;

namespace CAS.CoreTrack.Application.Features.Policies;

/// <summary>Preview and download of a stamped copy (ruling R7, BR-POL-003).</summary>
public interface IPolicyDocumentService
{
	/// <summary>
	/// The caller's own copy when the document is theirs (assigned, or acknowledged by them: R10, fix round 1): their
	/// acknowledgement if signed, management signatures and their copy signature. Otherwise, for a manager, the template
	/// with management signatures and <c>{EmployeeSignature}</c> blank.
	/// </summary>
	Task<PolicyFile> PreviewAsync(int id, CancellationToken ct = default);

	/// <summary>
	/// The caller downloads their own copy (<paramref name="employeeId"/> omitted or their own) when the document is
	/// theirs (assigned, or acknowledged by them); a manager downloads an ACKNOWLEDGED employee's copy (else 409).
	/// </summary>
	Task<PolicyFile> DownloadAsync(int id, int? employeeId, CancellationToken ct = default);
}

/// <summary>
/// Ruling R7. The document is NOT an <c>IScopedRecord</c>, so <see cref="IRecordFileReader"/> does not apply: access
/// is checked here first (<see cref="PolicyAccess"/>: 404 out of reach, BR-POL-001), and only then is the stored file
/// opened through <see cref="IFileReader"/>, by the name stored on the document (never one from the request). Generated
/// in memory per request; nothing is cached on disk. The reflection test L4 lists this class as the second permitted
/// <see cref="IFileReader"/> consumer.
/// </summary>
public sealed class PolicyDocumentService(
	IUnitOfWork unitOfWork,
	IQueryExecutor executor,
	ICurrentUser currentUser,
	IEmployeeDirectory directory,
	IFileReader fileReader,
	IPolicyDocumentStamper stamper,
	IPolicyDocumentInspector inspector,
	IRecordScope scope,
	ILogger<PolicyDocumentService> logger) : IPolicyDocumentService
{
	private readonly PolicyReader _reader = new(unitOfWork, executor);
	private PolicyAccess? _access;

	private PolicyAccess Access => _access ??= new PolicyAccess(currentUser, directory, _reader, executor, scope);

	public async Task<PolicyFile> PreviewAsync(int id, CancellationToken ct = default)
	{
		var document = await Access.VisibleAsync(id, ct);
		var storedFileName = Available(document);

		// Mine (assigned, or acknowledged by me, R10 fix round 1): my own copy. Otherwise (a manager): no copy owner.
		var owner = document.IsMine ? (await Access.CallerAsync(ct)).EmployeeId : null;
		var content = await StampAsync(document.DocumentId, storedFileName, owner, ct);
		return new PolicyFile(content, FileUpload.DisplayName($"{document.DocumentName}.docx", PolicyService.DefaultFileName));
	}

	public async Task<PolicyFile> DownloadAsync(int id, int? employeeId, CancellationToken ct = default)
	{
		var document = await Access.VisibleAsync(id, ct);
		var me = (await Access.CallerAsync(ct)).EmployeeId;
		var owner = employeeId ?? me;

		// My own copy (assigned, or acknowledged by me), whatever its state; anything else is a managed download (3a M6).
		var ownCopy = owner is not null && owner == me && document.IsMine;
		if (!ownCopy)
		{
			// Someone else's copy needs manage reach (BR-POL-001: the same 404 as a missing document).
			if (!document.Managed) throw PolicyAccess.Ref(id).NotFound();
			// A manager with no HRIS id asking for "my copy".
			if (owner is null) throw new ConflictException(PolicyMessages.NotAssigned);
			// Final fix wave (security audit M2): a Department Lead reaches only the copies of employees in their reach.
			if (!await Access.EmployeeInReachAsync(owner.Value, ct)) throw RecordRef.Employee(owner.Value).NotFound();
		}

		var storedFileName = Available(document);
		if (!ownCopy
			&& await executor.CountAsync(_reader.Acknowledgments().Where(a => a.DocumentId == id && a.EmployeeId == owner), ct) == 0)
			throw new ConflictException(PolicyMessages.NotAcknowledged); // ruling R7 (old DPS:276)

		var content = await StampAsync(document.DocumentId, storedFileName, owner, ct);
		var person = (await _reader.PeopleAsync([owner!.Value], ct)).GetValueOrDefault(owner.Value);
		var name = person is null
			? $"{document.DocumentName}_{owner}.docx"
			: $"{document.DocumentName}_{person.FirstName}_{person.LastName}.docx";
		return new PolicyFile(content, FileUpload.DisplayName(name, PolicyService.DefaultFileName));
	}

	/// <summary>Ruling R7 / open question (ao): a migrated document whose file is not copied yet is 409.</summary>
	private static string Available(PolicyDocumentAccess document) =>
		document.StoredFileName ?? throw new ConflictException(PolicyMessages.FileNotAvailable);

	/// <summary>The fill model (<see cref="PolicyStampModelBuilder"/>) for the copy of <paramref name="owner"/>, then the stamp.</summary>
	private async Task<byte[]> StampAsync(int id, string storedFileName, int? owner, CancellationToken ct)
	{
		var known = await executor.ToListAsync(
			unitOfWork.Repository<PolicyManagementRole>().Query().Select(r => r.TemplatePlaceholder), ct);
		var signers = (await _reader.SignersAsync([id], ct))[id].ToList();
		var signatures = (await _reader.ActiveManagementSignaturesAsync([id], ct)).ToDictionary(s => s.ManagementRoleId);

		PolicyAcknowledgment? acknowledgement = null;
		PolicyEmployeeAdminSignature? copy = null;
		if (owner is { } employeeId)
		{
			acknowledgement = await executor.FirstOrDefaultAsync(
				_reader.Acknowledgments().Where(a => a.DocumentId == id && a.EmployeeId == employeeId), ct);
			copy = await executor.FirstOrDefaultAsync(unitOfWork.Repository<PolicyEmployeeAdminSignature>().Query()
				.Where(s => s.DocumentId == id && s.EmployeeId == employeeId && !s.IsDeleted)
				.OrderByDescending(s => s.SignedAt), ct);
		}

		// Captions: the signer-name snapshot, else the HRIS name (ADR 0010 ids).
		var people = await _reader.PeopleAsync(signatures.Values.Select(s => s.SignedByEmployeeId)
			.Append(copy?.SignedByEmployeeId).Append(acknowledgement?.EmployeeId).OfType<int>(), ct);
		string? NameOf(string? snapshot, int? employeeId) =>
			snapshot ?? (employeeId is { } e ? people.GetValueOrDefault(e)?.FullName : null);

		var model = PolicyStampModelBuilder.Build(
			known,
			signers.Select(s => new PolicyStampSigner(s.TemplatePlaceholder,
				signatures.GetValueOrDefault(s.ManagementRoleId) is { } g
					? new PolicyStampSignature(g.Signature, NameOf(g.SignedByName, g.SignedByEmployeeId), g.SignedAt)
					: null)),
			acknowledgement is null ? null
				: new PolicyStampSignature(acknowledgement.EmployeeSignature, NameOf(null, acknowledgement.EmployeeId), acknowledgement.SignedAt),
			copy is null ? null : new PolicyStampSignature(copy.Signature, NameOf(copy.SignedByName, copy.SignedByEmployeeId), copy.SignedAt));

		// Final fix wave (security audit H1/H2/M1/L1, final review I2): every stamp starts with the package check, so a
		// hostile or broken stored file (migrated files never passed the upload check) is 409, never a crash or a 500.
		PolicyPackageVerdict verdict;
		await using (var package = await fileReader.OpenReadAsync(storedFileName, FilePurpose.PolicyDocument, ct))
			verdict = await inspector.InspectAsync(package, ct);
		if (!verdict.Usable)
		{
			logger.LogWarning("Policy document {DocumentId} was refused by the package check before stamping: {Reason}.",
				id, verdict.Reason);
			throw new ConflictException(PolicyMessages.CannotDisplay);
		}

		await using var template = await fileReader.OpenReadAsync(storedFileName, FilePurpose.PolicyDocument, ct);
		return await stamper.StampAsync(template, model, ct);
	}
}
