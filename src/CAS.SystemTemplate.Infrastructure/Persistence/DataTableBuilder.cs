using CAS.SystemTemplate.Application.Common.Extensions;
using CAS.SystemTemplate.Application.Common.Interfaces;
using CAS.SystemTemplate.Application.Common.Models;
using Mapster;

namespace CAS.SystemTemplate.Infrastructure.Persistence;

public sealed class DataTableBuilder(IQueryExecutor executor) : IDataTableBuilder
{
	public async Task<DataTableResponse<TDto>> BuildAsync<TEntity, TDto>(
		IQueryable<TEntity> source,
		DataTableRequest request,
		DataTableOptions options,
		CancellationToken ct = default)
	{
		var recordsTotal = await executor.CountAsync(source, ct);

		var filtered = source.ApplySearch(request, options);
		var recordsFiltered = await executor.CountAsync(filtered, ct);

		var page = filtered
			.ApplySort(request, options)
			.ApplyPaging(request)
			.ProjectToType<TDto>();

		var data = await executor.ToListAsync(page, ct);

		return Response(request, recordsTotal, recordsFiltered, data);
	}

	public async Task<DataTableResponse<TDto>> BuildProjectedAsync<TDto>(
		IQueryable<TDto> source,
		DataTableRequest request,
		DataTableOptions options,
		CancellationToken ct = default)
	{
		var recordsTotal = await executor.CountAsync(source, ct);

		var filtered = source.ApplySearch(request, options);
		var recordsFiltered = await executor.CountAsync(filtered, ct);

		// No ProjectToType: the caller already projected, which is the whole point of
		// this overload. Sorting and paging apply to that projection directly.
		var page = filtered
			.ApplySort(request, options)
			.ApplyPaging(request);

		var data = await executor.ToListAsync(page, ct);

		return Response(request, recordsTotal, recordsFiltered, data);
	}

	private static DataTableResponse<TDto> Response<TDto>(
		DataTableRequest request, int recordsTotal, int recordsFiltered, List<TDto> data) =>
		new()
		{
			Draw = request.Draw,
			RecordsTotal = recordsTotal,
			RecordsFiltered = recordsFiltered,
			Data = data
		};
}
