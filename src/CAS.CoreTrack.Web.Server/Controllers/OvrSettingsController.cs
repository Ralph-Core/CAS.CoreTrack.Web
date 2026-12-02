using CAS.CoreTrack.Application.Common.Models;
using CAS.CoreTrack.Application.Features.Ovr;
using CAS.CoreTrack.Web.Server.Authorization;
using CAS.CoreTrack.Web.Server.Filters;
using Microsoft.AspNetCore.Mvc;

namespace CAS.CoreTrack.Web.Server.Controllers;

/// <summary>
/// BR-OVR-006: the OVR setup lists and the two cascade maps. Every action carries an <c>ovrsettings.*</c> permission AND the
/// services require the caller's REAL access types to include ADMIN (409 otherwise), so a non-Admin holding an
/// <c>ovrsettings.*</c> code still cannot read or change the setup. No action is <c>[ReadDuringPreview]</c>: an Admin
/// previewing a narrower role is read-only (ADR 0007). The report form reads its options through
/// <c>GET api/violation-reports/cascade</c>, not through these routes.
/// </summary>
[Route("api/ovr-settings")]
public class OvrSettingsController(IOvrSetupService setup, IOvrSetupMapService maps) : ApiControllerBase
{
	// ---- violation types ----

	[HttpGet("violation-types")]
	[NoStore]
	[HasPermission(OvrSettingsPermissions.View)]
	public async Task<ActionResult<ApiResponse<List<OvrViolationTypeDto>>>> GetViolationTypes(CancellationToken ct) =>
		Ok(await setup.GetViolationTypesAsync(ct));

	[HttpGet("violation-types/{id:int}")]
	[NoStore]
	[HasPermission(OvrSettingsPermissions.View)]
	public async Task<ActionResult<ApiResponse<OvrViolationTypeDto>>> GetViolationType(int id, CancellationToken ct) =>
		Ok(await setup.GetViolationTypeAsync(id, ct));

	[HttpPost("violation-types")]
	[HasPermission(OvrSettingsPermissions.Create)]
	public async Task<ActionResult<ApiResponse<OvrViolationTypeDto>>> CreateViolationType(
		[FromBody] CreateOvrViolationTypeRequest request, CancellationToken ct) =>
		Ok(await setup.CreateViolationTypeAsync(request, ct));

	[HttpPut("violation-types/{id:int}")]
	[HasPermission(OvrSettingsPermissions.Edit)]
	public async Task<ActionResult<ApiResponse<OvrViolationTypeDto>>> UpdateViolationType(
		int id, [FromBody] UpdateOvrViolationTypeRequest request, CancellationToken ct) =>
		Ok(await setup.UpdateViolationTypeAsync(id, request, ct));

	[HttpDelete("violation-types/{id:int}")]
	[HasPermission(OvrSettingsPermissions.Delete)]
	public async Task<ActionResult<ApiResponse>> DeleteViolationType(int id, CancellationToken ct) =>
		Ok(await setup.DeleteViolationTypeAsync(id, ct));

	// ---- offense levels ----

	[HttpGet("offense-levels")]
	[NoStore]
	[HasPermission(OvrSettingsPermissions.View)]
	public async Task<ActionResult<ApiResponse<List<OvrOffenseLevelDto>>>> GetOffenseLevels(CancellationToken ct) =>
		Ok(await setup.GetOffenseLevelsAsync(ct));

	[HttpGet("offense-levels/{id:int}")]
	[NoStore]
	[HasPermission(OvrSettingsPermissions.View)]
	public async Task<ActionResult<ApiResponse<OvrOffenseLevelDto>>> GetOffenseLevel(int id, CancellationToken ct) =>
		Ok(await setup.GetOffenseLevelAsync(id, ct));

	[HttpPost("offense-levels")]
	[HasPermission(OvrSettingsPermissions.Create)]
	public async Task<ActionResult<ApiResponse<OvrOffenseLevelDto>>> CreateOffenseLevel(
		[FromBody] CreateOvrOffenseLevelRequest request, CancellationToken ct) =>
		Ok(await setup.CreateOffenseLevelAsync(request, ct));

	[HttpPut("offense-levels/{id:int}")]
	[HasPermission(OvrSettingsPermissions.Edit)]
	public async Task<ActionResult<ApiResponse<OvrOffenseLevelDto>>> UpdateOffenseLevel(
		int id, [FromBody] UpdateOvrOffenseLevelRequest request, CancellationToken ct) =>
		Ok(await setup.UpdateOffenseLevelAsync(id, request, ct));

	[HttpDelete("offense-levels/{id:int}")]
	[HasPermission(OvrSettingsPermissions.Delete)]
	public async Task<ActionResult<ApiResponse>> DeleteOffenseLevel(int id, CancellationToken ct) =>
		Ok(await setup.DeleteOffenseLevelAsync(id, ct));

	// ---- sanction types ----

	[HttpGet("sanction-types")]
	[NoStore]
	[HasPermission(OvrSettingsPermissions.View)]
	public async Task<ActionResult<ApiResponse<List<OvrSanctionTypeDto>>>> GetSanctionTypes(CancellationToken ct) =>
		Ok(await setup.GetSanctionTypesAsync(ct));

