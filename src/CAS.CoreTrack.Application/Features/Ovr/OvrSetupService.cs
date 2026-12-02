using System.Linq.Expressions;
using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Models;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Ovr;

namespace CAS.CoreTrack.Application.Features.Ovr;

/// <summary>
/// BR-OVR-006: the OVR setup lists (violation types, offense levels, sanction types, offense items). Admin only
/// (<see cref="OvrSetupAccess"/>, on every call, reads included: the report form reads its options through
/// <c>GET /cascade</c>, not through these). Codes are required, trimmed and unique across ALL rows, retired ones
/// included, because the deployed unique constraints are not filtered by IsActive. A delete retires the row
/// (IsActive = 0, ADR 0002); an edit with <c>IsActive = true</c> reactivates it. Audit columns are stamped by the
/// interceptor (Manila time, HRIS employee id).
/// </summary>
public sealed class OvrSetupService(IUnitOfWork unitOfWork, IQueryExecutor executor, ICurrentUser currentUser) : IOvrSetupService
{
	private IGenericRepository<OvrViolationType> Violations => unitOfWork.Repository<OvrViolationType>();
	private IGenericRepository<OvrOffenseLevel> Levels => unitOfWork.Repository<OvrOffenseLevel>();
	private IGenericRepository<OvrSanctionType> Sanctions => unitOfWork.Repository<OvrSanctionType>();
	private IGenericRepository<OvrOffenseItem> Items => unitOfWork.Repository<OvrOffenseItem>();

	private static readonly Expression<Func<OvrViolationType, OvrViolationTypeDto>> ViolationDto = v => new OvrViolationTypeDto
	{
		Id = v.ViolationTypeId, Code = v.ViolationTypeCode, Name = v.ViolationName, Description = v.Description,
		RequiresExplanation = v.RequiresExplanation, DisplayOrder = v.DisplayOrder, IsActive = v.IsActive
	};

	private static readonly Expression<Func<OvrOffenseLevel, OvrOffenseLevelDto>> LevelDto = l => new OvrOffenseLevelDto
	{
		Id = l.OffenseLevelId, Code = l.OffenseLevelCode, Name = l.OffenseLevelName, DisplayOrder = l.DisplayOrder, IsActive = l.IsActive
	};

	private static readonly Expression<Func<OvrSanctionType, OvrSanctionTypeDto>> SanctionDto = s => new OvrSanctionTypeDto
	{
		Id = s.SanctionTypeId, Code = s.SanctionCode, Name = s.SanctionName, Description = s.Description,
		DisplayOrder = s.DisplayOrder, IsActive = s.IsActive
	};

	private static readonly Expression<Func<OvrOffenseItem, OvrOffenseItemDto>> ItemDto = i => new OvrOffenseItemDto
	{
		Id = i.OffenseItemId, ViolationTypeId = i.ViolationTypeId, ViolationName = i.ViolationType!.ViolationName,
		OffenseLevelId = i.OffenseLevelId, OffenseLevelName = i.OffenseLevel!.OffenseLevelName, Code = i.OffenseCode,
		Name = i.OffenseName, Description = i.Description, RequiresExplanation = i.RequiresExplanation,
		DisplayOrder = i.DisplayOrder, IsActive = i.IsActive
	};

	// ---- violation types ---------------------------------------------------------------------

	public async Task<ApiResponse<List<OvrViolationTypeDto>>> GetViolationTypesAsync(CancellationToken ct = default)
	{
		await currentUser.EnsureOvrSetupAdminAsync(ct);
		return ApiResponses.Ok(await executor.ToListAsync(
			Violations.Query().OrderBy(v => v.DisplayOrder ?? int.MaxValue).ThenBy(v => v.ViolationTypeId).Select(ViolationDto), ct));
	}

	public async Task<ApiResponse<OvrViolationTypeDto>> GetViolationTypeAsync(int id, CancellationToken ct = default)
	{
		await currentUser.EnsureOvrSetupAdminAsync(ct);
		return ApiResponses.Ok(await ReadViolationAsync(id, ct));
	}

