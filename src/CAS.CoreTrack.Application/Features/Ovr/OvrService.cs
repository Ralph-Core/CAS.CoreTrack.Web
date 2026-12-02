using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Models;
using CAS.CoreTrack.Application.Common.Records;
using CAS.CoreTrack.Application.Common.Text;
using CAS.CoreTrack.Application.Features.Scorecards;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Ovr;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Views.Hris;

namespace CAS.CoreTrack.Application.Features.Ovr;

/// <summary>
/// ovr.ViolationReports (Plan 07), in the shape of PipService. Access is <see cref="IRecordScope"/> under
/// <see cref="ScopePolicies.EmployeeRecord"/> on every call (ADR 0006); signatures go through
/// <see cref="IRecordLifecycle"/>; the cascade is the pure <see cref="OvrCascade"/>; the rich text is
/// <see cref="OvrContent"/>. No email and no attachments.
/// <para>Concurrency: ovr.ViolationReports has no rowversion; its UpdatedAt is mapped as a concurrency token (EF only,
/// as PIP's Plan 05 R2). Every edit, signature and delete writes the report row, so a save that read the report before
/// another of them committed loses with 409.</para>
/// </summary>
public sealed class OvrService(
	IUnitOfWork unitOfWork,
	IQueryExecutor executor,
	IDataTableBuilder dataTable,
	IRecordScope scope,
	IRecordLifecycle lifecycle,
	IEmployeeDirectory directory,
	IDateTimeProvider clock,
	IRichTextSanitizer sanitizer,
	ICurrentUser currentUser) : IOvrService
{
	private static readonly ScopePolicy Policy = OvrReader.Policy;

	/// <summary>Server-owned, named against <see cref="OvrListItemDto"/>; searchable = string columns only.</summary>
	private static readonly DataTableOptions TableOptions = new()
	{
		DefaultSortColumn = "ReportDate",
		SortableColumns = ["Id", "ReportDate", "EmployeeName", "EmployeePosition", "DepartmentName", "Status", "EvaluatorName"],
		SearchableColumns = ["EmployeeName", "EmployeePosition", "DepartmentName", "Status", "EvaluatorName"]
	};

	private readonly OvrReader _reader = new(unitOfWork, executor, directory);
	private readonly OvrContent _content = new(sanitizer);
	private readonly OvrAccess _access = new(scope, currentUser, directory);

	private IGenericRepository<OvrViolationReport> Repository => unitOfWork.Repository<OvrViolationReport>();

	// ---- reads ----------------------------------------------------------------------------------

	public async Task<ApiResponse<DataTableResponse<OvrListItemDto>>> GetTableAsync(OvrTableRequest request, CancellationToken ct = default)
	{
		var scoped = await DashboardRowsAsync(request.DepartmentId, request.BusinessUnitId, ct);
		return ApiResponses.Ok(await dataTable.BuildProjectedAsync(_reader.ListItems(scoped), request, TableOptions, ct));
	}

	public async Task<ApiResponse<OvrDashboardSummaryDto>> GetDashboardSummaryAsync(OvrDashboardSummaryRequest request,
		CancellationToken ct = default)
	{
		var scoped = await DashboardRowsAsync(request.DepartmentId, request.BusinessUnitId, ct);

		return ApiResponses.Ok(new OvrDashboardSummaryDto
		{
			Records = await executor.CountAsync(scoped, ct),
			Pending = await executor.CountAsync(scoped.Where(r => r.Status == RecordStatus.Pending), ct),
			Completed = await executor.CountAsync(scoped.Where(r => r.Status == RecordStatus.Completed), ct)
		});
	}

	/// <summary>
	/// The dashboard's rows: available reports, the filters on the employee's CURRENT HRIS department and team (as
	/// PIP), then scope. Shared by the table and the tiles so they always agree.
	/// </summary>
	private async Task<IQueryable<OvrViolationReport>> DashboardRowsAsync(int? departmentId, int? teamId, CancellationToken ct)
	{
		var reports = _reader.Available();

		var employees = _reader.Employees();
		if (departmentId is { } department)
			reports = reports.Where(r => employees.Any(e => e.EmployeeId == r.EmployeeId && e.DepartmentId == department));
		if (teamId is { } team)
			reports = reports.Where(r => employees.Any(e => e.EmployeeId == r.EmployeeId && e.TeamId == team));

		// ADR 0006: scope before paging, so the counts never include hidden rows.
		return await scope.ApplyAsync(reports, Policy, r => r.EmployeeId, ct);
	}

	public async Task<ApiResponse<List<OvrListItemDto>>> GetMineAsync(CancellationToken ct = default)
	{
		// BR-ACC-002 / My records: about me, every status. A login with no employee has none.
		if (await directory.CurrentEmployeeIdAsync(ct) is not { } me)
			return ApiResponses.Ok(new List<OvrListItemDto>());

		var scoped = await scope.ApplyAsync(_reader.Available().Where(r => r.EmployeeId == me), Policy, r => r.EmployeeId, ct);
		return ApiResponses.Ok(await executor.ToListAsync(
			_reader.ListItems(scoped.OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.ReportId)), ct));
	}

	public async Task<ApiResponse<OvrDetailDto>> GetByIdAsync(int id, CancellationToken ct = default)
	{
		var header = await _reader.HeaderAsync(id, ct);
		await scope.EnsureCanViewAsync(Policy, OvrReader.Ref(id), header, ct); // BR-ACC-005: 404 out of scope

		return ApiResponses.Ok(await DetailAsync(header, ct));
	}

	public async Task<ApiResponse<OvrCascadeDto>> GetCascadeAsync(OvrCascadeRequest request, CancellationToken ct = default)
	{
		// BR-OVR-001: the setup is not a record (no scope); only active rows are offered (OvrCascade).
		var setup = await _reader.SetupAsync(ct);
		return ApiResponses.Ok(OvrCascade.Options(setup, request.ViolationTypeIds ?? [], request.OffenseLevelIds ?? []));
	}

	public async Task<ApiResponse<OvrEmployeePlacementDto>> GetEmployeePlacementAsync(int employeeId, CancellationToken ct = default)
	{
		// BR-ACC-004 / BR-ACC-005: only an employee the caller may write about; anyone else is the same 404.
		await scope.EnsureCanCreateAboutAsync(Policy, employeeId, ct);

		// BR-OVR-002: the position (read-only) and the department come from HRIS.
		var person = await directory.GetAsync(employeeId, ct);
		return ApiResponses.Ok(new OvrEmployeePlacementDto
		{
			EmployeeId = employeeId,
			PositionTitle = person?.Position,
			DepartmentId = person?.DepartmentId,
			DepartmentName = person?.DepartmentName
		});
	}

	public async Task<ApiResponse<List<DropDownDto>>> GetEmployeesAsync(int? departmentId, int? businessUnitId, CancellationToken ct = default)
	{
		// BR-OVR-002: the Department dropdown only narrows the list, so it is optional (the old getAllEmployees).
		var employees = await scope.ApplyAsync(
			_reader.Employees().Where(e => e.IsActive && (e.DepartmentId == OperationsEmployees.ExtraDepartmentId
				|| e.CoreServiceId == OperationsEmployees.CoreServiceId)),
			Policy, e => e.EmployeeId, ct);
		if (departmentId is { } department)
			employees = employees.Where(e => e.DepartmentId == department);
		if (businessUnitId is { } team)
			employees = employees.Where(e => e.TeamId == team);
		// BR-ACC-004: never offer the caller as the subject.
		if (await directory.CurrentEmployeeIdAsync(ct) is { } me)
			employees = employees.Where(e => e.EmployeeId != me);

		return ApiResponses.Ok(await DropDownAsync(employees, ct));
	}

	public async Task<ApiResponse<List<DropDownDto>>> GetTeamLeadsAsync(CancellationToken ct = default) =>
		// BR-OVR-002: team leads are not record subjects, so no record scope (as PIP's manager picker).
		ApiResponses.Ok(await DropDownAsync(_reader.TeamLeadCandidates(), ct));

	// ---- writes ---------------------------------------------------------------------------------

	public async Task<ApiResponse<OvrDetailDto>> CreateAsync(CreateOvrRequest request, CancellationToken ct = default)
	{
		// BR-ACC-004 / BR-ACC-005: before any lookup of the employee, so a hidden id reveals nothing.
		await scope.EnsureCanCreateAboutAsync(Policy, request.EmployeeId, ct);

		// BR-OVR-002: one or two team leads from the picker's set, never the employee.
		var (lead1, lead2) = await TeamLeadsAsync(request.EmployeeId, request.TeamLeadIds, current: new HashSet<int>(), ct);

		// BR-OVR-001: every tick offered by the cascade; BR-OVR-002: "Others" text.
		var setup = await _reader.SetupAsync(ct);
		var ticks = OvrCascade.Resolve(setup, Input(request.Violations, request.OffenseLevelIds, request.OffenseItems,
			request.SanctionTypeIds), OvrKeptTicks.None);

		// BR-OVR-003: the four write-ups, sanitised and required.
		var writeUps = _content.WriteUps(request.DiscussionSummary, request.ViolationSummary,
			request.SupervisorCommentsCommitments, request.AdditionalNotes);

		// BR-OVR-002 / BR-OVR-005: name, position and department copied from HRIS (IEmployeeDirectory) at create.
		var employee = await directory.GetAsync(request.EmployeeId, ct);
		var report = new OvrViolationReport
		{
			EmployeeId = request.EmployeeId,
			EmployeeFullName = FullName(employee),
			PositionTitle = employee?.Position,
			DepartmentId = employee?.DepartmentId,
			DepartmentName = employee?.DepartmentName,
			Status = RecordStatus.Pending, // BR-OVR-004
			IsDeleted = false
		};
		Apply(report, lead1, lead2, writeUps);
		AddTicks(report, ticks);

		// BR-OVR-003: the supervisor signature is optional at create. The lifecycle checks who may sign (never the
		// subject), resolves the signer from the session and stamps SignedAt; BR-OVR-004: one Supervisor alone is Pending.
		if (!string.IsNullOrWhiteSpace(request.SupervisorSignature))
		{
			var record = OvrSignedRecord.Of(report)!;
			await lifecycle.AddSignatureAsync(Policy, OvrReader.Ref(0), record, OvrSigning.Supervisor, OvrSigning.Roles,
				request.SupervisorSignature, ct);
			lifecycle.Complete(record, OvrSigning.Completion); // BR-OVR-004: stays Pending without the Employee
		}

		await Repository.AddAsync(report, ct);
		await unitOfWork.SaveChangesAsync(ct);

		return ApiResponses.Ok(await DetailAsync(report.ReportId, ct), "Violation report submitted successfully!");
	}

	public async Task<ApiResponse<OvrDetailDto>> UpdateAsync(int id, UpdateOvrRequest request, CancellationToken ct = default)
	{
		var report = await LoadTrackedAsync(id, ct, r => r.Signatures, r => r.ViolationRecords, r => r.OffenseRecords,
			r => r.SanctionRecords);

		// BR-SIG-002: Admin/OM/BPM any, DL/STL/TL their own, only until the employee signs (409 after).
		await scope.EnsureCanEditAsync(Policy, OvrReader.Ref(id), OvrSignedRecord.Of(report), ct);

		// Every edit moves the report's UpdatedAt (a concurrency token), even one that only changes child rows, so an
		// acknowledgement, a supervisor signature or a delete committed since this read makes the save 409.
		Repository.Update(report!);

		// After the scope and signed checks, so a 404 or 409 wins over a 400.
		var (lead1, lead2) = await TeamLeadsAsync(report!.EmployeeId, request.TeamLeadIds,
			current: new[] { report.TeamLead1Id, report.TeamLead2Id }.OfType<int>().ToHashSet(), ct);

		// BR-OVR-001: a tick already on the report may stay even if retired or re-mapped since; a new one must be offered.
		var setup = await _reader.SetupAsync(ct);
		var kept = new OvrKeptTicks(
			report.ViolationRecords.Select(r => r.ViolationTypeId).ToHashSet(),
			report.OffenseRecords.Select(r => r.OffenseLevelId).OfType<int>().ToHashSet(),
			report.OffenseRecords.Select(r => r.OffenseItemId).ToHashSet(),
			report.SanctionRecords.Select(r => r.SanctionTypeId).ToHashSet());
		var ticks = OvrCascade.Resolve(setup, Input(request.Violations, request.OffenseLevelIds, request.OffenseItems,
			request.SanctionTypeIds), kept);

		var writeUps = _content.WriteUps(request.DiscussionSummary, request.ViolationSummary,
			request.SupervisorCommentsCommitments, request.AdditionalNotes);

		// BR-OVR-005: names are copied on every save until the employee signs (then frozen, BR-SIG-008); the employee
		// and the department stay as saved at create (they drive the scope).
		var employee = await directory.GetAsync(report.EmployeeId, ct);
		report.EmployeeFullName = FullName(employee) ?? report.EmployeeFullName;
		report.PositionTitle = employee?.Position ?? report.PositionTitle;
		Apply(report, lead1, lead2, writeUps);

		// The child rows have no IsDeleted: the ticks of an unsigned report are replaced.
		foreach (var row in report.ViolationRecords.ToList()) unitOfWork.Repository<OvrViolationRecord>().Remove(row);
		foreach (var row in report.OffenseRecords.ToList()) unitOfWork.Repository<OvrOffenseRecord>().Remove(row);
		foreach (var row in report.SanctionRecords.ToList()) unitOfWork.Repository<OvrSanctionRecord>().Remove(row);
		AddTicks(report, ticks);

		await unitOfWork.SaveChangesAsync(ct);

		return ApiResponses.Ok(await DetailAsync(id, ct), "Violation report updated successfully.");
	}

	public async Task<ApiResponse> DeleteAsync(int id, CancellationToken ct = default)
	{
		var report = await LoadTrackedAsync(id, ct, r => r.Signatures);

		// BR-OVR-007: Admin/OM/BPM any, even signed; DL/STL/TL their own and only while the employee has not signed.
		await scope.EnsureCanDeleteAsync(Policy, OvrReader.Ref(id), OvrSignedRecord.Of(report), ct);

		// BR-SIG-007 / ADR 0002: kept as history, no longer available; its child rows are kept and unreachable with it.
		report!.IsDeleted = true;
		await unitOfWork.SaveChangesAsync(ct);

		return ApiResponses.Ok("Violation report has been successfully deleted.");
	}

	public async Task<ApiResponse> AcknowledgeAsync(int id, AcknowledgeOvrRequest request, CancellationToken ct = default)
	{
		var report = await LoadTrackedAsync(id, ct, r => r.Signatures);
		var record = OvrSignedRecord.Of(report);

		// BR-OVR-004 / BR-ACC-002: only the subject signs as the employee (404 hidden, 409 not the subject); a Completed
		// report is locked and a second Employee signature is refused (409, BR-SIG-006).
		await lifecycle.AddSignatureAsync(Policy, OvrReader.Ref(id), record, OvrSigning.Employee, OvrSigning.Roles,
			request.Signature!, ct);

		// BR-SIG-008: the employee signs the content they read (after the checks above; the signature just added is never
		// saved). From here the report is frozen for edit (BR-SIG-002).
		RecordVersion.EnsureUnchanged(report!, request.Version);

		// BR-OVR-004: the employee's comments are required with the signature.
		report!.EmployeeCommentsCommitments = _content.EmployeeComments(request.EmployeeCommentsCommitments);

		// BR-OVR-004 / BR-SIG-005: Completed only with the Supervisor signature too; stored in the same unit of work.
		Repository.Update(report);
		lifecycle.Complete(record!, OvrSigning.Completion);
		await unitOfWork.SaveChangesAsync(ct);

		return ApiResponses.Ok("Violation report acknowledged.");
	}

	public async Task<ApiResponse> SupervisorSignAsync(int id, SupervisorSignOvrRequest request, CancellationToken ct = default)
	{
		var report = await LoadTrackedAsync(id, ct, r => r.Signatures);
		var record = OvrSignedRecord.Of(report);

		// Rulings R10 / R12 (BR-OVR-004): not an edit, but the same people may do it: Admin/OM/BPM any report in scope,
		// DL/STL/TL the report's creator, never the subject (BR-ACC-004), WITHOUT the employee-signed lock.
		await scope.EnsureCanEditAsync(Policy, OvrReader.Ref(id), OvrSigning.SupervisorSignRecord(record), ct);

		// BR-OVR-004: only while Pending (a Completed report is 409); a second Supervisor signature is 409 (BR-SIG-006).
		await lifecycle.AddSignatureAsync(Policy, OvrReader.Ref(id), record, OvrSigning.Supervisor, OvrSigning.Roles,
			request.Signature!, ct);

		// BR-OVR-004 / BR-SIG-005: the status is recomputed in the same unit of work; the report row moves its token.
		Repository.Update(report!);
		lifecycle.Complete(record!, OvrSigning.Completion);
		await unitOfWork.SaveChangesAsync(ct);

		return ApiResponses.Ok("Violation report signed.");
	}

	// ---- helpers ------------------------------------------------------------------------------

	/// <summary>
	/// BR-OVR-002: the shape (1..2, distinct) is the validator's. Here: never the subject, and a NEW value (any value on
	/// create; on edit one not already on the report) must be in the picker's set (the SEC L1 pattern of PIP's
	/// managers), 400 keyed to <c>TeamLeadIds</c>. An unchanged value is kept even when it has left the set.
	/// </summary>
	private async Task<(int? Lead1, int? Lead2)> TeamLeadsAsync(int subjectEmployeeId, IReadOnlyList<int>? requested,
		IReadOnlySet<int> current, CancellationToken ct)
	{
		var ids = requested ?? [];
		if (ids.Count is < OvrRules.MinTeamLeads or > OvrRules.MaxTeamLeads || ids.Distinct().Count() != ids.Count)
			throw Refused("TeamLeadIds", ids.Count > OvrRules.MaxTeamLeads ? OvrMessages.TooManyTeamLeads : OvrMessages.TeamLeadRequired);

		if (ids.Contains(subjectEmployeeId)) throw Refused("TeamLeadIds", OvrMessages.TeamLeadIsSubject);

		var added = ids.Where(id => !current.Contains(id)).ToList();
		if (added.Count > 0)
		{
			var offered = await executor.CountAsync(
				_reader.TeamLeadCandidates().Where(e => added.Contains(e.EmployeeId)).Select(e => e.EmployeeId).Distinct(), ct);
			if (offered != added.Count) throw Refused("TeamLeadIds", OvrMessages.TeamLeadNotOffered);
		}

		return (ids[0], ids.Count > 1 ? ids[1] : null);
	}

	private static OvrTickInput Input(IReadOnlyList<OvrViolationTickRequest>? violations, IReadOnlyList<int>? levels,
		IReadOnlyList<OvrOffenseTickRequest>? items, IReadOnlyList<int>? sanctions) =>
		new(violations?.Select(v => v ?? new OvrViolationTickRequest()).ToList() ?? [],
			levels ?? [],
			items?.Select(i => i ?? new OvrOffenseTickRequest()).ToList() ?? [],
			sanctions ?? []);

	/// <summary>The fields create and edit share.</summary>
	private static void Apply(OvrViolationReport report, int? lead1, int? lead2, OvrWriteUps writeUps)
	{
		report.TeamLead1Id = lead1;
		report.TeamLead2Id = lead2;
		report.DiscussionSummary = writeUps.DiscussionSummary;
		report.ViolationSummary = writeUps.ViolationSummary;
		report.SupervisorCommentsCommitments = writeUps.SupervisorCommentsCommitments;
		report.AdditionalNotes = writeUps.AdditionalNotes;
	}

	/// <summary>
	/// BR-OVR-001: one row per tick. BR-OVR-005: the names (and the item's level) are copied from the setup now, so a
	/// later rename does not change the report. CreatedAt from IDateTimeProvider (ADR 0009, never the GETDATE() default);
	/// CreatedBy is the interceptor's (ADR 0010).
	/// </summary>
	private void AddTicks(OvrViolationReport report, OvrTicks ticks)
	{
		var now = clock.Now;
		foreach (var v in ticks.Violations)
			report.ViolationRecords.Add(new OvrViolationRecord
			{
				ViolationTypeId = v.Violation.Id,
				ViolationName = v.Violation.Name,
				Specifics = v.Specifics,
				CreatedAt = now
			});
		foreach (var i in ticks.Items)
			report.OffenseRecords.Add(new OvrOffenseRecord
			{
				OffenseItemId = i.Item.Id,
				OffenseName = i.Item.Name,
				OffenseLevelId = i.Level.Id,
				OffenseLevelName = i.Level.Name,
				Specifics = i.Specifics,
				CreatedAt = now
			});
		foreach (var s in ticks.Sanctions)
			report.SanctionRecords.Add(new OvrSanctionRecord { SanctionTypeId = s.Id, SanctionName = s.Name, CreatedAt = now });
	}

	private static string? FullName(EmployeeInfo? person) =>
		person is null ? null : $"{person.FirstName} {person.LastName}".Trim();

	private static ValidationException Refused(string field, string message) =>
		new(new Dictionary<string, string[]> { [field] = [message] });

	private async Task<List<DropDownDto>> DropDownAsync(IQueryable<VwOperationEmployee> employees, CancellationToken ct)
	{
		var rows = await executor.ToListAsync(
			employees.Select(e => new { e.EmployeeId, Name = e.FirstName + " " + e.LastName }).Distinct(), ct);

		return rows.Select(r => new DropDownDto(r.EmployeeId, r.Name))
			.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase).ThenBy(r => r.Id).ToList();
	}

	/// <summary>Tracked with the given children; null when missing or deleted (ADR 0002), passed straight to the scope.</summary>
	private Task<OvrViolationReport?> LoadTrackedAsync(int id, CancellationToken ct,
		params System.Linq.Expressions.Expression<Func<OvrViolationReport, object>>[] includes) =>
		Repository.GetTrackedAsync(r => r.ReportId == id && !r.IsDeleted, ct, includes);

	private async Task<OvrDetailDto> DetailAsync(int id, CancellationToken ct) => await DetailAsync((await _reader.HeaderAsync(id, ct))!, ct);

	private async Task<OvrDetailDto> DetailAsync(OvrHeader header, CancellationToken ct) =>
		await _access.WithFlagsAsync(await _reader.DetailAsync(header, ct), header, ct);
}