	[HttpGet("sanction-types/{id:int}")]
	[NoStore]
	[HasPermission(OvrSettingsPermissions.View)]
	public async Task<ActionResult<ApiResponse<OvrSanctionTypeDto>>> GetSanctionType(int id, CancellationToken ct) =>
		Ok(await setup.GetSanctionTypeAsync(id, ct));

	[HttpPost("sanction-types")]
	[HasPermission(OvrSettingsPermissions.Create)]
	public async Task<ActionResult<ApiResponse<OvrSanctionTypeDto>>> CreateSanctionType(
		[FromBody] CreateOvrSanctionTypeRequest request, CancellationToken ct) =>
		Ok(await setup.CreateSanctionTypeAsync(request, ct));

	[HttpPut("sanction-types/{id:int}")]
	[HasPermission(OvrSettingsPermissions.Edit)]
	public async Task<ActionResult<ApiResponse<OvrSanctionTypeDto>>> UpdateSanctionType(
		int id, [FromBody] UpdateOvrSanctionTypeRequest request, CancellationToken ct) =>
		Ok(await setup.UpdateSanctionTypeAsync(id, request, ct));

	[HttpDelete("sanction-types/{id:int}")]
	[HasPermission(OvrSettingsPermissions.Delete)]
	public async Task<ActionResult<ApiResponse>> DeleteSanctionType(int id, CancellationToken ct) =>
		Ok(await setup.DeleteSanctionTypeAsync(id, ct));

	// ---- offense items (policy violations) ----

	[HttpGet("offense-items")]
	[NoStore]
	[HasPermission(OvrSettingsPermissions.View)]
	public async Task<ActionResult<ApiResponse<List<OvrOffenseItemDto>>>> GetOffenseItems(CancellationToken ct) =>
		Ok(await setup.GetOffenseItemsAsync(ct));

	[HttpGet("offense-items/{id:int}")]
	[NoStore]
	[HasPermission(OvrSettingsPermissions.View)]
	public async Task<ActionResult<ApiResponse<OvrOffenseItemDto>>> GetOffenseItem(int id, CancellationToken ct) =>
		Ok(await setup.GetOffenseItemAsync(id, ct));

	[HttpPost("offense-items")]
	[HasPermission(OvrSettingsPermissions.Create)]
	public async Task<ActionResult<ApiResponse<OvrOffenseItemDto>>> CreateOffenseItem(
		[FromBody] CreateOvrOffenseItemRequest request, CancellationToken ct) =>
		Ok(await setup.CreateOffenseItemAsync(request, ct));

	[HttpPut("offense-items/{id:int}")]
	[HasPermission(OvrSettingsPermissions.Edit)]
	public async Task<ActionResult<ApiResponse<OvrOffenseItemDto>>> UpdateOffenseItem(
		int id, [FromBody] UpdateOvrOffenseItemRequest request, CancellationToken ct) =>
		Ok(await setup.UpdateOffenseItemAsync(id, request, ct));

	[HttpDelete("offense-items/{id:int}")]
	[HasPermission(OvrSettingsPermissions.Delete)]
	public async Task<ActionResult<ApiResponse>> DeleteOffenseItem(int id, CancellationToken ct) =>
		Ok(await setup.DeleteOffenseItemAsync(id, ct));

	// ---- the maps (add = create, remove = delete; a map row has nothing to edit) ----

	[HttpGet("level-map")]
	[NoStore]
	[HasPermission(OvrSettingsPermissions.View)]
	public async Task<ActionResult<ApiResponse<List<OvrLevelMapDto>>>> GetLevelMap(CancellationToken ct) =>
		Ok(await maps.GetLevelMapAsync(ct));

	[HttpPost("level-map")]
	[HasPermission(OvrSettingsPermissions.Create)]
	public async Task<ActionResult<ApiResponse<OvrLevelMapDto>>> AddLevelMap(
		[FromBody] CreateOvrLevelMapRequest request, CancellationToken ct) =>
		Ok(await maps.AddLevelMapAsync(request, ct));

	[HttpDelete("level-map/{mapId:int}")]
	[HasPermission(OvrSettingsPermissions.Delete)]
	public async Task<ActionResult<ApiResponse>> RemoveLevelMap(int mapId, CancellationToken ct) =>
		Ok(await maps.RemoveLevelMapAsync(mapId, ct));

	[HttpGet("sanction-map")]
	[NoStore]
	[HasPermission(OvrSettingsPermissions.View)]
	public async Task<ActionResult<ApiResponse<List<OvrSanctionMapDto>>>> GetSanctionMap(CancellationToken ct) =>
		Ok(await maps.GetSanctionMapAsync(ct));

	[HttpPost("sanction-map")]
	[HasPermission(OvrSettingsPermissions.Create)]
	public async Task<ActionResult<ApiResponse<OvrSanctionMapDto>>> AddSanctionMap(
		[FromBody] CreateOvrSanctionMapRequest request, CancellationToken ct) =>
		Ok(await maps.AddSanctionMapAsync(request, ct));

	[HttpDelete("sanction-map/{mapId:int}")]
	[HasPermission(OvrSettingsPermissions.Delete)]
	public async Task<ActionResult<ApiResponse>> RemoveSanctionMap(int mapId, CancellationToken ct) =>
		Ok(await maps.RemoveSanctionMapAsync(mapId, ct));
}
