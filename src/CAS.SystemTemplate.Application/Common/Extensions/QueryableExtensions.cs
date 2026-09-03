using System.Linq.Dynamic.Core;
using CAS.SystemTemplate.Application.Common.Models;

namespace CAS.SystemTemplate.Application.Common.Extensions;

public static class QueryableExtensions
{
	/// <summary>Builds a dynamic-LINQ OR predicate across the searchable columns.
	/// Uses string.Contains directly (not a call that first converts the column to a
	/// string) so EF Core can translate the predicate natively; EF can throw at
	/// query-translation time when a conversion call is added to a non-string member,
	/// so DataTableOptions.SearchableColumns may name string columns only. Adding a
	/// numeric column here will surface as a translation failure at runtime.</summary>
	public static IQueryable<T> ApplySearch<T>(
		this IQueryable<T> query, DataTableRequest request, DataTableOptions options)
	{
		if (string.IsNullOrWhiteSpace(request.Search) || options.SearchableColumns.Length == 0)
			return query;

		// Column names come from DataTableOptions (server-owned), never from the request.
		var predicate = string.Join(" or ",
			options.SearchableColumns.Select(c => $"{c} != null and {c}.Contains(@0)"));

		return query.Where(predicate, request.Search);
	}

	public static IQueryable<T> ApplySort<T>(
		this IQueryable<T> query, DataTableRequest request, DataTableOptions options)
	{
		// The string handed to Dynamic LINQ is the server-owned entry from
		// SortableColumns, never the request's own bytes, so no client-authored text
		// reaches the parser even after a successful case-insensitive match.
		var column = options.SortableColumns.FirstOrDefault(
			c => string.Equals(c, request.SortColumn, StringComparison.OrdinalIgnoreCase))
			?? options.DefaultSortColumn;

		var direction = string.Equals(request.SortDirection, "desc", StringComparison.OrdinalIgnoreCase)
			? "desc"
			: "asc";

		return query.OrderBy($"{column} {direction}");
	}

	public static IQueryable<T> ApplyPaging<T>(this IQueryable<T> query, DataTableRequest request)
	{
		var start = Math.Max(0, request.Start);
		// Over the cap clamps to the cap: a caller asking for 1000 means "as many as
		// you allow", not "give me the default 10".
		var length = request.Length <= 0 ? 10 : Math.Min(request.Length, 500);
		return query.Skip(start).Take(length);
	}
}
