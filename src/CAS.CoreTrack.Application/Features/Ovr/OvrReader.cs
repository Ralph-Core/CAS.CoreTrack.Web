using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Records;
using CAS.CoreTrack.Application.Features.Scorecards;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Ovr;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Views.Hris;

namespace CAS.CoreTrack.Application.Features.Ovr;

/// <summary>The report header with its scope fields (<see cref="IScopedRecord"/>).</summary>
internal sealed record OvrHeader : IScopedRecord
{
	public int ReportId { get; init; }
	public int SubjectEmployeeId { get; init; }
	public int? CreatedBy { get; init; }
	public DateTime CreatedAt { get; init; }

	/// <summary>UpdatedAt ?? CreatedAt (RecordVersion).</summary>
	public DateTime Version { get; init; }
	public int? DepartmentId { get; init; }
	public string? DepartmentName { get; init; }
	public string? EmployeeFullName { get; init; }
	public string? PositionTitle { get; init; }
	public int? TeamLead1Id { get; init; }
	public int? TeamLead2Id { get; init; }
	public string? DiscussionSummary { get; init; }
	public string? ViolationSummary { get; init; }
	public string? SupervisorCommentsCommitments { get; init; }
	public string? AdditionalNotes { get; init; }
	public string? EmployeeCommentsCommitments { get; init; }
	public string Status { get; init; } = string.Empty;
	public bool IsSignedByEmployee { get; init; }
	public bool IsSignedBySupervisor { get; init; }
}

/// <summary>
/// Reads for the OVR services: available reports only (ovr.ViolationReports has no query filter, so every read filters
/// IsDeleted here, ADR 0002), the names SAVED on the report (BR-OVR-005), live HRIS names for the people around it
/// through <see cref="IEmployeeDirectory"/>. No scope check here: callers pass what they read to <see cref="IRecordScope"/>.
/// </summary>
internal sealed class OvrReader(IUnitOfWork unitOfWork, IQueryExecutor executor, IEmployeeDirectory directory)
{
	/// <summary>OVR is an EmployeeRecord module (business-rules-reference §0): HR reaches nothing (decision #2 = D2).</summary>
	public static readonly ScopePolicy Policy = ScopePolicies.EmployeeRecord;

	public static RecordRef Ref(int id) => new(nameof(OvrViolationReport), id);

	/// <summary>ADR 0002: a deleted report is the same 404 as a missing one.</summary>
	public IQueryable<OvrViolationReport> Available() =>
		unitOfWork.Repository<OvrViolationReport>().Query().Where(r => !r.IsDeleted);

	public IQueryable<VwOperationEmployee> Employees() => unitOfWork.Repository<VwOperationEmployee>().Query();

	/// <summary>
	/// BR-OVR-002: the Team Lead picker's set, as PIP's L1 / L2 picker (ruling R7 there): active operations employees
	/// whose position names a Team Lead or a Manager. The picker lists it and a NEW team lead must be in it (SEC L1
	/// pattern), so a crafted id cannot name anyone else.
	/// </summary>
	public IQueryable<VwOperationEmployee> TeamLeadCandidates() =>
		Employees()
			.Where(e => e.IsActive && (e.DepartmentId == OperationsEmployees.ExtraDepartmentId
				|| e.CoreServiceId == OperationsEmployees.CoreServiceId))
			.Where(e => e.Position != null && (e.Position.Contains("Team Lead") || e.Position.Contains("Manager")));

