using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Models;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.App;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Views;

namespace CAS.CoreTrack.Application.Features.UserAccesses;

/// <summary>
/// app.UserAccess (ADR 0005): which access types a user holds. A user may hold several
/// (App_Schema.sql 2.4); the effective set is their union (CurrentUser).
/// </summary>
public sealed class UserAccessService(
	IUnitOfWork unitOfWork,
	IQueryExecutor executor,
	ICurrentUser currentUser,
	IDataTableBuilder dataTable) : IUserAccessService
{
	private IGenericRepository<UserAccess> Repository => unitOfWork.Repository<UserAccess>();

	/// <summary>
	/// Server-owned. These names reach Dynamic LINQ, so they never come from the client.
	/// Named against UserAccessDto, because the table is built from the projection below.
	///
	/// UserFullName is absent from both lists on purpose: it is concatenated in the
	/// projection, not a column, so sorting or searching it makes EF rebuild the
	/// expression inside ORDER BY / WHERE and throw at materialisation. UserEmail is a
	/// straight column from the user view, so it stands in for searching people by name.
	/// </summary>
	private static readonly DataTableOptions TableOptions = new()
	{
		DefaultSortColumn = "UserEmail",
		SortableColumns = ["UserEmail", "AccessTypeName", "AccessTypeCode", "IsActive", "CreatedAt"],
		SearchableColumns = ["UserEmail", "AccessTypeName", "AccessTypeCode"]
	};

	public async Task<ApiResponse<DataTableResponse<UserAccessDto>>> GetTableAsync(
		DataTableRequest request, CancellationToken ct = default)
	{
		var result = await dataTable.BuildProjectedAsync(ProjectedQuery(), request, TableOptions, ct);

		return ApiResponses.Ok(result);
	}

	/// <summary>
	/// Joins the user view for names; app.UserAccess stores only a bare UserId.
	///
	/// Ordering happens here, on the source columns, rather than on the returned
	/// IQueryable. Ordering the projection instead makes EF rebuild the whole DTO inside
	/// the ORDER BY — including the concatenated UserFullName — which it cannot
	/// translate, and the query then throws at materialisation rather than at compile time.
	/// </summary>
	private IQueryable<UserAccessDto> ProjectedQuery(bool ordered = false)
	{
		var users = unitOfWork.Repository<VwCombinedUserInformation>().Query();
		var types = unitOfWork.Repository<UserAccessType>().Query();

		var rows = from grant in Repository.Query()
				   join user in users on grant.UserId equals user.UserId
				   join type in types on grant.UserAccessTypeId equals type.UserAccessTypeId
				   select new { grant, user, type };

		// By the same columns the concatenation is built from, so the result matches what
		// ordering by UserFullName would have produced.
		if (ordered)
			rows = rows.OrderBy(r => r.user.FirstName).ThenBy(r => r.user.LastName)
				.ThenBy(r => r.type.DisplayOrder ?? int.MaxValue);

		return rows.Select(r => new UserAccessDto
		{
			Id = r.grant.UserAccessId,
			UserId = r.grant.UserId,
			UserFullName = ((r.user.FirstName ?? "") + " " + (r.user.LastName ?? "")).Trim(),
			UserEmail = r.user.UserEmail,
			UserAccessTypeId = r.grant.UserAccessTypeId,
			AccessTypeCode = r.type.AccessTypeCode,
			AccessTypeName = r.type.AccessTypeName,
			IsActive = r.grant.IsActive,
			CreatedAt = r.grant.CreatedAt
		});
	}

	public async Task<ApiResponse<List<UserAccessDto>>> GetAllAsync(CancellationToken ct = default)
	{
		var data = await executor.ToListAsync(ProjectedQuery(ordered: true), ct);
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
		// Every active login: a user may hold several access types, so one who already holds a
		// type can still be given another. CreateAsync refuses a type they already hold.
		var data = await executor.ToListAsync(
			unitOfWork.Repository<VwCombinedUserInformation>().Query()
				.Where(u => u.IsActive)
				.OrderBy(u => u.FirstName).ThenBy(u => u.LastName)
				.Select(u => new DropDownDto(
					u.UserId,
					((u.FirstName ?? "") + " " + (u.LastName ?? "")).Trim() + " (" + u.UserEmail + ")")), ct);

		return ApiResponses.Ok(data);
	}

	public async Task<ApiResponse<UserAccessDto>> CreateAsync(
		CreateUserAccessRequest request, CancellationToken ct = default)
	{
		// Audit M2: a real Admin only, and never for themselves.
		await currentUser.EnsureRealAdminAsync(ct);
		EnsureNotCallersOwnUser(request.UserId, "give yourself");
		await EnsureAccessTypeIsActiveAsync(request.UserAccessTypeId, ct);
		await EnsureLoginExistsAsync(request.UserId, ct);
		await EnsureUserDoesNotHoldTypeAsync(request.UserId, request.UserAccessTypeId, exceptId: null, ct);

		// UserAccessId is an identity; CreatedBy/CreatedAt are stamped by the interceptor.
		var entity = new UserAccess
		{
			UserId = request.UserId,
			UserAccessTypeId = request.UserAccessTypeId,
			IsActive = true
		};

		await Repository.AddAsync(entity, ct);
		await unitOfWork.SaveChangesAsync(ct);

		return await GetByIdAsync(entity.UserAccessId, ct);
	}

	public async Task<ApiResponse<UserAccessDto>> UpdateAsync(
		int id, UpdateUserAccessRequest request, CancellationToken ct = default)
	{
		await currentUser.EnsureRealAdminAsync(ct);

		var entity = await Repository.GetByIdAsync(id, ct)
			?? throw NotFoundException.For(nameof(UserAccess), id);

		if (entity.IsActive && !request.IsActive)
			EnsureNotCallersOwnGrant(entity, "deactivate");

		// Audit M2: reactivating one's own inactive grant is self-granting by another route.
		if (!entity.IsActive && request.IsActive)
			EnsureNotCallersOwnGrant(entity, "reactivate");

		if (entity.UserAccessTypeId != request.UserAccessTypeId)
		{
			EnsureNotCallersOwnGrant(entity, "change");
			await EnsureAccessTypeIsActiveAsync(request.UserAccessTypeId, ct);
			await EnsureUserDoesNotHoldTypeAsync(entity.UserId, request.UserAccessTypeId, exceptId: id, ct);
		}

		entity.UserAccessTypeId = request.UserAccessTypeId;
		entity.IsActive = request.IsActive;

		Repository.Update(entity);
		await unitOfWork.SaveChangesAsync(ct);

		return await GetByIdAsync(id, ct);
	}

	public async Task<ApiResponse> DeleteAsync(int id, CancellationToken ct = default)
	{
		await currentUser.EnsureRealAdminAsync(ct);

		var entity = await Repository.GetByIdAsync(id, ct)
			?? throw NotFoundException.For(nameof(UserAccess), id);

		EnsureNotCallersOwnGrant(entity, "remove");

		// Soft delete (ADR 0002): app.UserAccess has IsActive.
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

	private void EnsureNotCallersOwnUser(int targetUserId, string verb)
	{
		if (currentUser.UserId is { } userId && targetUserId == userId)
			throw new ConflictException(
				$"Cannot {verb} access — it would change your own account's access to this system.");
	}

	/// <summary>Audit M2: a grant must name a real login, or it waits for whoever later gets that id.</summary>
	private async Task EnsureLoginExistsAsync(int userId, CancellationToken ct)
	{
		if (!await unitOfWork.Repository<VwCombinedUserInformation>().ExistsAsync(u => u.UserId == userId, ct))
			throw new ConflictException($"User {userId} is not an existing login.");
	}

	/// <summary>
	/// UQ_UserAccess_User_Type is not filtered (App_Schema.sql 2.4): a user holds each type in one
	/// row, active or not. An inactive row is reactivated by editing it, not by a second create.
	/// </summary>
	private async Task EnsureUserDoesNotHoldTypeAsync(int userId, int accessTypeId, int? exceptId, CancellationToken ct)
	{
		if (await Repository.ExistsAsync(
			g => g.UserId == userId && g.UserAccessTypeId == accessTypeId && g.UserAccessId != exceptId, ct))
			throw new ConflictException(
				$"User {userId} already holds access type {accessTypeId}. Reactivate that grant instead.");
	}

	private async Task EnsureAccessTypeIsActiveAsync(int accessTypeId, CancellationToken ct)
	{
		if (!await unitOfWork.Repository<UserAccessType>()
			.ExistsAsync(t => t.UserAccessTypeId == accessTypeId && t.IsActive, ct))
			throw new ConflictException($"Access type {accessTypeId} does not exist or is inactive.");
	}
}
