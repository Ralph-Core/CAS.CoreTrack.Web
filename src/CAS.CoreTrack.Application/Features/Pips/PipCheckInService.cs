using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Models;
using CAS.CoreTrack.Application.Common.Records;
using CAS.CoreTrack.Application.Common.Text;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pip;

namespace CAS.CoreTrack.Application.Features.Pips;

/// <summary>
/// pip.WeeklyCheckInLogs (Plan 05, ruling R11). The PIP is loaded first and its scope decides 404 (a missing, deleted
/// or hidden PIP, or a check-in that is not a live one of THIS PIP, all answer the same 404); the rules run under
/// <see cref="PipReader.CheckInPolicy"/> (EmployeeRecord plus the PIP's creator). Every change that can move the
/// PIP's status (add, acknowledge, delete) recomputes it with <see cref="PipRules.IsCompleted"/> and writes the PIP
/// row in the same save (R2: its UpdatedAt token turns a race into a 409).
/// </summary>
public sealed class PipCheckInService(
	IUnitOfWork unitOfWork,
	IQueryExecutor executor,
	IRecordScope scope,
	IRecordLifecycle lifecycle,
	IEmployeeDirectory directory,
	IRichTextSanitizer sanitizer,
	ICurrentUser currentUser) : IPipCheckInService
{
	private static readonly ScopePolicy Policy = PipReader.CheckInPolicy;

	private readonly PipReader _reader = new(unitOfWork, executor);
	private readonly PipContent _content = new(sanitizer);
	private readonly PipAccess _access = new(scope, currentUser, directory);

	private IGenericRepository<PipSession> Sessions => unitOfWork.Repository<PipSession>();
	private IGenericRepository<PipWeeklyCheckIn> CheckIns => unitOfWork.Repository<PipWeeklyCheckIn>();

	public async Task<ApiResponse<PipDetailDto>> AddAsync(int id, CreatePipCheckInRequest request, CancellationToken ct = default)
	{
		var session = await Sessions.GetTrackedAsync(s => s.SessionId == id && !s.IsDeleted, ct, s => s.Signatures);

		// BR-PIP-005 / ruling R11: the PIP must be visible (404); the subject never adds (BR-ACC-004, 409); Admin, OM,
		// BPM or the PIP's creator, anyone else 409 (another Team Lead of the same team included). Whether the PIP is
		// signed or Completed does not matter, so the check sees it unsigned.
		var addRecord = session is null ? null
			: new ScopedRecord(session.EmployeeId, session.CreatedBy, session.DepartmentId, IsSignedByEmployee: false);
		await scope.EnsureCanEditAsync(Policy, PipReader.Ref(id), addRecord, ct);

		// BR-PIP-003 (FR I3): with no active objective there is nothing to check in against; a configuration state, not
		// the request's fault (409), and after the scope checks so a hidden PIP stays 404.
		var objectives = await _reader.ActiveObjectivesAsync(ct);
		if (objectives.Count == 0) throw new ConflictException(PipMessages.NoReviewObjectives);

		// SEC M1: at most PipRules.MaxCheckIns live check-ins per PIP (409). The PIP row is written below, so two adds
		// racing past this count cannot both commit (its UpdatedAt token, R2).
		if (await executor.CountAsync(_reader.LiveCheckIns().Where(c => c.SessionId == id), ct) >= PipRules.MaxCheckIns)
			throw new ConflictException(PipMessages.TooManyCheckIns);

		// BR-PIP-003: a note for every ACTIVE objective, nothing else; after the 404/409 checks, so they win over a 400.
		var notes = Notes(request.Notes, objectives.ToDictionary(o => o.ObjectiveId, o => o.ObjectiveName));

		// Ruling R11 / old PipSessionService.cs:344-359: the employee is the PIP's subject and the manager the caller,
		// whatever the client sent. CreatedBy / CreatedAt are the interceptor's (ADR 0010, D6).
		var checkIn = new PipWeeklyCheckIn
		{
			SessionId = id,
			EmployeeId = session!.EmployeeId,
			ManagerId = await directory.CurrentEmployeeIdAsync(ct),
			IsDeleted = false
		};
		SetDates(checkIn, request.CheckInDate, request.WeeklyCheckoutDate, request.EvaluationStart, request.EvaluationEnd);
		foreach (var (objectiveId, name, html) in notes)
			checkIn.ObjectiveRecords.Add(new PipObjectiveRecord { SessionId = id, ObjectiveId = objectiveId, ObjectiveName = name, Notes = html });

		// BR-PIP-003 / BR-PIP-006: the manager signs at create (role Manager), signer and time from the server.
		await lifecycle.AddSignatureAsync(Policy, PipReader.Ref(id), PipCheckInSignedRecord.Of(checkIn, session),
			PipSigning.Manager, PipSigning.CheckInRoles, request.ManagerSignature!, ct);

		// BR-PIP-004 / ruling R13: a new check-in is unsigned, so the PIP is Pending again (a Completed one included).
		Sessions.Update(session);
		session.Status = RecordStatus.Pending;
		await CheckIns.AddAsync(checkIn, ct);
		await unitOfWork.SaveChangesAsync(ct);

		return ApiResponses.Ok(await DetailAsync(id, ct), "Check-in saved successfully!");
	}

	public async Task<ApiResponse<PipDetailDto>> UpdateAsync(int id, int checkInId, UpdatePipCheckInRequest request,
		CancellationToken ct = default)
	{
		var (session, checkIn) = await LoadAsync(id, checkInId, ct, c => c.Signatures, c => c.ObjectiveRecords);

		// BR-PIP-005: Admin/OM/BPM or the PIP's creator, until the employee signs THIS check-in (then 409, Admin too).
		await scope.EnsureCanEditAsync(Policy, PipReader.CheckInRef(checkInId), PipCheckInSignedRecord.Of(checkIn, session), ct);

		// R2: the check-in's version moves on every edit (notes are child rows), so an employee who opened it before
		// cannot sign it; its UpdatedAt token turns a race with an acknowledgement or a delete into a 409.
		CheckIns.Update(checkIn!);

		// BR-PIP-003: exactly the objectives already on the check-in (a since-retired one stays, a new one is not added);
		// each name is copied again from the objective (a rename shows on the next save).
		var recorded = checkIn!.ObjectiveRecords.Select(r => r.ObjectiveId).ToList();
		var names = (await executor.ToListAsync(
				unitOfWork.Repository<PipReviewObjective>().Query().Where(o => recorded.Contains(o.ObjectiveId))
					.Select(o => new { o.ObjectiveId, o.ObjectiveName }), ct))
			.ToDictionary(o => o.ObjectiveId, o => o.ObjectiveName);
		var allowed = checkIn.ObjectiveRecords.ToDictionary(r => r.ObjectiveId,
			r => names.GetValueOrDefault(r.ObjectiveId) ?? r.ObjectiveName ?? string.Empty);
		var notes = Notes(request.Notes, allowed);

		SetDates(checkIn, request.CheckInDate, request.WeeklyCheckoutDate, request.EvaluationStart, request.EvaluationEnd);
		foreach (var (objectiveId, name, html) in notes)
		{
			var row = checkIn.ObjectiveRecords.Single(r => r.ObjectiveId == objectiveId);
			row.ObjectiveName = name;
			row.Notes = html;
		}

		await unitOfWork.SaveChangesAsync(ct);

		return ApiResponses.Ok(await DetailAsync(id, ct), "Check-in updated successfully.");
	}

	public async Task<ApiResponse> AcknowledgeAsync(int id, int checkInId, AcknowledgePipCheckInRequest request,
		CancellationToken ct = default)
	{
		var (session, checkIn) = await LoadAsync(id, checkInId, ct, c => c.Signatures);
		var record = PipCheckInSignedRecord.Of(checkIn, session);

		// BR-PIP-005 / BR-ACC-002 / BR-PIP-006: only the PIP's subject, once (a signed check-in is locked, 409); the
		// PIP need not be signed first (old parity).
		await lifecycle.AddSignatureAsync(Policy, PipReader.CheckInRef(checkInId), record,
			PipSigning.Employee, PipSigning.CheckInRoles, request.Signature!, ct);

		// BR-PIP-005: the employee signs the check-in they read (old contentVersion, PipSessionService.cs:839-891).
		RecordVersion.EnsureUnchanged(checkIn!, request.Version);

		// R2: the check-in row is written (a race with its edit or delete is 409) ...
		CheckIns.Update(checkIn!);
		// ... and BR-PIP-004: the PIP's status, from every OTHER live check-in plus this one, now signed.
		await RecomputeAsync(session!, checkIn!.WeeklyCheckInId, thisCheckInSigned: true, ct);

		await unitOfWork.SaveChangesAsync(ct);

		return ApiResponses.Ok("Check-in acknowledged.");
	}

	public async Task<ApiResponse> DeleteAsync(int id, int checkInId, CancellationToken ct = default)
	{
		var (session, checkIn) = await LoadAsync(id, checkInId, ct, c => c.Signatures);

		// BR-PIP-008: Admin/OM/BPM any, even signed; the PIP's creator (DL/STL/TL) only while the employee has not
		// signed this check-in (409).
		await scope.EnsureCanDeleteAsync(Policy, PipReader.CheckInRef(checkInId), PipCheckInSignedRecord.Of(checkIn, session), ct);

		// ADR 0002: soft. BR-PIP-004: the status from the remaining live check-ins.
		checkIn!.IsDeleted = true;
		await RecomputeAsync(session!, checkIn.WeeklyCheckInId, thisCheckInSigned: null, ct);

		await unitOfWork.SaveChangesAsync(ct);

		return ApiResponses.Ok("Check-in has been successfully deleted.");
	}

	// ---- helpers ------------------------------------------------------------------------------

	/// <summary>
	/// The PIP (tracked, with its Signatures) and the check-in (tracked, with the given children), or nulls: a missing,
	/// deleted or hidden PIP, a deleted check-in and a check-in of another PIP all reach the scope as null, the same 404.
	/// The PIP is read first, so its UpdatedAt token covers everything read after it.
	/// </summary>
	private async Task<(PipSession? Session, PipWeeklyCheckIn? CheckIn)> LoadAsync(int id, int checkInId, CancellationToken ct,
		params System.Linq.Expressions.Expression<Func<PipWeeklyCheckIn, object>>[] includes)
	{
		var session = await Sessions.GetTrackedAsync(s => s.SessionId == id && !s.IsDeleted, ct, s => s.Signatures);
		if (session is null) return (null, null);

		var checkIn = await CheckIns.GetTrackedAsync(c => c.WeeklyCheckInId == checkInId && c.SessionId == id && !c.IsDeleted, ct, includes);
		return (session, checkIn);
	}

	/// <summary>
	/// BR-PIP-004 / ruling R13: Completed when the PIP is signed and every live check-in is. <paramref name="thisCheckInSigned"/>
	/// is the changed check-in's new state, or null when it is no longer live (deleted). The PIP row is always written
	/// (R2), so two changes racing on its status cannot both commit.
	/// </summary>
	private async Task RecomputeAsync(PipSession session, int changedCheckInId, bool? thisCheckInSigned, CancellationToken ct)
	{
		Sessions.Update(session);
		var states = await _reader.CheckInSignedStatesAsync(session.SessionId, changedCheckInId, ct);
		if (thisCheckInSigned is { } signed) states.Add(signed);
		session.Status = PipRules.IsCompleted(PipSigning.IsSignedByEmployee(session), states)
			? RecordStatus.Completed
			: RecordStatus.Pending;
	}

	/// <summary>
	/// BR-PIP-003: the posted notes must be exactly <paramref name="allowed"/> (objective id to the name to copy): an id
	/// outside it or repeated, or one of it missing, is refused keyed to that objective (<c>Notes.{id}</c>); each note is
	/// required rich text. In the order of <paramref name="allowed"/>.
	/// </summary>
	private List<(int ObjectiveId, string Name, string Html)> Notes(IReadOnlyList<PipCheckInNoteRequest>? posted,
		IReadOnlyDictionary<int, string> allowed)
	{
		posted ??= [];
		var seen = new HashSet<int>();
		foreach (var note in posted)
		{
			if (!allowed.ContainsKey(note.ObjectiveId))
				throw PipContent.Refused(PipContent.NoteKey(note.ObjectiveId), PipMessages.ObjectiveNotOffered);
			if (!seen.Add(note.ObjectiveId))
				throw PipContent.Refused(PipContent.NoteKey(note.ObjectiveId), PipMessages.ObjectiveDuplicated);
		}

		if (allowed.Keys.FirstOrDefault(objectiveId => !seen.Contains(objectiveId)) is var missing and > 0)
			throw PipContent.Refused(PipContent.NoteKey(missing), PipMessages.ObjectiveMissing);

		var byObjective = posted.ToDictionary(n => n.ObjectiveId);
		return allowed.Select(o => (o.Key, o.Value, _content.Note(o.Key, byObjective[o.Key].Notes))).ToList();
	}

	/// <summary>Ruling R11: the four dates are stored as midnight in their DATETIME columns.</summary>
	private static void SetDates(PipWeeklyCheckIn checkIn, DateOnly? checkInDate, DateOnly? checkoutDate,
		DateOnly? evaluationStart, DateOnly? evaluationEnd)
	{
		checkIn.CheckInDate = Midnight(checkInDate);
		checkIn.WeeklyCheckoutDate = Midnight(checkoutDate);
		checkIn.EvaluationStart = Midnight(evaluationStart);
		checkIn.EvaluationEnd = Midnight(evaluationEnd);
	}

	private static DateTime? Midnight(DateOnly? date) => date?.ToDateTime(TimeOnly.MinValue);

	private async Task<PipDetailDto> DetailAsync(int id, CancellationToken ct)
	{
		var header = (await _reader.HeaderAsync(id, ct))!;
		return await _access.WithFlagsAsync(await _reader.DetailAsync(header, ct), header, ct);
	}
}
