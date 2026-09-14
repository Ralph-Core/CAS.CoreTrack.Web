using CAS.SystemTemplate.Application.Common.Models;

namespace CAS.SystemTemplate.Application.Common.Interfaces;

public interface IDataTableBuilder
{
	/// <summary>The one place server-side paging, sorting, and searching lives.
	/// Sorts and searches the entity, then projects with Mapster.</summary>
	Task<DataTableResponse<TDto>> BuildAsync<TEntity, TDto>(
		IQueryable<TEntity> source,
		DataTableRequest request,
		DataTableOptions options,
		CancellationToken ct = default);

	/// <summary>
	/// For a feature whose DTO is a hand-built projection Mapster cannot derive — a join
	/// across tables, or a correlated count. The caller projects; this sorts, searches and
	/// pages what it is given.
	/// </summary>
	/// <remarks>
	/// Sorting and searching here run against the <typeparamref name="TDto"/>'s own members,
	/// so <see cref="DataTableOptions"/> must name DTO properties rather than entity columns.
	/// A member the database cannot compute — a concatenation such as UserFullName, for
	/// instance — will not translate and throws when the query materialises, so name only
	/// columns the projection carries straight through from a table.
	/// </remarks>
	Task<DataTableResponse<TDto>> BuildProjectedAsync<TDto>(
		IQueryable<TDto> source,
		DataTableRequest request,
		DataTableOptions options,
		CancellationToken ct = default);
}
