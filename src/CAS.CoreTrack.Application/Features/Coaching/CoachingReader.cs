using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Records;
using CAS.CoreTrack.Application.Features.Scorecards;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Cch;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Views.Hris;

namespace CAS.CoreTrack.Application.Features.Coaching;

/// <summary>The log header with its scope fields (<see cref="IScopedRecord"/>).</summary>
internal sealed record CoachingHeader : IScopedRecord
{
	public int CoachingId { get; init; }
	public int SubjectEmployeeId { get; init; }
	public int? CreatedBy { get; init; }
	public DateTime CreatedAt { get; init; }

	/// <summary>UpdatedAt ?? CreatedAt (RecordVersion).</summary>
	public DateTime Version { get; init; }
	public int? DepartmentId { get; init; }
	public string? DepartmentName { get; init; }
	public string? PerfConcerns { get; init; }
	public string? SupervisorNotes { get; init; }
	public string? StartDoing { get; init; }
	public string? StopDoing { get; init; }
	public string? ContinueDoing { get; init; }
	public string? EmployeeResponse { get; init; }
	public string? EmployeeCommitment { get; init; }
	public string? AttachmentFileName { get; init; }
	public string Status { get; init; } = string.Empty;
	public bool IsSignedByEmployee { get; init; }
}

/// <summary>A live supporting PDF joined to its log's scope fields, for the scope-first download (BR-CCH-003, R3).</summary>
internal sealed record CoachingAttachmentRecord : IScopedRecord
{
	public int SubjectEmployeeId { get; init; }
	public int? CreatedBy { get; init; }
	public int? DepartmentId { get; init; }
	public bool IsSignedByEmployee { get; init; }
	public string StoredFileName { get; init; } = string.Empty;
	public string FileName { get; init; } = string.Empty;
}

/// <summary>
/// Reads for the coaching services: available rows only (cch.Sessions has no query filter, so every read filters
/// IsDeleted here, ADR 0002), names from HRIS through the Scorecard's reader (one placement lookup for every module,
/// FR I4). No scope check here: callers pass what they read to <see cref="IRecordScope"/> first.
/// </summary>
internal sealed class CoachingReader(IUnitOfWork unitOfWork, IQueryExecutor executor)
{
	/// <summary>Coaching is an EmployeeRecord module: HR reaches nothing (decision #2 = D2).</summary>
	public static readonly ScopePolicy Policy = ScopePolicies.EmployeeRecord;

	public static RecordRef Ref(int id) => new(nameof(CoachingSession), id);

	private readonly ScorecardReader _people = new(unitOfWork, executor);

	/// <summary>ADR 0002: a deleted log is the same 404 as a missing one.</summary>
	public IQueryable<CoachingSession> Available() => unitOfWork.Repository<CoachingSession>().Query().Where(s => !s.IsDeleted);

	public IQueryable<VwOperationEmployee> Employees() => _people.Employees();

	/// <summary>BR-CCH-006 / FR I4: the ONE ordered lookup of an employee's department (shared with Scorecard and PEV).</summary>
	public Task<ScorecardPlacement?> PlacementAsync(int employeeId, CancellationToken ct) => _people.PlacementAsync(employeeId, ct);

	/// <summary>The header with its scope fields, or null when missing or deleted (pass it straight to the scope).</summary>
	public Task<CoachingHeader?> HeaderAsync(int id, CancellationToken ct) =>
		executor.FirstOrDefaultAsync(
			Available().Where(s => s.CoachingId == id).Select(s => new CoachingHeader
			{
				CoachingId = s.CoachingId,
				SubjectEmployeeId = s.EmployeeId,
				CreatedBy = s.CreatedBy,
				CreatedAt = s.CreatedAt,
				Version = s.UpdatedAt ?? s.CreatedAt,
				DepartmentId = s.DepartmentId,
				DepartmentName = s.DepartmentName,
				PerfConcerns = s.PerfConcerns,
				SupervisorNotes = s.SupervisorNotes,
				StartDoing = s.StartDoing,
				StopDoing = s.StopDoing,
				ContinueDoing = s.ContinueDoing,
				EmployeeResponse = s.EmployeeResponse,
				EmployeeCommitment = s.EmployeeCommitment,
				AttachmentFileName = s.AttachmentFileName,
				Status = s.Status,
				// Same rule as CoachingSigning.IsSignedByEmployee, in SQL (ToLower: migrated roles vary in case).
				IsSignedByEmployee = s.Status == RecordStatus.Completed
					|| s.Signatures.Any(g => g.Role.ToLower() == CoachingSigning.Employee)
			}), ct);