	/// <summary>The whole setup, active and retired rows (small lists; see <see cref="OvrSetup"/>).</summary>
	public async Task<OvrSetup> SetupAsync(CancellationToken ct)
	{
		var violations = await executor.ToListAsync(unitOfWork.Repository<OvrViolationType>().Query()
			.Select(v => new OvrSetupViolation(v.ViolationTypeId, v.ViolationTypeCode, v.ViolationName, v.RequiresExplanation,
				v.DisplayOrder, v.IsActive)), ct);
		var levels = await executor.ToListAsync(unitOfWork.Repository<OvrOffenseLevel>().Query()
			.Select(l => new OvrSetupLevel(l.OffenseLevelId, l.OffenseLevelCode, l.OffenseLevelName, l.DisplayOrder, l.IsActive)), ct);
		var items = await executor.ToListAsync(unitOfWork.Repository<OvrOffenseItem>().Query()
			.Select(i => new OvrSetupItem(i.OffenseItemId, i.ViolationTypeId, i.OffenseLevelId, i.OffenseCode, i.OffenseName,
				i.RequiresExplanation, i.DisplayOrder, i.IsActive)), ct);
		var sanctions = await executor.ToListAsync(unitOfWork.Repository<OvrSanctionType>().Query()
			.Select(s => new OvrSetupSanction(s.SanctionTypeId, s.SanctionCode, s.SanctionName, s.DisplayOrder, s.IsActive)), ct);
		var levelMap = await executor.ToListAsync(unitOfWork.Repository<OvrViolationOffenseLevelMap>().Query()
			.Select(m => new OvrLevelPair(m.ViolationTypeId, m.OffenseLevelId)), ct);
		var sanctionMap = await executor.ToListAsync(unitOfWork.Repository<OvrViolationOffenseLevelSanctionMap>().Query()
			.Select(m => new OvrSanctionRule(m.ViolationTypeId, m.OffenseLevelId, m.SanctionTypeId)), ct);

		return new OvrSetup(violations, levels, items, sanctions, levelMap, sanctionMap);
	}

	/// <summary>The header with its scope fields, or null when missing or deleted (pass it straight to the scope).</summary>
	public Task<OvrHeader?> HeaderAsync(int id, CancellationToken ct) =>
		executor.FirstOrDefaultAsync(
			Available().Where(r => r.ReportId == id).Select(r => new OvrHeader
			{
				ReportId = r.ReportId,
				SubjectEmployeeId = r.EmployeeId,
				CreatedBy = r.CreatedBy,
				CreatedAt = r.CreatedAt,
				Version = r.UpdatedAt ?? r.CreatedAt,
				DepartmentId = r.DepartmentId,
				DepartmentName = r.DepartmentName,
				EmployeeFullName = r.EmployeeFullName,
				PositionTitle = r.PositionTitle,
				TeamLead1Id = r.TeamLead1Id,
				TeamLead2Id = r.TeamLead2Id,
				DiscussionSummary = r.DiscussionSummary,
				ViolationSummary = r.ViolationSummary,
				SupervisorCommentsCommitments = r.SupervisorCommentsCommitments,
				AdditionalNotes = r.AdditionalNotes,
				EmployeeCommentsCommitments = r.EmployeeCommentsCommitments,
				Status = r.Status,
				// Same rule as OvrSigning.IsSignedBy, in SQL (the column is case-insensitive in SQL Server).
				IsSignedByEmployee = r.Signatures.Any(g => g.Role == OvrSigning.Employee),
				IsSignedBySupervisor = r.Signatures.Any(g => g.Role == OvrSigning.Supervisor)
			}), ct);

	/// <summary>The table / My records row: the saved names (BR-OVR-005), the writer's live name by correlated subquery.</summary>
	public IQueryable<OvrListItemDto> ListItems(IQueryable<OvrViolationReport> reports)
	{
		var employees = Employees();
		return reports.Select(r => new OvrListItemDto
		{
			Id = r.ReportId,
			EmployeeId = r.EmployeeId,
			EmployeeName = r.EmployeeFullName,
			EmployeePosition = r.PositionTitle,
			DepartmentName = r.DepartmentName,
			ReportDate = r.CreatedAt,
			Status = r.Status,
			EvaluatorId = r.CreatedBy,
			EvaluatorName = employees.Where(e => e.EmployeeId == r.CreatedBy)
				.OrderByDescending(e => e.IsActive).Select(e => e.FirstName + " " + e.LastName).FirstOrDefault(),
			HasEmployeeSignature = r.Signatures.Any(g => g.Role == OvrSigning.Employee),
			HasSupervisorSignature = r.Signatures.Any(g => g.Role == OvrSigning.Supervisor)
		});
	}