	public async Task<ApiResponse<OvrViolationTypeDto>> CreateViolationTypeAsync(CreateOvrViolationTypeRequest request, CancellationToken ct = default)
	{
		await currentUser.EnsureOvrSetupAdminAsync(ct);
		var code = request.Code.Trim();
		await EnsureCodeFreeAsync(Violations, e => e.ViolationTypeCode.ToUpper() == code.ToUpper(), e => e.IsActive, "violation type", code, ct);

		var entity = new OvrViolationType
		{
			ViolationTypeCode = code, ViolationName = request.Name.Trim(), Description = Clean(request.Description),
			RequiresExplanation = request.RequiresExplanation, DisplayOrder = request.DisplayOrder, IsActive = true
		};
		await Violations.AddAsync(entity, ct);
		await unitOfWork.SaveChangesAsync(ct);

		return ApiResponses.Ok(await ReadViolationAsync(entity.ViolationTypeId, ct), "Violation type created.");
	}

	public async Task<ApiResponse<OvrViolationTypeDto>> UpdateViolationTypeAsync(int id, UpdateOvrViolationTypeRequest request, CancellationToken ct = default)
	{
		await currentUser.EnsureOvrSetupAdminAsync(ct);
		var entity = await Violations.GetByIdAsync(id, ct) ?? throw NotFoundException.For(nameof(OvrViolationType), id);
		var code = request.Code.Trim();
		await EnsureCodeFreeAsync(Violations, e => e.ViolationTypeCode.ToUpper() == code.ToUpper() && e.ViolationTypeId != id,
			e => e.IsActive, "violation type", code, ct);

		entity.ViolationTypeCode = code;
		entity.ViolationName = request.Name.Trim();
		entity.Description = Clean(request.Description);
		entity.RequiresExplanation = request.RequiresExplanation;
		entity.DisplayOrder = request.DisplayOrder;
		entity.IsActive = request.IsActive;
		Violations.Update(entity);
		await unitOfWork.SaveChangesAsync(ct);

		return ApiResponses.Ok(await ReadViolationAsync(id, ct), "Violation type updated.");
	}

	public async Task<ApiResponse> DeleteViolationTypeAsync(int id, CancellationToken ct = default)
	{
		await currentUser.EnsureOvrSetupAdminAsync(ct);
		var entity = await Violations.GetByIdAsync(id, ct) ?? throw NotFoundException.For(nameof(OvrViolationType), id);
		entity.IsActive = false; // ADR 0002: retired, never hard-deleted.
		Violations.Update(entity);
		await unitOfWork.SaveChangesAsync(ct);
		return ApiResponses.Ok("Violation type retired.");
	}

	private async Task<OvrViolationTypeDto> ReadViolationAsync(int id, CancellationToken ct) =>
		await executor.FirstOrDefaultAsync(Violations.Query().Where(v => v.ViolationTypeId == id).Select(ViolationDto), ct)
		?? throw NotFoundException.For(nameof(OvrViolationType), id);

	// ---- offense levels ----------------------------------------------------------------------

	public async Task<ApiResponse<List<OvrOffenseLevelDto>>> GetOffenseLevelsAsync(CancellationToken ct = default)
	{
		await currentUser.EnsureOvrSetupAdminAsync(ct);
		return ApiResponses.Ok(await executor.ToListAsync(
			Levels.Query().OrderBy(l => l.DisplayOrder ?? int.MaxValue).ThenBy(l => l.OffenseLevelId).Select(LevelDto), ct));
	}

	public async Task<ApiResponse<OvrOffenseLevelDto>> GetOffenseLevelAsync(int id, CancellationToken ct = default)
	{
		await currentUser.EnsureOvrSetupAdminAsync(ct);
		return ApiResponses.Ok(await ReadLevelAsync(id, ct));
	}

	public async Task<ApiResponse<OvrOffenseLevelDto>> CreateOffenseLevelAsync(CreateOvrOffenseLevelRequest request, CancellationToken ct = default)
	{
		await currentUser.EnsureOvrSetupAdminAsync(ct);
		var code = request.Code.Trim();
		await EnsureCodeFreeAsync(Levels, e => e.OffenseLevelCode.ToUpper() == code.ToUpper(), e => e.IsActive, "offense level", code, ct);

		var entity = new OvrOffenseLevel
		{
			OffenseLevelCode = code, OffenseLevelName = request.Name.Trim(), DisplayOrder = request.DisplayOrder, IsActive = true
		};
		await Levels.AddAsync(entity, ct);
		await unitOfWork.SaveChangesAsync(ct);

		return ApiResponses.Ok(await ReadLevelAsync(entity.OffenseLevelId, ct), "Offense level created.");
	}

