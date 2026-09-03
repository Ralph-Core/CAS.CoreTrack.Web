using CAS.SystemTemplate.Application.Common.Models;

namespace CAS.SystemTemplate.Application.Common.Interfaces;

public interface IDataTableBuilder
{
	/// <summary>The one place server-side paging, sorting, and searching lives.</summary>
	Task<DataTableResponse<TDto>> BuildAsync<TEntity, TDto>(
		IQueryable<TEntity> source,
		DataTableRequest request,
		DataTableOptions options,
		CancellationToken ct = default);
}