	/// <summary>
	/// The full detail of a header the caller has already scope-checked, every caller flag false (the service sets
	/// them). The ticks print the names SAVED on the report (BR-OVR-005), never today's setup.
	/// </summary>
	public async Task<OvrDetailDto> DetailAsync(OvrHeader header, CancellationToken ct)
	{
		var id = header.ReportId;

		var violations = await executor.ToListAsync(
			unitOfWork.Repository<OvrViolationRecord>().Query().Where(r => r.ReportId == id).OrderBy(r => r.ViolationRecordId)
				.Select(r => new OvrViolationRecordDto { ViolationTypeId = r.ViolationTypeId, ViolationName = r.ViolationName, Specifics = r.Specifics }), ct);

		var items = await executor.ToListAsync(
			unitOfWork.Repository<OvrOffenseRecord>().Query().Where(r => r.ReportId == id).OrderBy(r => r.OffenseRecordId)
				.Select(r => new OvrOffenseRecordDto
				{
					OffenseItemId = r.OffenseItemId,
					OffenseName = r.OffenseName,
					OffenseLevelId = r.OffenseLevelId,
					OffenseLevelName = r.OffenseLevelName,
					Specifics = r.Specifics
				}), ct);

		var sanctions = await executor.ToListAsync(
			unitOfWork.Repository<OvrSanctionRecord>().Query().Where(r => r.ReportId == id).OrderBy(r => r.SanctionRecordId)
				.Select(r => new OvrSanctionRecordDto { SanctionTypeId = r.SanctionTypeId, SanctionName = r.SanctionName }), ct);

		var signatures = await executor.ToListAsync(
			unitOfWork.Repository<OvrSignature>().Query().Where(g => g.ReportId == id)
				.OrderBy(g => g.SignedAt).ThenBy(g => g.SignatureId), ct);

		var teamLeads = new List<OvrPersonDto>();
		foreach (var lead in new[] { header.TeamLead1Id, header.TeamLead2Id }.OfType<int>())
			teamLeads.Add(new OvrPersonDto { EmployeeId = lead, Name = await NameAsync(lead, ct) });

		var signatureDtos = new List<OvrSignatureDto>();
		foreach (var g in signatures)
			signatureDtos.Add(new OvrSignatureDto
			{
				Role = g.Role,
				SignedByEmployeeId = g.SignedByEmployeeId,
				SignerName = await NameAsync(g.SignedByEmployeeId, ct),
				Signature = g.Signature,
				SignedAt = g.SignedAt
			});

		return new OvrDetailDto
		{
			Id = id,
			EmployeeId = header.SubjectEmployeeId,
			EmployeeName = header.EmployeeFullName,
			PositionTitle = header.PositionTitle,
			DepartmentId = header.DepartmentId,
			DepartmentName = header.DepartmentName,
			TeamLeads = teamLeads,
			Violations = violations,
			// No table of its own: the levels are the ones under the ticked policy violations (the old portal's detail).
			OffenseLevels = items.Where(i => i.OffenseLevelId is not null).GroupBy(i => i.OffenseLevelId!.Value)
				.Select(g => new OvrOffenseLevelRecordDto { OffenseLevelId = g.Key, OffenseLevelName = g.First().OffenseLevelName })
				.ToList(),
			OffenseItems = items,
			Sanctions = sanctions,
			DiscussionSummary = header.DiscussionSummary,
			ViolationSummary = header.ViolationSummary,
			SupervisorCommentsCommitments = header.SupervisorCommentsCommitments,
			AdditionalNotes = header.AdditionalNotes,
			EmployeeCommentsCommitments = header.EmployeeCommentsCommitments,
			Status = header.Status,
			IsSignedByEmployee = header.IsSignedByEmployee,
			IsSignedBySupervisor = header.IsSignedBySupervisor,
			SupervisorId = header.CreatedBy,
			SupervisorName = await NameAsync(header.CreatedBy, ct),
			CreatedAt = header.CreatedAt,
			CreatedBy = header.CreatedBy,
			Version = header.Version,
			Signatures = signatureDtos
		};
	}

	/// <summary>A person's live HRIS name (the directory memoises per request), or null when HRIS has no row.</summary>
	public async Task<string?> NameAsync(int? employeeId, CancellationToken ct) =>
		employeeId is { } id && await directory.GetAsync(id, ct) is { } person ? $"{person.FirstName} {person.LastName}" : null;
}