	public async Task<ApiResponse<OvrOffenseLevelDto>> UpdateOffenseLevelAsync(int id, UpdateOvrOffenseLevelRequest request, CancellationToken ct = default)
	{
		await currentUser.EnsureOvrSetupAdminAsync(ct);
		var entity = await Levels.GetByIdAsync(id, ct) ?? throw NotFoundException.For(nameof(OvrOffenseLevel), id);
		var code = request.Code.Trim();
		await EnsureCodeFreeAsync(Levels, e => e.OffenseLevelCode.ToUpper() == code.ToUpper() && e.OffenseLevelId != id,
			e => e.IsActive, "offense level", code, ct);

		entity.OffenseLevelCode = code;
		entity.OffenseLevelName = request.Name.Trim();
		entity.DisplayOrder = request.DisplayOrder;
		entity.IsActive = request.IsActive;
		Levels.Update(entity);
		await unitOfWork.SaveChangesAsync(ct);

		return ApiResponses.Ok(await ReadLevelAsync(id, ct), "Offense level updated.");
	}

	public async Task<ApiResponse> DeleteOffenseLevelAsync(int id, CancellationToken ct = default)
	{
		await currentUser.EnsureOvrSetupAdminAsync(ct);
		var entity = await Levels.GetByIdAsync(id, ct) ?? throw NotFoundException.For(nameof(OvrOffenseLevel), id);
		entity.IsActive = false;
		Levels.Update(entity);
		await unitOfWork.SaveChangesAsync(ct);
		return ApiResponses.Ok("Offense level retired.");
	}

	private async Task<OvrOffenseLevelDto> ReadLevelAsync(int id, CancellationToken ct) =>
		await executor.FirstOrDefaultAsync(Levels.Query().Where(l => l.OffenseLevelId == id).Select(LevelDto), ct)
		?? throw NotFoundException.For(nameof(OvrOffenseLevel), id);

	// ---- sanction types ----------------------------------------------------------------------

	public async Task<ApiResponse<List<OvrSanctionTypeDto>>> GetSanctionTypesAsync(CancellationToken ct = default)
	{
		await currentUser.EnsureOvrSetupAdminAsync(ct);
		return ApiResponses.Ok(await executor.ToListAsync(
			Sanctions.Query().OrderBy(s => s.DisplayOrder ?? int.MaxValue).ThenBy(s => s.SanctionTypeId).Select(SanctionDto), ct));
	}

	public async Task<ApiResponse<OvrSanctionTypeDto>> GetSanctionTypeAsync(int id, CancellationToken ct = default)
	{
		await currentUser.EnsureOvrSetupAdminAsync(ct);
		return ApiResponses.Ok(await ReadSanctionAsync(id, ct));
	}

	public async Task<ApiResponse<OvrSanctionTypeDto>> CreateSanctionTypeAsync(CreateOvrSanctionTypeRequest request, CancellationToken ct = default)
	{
		await currentUser.EnsureOvrSetupAdminAsync(ct);
		var code = request.Code.Trim();
		await EnsureCodeFreeAsync(Sanctions, e => e.SanctionCode.ToUpper() == code.ToUpper(), e => e.IsActive, "sanction type", code, ct);

		var entity = new OvrSanctionType
		{
			SanctionCode = code, SanctionName = request.Name.Trim(), Description = Clean(request.Description),
			DisplayOrder = request.DisplayOrder, IsActive = true
		};
		await Sanctions.AddAsync(entity, ct);
		await unitOfWork.SaveChangesAsync(ct);

		return ApiResponses.Ok(await ReadSanctionAsync(entity.SanctionTypeId, ct), "Sanction type created.");
	}

