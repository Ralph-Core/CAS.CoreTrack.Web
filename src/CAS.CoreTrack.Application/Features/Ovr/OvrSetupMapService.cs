using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Models;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Ovr;

namespace CAS.CoreTrack.Application.Features.Ovr;

/// <summary>
/// BR-OVR-006: the violation x level map and the violation x level -> sanction map the form cascade reads (BR-OVR-001,
/// BR-OVR-008: the maps are data). Admin only, reads included. Neither table has IsActive or audit columns, so removing
/// a row is a real delete. A pair that still carries offense items or sanction rules cannot be removed (409 naming what
/// depends on it): the composite foreign keys would refuse it, so the service says so first.
/// </summary>
public sealed class OvrSetupMapService(IUnitOfWork unitOfWork, IQueryExecutor executor, ICurrentUser currentUser) : IOvrSetupMapService
{
	private IGenericRepository<OvrViolationOffenseLevelMap> LevelMap => unitOfWork.Repository<OvrViolationOffenseLevelMap>();
	private IGenericRepository<OvrViolationOffenseLevelSanctionMap> SanctionMap => unitOfWork.Repository<OvrViolationOffenseLevelSanctionMap>();

	private IQueryable<OvrLevelMapDto> LevelMapDtos() => LevelMap.Query().Select(m => new OvrLevelMapDto
	{
		MapId = m.MapId,
		ViolationTypeId = m.ViolationTypeId,
		ViolationName = m.ViolationType.ViolationName,
		OffenseLevelId = m.OffenseLevelId,
		OffenseLevelName = m.OffenseLevel.OffenseLevelName
	});

	private IQueryable<OvrSanctionMapDto> SanctionMapDtos() => SanctionMap.Query().Select(m => new OvrSanctionMapDto
	{
		MapId = m.MapId,
		ViolationTypeId = m.ViolationTypeId,
		ViolationName = m.LevelMap.ViolationType.ViolationName,
		OffenseLevelId = m.OffenseLevelId,
		OffenseLevelName = m.LevelMap.OffenseLevel.OffenseLevelName,
		SanctionTypeId = m.SanctionTypeId,
		SanctionName = m.SanctionType.SanctionName
	});

	// ---- violation x level ---------------------------------------------------------------------

	public async Task<ApiResponse<List<OvrLevelMapDto>>> GetLevelMapAsync(CancellationToken ct = default)
	{
		await currentUser.EnsureOvrSetupAdminAsync(ct);
		return ApiResponses.Ok(await executor.ToListAsync(
			LevelMapDtos().OrderBy(m => m.ViolationTypeId).ThenBy(m => m.OffenseLevelId), ct));
	}

	public async Task<ApiResponse<OvrLevelMapDto>> AddLevelMapAsync(CreateOvrLevelMapRequest request, CancellationToken ct = default)
	{
		await currentUser.EnsureOvrSetupAdminAsync(ct);

		// Missing or retired references are 409 (CONVENTIONS), not a foreign-key exception.
		var violation = await unitOfWork.Repository<OvrViolationType>().GetByIdAsync(request.ViolationTypeId, ct);
		if (violation is not { IsActive: true }) throw new ConflictException("The violation is missing or retired.");
		var level = await unitOfWork.Repository<OvrOffenseLevel>().GetByIdAsync(request.OffenseLevelId, ct);
		if (level is not { IsActive: true }) throw new ConflictException("The offense level is missing or retired.");

		if (await LevelMap.ExistsAsync(m => m.ViolationTypeId == request.ViolationTypeId && m.OffenseLevelId == request.OffenseLevelId, ct))
			throw new ConflictException($"'{level.OffenseLevelName}' is already mapped to '{violation.ViolationName}'.");

		var entity = new OvrViolationOffenseLevelMap { ViolationTypeId = request.ViolationTypeId, OffenseLevelId = request.OffenseLevelId };
		await LevelMap.AddAsync(entity, ct);
		await unitOfWork.SaveChangesAsync(ct);

		return ApiResponses.Ok(
			await executor.FirstOrDefaultAsync(LevelMapDtos().Where(m => m.MapId == entity.MapId), ct)
				?? throw NotFoundException.For(nameof(OvrViolationOffenseLevelMap), entity.MapId),
			"Level added to the violation.");
	}

