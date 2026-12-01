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
/// <item>SQLite: recognised ONLY so the relational test databases exercise this real mapping (CoreTrack runs on SQL
/// Server). Its message names the table and columns, not the index, so the name is resolved from the failing entries'
/// keys and unique indexes over exactly those columns.</item>
/// </list>
/// A PRIMARY KEY violation is never a user race on CoreTrack's IDENTITY tables but a bug, so it is NOT recognised: it
/// stays on the 500 path, logged at Error with the full exception by the middleware.
/// </summary>
internal static partial class UniqueViolations
{
	/// <summary>2627: "Violation of UNIQUE KEY constraint 'X'"; 2601: "... with unique index 'X'".</summary>
	public static readonly IReadOnlySet<int> SqlServerNumbers = new HashSet<int> { 2601, 2627 };

	private const string SqliteMarker = "UNIQUE constraint failed: ";

	/// <summary>
	/// True when <paramref name="exception"/> is a unique-key or unique-index violation (not a primary key);
	/// <paramref name="name"/> is the constraint or index, or null when it cannot be told.
	/// </summary>
	public static bool TryRead(DbUpdateException exception, out string? name)
	{
		name = null;
		switch (FindDbException(exception))
		{
			case SqlException sql:
				return TryReadSqlServer(sql.Number, sql.Message, out name);
			// For the relational tests only (see the class summary).
			case { } db when db.Message.Contains(SqliteMarker, StringComparison.Ordinal):
				var (resolved, primaryKey) = ResolveSqlite(db.Message, exception.Entries.Select(e => e.Metadata));
				name = resolved;
				return !primaryKey;
			default:
				return false;
		}
	}

	/// <summary>The SQL Server half of <see cref="TryRead"/>, by error number and message.</summary>
	public static bool TryReadSqlServer(int number, string message, out string? name)
	{
		name = null;
		if (!SqlServerNumbers.Contains(number)) return false;
		if (message.Contains("PRIMARY KEY constraint", StringComparison.OrdinalIgnoreCase)) return false;

		var parsed = ParseSqlServerName(message);
		if (IsPrimaryKeyName(parsed)) return false;
		name = parsed;
		return true;
	}

	/// <summary>CoreTrack names every primary key PK_&lt;Table&gt; (the mappings' <c>HasName</c>).</summary>
	public static bool IsPrimaryKeyName(string? name) => name?.StartsWith("PK_", StringComparison.OrdinalIgnoreCase) == true;

	/// <summary>The constraint or index name in a SQL Server 2601 / 2627 message, or null when it has none.</summary>
	public static string? ParseSqlServerName(string message)
	{
		var match = SqlServerName().Match(message);
		return match.Success ? match.Groups["name"].Value : null;
	}

	/// <summary>
	/// The primary key or unique index of <paramref name="entityTypes"/> whose table and columns are the ones SQLite
	/// reports ("UNIQUE constraint failed: Table.ColA, Table.ColB"), and whether it is the primary key; (null, false)
	/// when none matches.
	/// </summary>
	public static (string? Name, bool PrimaryKey) ResolveSqlite(string message, IEnumerable<IEntityType> entityTypes)
	{
		var start = message.IndexOf(SqliteMarker, StringComparison.Ordinal) + SqliteMarker.Length;
		var reported = message[start..].TrimEnd('\'', '.', ' ')
			.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
			.Select(c => c.Split('.') is [var table, var column] ? (Table: table, Column: column) : (Table: "", Column: c))
			.ToList();
		if (reported.Count == 0) return (null, false);

		foreach (var type in entityTypes.Distinct())
		{
			if (!string.Equals(type.GetTableName(), reported[0].Table, StringComparison.OrdinalIgnoreCase)) continue;
			var table = StoreObjectIdentifier.Table(type.GetTableName()!, type.GetSchema());
			bool Matches(IEnumerable<IProperty> properties)
			{
				var columns = properties.Select(p => p.GetColumnName(table)).ToList();
				return columns.Count == reported.Count
					&& columns.Zip(reported).All(pair => string.Equals(pair.First, pair.Second.Column, StringComparison.OrdinalIgnoreCase));
			}

			if (type.FindPrimaryKey() is { } key && Matches(key.Properties))
				return (key.GetName(table), true);
			foreach (var index in type.GetIndexes().Where(i => i.IsUnique))
				if (Matches(index.Properties))
					return (index.GetDatabaseName(table), false);
		}

		return (null, false);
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