	public async Task<ApiResponse<OvrSanctionTypeDto>> UpdateSanctionTypeAsync(int id, UpdateOvrSanctionTypeRequest request, CancellationToken ct = default)
	{
		await currentUser.EnsureOvrSetupAdminAsync(ct);
		var entity = await Sanctions.GetByIdAsync(id, ct) ?? throw NotFoundException.For(nameof(OvrSanctionType), id);
		var code = request.Code.Trim();
		await EnsureCodeFreeAsync(Sanctions, e => e.SanctionCode.ToUpper() == code.ToUpper() && e.SanctionTypeId != id,
			e => e.IsActive, "sanction type", code, ct);

		entity.SanctionCode = code;
		entity.SanctionName = request.Name.Trim();
		entity.Description = Clean(request.Description);
		entity.DisplayOrder = request.DisplayOrder;
		entity.IsActive = request.IsActive;
		Sanctions.Update(entity);
		await unitOfWork.SaveChangesAsync(ct);

		return ApiResponses.Ok(await ReadSanctionAsync(id, ct), "Sanction type updated.");
	}

	public async Task<ApiResponse> DeleteSanctionTypeAsync(int id, CancellationToken ct = default)
	{
		await currentUser.EnsureOvrSetupAdminAsync(ct);
		var entity = await Sanctions.GetByIdAsync(id, ct) ?? throw NotFoundException.For(nameof(OvrSanctionType), id);
		entity.IsActive = false;
		Sanctions.Update(entity);
		await unitOfWork.SaveChangesAsync(ct);
		return ApiResponses.Ok("Sanction type retired.");
	}

	private async Task<OvrSanctionTypeDto> ReadSanctionAsync(int id, CancellationToken ct) =>
		await executor.FirstOrDefaultAsync(Sanctions.Query().Where(s => s.SanctionTypeId == id).Select(SanctionDto), ct)
		?? throw NotFoundException.For(nameof(OvrSanctionType), id);

	// ---- offense items -----------------------------------------------------------------------

	public async Task<ApiResponse<List<OvrOffenseItemDto>>> GetOffenseItemsAsync(CancellationToken ct = default)
	{
		await currentUser.EnsureOvrSetupAdminAsync(ct);
		return ApiResponses.Ok(await executor.ToListAsync(
			Items.Query().OrderBy(i => i.DisplayOrder ?? int.MaxValue).ThenBy(i => i.OffenseItemId).Select(ItemDto), ct));
	}

	public async Task<ApiResponse<OvrOffenseItemDto>> GetOffenseItemAsync(int id, CancellationToken ct = default)
	{
		await currentUser.EnsureOvrSetupAdminAsync(ct);
		return ApiResponses.Ok(await ReadItemAsync(id, ct));
	}

	public async Task<ApiResponse<OvrOffenseItemDto>> CreateOffenseItemAsync(CreateOvrOffenseItemRequest request, CancellationToken ct = default)
	{
		await currentUser.EnsureOvrSetupAdminAsync(ct);
		await EnsureItemPlacementAsync(request.ViolationTypeId, request.OffenseLevelId, request.RequiresExplanation, current: null, ct);
		await EnsureItemCodeFreeAsync(request.ViolationTypeId, request.OffenseLevelId, request.Code.Trim(), exceptId: null, ct);

		var entity = new OvrOffenseItem
		{
			ViolationTypeId = request.ViolationTypeId, OffenseLevelId = request.OffenseLevelId, OffenseCode = request.Code.Trim(),
			OffenseName = request.Name.Trim(), Description = Clean(request.Description),
			RequiresExplanation = request.RequiresExplanation, DisplayOrder = request.DisplayOrder, IsActive = true
		};
		await Items.AddAsync(entity, ct);
		await unitOfWork.SaveChangesAsync(ct);

		return ApiResponses.Ok(await ReadItemAsync(entity.OffenseItemId, ct), "Offense item created.");
	}

	public async Task<ApiResponse<OvrOffenseItemDto>> UpdateOffenseItemAsync(int id, UpdateOvrOffenseItemRequest request, CancellationToken ct = default)
	{
		await currentUser.EnsureOvrSetupAdminAsync(ct);
		var entity = await Items.GetByIdAsync(id, ct) ?? throw NotFoundException.For(nameof(OvrOffenseItem), id);
		await EnsureItemPlacementAsync(request.ViolationTypeId, request.OffenseLevelId, request.RequiresExplanation, entity, ct);
		await EnsureItemCodeFreeAsync(request.ViolationTypeId, request.OffenseLevelId, request.Code.Trim(), id, ct);

		entity.ViolationTypeId = request.ViolationTypeId;
		entity.OffenseLevelId = request.OffenseLevelId;
		entity.OffenseCode = request.Code.Trim();
		entity.OffenseName = request.Name.Trim();
		entity.Description = Clean(request.Description);
		entity.RequiresExplanation = request.RequiresExplanation;
		entity.DisplayOrder = request.DisplayOrder;
		entity.IsActive = request.IsActive;
		Items.Update(entity);
		await unitOfWork.SaveChangesAsync(ct);

		return ApiResponses.Ok(await ReadItemAsync(id, ct), "Offense item updated.");
	}

