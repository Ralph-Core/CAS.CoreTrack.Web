using System.Data.Common;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace CAS.CoreTrack.Infrastructure.Persistence.UnitOfWork;

/// <summary>
/// Tells a save refused by a unique key or unique index apart from every other database error, and names the
/// constraint, so <see cref="UnitOfWork"/> can answer it as a 409 (Plan 06 R5/R6) instead of a 500.
/// <list type="bullet">
/// <item>SQL Server (production): <see cref="SqlException"/> number 2627 (UNIQUE / PRIMARY KEY constraint) or 2601
/// (unique index); the name is read from the message.</item>
/// <item>SQLite (the relational test databases): its message names the table and columns, not the index, so the name
/// is resolved from the failing entries' unique indexes over exactly those columns.</item>
/// </list>
/// </summary>
internal static partial class UniqueViolations
{
	/// <summary>2627: "Violation of UNIQUE KEY constraint 'X'"; 2601: "... with unique index 'X'".</summary>
	public static readonly IReadOnlySet<int> SqlServerNumbers = new HashSet<int> { 2601, 2627 };

	private const string SqliteMarker = "UNIQUE constraint failed: ";

	/// <summary>True when <paramref name="exception"/> is a unique violation; <paramref name="name"/> is the constraint or null.</summary>
	public static bool TryRead(DbUpdateException exception, out string? name)
	{
		name = null;
		switch (FindDbException(exception))
		{
			case SqlException sql when SqlServerNumbers.Contains(sql.Number):
				name = ParseSqlServerName(sql.Message);
				return true;
			case { } db when db.Message.Contains(SqliteMarker, StringComparison.Ordinal):
				name = ResolveSqliteName(db.Message, exception.Entries.Select(e => e.Metadata));
				return true;
			default:
				return false;
		}
	}

	/// <summary>The constraint or index name in a SQL Server 2601 / 2627 message, or null when it has none.</summary>
	public static string? ParseSqlServerName(string message)
	{
		var match = SqlServerName().Match(message);
		return match.Success ? match.Groups["name"].Value : null;
	}

	/// <summary>
	/// The unique index of <paramref name="entityTypes"/> whose table and columns are the ones SQLite reports
	/// ("UNIQUE constraint failed: Table.ColA, Table.ColB"), or null when none matches.
	/// </summary>
	public static string? ResolveSqliteName(string message, IEnumerable<IEntityType> entityTypes)
	{
		var start = message.IndexOf(SqliteMarker, StringComparison.Ordinal) + SqliteMarker.Length;
		var reported = message[start..].TrimEnd('\'', '.', ' ')
			.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
			.Select(c => c.Split('.') is [var table, var column] ? (Table: table, Column: column) : (Table: "", Column: c))
			.ToList();
		if (reported.Count == 0) return null;

		foreach (var type in entityTypes.Distinct())
		{
			if (!string.Equals(type.GetTableName(), reported[0].Table, StringComparison.OrdinalIgnoreCase)) continue;
			var table = StoreObjectIdentifier.Table(type.GetTableName()!, type.GetSchema());
			foreach (var index in type.GetIndexes().Where(i => i.IsUnique))
			{
				var columns = index.Properties.Select(p => p.GetColumnName(table)).ToList();
				if (columns.Count == reported.Count
					&& columns.Zip(reported).All(pair => string.Equals(pair.First, pair.Second.Column, StringComparison.OrdinalIgnoreCase)))
					return index.GetDatabaseName(table);
			}
		}

		return null;
	}

	private static DbException? FindDbException(Exception exception)
	{
		for (var current = exception.InnerException; current is not null; current = current.InnerException)
			if (current is DbException db) return db;
		return null;
	}

	[GeneratedRegex(@"(?:constraint|unique index) '(?<name>[^']+)'", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
	private static partial Regex SqlServerName();
}
