using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Files;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Models;
using CAS.CoreTrack.Application.Common.Records;
using CAS.CoreTrack.Application.Common.Text;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Cch;
using Microsoft.Extensions.Logging;

namespace CAS.CoreTrack.Application.Features.Coaching;

/// <summary>
/// cch.Sessions (Plan 04), in the shape of ScorecardService and PerformanceEvaluationService. Access is
/// <see cref="IRecordScope"/> under <see cref="ScopePolicies.EmployeeRecord"/> on every call (ADR 0006); signatures go
/// through <see cref="IRecordLifecycle"/>; the checklist rules live in <see cref="CoachingChecklist"/>; supporting PDFs
/// go through <see cref="IFileStore"/> (purpose CoachingAttachment: PDF only, 10 MB) and are purged again when the
/// database save fails. No email is sent (ruling R15).
/// </summary>
public sealed class CoachingService(
	IUnitOfWork unitOfWork,
	IQueryExecutor executor,
	IDataTableBuilder dataTable,
	IRecordScope scope,
	IRecordLifecycle lifecycle,
	IEmployeeDirectory directory,
	IFileStore fileStore,
	IDateTimeProvider clock,
	IRichTextSanitizer sanitizer,
	ICurrentUser currentUser,
	ILogger<CoachingService> logger) : ICoachingService
{
	private static readonly ScopePolicy Policy = CoachingReader.Policy;

	/// <summary>The controller's Create permission; <see cref="GetFormAsync"/> asks for it on the employee branch.</summary>
	private const string CreatePermission = "coaching.create";

	/// <summary>The name a nameless upload is stored under: no extension, so the PDF-only check refuses it (fail closed).</summary>
	private const string UnnamedUpload = "document";

	/// <summary>Server-owned, named against <see cref="CoachingListItemDto"/>; searchable = string columns only.</summary>
	private static readonly DataTableOptions TableOptions = new()
	{
		DefaultSortColumn = "CoachingDate",
		SortableColumns = ["CoachingDate", "EmployeeName", "EmployeePosition", "SupervisorName", "DepartmentName", "Status"],
		SearchableColumns = ["EmployeeName", "EmployeePosition", "SupervisorName", "DepartmentName", "Status"]
	};

	private static readonly IReadOnlySet<(int, int)> NothingKept = new HashSet<(int, int)>();

	private readonly CoachingReader _reader = new(unitOfWork, executor);

	private IGenericRepository<CoachingSession> Repository => unitOfWork.Repository<CoachingSession>();

	public async Task<ApiResponse<DataTableResponse<CoachingListItemDto>>> GetTableAsync(
		CoachingTableRequest request, CancellationToken ct = default)
	{
		var scoped = await DashboardRowsAsync(request.DepartmentId, request.BusinessUnitId, ct);
		var page = await dataTable.BuildProjectedAsync(_reader.ListItems(scoped), request, TableOptions, ct);
		page.Data = await _reader.WithCategoriesAsync(page.Data, ct);
		return ApiResponses.Ok(page);
	}

	public async Task<ApiResponse<CoachingDashboardSummaryDto>> GetDashboardSummaryAsync(
		CoachingDashboardSummaryRequest request, CancellationToken ct = default)
	{
		var scoped = await DashboardRowsAsync(request.DepartmentId, request.BusinessUnitId, ct);

		return ApiResponses.Ok(new CoachingDashboardSummaryDto
		{
			Records = await executor.CountAsync(scoped, ct),
			Pending = await executor.CountAsync(scoped.Where(s => s.Status == RecordStatus.Pending), ct),
			Completed = await executor.CountAsync(scoped.Where(s => s.Status == RecordStatus.Completed), ct)
		});
	}

	/// <summary>
	/// The dashboard's rows: the old filters on the employee's CURRENT HRIS department and current active roster team (Business Unit, ADR 0011), then scope. Shared
	/// by the table and the tiles so they always agree.
	/// </summary>
	private async Task<IQueryable<CoachingSession>> DashboardRowsAsync(int? departmentId, int? teamId, CancellationToken ct)
	{
		var sessions = _reader.Available();

		var employees = _reader.Employees();
		if (departmentId is { } department)
			sessions = sessions.Where(s => employees.Any(e => e.EmployeeId == s.EmployeeId && e.DepartmentId == department));
		if (teamId is { } team)
		{
			// ISS-001 / ADR 0011 section 6: the Business Unit is the Team Roster team (the department above stays HRIS).
			var rosterMembers = Shared.Roster.RosterTeamNames.MemberIds(unitOfWork, team);
			sessions = sessions.Where(s => rosterMembers.Contains(s.EmployeeId));
		}

		// ADR 0006: scope before paging, so the counts never include hidden rows.
		return await scope.ApplyAsync(sessions, Policy, s => s.EmployeeId, ct);
	}

	public async Task<ApiResponse<List<CoachingListItemDto>>> GetMineAsync(CancellationToken ct = default)
	{
		// BR-ACC-002 / My records: about me, every status. A login with no employee has none.
		if (await directory.CurrentEmployeeIdAsync(ct) is not { } me)
			return ApiResponses.Ok(new List<CoachingListItemDto>());

		var scoped = await scope.ApplyAsync(_reader.Available().Where(s => s.EmployeeId == me), Policy, s => s.EmployeeId, ct);
		var data = await executor.ToListAsync(
			_reader.ListItems(scoped.OrderByDescending(s => s.CreatedAt).ThenByDescending(s => s.CoachingId)), ct);

		return ApiResponses.Ok(await _reader.WithCategoriesAsync(data, ct));
	}

	public async Task<ApiResponse<CoachingDetailDto>> GetByIdAsync(int id, CancellationToken ct = default)
	{
		var header = await _reader.HeaderAsync(id, ct);
		await scope.EnsureCanViewAsync(Policy, CoachingReader.Ref(id), header, ct);

		return ApiResponses.Ok(await _reader.DetailAsync(header, ct));
	}

	public async Task<ApiResponse<CoachingFormDto>> GetFormAsync(int? departmentId, int? employeeId = null, CancellationToken ct = default)
	{
		string? departmentName = null;
		if (employeeId is { } employee)
		{
			// SEC L1 (PEV I1 precedent): the department-only form needs .view, but an employee's placement is for
			// someone about to create: 403 without create, before any scope check, so a viewer cannot probe employees.
			if (!await currentUser.HasPermissionAsync(CreatePermission, ct))
				throw new ForbiddenException($"Missing permission '{CreatePermission}'.");

			// The placement is personal data: the create scope first (BR-ACC-004 / BR-ACC-005).
			await scope.EnsureCanCreateAboutAsync(Policy, employee, ct);

			// Ruling R9: the SAME placement lookup CreateAsync saves (BR-CCH-006); it wins over the picker's department.
			var placement = await _reader.PlacementAsync(employee, ct);
			departmentId = placement?.DepartmentId;
			departmentName = placement?.DepartmentName;
		}

		var checklist = await CoachingChecklist.LoadAsync(unitOfWork, executor, ct);
		return ApiResponses.Ok(new CoachingFormDto
		{
			DepartmentId = departmentId,
			DepartmentName = departmentName,
			Categories = checklist.Form(departmentId) // BR-CCH-005 / ruling R7
		});
	}

	public async Task<ApiResponse<CoachingDetailDto>> CreateAsync(CreateCoachingRequest request, IReadOnlyList<FileUpload> files,
		CancellationToken ct = default)
	{
		// BR-ACC-004 / BR-ACC-005: before any lookup of the employee, so a hidden id reveals nothing.
		await scope.EnsureCanCreateAboutAsync(Policy, request.EmployeeId, ct);

		// BR-CCH-006 / ruling R9: the department is the employee's placement, decided by the server; the form's value
		// is display only and must agree with it.
		var placement = await _reader.PlacementAsync(request.EmployeeId, ct);
		if (request.DepartmentId is { } shown && shown != placement?.DepartmentId)
			throw Refused(nameof(CreateCoachingRequest.DepartmentId), CoachingMessages.DepartmentMismatch);

		// BR-CCH-002 / BR-CCH-005 / ruling R8: every tick offered for that department; "Others" needs text.
		var checklist = await CoachingChecklist.LoadAsync(unitOfWork, executor, ct);
		var ticks = checklist.Resolve(request.Ticks, placement?.DepartmentId, NothingKept);

		// Ruling R6: the two rich fields, as Scorecard's Supervisor Comments (BR-SCR-007).
		var concerns = CleanRichText(nameof(CreateCoachingRequest.PerfConcerns), request.PerfConcerns, CoachingMessages.PerfConcerns);
		var notes = CleanRichText(nameof(CreateCoachingRequest.SupervisorNotes), request.SupervisorNotes, CoachingMessages.SupervisorNotes);

		// BR-CCH-003: the cap is checked before any file is written.
		EnsureAttachmentCap(files.Count, files.Count);

		// BR-CCH-003 / ruling R10: no date is taken from the request; CreatedAt (the coaching date) is stamped from
		// IDateTimeProvider by the audit interceptor at the save below.
		var session = new CoachingSession
		{
			EmployeeId = request.EmployeeId,
			DepartmentId = placement?.DepartmentId,     // BR-CCH-006
			DepartmentName = placement?.DepartmentName,
			PerfConcerns = concerns,
			SupervisorNotes = notes,
			Status = RecordStatus.Pending,
			IsDeleted = false
		};
		AddTicks(session, ticks);

		// BR-SIG-001: the supervisor signs at submit; the lifecycle checks who may sign, resolves the signer from the
		// session and stamps SignedAt (D6).
		await lifecycle.AddSignatureAsync(Policy, CoachingReader.Ref(0), CoachingSignedRecord.Of(session),
			CoachingSigning.Supervisor, CoachingSigning.Roles, request.SupervisorSignature!, ct);

		await SaveWithFilesAsync(session, files, isNew: true, ct);

		return ApiResponses.Ok(await DetailAsync(session.CoachingId, ct), "Coaching log submitted successfully!");
	}

	public async Task<ApiResponse<CoachingDetailDto>> UpdateAsync(int id, UpdateCoachingRequest request, IReadOnlyList<FileUpload> files,
		CancellationToken ct = default)
	{
		var session = await LoadTrackedAsync(id, ct, s => s.Signatures, s => s.ItemRecords, s => s.Attachments);

		// BR-SIG-002 / BR-CCH-004: Admin/OM/BPM any, DL/STL/TL their own, only while Pending (409 after).
		await scope.EnsureCanEditAsync(Policy, CoachingReader.Ref(id), CoachingSignedRecord.Of(session), ct);

		// BR-CCH-004 (SEC M4): every edit moves the log's version, even one that only changes ticks or attachments, so
		// an employee who opened the log before it cannot sign it. Marks the tracked log row only. UpdatedAt is a
		// concurrency token (SEC L1): an edit, acknowledgement or delete committed since this read makes the save 409.
		Repository.Update(session!);

		// After the scope and signed checks, so a 404 or 409 wins over a 400.
		// Ruling R8: ticks already on the log may stay although retired since; new ones must be offered. The
		// department is the one saved at create (BR-CCH-006), never re-resolved.
		var checklist = await CoachingChecklist.LoadAsync(unitOfWork, executor, ct);
		var kept = session!.ItemRecords.Select(r => (r.CoachingCategoryId, r.CoachingItemId)).ToHashSet();
		var ticks = checklist.Resolve(request.Ticks, session.DepartmentId, kept);

		var concerns = CleanRichText(nameof(UpdateCoachingRequest.PerfConcerns), request.PerfConcerns, CoachingMessages.PerfConcerns);
		var notes = CleanRichText(nameof(UpdateCoachingRequest.SupervisorNotes), request.SupervisorNotes, CoachingMessages.SupervisorNotes);

		// BR-CCH-003: the removed ids must be live attachments of THIS log; the cap counts what is live after the edit.
		var live = session.Attachments.Where(a => !a.IsDeleted).ToList();
		var removed = (request.RemovedAttachmentIds ?? []).Distinct().ToList();
		if (removed.Any(rid => live.All(a => a.CoachingAttachmentId != rid)))
			throw Refused(nameof(UpdateCoachingRequest.RemovedAttachmentIds), CoachingMessages.AttachmentNotFound);
		// SEC M1: the lifetime cap counts every row of this log, removed ones included.
		EnsureAttachmentCap(live.Count - removed.Count + files.Count, session.Attachments.Count + files.Count);

		session.PerfConcerns = concerns;
		session.SupervisorNotes = notes;

		// The tick rows are derived data with no IsDeleted: a kept tick keeps its row (and CreatedAt), an unticked
		// one is removed, a new one is added.
		var wanted = ticks.Select(t => (t.CategoryId, t.ItemId)).ToHashSet();
		foreach (var row in session.ItemRecords.ToList())
		{
			if (wanted.Contains((row.CoachingCategoryId, row.CoachingItemId)))
				row.Specifics = ticks.First(t => t.CategoryId == row.CoachingCategoryId && t.ItemId == row.CoachingItemId).Specifics;
			else
				unitOfWork.Repository<CoachingItemRecord>().Remove(row);
		}
		AddTicks(session, ticks.Where(t => !kept.Contains((t.CategoryId, t.ItemId))));

		// Ruling R11: a removed supporting PDF is soft-deleted; its file is kept (ADR 0002).
		foreach (var attachment in live.Where(a => removed.Contains(a.CoachingAttachmentId)))
			attachment.IsDeleted = true;

		await SaveWithFilesAsync(session, files, isNew: false, ct);

		return ApiResponses.Ok(await DetailAsync(id, ct), "Coaching log updated successfully.");
	}

	public async Task<ApiResponse> DeleteAsync(int id, CancellationToken ct = default)
	{
		var session = await LoadTrackedAsync(id, ct, s => s.Signatures);

		// BR-CCH-007 / BR-SIG-002: Admin/OM/BPM any, even Completed; DL/STL/TL their own, Pending only (409).
		await scope.EnsureCanDeleteAsync(Policy, CoachingReader.Ref(id), CoachingSignedRecord.Of(session), ct);

		// BR-SIG-007 / ADR 0002: kept as history, no longer available; its attachments are kept as they are.
		session!.IsDeleted = true;
		await unitOfWork.SaveChangesAsync(ct);

		return ApiResponses.Ok("Coaching log has been successfully deleted.");
	}

	public async Task<ApiResponse> AcknowledgeAsync(int id, AcknowledgeCoachingRequest request, CancellationToken ct = default)
	{
		var session = await LoadTrackedAsync(id, ct, s => s.Signatures);
		var record = CoachingSignedRecord.Of(session);

		// BR-CCH-004 / BR-ACC-002 / BR-SIG-001: only the coached employee signs as the employee (404 hidden, 409 not the
		// subject); a Completed log is locked and a second employee signature is refused (BR-SIG-006).
		await lifecycle.AddSignatureAsync(Policy, CoachingReader.Ref(id), record,
			CoachingSigning.Employee, CoachingSigning.Roles, request.Signature!, ct);

		// BR-CCH-004 / BR-SIG-001: the employee signs the log they read. After the checks above (a hidden log stays 404,
		// a completed one keeps its own 409); the signature just added is never saved.
		RecordVersion.EnsureUnchanged(session!, request.Version);

		// The old acknowledgement page's two editors (EmployeeAcknowledgement.jsx:700-736), as rich text.
		session!.EmployeeResponse = CleanRichText(nameof(AcknowledgeCoachingRequest.EmployeeResponse), request.EmployeeResponse,
			CoachingMessages.EmployeeResponse);
		session.EmployeeCommitment = CleanRichText(nameof(AcknowledgeCoachingRequest.EmployeeCommitment), request.EmployeeCommitment,
			CoachingMessages.EmployeeCommitment);

		// BR-SIG-005: Completed in the same unit of work as the signature (Status and UpdatedAt are concurrency tokens:
		// a race with another acknowledgement, an edit or a delete is 409).
		lifecycle.Complete(record!, CoachingSigning.Completion);
		await unitOfWork.SaveChangesAsync(ct);

		return ApiResponses.Ok("Coaching log acknowledged.");
	}

	// ---- helpers ------------------------------------------------------------------------------

	private void AddTicks(CoachingSession session, IEnumerable<CoachingTick> ticks)
	{
		var now = clock.Now; // D6: never the column default; CreatedBy is the interceptor's (ADR 0010)
		foreach (var tick in ticks)
			session.ItemRecords.Add(new CoachingItemRecord
			{
				CoachingCategoryId = tick.CategoryId,
				CoachingItemId = tick.ItemId,
				Specifics = tick.Specifics,
				CreatedAt = now
			});
	}

	private static void EnsureAttachmentCap(int liveAfterSave, int uploadedAfterSave)
	{
		// BR-CCH-003 / ruling R3: at most 5 live PDFs per log.
		if (liveAfterSave > CoachingRules.MaxAttachments)
			throw Refused("Files", CoachingMessages.TooManyFiles);

		// Plan 04 SEC M1: at most 20 uploads over the log's life, removed ones included (their files are kept).
		if (uploadedAfterSave > CoachingRules.MaxUploadsPerLog)
			throw Refused("Files", CoachingMessages.TooManyUploads);
	}

	/// <summary>
	/// Stores each upload (BR-CCH-003: PDF only, 10 MB, checked by the store) and adds its row, then saves the log in
	/// one unit of work. If anything fails after a file was written (a refused second file, a lost race, a database
	/// error), every file written by THIS request is purged (IFileStore.PurgeAsync contract), so no orphan stays.
	/// </summary>
	private async Task SaveWithFilesAsync(CoachingSession session, IReadOnlyList<FileUpload> files, bool isNew, CancellationToken ct)
	{
		var written = new List<string>();
		try
		{
			foreach (var file in files)
			{
				var name = FileUpload.DisplayName(file.FileName, UnnamedUpload);
				StoredFile stored;
				try
				{
					await using var content = file.Open();
					stored = await fileStore.SaveAsync(content, FilePurpose.CoachingAttachment, name, ct);
				}
				catch (ValidationException refused)
				{
					// The store's messages never echo the name; keyed to the form's Supporting Documents field.
					throw new ValidationException(new Dictionary<string, string[]>
					{
						["Files"] = refused.Errors.SelectMany(e => e.Value).ToArray()
					});
				}

				written.Add(stored.StoredFileName);
				session.Attachments.Add(new CoachingAttachment
				{
					FileName = name,
					StoredFileName = stored.StoredFileName,
					ContentType = stored.ContentType,
					SizeBytes = stored.Size,
					Checksum = stored.Hash,
					IsDeleted = false
				});
			}

			if (isNew) await Repository.AddAsync(session, ct);
			await unitOfWork.SaveChangesAsync(ct);
		}
		catch
		{
			await PurgeAsync(written);
			throw;
		}
	}

	/// <summary>Compensation only (the save failed): CancellationToken.None, failures logged by type and stored name.</summary>
	private async Task PurgeAsync(IEnumerable<string> storedFileNames)
	{
		foreach (var storedFileName in storedFileNames)
		{
			try
			{
				await fileStore.PurgeAsync(storedFileName, FilePurpose.CoachingAttachment, CancellationToken.None);
			}
			catch (Exception ex)
			{
				// SEC L6: the type and the generated stored name only (a GUID, no personal data).
				logger.LogError(
					"A coaching attachment ({StoredFileName}) could not be purged after a failed save ({ExceptionType}); the file is an orphan.",
					storedFileName, ex.GetType().Name);
			}
		}
	}

	/// <summary>
	/// The Scorecard's rich-text order (BR-SCR-007, rulings R7-R9 of Plan 02): PreCheck the raw value, sanitise (an
	/// <see cref="ArgumentException"/> is the guard refusing it: TooLarge), then the limits. Every coaching rich field
	/// is required.
	/// </summary>
	private string CleanRichText(string field, string? raw, RichTextMessages messages)
	{
		var limits = CoachingRules.RichTextLimits;
		if (RichText.PreCheck(raw, limits, messages) is { } refused) throw Refused(field, refused);

		RichTextContent content;
		try
		{
			content = sanitizer.Sanitize(raw);
		}
		catch (ArgumentException)
		{
			throw Refused(field, messages.TooLarge);
		}

		if (RichText.Check(content, limits, messages) is { } message) throw Refused(field, message);

		return content.Html;
	}

	private static ValidationException Refused(string field, string message) =>
		new(new Dictionary<string, string[]> { [field] = [message] });

	/// <summary>Tracked with the given children; null when missing or deleted (ADR 0002), passed straight to the scope.</summary>
	private Task<CoachingSession?> LoadTrackedAsync(int id, CancellationToken ct,
		params System.Linq.Expressions.Expression<Func<CoachingSession, object>>[] includes) =>
		Repository.GetTrackedAsync(s => s.CoachingId == id && !s.IsDeleted, ct, includes);

	private async Task<CoachingDetailDto> DetailAsync(int id, CancellationToken ct) =>
		await _reader.DetailAsync((await _reader.HeaderAsync(id, ct))!, ct);
}