	/// <summary>
	/// A LIVE attachment of a LIVE log, joined to the log's scope fields; null when the file is on another log, removed,
	/// or the log is missing or deleted, so every one of those is the same 404 (BR-ACC-005).
	/// </summary>
	public Task<CoachingAttachmentRecord?> AttachmentAsync(int id, int attachmentId, CancellationToken ct) =>
		executor.FirstOrDefaultAsync(
			unitOfWork.Repository<CoachingAttachment>().Query()
				.Where(a => a.CoachingAttachmentId == attachmentId && a.CoachingId == id && !a.IsDeleted && !a.Session.IsDeleted)
				.Select(a => new CoachingAttachmentRecord
				{
					SubjectEmployeeId = a.Session.EmployeeId,
					CreatedBy = a.Session.CreatedBy,
					DepartmentId = a.Session.DepartmentId,
					IsSignedByEmployee = a.Session.Status == RecordStatus.Completed
						|| a.Session.Signatures.Any(g => g.Role.ToLower() == CoachingSigning.Employee),
					StoredFileName = a.StoredFileName,
					FileName = a.FileName
				}), ct);

	/// <summary>
	/// The table / My records row, names by correlated subquery (the view may repeat an employee). Categories are
	/// filled after paging by <see cref="WithCategoriesAsync"/>: a collection inside the projection needs SQL APPLY.
	/// </summary>
	public IQueryable<CoachingListItemDto> ListItems(IQueryable<CoachingSession> sessions)
	{
		var employees = Employees();
		return sessions.Select(s => new CoachingListItemDto
		{
			Id = s.CoachingId,
			EmployeeId = s.EmployeeId,
			EmployeeName = employees.Where(e => e.EmployeeId == s.EmployeeId)
				.OrderByDescending(e => e.IsActive).Select(e => e.FirstName + " " + e.LastName).FirstOrDefault(),
			EmployeePosition = employees.Where(e => e.EmployeeId == s.EmployeeId)
				.OrderByDescending(e => e.IsActive).Select(e => e.Position).FirstOrDefault(),
			SupervisorId = s.CreatedBy,
			SupervisorName = employees.Where(e => e.EmployeeId == s.CreatedBy)
				.OrderByDescending(e => e.IsActive).Select(e => e.FirstName + " " + e.LastName).FirstOrDefault(),
			DepartmentName = s.DepartmentName,
			CoachingDate = s.CreatedAt,
			Status = s.Status
		});
	}

	/// <summary>
	/// The old dashboard's "Coaching Actions" for one page of rows: the categories each log has a tick in, in display
	/// order. Design note 2: a join, not code. One query for the page.
	/// </summary>
	public async Task<List<CoachingListItemDto>> WithCategoriesAsync(IReadOnlyList<CoachingListItemDto> rows, CancellationToken ct)
	{
		if (rows.Count == 0) return [];

		var ids = rows.Select(r => r.Id).ToList();
		var ticked = await executor.ToListAsync(
			unitOfWork.Repository<CoachingItemRecord>().Query()
				.Where(r => ids.Contains(r.CoachingId))
				.Select(r => new { r.CoachingId, r.Category.CategoryName, r.Category.DisplayOrder, r.CoachingCategoryId })
				.Distinct(), ct);
		var byLog = ticked.ToLookup(t => t.CoachingId);

		return rows.Select(r => r with
		{
			Categories = byLog[r.Id]
				.OrderBy(t => t.DisplayOrder ?? int.MaxValue).ThenBy(t => t.CoachingCategoryId)
				.Select(t => t.CategoryName).ToList()
		}).ToList();
	}

