using CAS.SystemTemplate.Application.Common.Exceptions;
using CAS.SystemTemplate.Application.Common.Interfaces;
using CAS.SystemTemplate.Application.Common.Models;
using CAS.SystemTemplate.Domain.Entities.CurrentApplication.Tables;
using Mapster;

namespace CAS.SystemTemplate.Application.Features.Items;

public sealed class ItemService(
	IUnitOfWork unitOfWork,
	IQueryExecutor executor,
	IDataTableBuilder dataTable) : IItemService
{
	private IGenericRepository<Item> Repository => unitOfWork.Repository<Item>();

	/// <summary>Server-owned. These names reach Dynamic LINQ, so they never come from the client.</summary>
	private static readonly DataTableOptions TableOptions = new()
	{
		DefaultSortColumn = "Name",
		SortableColumns = ["Name", "UnitPrice", "Quantity", "Status", "CreatedAt"],
		SearchableColumns = ["Name", "Description", "Category.Name"]
	};

	public async Task<ApiResponse<DataTableResponse<ItemDto>>> GetTableAsync(
		DataTableRequest request, int? categoryId, CancellationToken ct = default)
	{
		var query = Repository.Query();

		if (categoryId is > 0)
			query = query.Where(i => i.CategoryId == categoryId);

		var result = await dataTable.BuildAsync<Item, ItemDto>(query, request, TableOptions, ct);
		return ApiResponses.Ok(result);
	}

	public async Task<ApiResponse<ItemDto>> GetByIdAsync(int id, CancellationToken ct = default)
	{
		var data = await executor.FirstOrDefaultAsync(
			Repository.Query().Where(i => i.Id == id).ProjectToType<ItemDto>(), ct)
			?? throw NotFoundException.For(nameof(Item), id);

		return ApiResponses.Ok(data);
	}

	public async Task<ApiResponse<ItemDto>> CreateAsync(
		CreateItemRequest request, CancellationToken ct = default)
	{
		await EnsureCategoryExistsAsync(request.CategoryId, ct);

		var item = new Item
		{
			Name = request.Name,
			Description = request.Description,
			CategoryId = request.CategoryId,
			UnitPrice = request.UnitPrice,
			Quantity = request.Quantity,
			Status = request.Status,
			IsActive = true
		};

		await Repository.AddAsync(item, ct);
		await unitOfWork.SaveChangesAsync(ct);

		return ApiResponses.Ok(await ReadAsync(item.Id, ct), "Item created.");
	}

	public async Task<ApiResponse<ItemDto>> UpdateAsync(
		int id, UpdateItemRequest request, CancellationToken ct = default)
	{
		var item = await Repository.GetByIdAsync(id, ct)
			?? throw NotFoundException.For(nameof(Item), id);

		await EnsureCategoryExistsAsync(request.CategoryId, ct);

		item.Name = request.Name;
		item.Description = request.Description;
		item.CategoryId = request.CategoryId;
		item.UnitPrice = request.UnitPrice;
		item.Quantity = request.Quantity;
		item.Status = request.Status;
		item.IsActive = request.IsActive;

		Repository.Update(item);
		await unitOfWork.SaveChangesAsync(ct);

		return ApiResponses.Ok(await ReadAsync(id, ct), "Item updated.");
	}

	public async Task<ApiResponse> DeleteAsync(int id, CancellationToken ct = default)
	{
		var item = await Repository.GetByIdAsync(id, ct)
			?? throw NotFoundException.For(nameof(Item), id);

		item.IsActive = false;

		Repository.Update(item);
		await unitOfWork.SaveChangesAsync(ct);

		return ApiResponses.Ok("Item deactivated.");
	}

	private async Task EnsureCategoryExistsAsync(int categoryId, CancellationToken ct)
	{
		if (!await unitOfWork.Repository<Category>().ExistsAsync(c => c.Id == categoryId && c.IsActive, ct))
			throw new ConflictException($"Category {categoryId} does not exist or is inactive.");
	}

	// Re-reads through the projection so CategoryName is populated from the join
	// rather than guessed from the tracked entity.
	private async Task<ItemDto> ReadAsync(int id, CancellationToken ct) =>
		await executor.FirstOrDefaultAsync(
			Repository.Query().Where(i => i.Id == id).ProjectToType<ItemDto>(), ct)
		?? throw NotFoundException.For(nameof(Item), id);
}
