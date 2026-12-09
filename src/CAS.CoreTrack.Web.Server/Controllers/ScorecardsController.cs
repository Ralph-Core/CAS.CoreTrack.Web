using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Models;
using CAS.CoreTrack.Application.Features.Scorecards;
using CAS.CoreTrack.Application.Features.Shared.Roster;
using CAS.CoreTrack.Web.Server.Authorization;
using CAS.CoreTrack.Web.Server.Filters;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace CAS.CoreTrack.Web.Server.Controllers;

/// <summary>
/// Scorecard (Plan 02). Record scope is applied in the services (ADR 0006): out of scope is 404, a
/// rule broken on a visible record is 409, a missing permission 403.
/// </summary>
[Route("api/scorecards")]
public class ScorecardsController(
	IScorecardService service,
	IScorecardDocumentService documents,
	IRosterPickerService pickers) : ApiControllerBase
{
	[HttpPost("table")]
	[ReadDuringPreview] // a read sent as POST: allowed during an Admin role preview
	[NoStore] // SEC L1: personal data, never cached
	[HasPermission("scorecard.view")]
	public async Task<ActionResult<ApiResponse<DataTableResponse<ScorecardListItemDto>>>> GetTable(
		[FromBody] ScorecardTableRequest request, CancellationToken ct) =>
		Ok(await service.GetTableAsync(request, ct));

	/// <summary>The dashboard tiles: counts over the rows the table lists for the same filters.</summary>
	[HttpGet("dashboard-summary")]
	[NoStore]
	[HasPermission("scorecard.view")]
	public async Task<ActionResult<ApiResponse<ScorecardDashboardSummaryDto>>> GetDashboardSummary(
		[FromQuery] ScorecardDashboardSummaryRequest request, CancellationToken ct) =>
		Ok(await service.GetDashboardSummaryAsync(request, ct));

	[HttpGet("mine")]
	[NoStore]
	[HasPermission("scorecard.view")]
	public async Task<ActionResult<ApiResponse<List<ScorecardListItemDto>>>> GetMine(CancellationToken ct) =>
		Ok(await service.GetMineAsync(ct));

	[HttpGet("{id:int}")]
	[NoStore]
	[HasPermission("scorecard.view")]
	public async Task<ActionResult<ApiResponse<ScorecardDetailDto>>> GetById(int id, CancellationToken ct) =>
		Ok(await service.GetByIdAsync(id, ct));

	/// <summary>The entry form's live Summary Report (nothing is saved).</summary>
	[HttpGet("summary-report")]
	[NoStore] // SEC L1: attendance and SFR3 data about a person
	[HasPermission("scorecard.create")]
	public async Task<ActionResult<ApiResponse<ScorecardSummaryReportDto>>> GetSummaryReport(
		[FromQuery] ScorecardSummaryReportRequest request, CancellationToken ct) =>
		Ok(await service.GetSummaryReportAsync(request, ct));

	[HttpPost]
	[RequestSizeLimit(16_000_000)] // BR-SCR-007: rich comments carry screenshots; IIS maxAllowedContentLength must stay above 12 MB
	[HasPermission("scorecard.create")]
	public async Task<ActionResult<ApiResponse<ScorecardDetailDto>>> Create(
		[FromBody] CreateScorecardRequest request, CancellationToken ct) =>
		Ok(await service.CreateAsync(request, ct));

	[HttpPut("{id:int}")]
	[RequestSizeLimit(16_000_000)] // BR-SCR-007
	[HasPermission("scorecard.edit")]
	public async Task<ActionResult<ApiResponse<ScorecardDetailDto>>> Update(
		int id, [FromBody] UpdateScorecardRequest request, CancellationToken ct) =>
		Ok(await service.UpdateAsync(id, request, ct));

	[HttpDelete("{id:int}")]
	[HasPermission("scorecard.delete")]
	public async Task<ActionResult<ApiResponse>> Delete(int id, CancellationToken ct) =>
		Ok(await service.DeleteAsync(id, ct));

	[HttpPost("{id:int}/acknowledge")]
	[HasPermission("scorecard.acknowledge")]
	public async Task<ActionResult<ApiResponse>> Acknowledge(
		int id, [FromBody] AcknowledgeScorecardRequest request, CancellationToken ct) =>
		Ok(await service.AcknowledgeAsync(id, request, ct));

	[HttpGet("{id:int}/pdf")]
	[NoStore]
	[HasPermission("scorecard.view")]
	public async Task<IActionResult> DownloadPdf(int id, CancellationToken ct)
	{
		var pdf = await documents.GetPdfAsync(id, ct);
		Response.Headers.XContentTypeOptions = "nosniff";
		// fileDownloadName makes it Content-Disposition: attachment.
		return File(pdf.Content, ScorecardPdfFile.ContentType, pdf.FileName);
	}

	[HttpPost("{id:int}/email")]
	[HasPermission("scorecard.email")]
	public async Task<ActionResult<ApiResponse>> Email(int id, CancellationToken ct) =>
		Ok(await documents.SendEmailAsync(id, ct));

	[HttpGet("dropdowns/departments")]
	[HasPermission("scorecard.view")]
	public async Task<ActionResult<ApiResponse<List<DropDownDto>>>> GetDepartments(CancellationToken ct) =>
		Ok(await pickers.GetDepartmentsAsync(ScopePolicies.EmployeeRecord, ct));

	[HttpGet("dropdowns/business-units")]
	[HasPermission("scorecard.view")]
	public async Task<ActionResult<ApiResponse<List<DropDownDto>>>> GetBusinessUnits(
		[FromQuery] int departmentId, CancellationToken ct) =>
		Ok(await pickers.GetBusinessUnitsAsync(ScopePolicies.EmployeeRecord, departmentId, ct));

	[HttpGet("dropdowns/employees")]
	[HasPermission("scorecard.view")]
	public async Task<ActionResult<ApiResponse<List<DropDownDto>>>> GetEmployees(
		[FromQuery] int departmentId, [FromQuery, BindRequired] int businessUnitId, CancellationToken ct) =>
		Ok(await pickers.GetEmployeesAsync(ScopePolicies.EmployeeRecord, departmentId, businessUnitId, ct));
}