	public async Task<ApiResponse> RemoveLevelMapAsync(int mapId, CancellationToken ct = default)
	{
		await currentUser.EnsureOvrSetupAdminAsync(ct);
		var entity = await LevelMap.GetByIdAsync(mapId, ct) ?? throw NotFoundException.For(nameof(OvrViolationOffenseLevelMap), mapId);

		// Every row counts, retired included: the composite foreign keys do not look at IsActive.
		var items = await executor.CountAsync(unitOfWork.Repository<OvrOffenseItem>().Query()
			.Where(i => i.ViolationTypeId == entity.ViolationTypeId && i.OffenseLevelId == entity.OffenseLevelId), ct);
		var sanctions = await executor.CountAsync(SanctionMap.Query()
			.Where(s => s.ViolationTypeId == entity.ViolationTypeId && s.OffenseLevelId == entity.OffenseLevelId), ct);
		if (items > 0 || sanctions > 0)
			throw new ConflictException(
				$"This violation and level still has {items} offense item(s) and {sanctions} sanction rule(s). Remove or move them first.");

		LevelMap.Remove(entity);
		await unitOfWork.SaveChangesAsync(ct);
		return ApiResponses.Ok("Level removed from the violation.");
	}

	// ---- violation x level -> sanction ---------------------------------------------------------

	public async Task<ApiResponse<List<OvrSanctionMapDto>>> GetSanctionMapAsync(CancellationToken ct = default)
	{
		await currentUser.EnsureOvrSetupAdminAsync(ct);
		return ApiResponses.Ok(await executor.ToListAsync(
			SanctionMapDtos().OrderBy(m => m.ViolationTypeId).ThenBy(m => m.OffenseLevelId).ThenBy(m => m.SanctionTypeId), ct));
	}

	public async Task<ApiResponse<OvrSanctionMapDto>> AddSanctionMapAsync(CreateOvrSanctionMapRequest request, CancellationToken ct = default)
	{
		await currentUser.EnsureOvrSetupAdminAsync(ct);

		var sanction = await unitOfWork.Repository<OvrSanctionType>().GetByIdAsync(request.SanctionTypeId, ct);
		if (sanction is not { IsActive: true }) throw new ConflictException("The sanction is missing or retired.");

		// The composite FK: the (violation, level) pair must be in the violation x level map.
		if (!await LevelMap.ExistsAsync(m => m.ViolationTypeId == request.ViolationTypeId && m.OffenseLevelId == request.OffenseLevelId, ct))
			throw new ConflictException("This level is not mapped to this violation. Add the pair to the violation x level map first.");

		if (await SanctionMap.ExistsAsync(m => m.ViolationTypeId == request.ViolationTypeId
			&& m.OffenseLevelId == request.OffenseLevelId && m.SanctionTypeId == request.SanctionTypeId, ct))
			throw new ConflictException($"'{sanction.SanctionName}' is already offered for this violation and level.");

		var entity = new OvrViolationOffenseLevelSanctionMap
		{
			ViolationTypeId = request.ViolationTypeId, OffenseLevelId = request.OffenseLevelId, SanctionTypeId = request.SanctionTypeId
		};
		await SanctionMap.AddAsync(entity, ct);
		await unitOfWork.SaveChangesAsync(ct);

		return ApiResponses.Ok(
			await executor.FirstOrDefaultAsync(SanctionMapDtos().Where(m => m.MapId == entity.MapId), ct)
				?? throw NotFoundException.For(nameof(OvrViolationOffenseLevelSanctionMap), entity.MapId),
			"Sanction added to the violation and level.");
	}

	public async Task<ApiResponse> RemoveSanctionMapAsync(int mapId, CancellationToken ct = default)
	{
		await currentUser.EnsureOvrSetupAdminAsync(ct);
		var entity = await SanctionMap.GetByIdAsync(mapId, ct) ?? throw NotFoundException.For(nameof(OvrViolationOffenseLevelSanctionMap), mapId);

		SanctionMap.Remove(entity);
		await unitOfWork.SaveChangesAsync(ct);
		return ApiResponses.Ok("Sanction removed from the violation and level.");
	}
}
