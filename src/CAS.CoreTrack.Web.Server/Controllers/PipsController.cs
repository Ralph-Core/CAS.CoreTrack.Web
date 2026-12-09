using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Models;
using CAS.CoreTrack.Application.Features.Pips;
using CAS.CoreTrack.Application.Features.Scorecards;
using CAS.CoreTrack.Application.Features.Shared.Roster;
using CAS.CoreTrack.Web.Server.Authorization;
using CAS.CoreTrack.Web.Server.Filters;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace CAS.CoreTrack.Web.Server.Controllers;

/// <summary>
/// PIP (Plan 05), in the shape of CoachingController. Record scope is applied in the services (ADR 0006): out of scope
/// is 404, a rule broken on a visible PIP or check-in is 409, a missing permission 403 (HR_PERSONNEL holds no pip
/// permission, decision #2 = D2).
/// </summary>
[Route("api/pips")]
public class PipsController(
	IPipService service,
	IPipCheckInService checkIns,
	IPipDocumentService documents,
	IRosterPickerService pickers) : ApiControllerBase
{
	/// <summary>
	/// BR-PIP-002: up to 20 issues of two rich fields each. Each field allows 6 images of 1 MB (BR-SCR-007 limits), so
	/// the worst case of 40 full fields is not a budget; 50,000,000 bytes holds 20 issues with a few screenshots each.
	/// Above IIS's default maxAllowedContentLength (30,000,000), which Coaching (70,000,000) already requires raising.
	/// </summary>
	public const long PipRequestLimit = 50_000_000;

	/// <summary>
	/// BR-PIP-003: one rich note per objective (six). The old check-in form blocked a submit at 25 MB of notes
	/// (WeeklyCheckinLogModal.jsx:144-146); plus the dates and the manager signature (500,000 characters at most).
	/// Below IIS's default (30,000,000).
	/// </summary>
	public const long CheckInRequestLimit = 28_000_000;

	/// <summary>
	/// SEC Info I2: an acknowledgement is a signature image (500,000 characters at most) and a version, nothing rich, so
	/// the PIP and check-in acknowledge actions accept at most this many bytes.
	/// </summary>
	public const long AcknowledgeRequestLimit = 1_000_000;

	[HttpPost("table")]
	[ReadDuringPreview] // a read sent as POST: allowed during an Admin role preview
	[NoStore] // personal data, never cached
	[HasPermission("pip.view")]
	public async Task<ActionResult<ApiResponse<DataTableResponse<PipListItemDto>>>> GetTable(
		[FromBody] PipTableRequest request, CancellationToken ct) =>
		Ok(await service.GetTableAsync(request, ct));

	/// <summary>The dashboard tiles (Total / Pending / Completed) over the rows the table lists for the same filters.</summary>
	[HttpGet("dashboard-summary")]
	[NoStore]
	[HasPermission("pip.view")]
	public async Task<ActionResult<ApiResponse<PipDashboardSummaryDto>>> GetDashboardSummary(
		[FromQuery] PipDashboardSummaryRequest request, CancellationToken ct) =>
		Ok(await service.GetDashboardSummaryAsync(request, ct));

	[HttpGet("mine")]
	[NoStore]
	[HasPermission("pip.view")]
	public async Task<ActionResult<ApiResponse<List<PipListItemDto>>>> GetMine(CancellationToken ct) =>
		Ok(await service.GetMineAsync(ct));

	/// <summary>The PIP with its check-ins and the caller's flags (ruling R15).</summary>
	[HttpGet("{id:int}")]
	[NoStore]
	[HasPermission("pip.view")]
	public async Task<ActionResult<ApiResponse<PipDetailDto>>> GetById(int id, CancellationToken ct) =>
		Ok(await service.GetByIdAsync(id, ct));

	/// <summary>BR-PIP-002 / BR-PIP-003: the default issue count and the active review objectives.</summary>
	[HttpGet("form")]
	[HasPermission("pip.view")]
	public async Task<ActionResult<ApiResponse<PipFormDto>>> GetForm(CancellationToken ct) =>
		Ok(await service.GetFormAsync(ct));

	[HttpPost]
	[RequestSizeLimit(PipRequestLimit)] // BR-PIP-002: rich issues carry screenshots
	[HasPermission("pip.create")]
	public async Task<ActionResult<ApiResponse<PipDetailDto>>> Create([FromBody] CreatePipRequest request, CancellationToken ct) =>
		Ok(await service.CreateAsync(request, ct));

	[HttpPut("{id:int}")]
	[RequestSizeLimit(PipRequestLimit)]
	[HasPermission("pip.edit")]
	public async Task<ActionResult<ApiResponse<PipDetailDto>>> Update(
		int id, [FromBody] UpdatePipRequest request, CancellationToken ct) =>
		Ok(await service.UpdateAsync(id, request, ct));

	[HttpDelete("{id:int}")]
	[HasPermission("pip.delete")]
	public async Task<ActionResult<ApiResponse>> Delete(int id, CancellationToken ct) =>
		Ok(await service.DeleteAsync(id, ct));

	[HttpPost("{id:int}/acknowledge")]
	[RequestSizeLimit(AcknowledgeRequestLimit)] // SEC Info I2
	[HasPermission("pip.acknowledge")]
	public async Task<ActionResult<ApiResponse>> Acknowledge(
		int id, [FromBody] AcknowledgePipRequest request, CancellationToken ct) =>
		Ok(await service.AcknowledgeAsync(id, request, ct));

	// ---- check-ins (ruling R11) ----

	[HttpPost("{id:int}/check-ins")]
	[RequestSizeLimit(CheckInRequestLimit)] // BR-PIP-003: rich notes
	[HasPermission("pip.edit")]
	public async Task<ActionResult<ApiResponse<PipDetailDto>>> AddCheckIn(
		int id, [FromBody] CreatePipCheckInRequest request, CancellationToken ct) =>
		Ok(await checkIns.AddAsync(id, request, ct));

	[HttpPut("{id:int}/check-ins/{checkInId:int}")]
	[RequestSizeLimit(CheckInRequestLimit)]
	[HasPermission("pip.edit")]
	public async Task<ActionResult<ApiResponse<PipDetailDto>>> UpdateCheckIn(
		int id, int checkInId, [FromBody] UpdatePipCheckInRequest request, CancellationToken ct) =>
		Ok(await checkIns.UpdateAsync(id, checkInId, request, ct));

	[HttpPost("{id:int}/check-ins/{checkInId:int}/acknowledge")]
	[RequestSizeLimit(AcknowledgeRequestLimit)] // SEC Info I2
	[HasPermission("pip.acknowledge")]
	public async Task<ActionResult<ApiResponse>> AcknowledgeCheckIn(
		int id, int checkInId, [FromBody] AcknowledgePipCheckInRequest request, CancellationToken ct) =>
		Ok(await checkIns.AcknowledgeAsync(id, checkInId, request, ct));

	[HttpDelete("{id:int}/check-ins/{checkInId:int}")]
	[HasPermission("pip.delete")]
	public async Task<ActionResult<ApiResponse>> DeleteCheckIn(int id, int checkInId, CancellationToken ct) =>
		Ok(await checkIns.DeleteAsync(id, checkInId, ct));

	/// <summary>Ruling R14: the PIP followed by its live check-ins, one document.</summary>
	[HttpGet("{id:int}/pdf")]
	[NoStore]
	[HasPermission("pip.view")]
	public async Task<IActionResult> DownloadPdf(int id, CancellationToken ct)
	{
		var pdf = await documents.GetPdfAsync(id, ct);
		Response.Headers.XContentTypeOptions = "nosniff";
		return File(pdf.Content, PipPdfFile.ContentType, pdf.FileName);
	}

	// The pickers come from the Team Roster (ADR 0011), scoped by PIP's policy, ScopePolicies.EmployeeRecord
	// (PipReader.Policy; the reader is internal to Application, and a test pins the two as the same).

	[HttpGet("dropdowns/departments")]
	[HasPermission("pip.view")]
	public async Task<ActionResult<ApiResponse<List<DropDownDto>>>> GetDepartments(CancellationToken ct) =>
		Ok(await pickers.GetDepartmentsAsync(ScopePolicies.EmployeeRecord, ct));

	[HttpGet("dropdowns/business-units")]
	[HasPermission("pip.view")]
	public async Task<ActionResult<ApiResponse<List<DropDownDto>>>> GetBusinessUnits(
		[FromQuery] int departmentId, CancellationToken ct) =>
		Ok(await pickers.GetBusinessUnitsAsync(ScopePolicies.EmployeeRecord, departmentId, ct));

	[HttpGet("dropdowns/employees")]
	[HasPermission("pip.view")]
	public async Task<ActionResult<ApiResponse<List<DropDownDto>>>> GetEmployees(
		[FromQuery] int departmentId, [FromQuery, BindRequired] int businessUnitId, CancellationToken ct) =>
		Ok(await pickers.GetEmployeesAsync(ScopePolicies.EmployeeRecord, departmentId, businessUnitId, ct));

	/// <summary>Ruling R7: the L1 / L2 Manager picker (entry and edit forms only).</summary>
	[HttpGet("dropdowns/managers")]
	[HasPermission("pip.create")]
	public async Task<ActionResult<ApiResponse<List<DropDownDto>>>> GetManagers(CancellationToken ct) =>
		Ok(await service.GetManagersAsync(ct));
}
