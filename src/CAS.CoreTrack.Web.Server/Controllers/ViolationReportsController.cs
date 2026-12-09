using CAS.CoreTrack.Application.Common.Models;
using CAS.CoreTrack.Application.Features.Ovr;
using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Features.Shared.Roster;
using CAS.CoreTrack.Web.Server.Authorization;
using CAS.CoreTrack.Web.Server.Filters;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace CAS.CoreTrack.Web.Server.Controllers;

/// <summary>
/// OVR (Plan 07), in the shape of PipsController. Record scope is applied in the services (ADR 0006): out of scope is
/// 404, a rule broken on a visible report is 409, a missing permission 403 (HR_PERSONNEL holds no ovr permission,
/// decision #2 = D2). The setup lists (ovrsettings.*) are a separate controller (Plan 07 Task 3b).
/// </summary>
[Route("api/violation-reports")]
public class ViolationReportsController(
	IOvrService service,
	IOvrDocumentService documents,
	IRosterPickerService pickers) : ApiControllerBase
{
	/// <summary>
	/// BR-OVR-003: four rich write-ups. Each allows 6 images of 1 MB (BR-SCR-007 limits) and a raw value of at most
	/// 12,000,000 characters; four of them plus the ticks and the signature fit in 50,000,000 bytes (PIP's limit). Above
	/// IIS's default maxAllowedContentLength (30,000,000), which PIP and Coaching already require raising.
	/// </summary>
	public const long ReportRequestLimit = 50_000_000;

	/// <summary>BR-OVR-004: one rich field (the employee's comments) and a signature, as Coaching's acknowledgement.</summary>
	public const long AcknowledgeRequestLimit = 16_000_000;

	/// <summary>A signature image (500,000 characters at most), nothing rich (as PIP's SEC Info I2).</summary>
	public const long SignRequestLimit = 1_000_000;

	[HttpPost("table")]
	[ReadDuringPreview] // a read sent as POST: allowed during an Admin role preview
	[NoStore] // personal data, never cached
	[HasPermission(OvrPermissions.View)]
	public async Task<ActionResult<ApiResponse<DataTableResponse<OvrListItemDto>>>> GetTable(
		[FromBody] OvrTableRequest request, CancellationToken ct) =>
		Ok(await service.GetTableAsync(request, ct));

	/// <summary>The dashboard tiles (Total / Pending / Completed) over the rows the table lists for the same filters.</summary>
	[HttpGet("dashboard-summary")]
	[NoStore]
	[HasPermission(OvrPermissions.View)]
	public async Task<ActionResult<ApiResponse<OvrDashboardSummaryDto>>> GetDashboardSummary(
		[FromQuery] OvrDashboardSummaryRequest request, CancellationToken ct) =>
		Ok(await service.GetDashboardSummaryAsync(request, ct));

	[HttpGet("mine")]
	[NoStore]
	[HasPermission(OvrPermissions.View)]
	public async Task<ActionResult<ApiResponse<List<OvrListItemDto>>>> GetMine(CancellationToken ct) =>
		Ok(await service.GetMineAsync(ct));

	/// <summary>The report with its ticks, signatures and the caller's flags.</summary>
	[HttpGet("{id:int}")]
	[NoStore]
	[HasPermission(OvrPermissions.View)]
	public async Task<ActionResult<ApiResponse<OvrDetailDto>>> GetById(int id, CancellationToken ct) =>
		Ok(await service.GetByIdAsync(id, ct));

	/// <summary>BR-OVR-001: the options of every step for the ticks given (?violationTypeIds=..&amp;offenseLevelIds=..).</summary>
	[HttpGet("cascade")]
	[HasPermission(OvrPermissions.View)]
	public async Task<ActionResult<ApiResponse<OvrCascadeDto>>> GetCascade(
		[FromQuery] OvrCascadeRequest request, CancellationToken ct) =>
		Ok(await service.GetCascadeAsync(request, ct));

	[HttpPost]
	[RequestSizeLimit(ReportRequestLimit)] // BR-OVR-003: rich write-ups carry screenshots
	[HasPermission(OvrPermissions.Create)]
	public async Task<ActionResult<ApiResponse<OvrDetailDto>>> Create([FromBody] CreateOvrRequest request, CancellationToken ct) =>
		Ok(await service.CreateAsync(request, ct));

	[HttpPut("{id:int}")]
	[RequestSizeLimit(ReportRequestLimit)]
	[HasPermission(OvrPermissions.Edit)]
	public async Task<ActionResult<ApiResponse<OvrDetailDto>>> Update(
		int id, [FromBody] UpdateOvrRequest request, CancellationToken ct) =>
		Ok(await service.UpdateAsync(id, request, ct));

	[HttpDelete("{id:int}")]
	[HasPermission(OvrPermissions.Delete)]
	public async Task<ActionResult<ApiResponse>> Delete(int id, CancellationToken ct) =>
		Ok(await service.DeleteAsync(id, ct));

	[HttpPost("{id:int}/acknowledge")]
	[RequestSizeLimit(AcknowledgeRequestLimit)]
	[HasPermission(OvrPermissions.Acknowledge)]
	public async Task<ActionResult<ApiResponse>> Acknowledge(
		int id, [FromBody] AcknowledgeOvrRequest request, CancellationToken ct) =>
		Ok(await service.AcknowledgeAsync(id, request, ct));

	/// <summary>Rulings R10 / R12: gated by ovr.edit plus the record-level edit set, without the employee-signed lock.</summary>
	[HttpPost("{id:int}/supervisor-sign")]
	[RequestSizeLimit(SignRequestLimit)]
	[HasPermission(OvrPermissions.Edit)]
	public async Task<ActionResult<ApiResponse>> SupervisorSign(
		int id, [FromBody] SupervisorSignOvrRequest request, CancellationToken ct) =>
		Ok(await service.SupervisorSignAsync(id, request, ct));

	/// <summary>The report as saved (BR-OVR-005), one document.</summary>
	[HttpGet("{id:int}/pdf")]
	[NoStore]
	[HasPermission(OvrPermissions.View)]
	public async Task<IActionResult> DownloadPdf(int id, CancellationToken ct)
	{
		var pdf = await documents.GetPdfAsync(id, ct);
		Response.Headers.XContentTypeOptions = "nosniff";
		return File(pdf.Content, OvrPdfFile.ContentType, pdf.FileName);
	}

	// ---- pickers ----

	/// <summary>BR-OVR-002: the position and department an employee in scope fills in.</summary>
	[HttpGet("employees/{employeeId:int}/placement")]
	[NoStore]
	[HasPermission(OvrPermissions.Create)]
	public async Task<ActionResult<ApiResponse<OvrEmployeePlacementDto>>> GetEmployeePlacement(int employeeId, CancellationToken ct) =>
		Ok(await service.GetEmployeePlacementAsync(employeeId, ct));

	// The department, business-unit and employee pickers read the Team Roster (ADR 0011) through the shared
	// IRosterPickerService, scoped by OVR's policy: ScopePolicies.EmployeeRecord (OvrReader.Policy, which is internal;
	// OvrServiceTests pins that they are the same).

	[HttpGet("dropdowns/departments")]
	[HasPermission(OvrPermissions.View)]
	public async Task<ActionResult<ApiResponse<List<DropDownDto>>>> GetDepartments(CancellationToken ct) =>
		Ok(await pickers.GetDepartmentsAsync(ScopePolicies.EmployeeRecord, ct));

	[HttpGet("dropdowns/business-units")]
	[HasPermission(OvrPermissions.View)]
	public async Task<ActionResult<ApiResponse<List<DropDownDto>>>> GetBusinessUnits(
		[FromQuery] int departmentId, CancellationToken ct) =>
		Ok(await pickers.GetBusinessUnitsAsync(ScopePolicies.EmployeeRecord, departmentId, ct));

	/// <summary>
	/// BR-OVR-002 as amended by ADR 0011: the employees of one roster team, so the Department and the Business Unit are
	/// both required (a missing one is a 400, not an empty list).
	/// </summary>
	[HttpGet("dropdowns/employees")]
	[HasPermission(OvrPermissions.View)]
	public async Task<ActionResult<ApiResponse<List<DropDownDto>>>> GetEmployees(
		[FromQuery, BindRequired] int departmentId, [FromQuery, BindRequired] int businessUnitId, CancellationToken ct) =>
		Ok(await pickers.GetEmployeesAsync(ScopePolicies.EmployeeRecord, departmentId, businessUnitId, ct));

	/// <summary>BR-OVR-002: the Team Lead picker (entry and edit forms only).</summary>
	[HttpGet("dropdowns/team-leads")]
	[HasPermission(OvrPermissions.Create)]
	public async Task<ActionResult<ApiResponse<List<DropDownDto>>>> GetTeamLeads(CancellationToken ct) =>
		Ok(await service.GetTeamLeadsAsync(ct));
}
