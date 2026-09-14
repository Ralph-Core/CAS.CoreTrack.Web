using CAS.SystemTemplate.Application.Common.Exceptions;
using CAS.SystemTemplate.Application.Common.Interfaces;
using CAS.SystemTemplate.Application.Common.Models;
using CAS.SystemTemplate.Domain.Entities.CurrentApplication.Tables;
using Mapster;

namespace CAS.SystemTemplate.Application.Features.Categories;

public sealed class CategoryService(
	IUnitOfWork unitOfWork,
	IQueryExecutor executor,
	IDataTableBuilder dataTable) : ICategoryService
{
	private IGenericRepository<Category> Repository => unitOfWork.Repository<Category>();

	/// <summary>Server-owned. These names reach Dynamic LINQ, so they never come from the client.</summary>
	private static readonly DataTableOptions TableOptions = new()
	{
		DefaultSortColumn = "Name",
		SortableColumns = ["Name", "IsActive", "CreatedAt"],
		SearchableColumns = ["Name", "Description"]
	};

	public async Task<ApiResponse<DataTableResponse<CategoryDto>>> GetTableAsync(
		DataTableRequest request, CancellationToken ct = default)
	{
		var result = await dataTable.BuildAsync<Category, CategoryDto>(
			Repository.Query(), request, TableOptions, ct);

		return ApiResponses.Ok(result);
	}

	public async Task<ApiResponse<List<CategoryDto>>> GetAllAsync(CancellationToken ct = default)
	{
		var data = await executor.ToListAsync(
			Repository.Query().OrderBy(c => c.Name).ProjectToType<CategoryDto>(), ct);

		return ApiResponses.Ok(data);
	}

	public async Task<ApiResponse<CategoryDto>> GetByIdAsync(int id, CancellationToken ct = default)
	{
		var data = await executor.FirstOrDefaultAsync(
			Repository.Query().Where(c => c.Id == id).ProjectToType<CategoryDto>(), ct)
			?? throw NotFoundException.For(nameof(Category), id);

		return ApiResponses.Ok(data);
	}

	public async Task<ApiResponse<List<DropDownDto>>> GetDropDownAsync(CancellationToken ct = default)
	{
		var data = await executor.ToListAsync(
			Repository.Query()
				.Where(c => c.IsActive)
				.OrderBy(c => c.Name)
				.Select(c => new DropDownDto(c.Id, c.Name)), ct);

		return ApiResponses.Ok(data);
	}

	public async Task<ApiResponse<CategoryDto>> CreateAsync(
		CreateCategoryRequest request, CancellationToken ct = default)
	{
		// Scoped to active rows, matching the filtered UX_categories_name index, so a
		// deactivated category does not permanently burn its name.
		if (await Repository.ExistsAsync(c => c.Name == request.Name && c.IsActive, ct))
			throw new ConflictException($"A category named '{request.Name}' already exists.");

		var category = new Category
		{
			Name = request.Name,
			Description = request.Description,
			IsActive = true
		};

		// CreatedAt/CreatedBy are stamped by AuditableEntityInterceptor.
		await Repository.AddAsync(category, ct);
		await unitOfWork.SaveChangesAsync(ct);

		return ApiResponses.Ok(category.Adapt<CategoryDto>(), "Category created.");
	}

	public async Task<ApiResponse<CategoryDto>> UpdateAsync(
		int id, UpdateCategoryRequest request, CancellationToken ct = default)
	{
		var category = await Repository.GetByIdAsync(id, ct)
			?? throw NotFoundException.For(nameof(Category), id);

		// Scoped to active rows, matching the filtered UX_categories_name index.
		if (await Repository.ExistsAsync(c => c.Name == request.Name && c.Id != id && c.IsActive, ct))
			throw new ConflictException($"A category named '{request.Name}' already exists.");

		category.Name = request.Name;
		category.Description = request.Description;
		category.IsActive = request.IsActive;

		Repository.Update(category);
		await unitOfWork.SaveChangesAsync(ct);

		return ApiResponses.Ok(category.Adapt<CategoryDto>(), "Category updated.");
	}

	public async Task<ApiResponse> DeleteAsync(int id, CancellationToken ct = default)
	{
		var category = await Repository.GetByIdAsync(id, ct)
			?? throw NotFoundException.For(nameof(Category), id);

		// Soft delete: rows are referenced by items and by historical records.
		category.IsActive = false;

		Repository.Update(category);
		await unitOfWork.SaveChangesAsync(ct);

		return ApiResponses.Ok("Category deactivated.");
	}
}
