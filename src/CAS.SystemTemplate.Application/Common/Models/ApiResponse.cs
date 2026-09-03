namespace CAS.SystemTemplate.Application.Common.Models;

public class ApiResponse
{
	public bool IsSuccess { get; init; } = true;
	public string Message { get; init; } = string.Empty;
	public IDictionary<string, string[]>? Errors { get; init; }
}

public sealed class ApiResponse<T> : ApiResponse
{
	public T? Data { get; init; }
}

public static class ApiResponses
{
	public static ApiResponse<T> Ok<T>(T data, string message = "") =>
		new() { Data = data, Message = message };

	public static ApiResponse Ok(string message = "") =>
		new() { Message = message };

	public static ApiResponse Fail(string message, IDictionary<string, string[]>? errors = null) =>
		new() { IsSuccess = false, Message = message, Errors = errors };
}
