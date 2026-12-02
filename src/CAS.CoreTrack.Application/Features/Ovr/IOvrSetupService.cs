using CAS.CoreTrack.Application.Common.Models;

namespace CAS.CoreTrack.Application.Features.Ovr;

/// <summary>BR-OVR-006: the OVR setup lists, Admin only. A delete retires the row (IsActive = 0, ADR 0002).</summary>
public interface IOvrSetupService
{
	Task<ApiResponse<List<OvrViolationTypeDto>>> GetViolationTypesAsync(CancellationToken ct = default);
	Task<ApiResponse<OvrViolationTypeDto>> GetViolationTypeAsync(int id, CancellationToken ct = default);
	Task<ApiResponse<OvrViolationTypeDto>> CreateViolationTypeAsync(CreateOvrViolationTypeRequest request, CancellationToken ct = default);
	Task<ApiResponse<OvrViolationTypeDto>> UpdateViolationTypeAsync(int id, UpdateOvrViolationTypeRequest request, CancellationToken ct = default);
	Task<ApiResponse> DeleteViolationTypeAsync(int id, CancellationToken ct = default);

	Task<ApiResponse<List<OvrOffenseLevelDto>>> GetOffenseLevelsAsync(CancellationToken ct = default);
	Task<ApiResponse<OvrOffenseLevelDto>> GetOffenseLevelAsync(int id, CancellationToken ct = default);
	Task<ApiResponse<OvrOffenseLevelDto>> CreateOffenseLevelAsync(CreateOvrOffenseLevelRequest request, CancellationToken ct = default);
	Task<ApiResponse<OvrOffenseLevelDto>> UpdateOffenseLevelAsync(int id, UpdateOvrOffenseLevelRequest request, CancellationToken ct = default);
	Task<ApiResponse> DeleteOffenseLevelAsync(int id, CancellationToken ct = default);

	Task<ApiResponse<List<OvrSanctionTypeDto>>> GetSanctionTypesAsync(CancellationToken ct = default);
	Task<ApiResponse<OvrSanctionTypeDto>> GetSanctionTypeAsync(int id, CancellationToken ct = default);
	Task<ApiResponse<OvrSanctionTypeDto>> CreateSanctionTypeAsync(CreateOvrSanctionTypeRequest request, CancellationToken ct = default);
	Task<ApiResponse<OvrSanctionTypeDto>> UpdateSanctionTypeAsync(int id, UpdateOvrSanctionTypeRequest request, CancellationToken ct = default);
	Task<ApiResponse> DeleteSanctionTypeAsync(int id, CancellationToken ct = default);

	Task<ApiResponse<List<OvrOffenseItemDto>>> GetOffenseItemsAsync(CancellationToken ct = default);
	Task<ApiResponse<OvrOffenseItemDto>> GetOffenseItemAsync(int id, CancellationToken ct = default);
	Task<ApiResponse<OvrOffenseItemDto>> CreateOffenseItemAsync(CreateOvrOffenseItemRequest request, CancellationToken ct = default);
	Task<ApiResponse<OvrOffenseItemDto>> UpdateOffenseItemAsync(int id, UpdateOvrOffenseItemRequest request, CancellationToken ct = default);
	Task<ApiResponse> DeleteOffenseItemAsync(int id, CancellationToken ct = default);
}

/// <summary>BR-OVR-006: the two maps the cascade reads (violation x level, and violation x level -> sanction), Admin only.</summary>
public interface IOvrSetupMapService
{
	Task<ApiResponse<List<OvrLevelMapDto>>> GetLevelMapAsync(CancellationToken ct = default);
	Task<ApiResponse<OvrLevelMapDto>> AddLevelMapAsync(CreateOvrLevelMapRequest request, CancellationToken ct = default);
	Task<ApiResponse> RemoveLevelMapAsync(int mapId, CancellationToken ct = default);

	Task<ApiResponse<List<OvrSanctionMapDto>>> GetSanctionMapAsync(CancellationToken ct = default);
	Task<ApiResponse<OvrSanctionMapDto>> AddSanctionMapAsync(CreateOvrSanctionMapRequest request, CancellationToken ct = default);
	Task<ApiResponse> RemoveSanctionMapAsync(int mapId, CancellationToken ct = default);
}
