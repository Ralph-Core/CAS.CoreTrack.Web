namespace CAS.SystemTemplate.Application.Common.Models;

/// <summary>Client-supplied. Every value here is untrusted.</summary>
public class DataTableRequest
{
	public int Draw { get; set; } = 1;
	public int Start { get; set; }
	public int Length { get; set; } = 10;
	public string? Search { get; set; }
	public string? SortColumn { get; set; }
	public string SortDirection { get; set; } = "asc";
}

/// <summary>Server-supplied. Names here reach System.Linq.Dynamic.Core, so they
/// must never originate from the request.</summary>
public sealed class DataTableOptions
{
	public required string DefaultSortColumn { get; init; }
	public string[] SortableColumns { get; init; } = [];
	public string[] SearchableColumns { get; init; } = [];
}

public sealed class DataTableResponse<T>
{
	public int Draw { get; set; }
	public int RecordsTotal { get; set; }
	public int RecordsFiltered { get; set; }
	public IReadOnlyList<T> Data { get; set; } = [];
}
