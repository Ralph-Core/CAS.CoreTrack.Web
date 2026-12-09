using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Models;
using CAS.CoreTrack.Application.Features.Coaching;
using CAS.CoreTrack.Application.Features.Scorecards;
using CAS.CoreTrack.Application.Features.Shared.Roster;
using CAS.CoreTrack.Web.Server.Authorization;
using CAS.CoreTrack.Web.Server.Extensions;
using CAS.CoreTrack.Web.Server.Filters;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace CAS.CoreTrack.Web.Server.Controllers;

/// <summary>
/// Coaching (Plan 04), in the shape of ScorecardsController and PerformanceEvaluationsController. Record scope is
/// applied in the services (ADR 0006): out of scope is 404, a rule broken on a visible log is 409, a missing
/// permission 403 (HR_PERSONNEL holds no coaching permission, decision #2 = D2).
/// </summary>
[Route("api/coaching")]
public class CoachingController(
	ICoachingService service,
	ICoachingDocumentService documents,
	IRosterPickerService pickers) : ApiControllerBase
{
	/// <summary>
	/// BR-CCH-003: up to 5 PDFs of 10 MB each (52,428,800 bytes) plus the two rich fields (16,000,000, as PEV's
	/// rich fields). IIS maxAllowedContentLength (default 30,000,000) must be raised above it on the server.
	/// </summary>
	public const long UploadRequestLimit = 70_000_000;

	/// <summary>One rich field's raw ceiling is 12,000,000 characters (CoachingRules); a form value may carry it.</summary>
	public const int FormValueLimit = 16_000_000;

	/// <summary>The acknowledgement's two rich fields (BR-CCH-004), as PEV's create.</summary>
	public const long AcknowledgeRequestLimit = 16_000_000;

	[HttpPost("table")]
	[ReadDuringPreview] // a read sent as POST: allowed during an Admin role preview
	[NoStore] // SEC L1: personal data, never cached
	[HasPermission("coaching.view")]
	public async Task<ActionResult<ApiResponse<DataTableResponse<CoachingListItemDto>>>> GetTable(
		[FromBody] CoachingTableRequest request, CancellationToken ct) =>
		Ok(await service.GetTableAsync(request, ct));

	/// <summary>The dashboard tiles: counts over the rows the table lists for the same filters.</summary>
	[HttpGet("dashboard-summary")]
	[NoStore]
	[HasPermission("coaching.view")]
	public async Task<ActionResult<ApiResponse<CoachingDashboardSummaryDto>>> GetDashboardSummary(
		[FromQuery] CoachingDashboardSummaryRequest request, CancellationToken ct) =>
		Ok(await service.GetDashboardSummaryAsync(request, ct));

	[HttpGet("mine")]
	[NoStore]
	[HasPermission("coaching.view")]
	public async Task<ActionResult<ApiResponse<List<CoachingListItemDto>>>> GetMine(CancellationToken ct) =>
		Ok(await service.GetMineAsync(ct));

	[HttpGet("{id:int}")]
	[NoStore]
	[HasPermission("coaching.view")]
	public async Task<ActionResult<ApiResponse<CoachingDetailDto>>> GetById(int id, CancellationToken ct) =>
		Ok(await service.GetByIdAsync(id, ct));

	/// <summary>
	/// BR-CCH-005 / ruling R7: the checklists a new log offers. With <c>employeeId</c> they are the employee's placement
	/// department's (the one create saves; it wins over <c>departmentId</c>, and needs coaching.create (403) and the
	/// create scope); otherwise the given department's (.view is enough).
	/// </summary>
	[HttpGet("form")]
	[NoStore] // with employeeId it carries the employee's placement department
	[HasPermission("coaching.view")]
	public async Task<ActionResult<ApiResponse<CoachingFormDto>>> GetForm(
		[FromQuery] int? departmentId, [FromQuery] int? employeeId, CancellationToken ct) =>
		Ok(await service.GetFormAsync(departmentId, employeeId, ct));

	/// <summary>multipart/form-data: the request's fields (<c>Ticks[0].CategoryId</c>, ...) and the PDFs in <c>files</c>.</summary>
	[HttpPost]
	[RequestSizeLimit(UploadRequestLimit)]
	[RequestFormLimits(MultipartBodyLengthLimit = UploadRequestLimit, ValueLengthLimit = FormValueLimit)]
	[HasPermission("coaching.create")]
	public async Task<ActionResult<ApiResponse<CoachingDetailDto>>> Create(
		[FromForm] CreateCoachingRequest request, [FromForm] List<IFormFile>? files, CancellationToken ct) =>
		Ok(await service.CreateAsync(request, files.AsUploads(), ct));

	/// <summary>multipart/form-data like create, plus <c>RemovedAttachmentIds</c>.</summary>
	[HttpPut("{id:int}")]
	[RequestSizeLimit(UploadRequestLimit)]
	[RequestFormLimits(MultipartBodyLengthLimit = UploadRequestLimit, ValueLengthLimit = FormValueLimit)]
	[HasPermission("coaching.edit")]
	public async Task<ActionResult<ApiResponse<CoachingDetailDto>>> Update(
		int id, [FromForm] UpdateCoachingRequest request, [FromForm] List<IFormFile>? files, CancellationToken ct) =>
		Ok(await service.UpdateAsync(id, request, files.AsUploads(), ct));

	[HttpDelete("{id:int}")]
	[HasPermission("coaching.delete")]
	public async Task<ActionResult<ApiResponse>> Delete(int id, CancellationToken ct) =>
		Ok(await service.DeleteAsync(id, ct));

	[HttpPost("{id:int}/acknowledge")]
	[RequestSizeLimit(AcknowledgeRequestLimit)] // BR-CCH-004: two rich fields
	[HasPermission("coaching.acknowledge")]
	public async Task<ActionResult<ApiResponse>> Acknowledge(
		int id, [FromBody] AcknowledgeCoachingRequest request, CancellationToken ct) =>
		Ok(await service.AcknowledgeAsync(id, request, ct));

	/// <summary>BR-CCH-003: one supporting PDF; the log's scope is checked before the disk is touched.</summary>
	[HttpGet("{id:int}/attachments/{attachmentId:int}")]
	[NoStore]
	[HasPermission("coaching.view")]
	public async Task<IActionResult> DownloadAttachment(int id, int attachmentId, CancellationToken ct)
	{
		var file = await documents.GetAttachmentAsync(id, attachmentId, ct);
		Response.Headers.XContentTypeOptions = "nosniff";
		// fileDownloadName makes it Content-Disposition: attachment (the original name, cleaned).
		return File(file.Content, file.ContentType, file.FileName);
	}

	/// <summary>Ruling R12: the log rendered with an active template (omitted = the first active one, or the default layout).</summary>
	[HttpGet("{id:int}/pdf")]
	[NoStore]
	[HasPermission("coaching.view")]
	public async Task<IActionResult> DownloadPdf(int id, [FromQuery] int? templateId, CancellationToken ct)
	{
		var pdf = await documents.GetPdfAsync(id, templateId, ct);
		Response.Headers.XContentTypeOptions = "nosniff";
		return File(pdf.Content, CoachingPdfFile.ContentType, pdf.FileName);
	}

	/// <summary>Ruling R12: the templates the PDF dialog offers.</summary>
	[HttpGet("templates")]
	[HasPermission("coaching.view")]
	public async Task<ActionResult<ApiResponse<List<CoachingTemplateDto>>>> GetTemplates(CancellationToken ct) =>
		Ok(await documents.GetTemplatesAsync(ct));

	// The pickers come from the Team Roster (ADR 0011), scoped by Coaching's policy, ScopePolicies.EmployeeRecord
	// (CoachingReader.Policy; the reader is internal to Application, and a test pins the two as the same).

	[HttpGet("dropdowns/departments")]
	[HasPermission("coaching.view")]
	public async Task<ActionResult<ApiResponse<List<DropDownDto>>>> GetDepartments(CancellationToken ct) =>
		Ok(await pickers.GetDepartmentsAsync(ScopePolicies.EmployeeRecord, ct));

	[HttpGet("dropdowns/business-units")]
	[HasPermission("coaching.view")]
	public async Task<ActionResult<ApiResponse<List<DropDownDto>>>> GetBusinessUnits(
		[FromQuery] int departmentId, CancellationToken ct) =>
		Ok(await pickers.GetBusinessUnitsAsync(ScopePolicies.EmployeeRecord, departmentId, ct));

	[HttpGet("dropdowns/employees")]
	[HasPermission("coaching.view")]
	public async Task<ActionResult<ApiResponse<List<DropDownDto>>>> GetEmployees(
		[FromQuery] int departmentId, [FromQuery, BindRequired] int businessUnitId, CancellationToken ct) =>
		Ok(await pickers.GetEmployeesAsync(ScopePolicies.EmployeeRecord, departmentId, businessUnitId, ct));
}
