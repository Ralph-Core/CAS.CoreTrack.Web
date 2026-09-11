using CAS.SystemTemplate.Application.Common.Exceptions;
using CAS.SystemTemplate.Application.Common.Interfaces;
using CAS.SystemTemplate.Application.Common.Models;
using CAS.SystemTemplate.Domain.Entities.CurrentApplication.Tables;
using CAS.SystemTemplate.Domain.Entities.CurrentApplication.Views;

namespace CAS.SystemTemplate.Application.Features.UserAccesses;

public sealed class UserAccessService(
	IUnitOfWork unitOfWork,
	IQueryExecutor executor,
	ICurrentUser currentUser,
	IDateTimeProvider clock) : IUserAccessService
{
	private IGenericRepository<UserAccess> Repository => unitOfWork.Repository<UserAccess>();

	/// <summary>Joins the user view for names; user_access stores only a bare user_id.</summary>
	private IQueryable<UserAccessDto> ProjectedQuery()
	{
		var users = unitOfWork.Repository<VwCombinedUserInformation>().Query();
		var types = unitOfWork.Repository<UserAccessType>().Query();

		return from grant in Repository.Query()
			   join user in users on grant.UserId equals user.UserId
			   join type in types on grant.UserAccessId equals type.Id
			   select new UserAccessDto(
				   grant.Id,
				   grant.UserId,
				   ((user.FirstName ?? "") + " " + (user.LastName ?? "")).Trim(),
				   user.UserEmail,
				   grant.UserAccessId,
				   type.AccessType,
				   grant.IsActive,
				   grant.CreatedDate);
	}

	public async Task<ApiResponse<List<UserAccessDto>>> GetAllAsync(CancellationToken ct = default)
	{
		var data = await executor.ToListAsync(ProjectedQuery().OrderBy(g => g.UserFullName), ct);
		return ApiResponses.Ok(data);
	}

	public async Task<ApiResponse<UserAccessDto>> GetByIdAsync(int id, CancellationToken ct = default)
	{
		var data = await executor.FirstOrDefaultAsync(ProjectedQuery().Where(g => g.Id == id), ct)
			?? throw NotFoundException.For(nameof(UserAccess), id);

		return ApiResponses.Ok(data);
	}

	public async Task<ApiResponse<List<DropDownDto>>> GetAvailableUsersAsync(CancellationToken ct = default)
	{
		var granted = Repository.Query().Where(g => g.IsActive).Select(g => g.UserId);

		var data = await executor.ToListAsync(
			unitOfWork.Repository<VwCombinedUserInformation>().Query()
				.Where(u => u.IsActive && !granted.Contains(u.UserId))
				.OrderBy(u => u.FirstName).ThenBy(u => u.LastName)
				.Select(u => new DropDownDto(
					u.UserId,
					((u.FirstName ?? "") + " " + (u.LastName ?? "")).Trim() + " (" + u.UserEmail + ")")), ct);

		return ApiResponses.Ok(data);
	}

	public async Task<ApiResponse<UserAccessDto>> CreateAsync(
		CreateUserAccessRequest request, CancellationToken ct = default)
	{
		await EnsureAccessTypeIsActiveAsync(request.UserAccessId, ct);

		// GetLoggedUserAsync takes the first active grant, so a second would make the
		// user's effective role depend on row order.
		if (await Repository.ExistsAsync(g => g.UserId == request.UserId && g.IsActive, ct))
			throw new ConflictException($"User {request.UserId} already has an active access grant.");

		var entity = new UserAccess
		{
			UserId = request.UserId,
			UserAccessId = request.UserAccessId,
			IsActive = true,
			// No audit interceptor on this entity: user_access is not IAuditableEntity.
			CreatedBy = currentUser.UserId ?? 0,
			CreatedDate = clock.Now
		};

		// user_access.id is not an identity column, so the id is assigned here.
		// MAX(id)+1 and the insert share one transaction; a concurrent create is a
		// primary-key violation, which is acceptable for an admin screen.
		await unitOfWork.ExecuteInTransactionAsync(async () =>
		{
			var maxId = await executor.FirstOrDefaultAsync(
				Repository.Query().OrderByDescending(g => g.Id).Select(g => (int?)g.Id), ct);

			entity.Id = (maxId ?? 0) + 1;
			await Repository.AddAsync(entity, ct);
		}, ct);

		return await GetByIdAsync(entity.Id, ct);
	}

	public async Task<ApiResponse<UserAccessDto>> UpdateAsync(
		int id, UpdateUserAccessRequest request, CancellationToken ct = default)
	{
		var entity = await Repository.GetByIdAsync(id, ct)
			?? throw NotFoundException.For(nameof(UserAccess), id);

		if (entity.IsActive && !request.IsActive)
			EnsureNotCallersOwnGrant(entity, "deactivate");

		if (entity.UserAccessId != request.UserAccessId)
			await EnsureAccessTypeIsActiveAsync(request.UserAccessId, ct);

		entity.UserAccessId = request.UserAccessId;
		entity.IsActive = request.IsActive;

		// CreatedBy/CreatedDate are set once on create and never touched here.
		Repository.Update(entity);
		await unitOfWork.SaveChangesAsync(ct);

		return await GetByIdAsync(id, ct);
	}

	public async Task<ApiResponse> DeleteAsync(int id, CancellationToken ct = default)
	{
		var entity = await Repository.GetByIdAsync(id, ct)
			?? throw NotFoundException.For(nameof(UserAccess), id);

		EnsureNotCallersOwnGrant(entity, "remove");

		// Soft delete: user_access has is_active.
		entity.IsActive = false;
		Repository.Update(entity);
		await unitOfWork.SaveChangesAsync(ct);

		return ApiResponses.Ok("Access grant deactivated.");
	}

	private void EnsureNotCallersOwnGrant(UserAccess entity, string verb)
	{
		if (currentUser.UserId is { } userId && entity.UserId == userId)
			throw new ConflictException(
				$"Cannot {verb} this grant — it is your own account's access to this system.");
	}

	private async Task EnsureAccessTypeIsActiveAsync(int accessTypeId, CancellationToken ct)
	{
		if (!await unitOfWork.Repository<UserAccessType>()
			.ExistsAsync(t => t.Id == accessTypeId && t.IsActive, ct))
			throw new ConflictException($"Access type {accessTypeId} does not exist or is inactive.");
	}
}