	public async Task<ApiResponse> DeleteOffenseItemAsync(int id, CancellationToken ct = default)
	{
		await currentUser.EnsureOvrSetupAdminAsync(ct);
		var entity = await Items.GetByIdAsync(id, ct) ?? throw NotFoundException.For(nameof(OvrOffenseItem), id);
		entity.IsActive = false;
		Items.Update(entity);
		await unitOfWork.SaveChangesAsync(ct);
		return ApiResponses.Ok("Offense item retired.");
	}

	private async Task<OvrOffenseItemDto> ReadItemAsync(int id, CancellationToken ct) =>
		await executor.FirstOrDefaultAsync(Items.Query().Where(i => i.OffenseItemId == id).Select(ItemDto), ct)
		?? throw NotFoundException.For(nameof(OvrOffenseItem), id);

	/// <summary>
	/// BR-OVR-006: where an item sits. The level must exist and be available; a violation is required unless the item is
	/// a level's "Others" item (RequiresExplanation), and when set it must exist, be available, and form a pair with the
	/// level in ovr.ViolationOffenseLevelMap (the composite FK of the cascade), refused as 409 here rather than as a
	/// foreign-key exception. A reference the item already holds (an edit that leaves it unchanged) is not re-checked
	/// for "available": the row may be retired and still be edited or reactivated.
	/// </summary>
	private async Task EnsureItemPlacementAsync(int? violationTypeId, int levelId, bool requiresExplanation, OvrOffenseItem? current, CancellationToken ct)
	{
		var levelUnchanged = current?.OffenseLevelId == levelId;
		var level = await Levels.GetByIdAsync(levelId, ct);
		if (level is null || (!level.IsActive && !levelUnchanged))
			throw new ConflictException("The offense level is missing or retired.");

		if (violationTypeId is null)
		{
			if (!requiresExplanation)
				throw new ConflictException("Choose the violation this item belongs to (only an \"Others\" item that asks for an explanation has none).");
			return;
		}

		var violation = await Violations.GetByIdAsync(violationTypeId.Value, ct);
		if (violation is null || (!violation.IsActive && current?.ViolationTypeId != violationTypeId))
			throw new ConflictException("The violation is missing or retired.");

		if (!await unitOfWork.Repository<OvrViolationOffenseLevelMap>()
			.ExistsAsync(m => m.ViolationTypeId == violationTypeId && m.OffenseLevelId == levelId, ct))
			throw new ConflictException($"'{level.OffenseLevelName}' is not mapped to '{violation.ViolationName}'. Add the pair to the violation x level map first.");
	}

	/// <summary>BR-OVR-006: the code is unique within its violation + level, retired rows included (UQ_OffenseItems_Violation_Level_Code).</summary>
	private Task EnsureItemCodeFreeAsync(int? violationTypeId, int levelId, string code, int? exceptId, CancellationToken ct) =>
		EnsureCodeFreeAsync(Items,
			e => e.OffenseCode.ToUpper() == code.ToUpper() && e.ViolationTypeId == violationTypeId && e.OffenseLevelId == levelId
				&& e.OffenseItemId != exceptId,
			e => e.IsActive, "offense item", code, ct, " under that violation and level");

	// ---- shared ------------------------------------------------------------------------------

	/// <summary>
	/// BR-OVR-006: 409 with a clear message when another row (active or retired) holds the code, never a SQL exception.
	/// </summary>
	private static async Task EnsureCodeFreeAsync<T>(IGenericRepository<T> repository, Expression<Func<T, bool>> sameCode,
		Func<T, bool> isActive, string what, string code, CancellationToken ct, string scope = "") where T : class
	{
		var rows = await repository.FindAsync(sameCode, ct);
		if (rows.Count == 0) return;

		throw new ConflictException(rows.Any(isActive)
			? $"A {what} with code '{code}' already exists{scope}."
			: $"Code '{code}' belongs to a retired {what}{scope} and cannot be reused.");
	}

	private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