	/// <summary>The full detail of a header the caller has already scope-checked.</summary>
	public async Task<CoachingDetailDto> DetailAsync(CoachingHeader header, CancellationToken ct)
	{
		var signatures = await executor.ToListAsync(
			unitOfWork.Repository<CoachingSignature>().Query()
				.Where(g => g.CoachingId == header.CoachingId)
				.OrderBy(g => g.SignedAt).ThenBy(g => g.CoachingSignatureId), ct);

		var ticks = await executor.ToListAsync(
			unitOfWork.Repository<CoachingItemRecord>().Query()
				.Where(r => r.CoachingId == header.CoachingId)
				.Select(r => new CoachingTick(r.CoachingCategoryId, r.CoachingItemId, r.Specifics)), ct);

		var attachments = await executor.ToListAsync(
			unitOfWork.Repository<CoachingAttachment>().Query()
				.Where(a => a.CoachingId == header.CoachingId && !a.IsDeleted)
				.OrderBy(a => a.CreatedAt).ThenBy(a => a.CoachingAttachmentId)
				.Select(a => new CoachingAttachmentDto
				{
					AttachmentId = a.CoachingAttachmentId,
					FileName = a.FileName,
					SizeBytes = a.SizeBytes,
					CreatedAt = a.CreatedAt
				}), ct);

		var checklist = await CoachingChecklist.LoadAsync(unitOfWork, executor, ct);

		int[] ids = [header.SubjectEmployeeId, .. signatures.Select(g => g.SignedByEmployeeId)];
		if (header.CreatedBy is { } writer) ids = [.. ids, writer];
		var people = await _people.PeopleAsync(ids, ct);
		var employee = people.GetValueOrDefault(header.SubjectEmployeeId);
		var businessUnit = (await Shared.Roster.RosterTeamNames.CurrentTeamNamesAsync(unitOfWork, executor, [header.SubjectEmployeeId], ct))
			.GetValueOrDefault(header.SubjectEmployeeId); // ISS-001: the roster team, not the HRIS one
		var position = await executor.FirstOrDefaultAsync(
			Employees().Where(e => e.EmployeeId == header.SubjectEmployeeId)
				.OrderByDescending(e => e.IsActive).Select(e => e.Position), ct);

		return new CoachingDetailDto
		{
			Id = header.CoachingId,
			EmployeeId = header.SubjectEmployeeId,
			EmployeeFirstName = employee?.FirstName,
			EmployeeLastName = employee?.LastName,
			EmployeeName = employee?.FullName,
			EmployeePosition = position,
			BusinessUnit = businessUnit,
			DepartmentId = header.DepartmentId,
			DepartmentName = header.DepartmentName,
			SupervisorId = header.CreatedBy,
			SupervisorName = header.CreatedBy is { } by ? people.GetValueOrDefault(by)?.FullName : null,
			CoachingDate = header.CreatedAt,
			Checklist = checklist.ForLog(header.DepartmentId, ticks),
			PerfConcerns = header.PerfConcerns,
			SupervisorNotes = header.SupervisorNotes,
			StartDoing = NullIfBlank(header.StartDoing),
			StopDoing = NullIfBlank(header.StopDoing),
			ContinueDoing = NullIfBlank(header.ContinueDoing),
			EmployeeResponse = header.EmployeeResponse,
			EmployeeCommitment = header.EmployeeCommitment,
			Attachments = attachments,
			MigratedAttachmentFileName = NullIfBlank(header.AttachmentFileName),
			Status = header.Status,
			IsSignedByEmployee = header.IsSignedByEmployee,
			CreatedAt = header.CreatedAt,
			CreatedBy = header.CreatedBy,
			Version = header.Version,
			Signatures = signatures.Select(g => new CoachingSignatureDto
			{
				Role = g.Role,
				SignedByEmployeeId = g.SignedByEmployeeId,
				SignerName = people.GetValueOrDefault(g.SignedByEmployeeId)?.FullName,
				Signature = g.Signature,
				SignedAt = g.SignedAt
			}).ToList()
		};
	}

	/// <summary>Ruling R6: Start/Stop/Continue (and the migrated file name) show only when they hold something.</summary>
	private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;
}
