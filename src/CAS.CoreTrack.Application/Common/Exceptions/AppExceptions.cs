namespace CAS.CoreTrack.Application.Common.Exceptions;

public class NotFoundException(string message) : Exception(message)
{
	public static NotFoundException For(string entity, object key) =>
		new($"{entity} with id {key} was not found.");
}

public class ValidationException(IDictionary<string, string[]> errors)
	: Exception("One or more validation errors occurred.")
{
	public IDictionary<string, string[]> Errors { get; } = errors;
}

public class ForbiddenException(string message) : Exception(message);

public class ConflictException : Exception
{
	public ConflictException(string message) : base(message) { }

	/// <summary>Keeps the underlying cause (e.g. a lost concurrency race) for the logs; the client sees only the message.</summary>
	public ConflictException(string message, Exception innerException) : base(message, innerException) { }
}

/// <summary>
/// A save refused by a unique key or unique index of the database (two requests raced past the service's own check).
/// Infrastructure's unit of work raises it (Application never sees EF or the provider); a module that knows the
/// constraint catches it around its save and rethrows its own 409 text (e.g. BR-POL-005). Uncaught, it is a 409 with
/// the generic <see cref="DefaultMessage"/>: the client sees no constraint name, column or key value.
/// </summary>
public sealed class UniqueConstraintException : ConflictException
{
	public const string DefaultMessage =
		"This change conflicts with one saved at the same time, so it was not saved. Reload and try again.";

	public UniqueConstraintException(string? constraintName, Exception innerException)
		: base(DefaultMessage, innerException) => ConstraintName = constraintName;

	/// <summary>The violated constraint or index (e.g. <c>UQ_Acknowledgments_Document_Employee</c>), or null when unknown.</summary>
	public string? ConstraintName { get; }

	/// <summary>True when the violated constraint is <paramref name="name"/> (case-insensitive, as SQL Server names are).</summary>
	public bool Is(string name) => string.Equals(ConstraintName, name, StringComparison.OrdinalIgnoreCase);
}
