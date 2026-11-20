using CAS.CoreTrack.Application.Common.Models;
using CAS.CoreTrack.Application.Features.SavedSignatures;
using CAS.CoreTrack.Web.Server.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CAS.CoreTrack.Web.Server.Controllers;

[Route("api/saved-signatures")]
public class SavedSignaturesController(ISavedSignatureService service) : ApiControllerBase
{
	[HttpGet]
	[HasPermission("savedsignature.view")]
	public async Task<ActionResult<ApiResponse<List<SavedSignatureDto>>>> GetMine(CancellationToken ct) =>
		Ok(await service.GetMineAsync(ct));

	[HttpPost]
	[HasPermission("savedsignature.create")]
	public async Task<ActionResult<ApiResponse<SavedSignatureDto>>> Create(
		[FromBody] CreateSavedSignatureRequest request, CancellationToken ct) =>
		Ok(await service.CreateAsync(request, ct));

	[HttpDelete("{id:int}")]
	[HasPermission("savedsignature.delete")]
	public async Task<ActionResult<ApiResponse>> Delete(int id, CancellationToken ct) =>
		Ok(await service.DeleteAsync(id, ct));
}
