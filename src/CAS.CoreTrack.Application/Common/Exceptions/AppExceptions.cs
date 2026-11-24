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
