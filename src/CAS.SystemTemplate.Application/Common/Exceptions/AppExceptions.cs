namespace CAS.SystemTemplate.Application.Common.Exceptions;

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

public class ConflictException(string message) : Exception(message);
