using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Models;
using CAS.CoreTrack.Application.Features.PerformanceEvaluations;
using CAS.CoreTrack.Application.Features.Scorecards;
using CAS.CoreTrack.Application.Features.Shared.Roster;
using CAS.CoreTrack.Web.Server.Authorization;
using CAS.CoreTrack.Web.Server.Filters;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace CAS.CoreTrack.Web.Server.Controllers;

/// <summary>
/// Performance Evaluation (Plan 03), in the shape of ScorecardsController. Record scope is applied in the services
/// (ADR 0006): out of scope is 404, a rule broken on a visible record is 409 ("Your access is view-only." when it is
/// seen only through HR, BR-PEV-011), a missing permission 403 (an HR-only caller holds only
/// <c>performanceevaluation.view</c>, so every write answers 403).
/// </summary>
[Route("api/performance-evaluations")]
public class PerformanceEvaluationsController(
	IPerformanceEvaluationService service,
	IEvaluationDocumentService documents,
	IRosterPickerService pickers) : ApiControllerBase
{
	[HttpPost("table")]
	[ReadDuringPreview] // a read sent as POST: allowed during an Admin role preview
	[NoStore] // SEC L1: personal data, never cached
	[HasPermission("performanceevaluation.view")]
	public async Task<ActionResult<ApiResponse<DataTableResponse<EvaluationListItemDto>>>> GetTable(
		[FromBody] EvaluationTableRequest request, CancellationToken ct) =>
		Ok(await service.GetTableAsync(request, ct));

	/// <summary>The dashboard tiles: counts over the rows the table lists for the same filters.</summary>
	[HttpGet("dashboard-summary")]
	[NoStore]
	[HasPermission("performanceevaluation.view")]
	public async Task<ActionResult<ApiResponse<EvaluationDashboardSummaryDto>>> GetDashboardSummary(
		[FromQuery] EvaluationDashboardSummaryRequest request, CancellationToken ct) =>
		Ok(await service.GetDashboardSummaryAsync(request, ct));

	[HttpGet("mine")]
	[NoStore]
	[HasPermission("performanceevaluation.view")]
	public async Task<ActionResult<ApiResponse<List<EvaluationListItemDto>>>> GetMine(CancellationToken ct) =>
		Ok(await service.GetMineAsync(ct));

	[HttpGet("{id:int}")]
	[NoStore]
	[HasPermission("performanceevaluation.view")]
	public async Task<ActionResult<ApiResponse<EvaluationDetailDto>>> GetById(int id, CancellationToken ct) =>
		Ok(await service.GetByIdAsync(id, ct));

	/// <summary>
	/// BR-PEV-009: the evaluation form (sections, criteria, bands) a create would score against. With
	/// <c>employeeId</c> it is the employee's placement department's (the one create stores; it wins over
	/// <c>departmentId</c>, and needs performanceevaluation.create (403, SEC L1) and the create scope); otherwise the
	/// given department's, or the default one (.view is enough).
	/// </summary>
	[HttpGet("template")]
	[NoStore] // with employeeId it carries the employee's placement department
	[HasPermission("performanceevaluation.view")]
	public async Task<ActionResult<ApiResponse<EvaluationTemplateDto>>> GetTemplate(
		[FromQuery] int? departmentId, [FromQuery] int? employeeId, CancellationToken ct) =>
		Ok(await service.GetTemplateAsync(departmentId, employeeId, ct));

	/// <summary>The entry form's live Summary Report (nothing is saved).</summary>
	[HttpGet("summary-report")]
	[NoStore] // SEC L1: attendance and SFR3 data about a person
	[HasPermission("performanceevaluation.create")]
	public async Task<ActionResult<ApiResponse<ScorecardSummaryReportDto>>> GetSummaryReport(
		[FromQuery] EvaluationSummaryReportRequest request, CancellationToken ct) =>
		Ok(await service.GetSummaryReportAsync(request, ct));

	[HttpPost]
	[RequestSizeLimit(16_000_000)] // BR-PEV-006: rich action-plan fields carry screenshots; IIS maxAllowedContentLength must stay above it
	[HasPermission("performanceevaluation.create")]
	public async Task<ActionResult<ApiResponse<EvaluationDetailDto>>> Create(
		[FromBody] CreateEvaluationRequest request, CancellationToken ct) =>
		Ok(await service.CreateAsync(request, ct));

	[HttpPut("{id:int}")]
	[RequestSizeLimit(16_000_000)] // BR-PEV-006
	[HasPermission("performanceevaluation.edit")]
	public async Task<ActionResult<ApiResponse<EvaluationDetailDto>>> Update(
		int id, [FromBody] UpdateEvaluationRequest request, CancellationToken ct) =>
		Ok(await service.UpdateAsync(id, request, ct));

	[HttpDelete("{id:int}")]
	[HasPermission("performanceevaluation.delete")]
	public async Task<ActionResult<ApiResponse>> Delete(int id, CancellationToken ct) =>
		Ok(await service.DeleteAsync(id, ct));

	[HttpPost("{id:int}/acknowledge")]
	[HasPermission("performanceevaluation.acknowledge")]
	public async Task<ActionResult<ApiResponse>> Acknowledge(
		int id, [FromBody] AcknowledgeEvaluationRequest request, CancellationToken ct) =>
		Ok(await service.AcknowledgeAsync(id, request, ct));

	/// <summary>S7: a read; HR may download an SFR3 evaluation it can see.</summary>
	[HttpGet("{id:int}/pdf")]
	[NoStore]
	[HasPermission("performanceevaluation.view")]
	public async Task<IActionResult> DownloadPdf(int id, CancellationToken ct)
	{
		var pdf = await documents.GetPdfAsync(id, ct);
		Response.Headers.XContentTypeOptions = "nosniff";
		// fileDownloadName makes it Content-Disposition: attachment.
		return File(pdf.Content, EvaluationPdfFile.ContentType, pdf.FileName);
	}

	[HttpPost("{id:int}/email")]
	[HasPermission("performanceevaluation.email")]
	public async Task<ActionResult<ApiResponse>> Email(int id, CancellationToken ct) =>
		Ok(await documents.SendEmailAsync(id, ct));

	// The pickers come from the Team Roster (ADR 0011). Departments and business units also drive the table filters, so
	// they use ScopePolicies.PerformanceEvaluation with the department as the record department: HR's filters offer the
	// SFR3 departments (BR-PEV-011).
	/// <summary>Departments to filter or create in. HR sees the SFR3 departments (BR-PEV-011).</summary>
	[HttpGet("dropdowns/departments")]
	[HasPermission("performanceevaluation.view")]
	public async Task<ActionResult<ApiResponse<List<DropDownDto>>>> GetDepartments(CancellationToken ct) =>
		Ok(await pickers.GetDepartmentsAsync(ScopePolicies.PerformanceEvaluation, ct));

	/// <summary>Business units (roster teams) of a department, under the same policy as the departments.</summary>
	[HttpGet("dropdowns/business-units")]
	[HasPermission("performanceevaluation.view")]
	public async Task<ActionResult<ApiResponse<List<DropDownDto>>>> GetBusinessUnits(
		[FromQuery] int departmentId, CancellationToken ct) =>
		Ok(await pickers.GetBusinessUnitsAsync(ScopePolicies.PerformanceEvaluation, departmentId, ct));

	/// <summary>
	/// The create picker: <see cref="ScopePolicies.EmployeeRecord"/>, the PEV matrix without HR's view-only reach, so HR is
	/// never offered a subject and a Team Lead who also holds HR is never offered someone they cannot evaluate. Never the
	/// caller (BR-ACC-004). The business unit is required (ADR 0011, Ruling R6): a missing one is a 400, not an empty list.
	/// </summary>
	[HttpGet("dropdowns/employees")]
	[HasPermission("performanceevaluation.view")]
	public async Task<ActionResult<ApiResponse<List<DropDownDto>>>> GetEmployees(
		[FromQuery] int departmentId, [FromQuery, BindRequired] int businessUnitId, CancellationToken ct) =>
		Ok(await pickers.GetEmployeesAsync(ScopePolicies.EmployeeRecord, departmentId, businessUnitId, ct));
}
