using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Records;
using CAS.CoreTrack.Application.Common.Models;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.App;

namespace CAS.CoreTrack.Application.Features.SavedSignatures;

/// <summary>app.EmployeeSavedSignatures: the caller's reusable signatures, at most 3 active.</summary>
public sealed class SavedSignatureService(
	IUnitOfWork unitOfWork,
	IQueryExecutor executor,
	IEmployeeDirectory directory,
	IDateTimeProvider clock) : ISavedSignatureService
{
	public const int MaxActive = 3;

	private IGenericRepository<EmployeeSavedSignature> Repository => unitOfWork.Repository<EmployeeSavedSignature>();

	public async Task<ApiResponse<List<SavedSignatureDto>>> GetMineAsync(CancellationToken ct = default)
	{
		var employeeId = await CurrentEmployeeIdAsync(ct);

		var data = await executor.ToListAsync(
			Repository.Query()
				.Where(s => s.EmployeeId == employeeId && !s.IsDeleted)
				.OrderByDescending(s => s.CreatedAt).ThenByDescending(s => s.SavedSignatureId)
				.Select(s => new SavedSignatureDto { Id = s.SavedSignatureId, Signature = s.Signature, CreatedAt = s.CreatedAt }),
			ct);

		return ApiResponses.Ok(data);
	}

	public async Task<ApiResponse<SavedSignatureDto>> CreateAsync(
		CreateSavedSignatureRequest request, CancellationToken ct = default)
	{
		var employeeId = await CurrentEmployeeIdAsync(ct);

		// BR-SIG-003: deleted rows do not count.
		var active = await executor.CountAsync(
			Repository.Query().Where(s => s.EmployeeId == employeeId && !s.IsDeleted), ct);
		if (active >= MaxActive)
			throw new ConflictException(
				$"You can keep at most {MaxActive} saved signatures. Delete one before adding another.");

		var entity = new EmployeeSavedSignature
		{
			EmployeeId = employeeId,
			Signature = request.Signature,
			IsDeleted = false,
			CreatedAt = clock.Now // D6: not the column default
		};

		await Repository.AddAsync(entity, ct);
		await unitOfWork.SaveChangesAsync(ct);

		return ApiResponses.Ok(
			new SavedSignatureDto { Id = entity.SavedSignatureId, Signature = entity.Signature, CreatedAt = entity.CreatedAt },
			"Signature saved.");
	}

	public async Task<ApiResponse> DeleteAsync(int id, CancellationToken ct = default)
	{
		var employeeId = await CurrentEmployeeIdAsync(ct);

		var entity = await Repository.GetByIdAsync(id, ct);

		// Someone else's, an already deleted one and a missing one all answer alike.
		if (entity is null || entity.EmployeeId != employeeId || entity.IsDeleted)
			throw NotFoundException.For(nameof(EmployeeSavedSignature), id);

		// BR-SIG-007: kept as history.
		entity.IsDeleted = true;
		entity.DeletedAt = clock.Now;
		Repository.Update(entity);
		await unitOfWork.SaveChangesAsync(ct);

		return ApiResponses.Ok("Signature deleted.");
	}

	private async Task<int> CurrentEmployeeIdAsync(CancellationToken ct) =>
		await directory.CurrentEmployeeIdAsync(ct)
		?? throw new ConflictException("Saved signatures belong to employees; this login is not linked to an employee.");
}
