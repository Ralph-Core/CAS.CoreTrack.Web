using System.Text.Json;
using CAS.SystemTemplate.Application.Common.Exceptions;
using CAS.SystemTemplate.Application.Common.Models;

namespace CAS.SystemTemplate.Web.Server.Middleware;

public sealed class ExceptionHandlingMiddleware(
	RequestDelegate next,
	ILogger<ExceptionHandlingMiddleware> logger)
{
	public async Task InvokeAsync(HttpContext context)
	{
		try
		{
			await next(context);
		}
		catch (Exception exception)
		{
			await HandleAsync(context, exception);
		}
	}

	private async Task HandleAsync(HttpContext context, Exception exception)
	{
		var (status, response) = exception switch
		{
			NotFoundException e => (StatusCodes.Status404NotFound, ApiResponses.Fail(e.Message)),
			ValidationException e => (StatusCodes.Status400BadRequest, ApiResponses.Fail(e.Message, e.Errors)),
			ForbiddenException e => (StatusCodes.Status403Forbidden, ApiResponses.Fail(e.Message)),
			ConflictException e => (StatusCodes.Status409Conflict, ApiResponses.Fail(e.Message)),
			_ => (StatusCodes.Status500InternalServerError,
			      ApiResponses.Fail("An unexpected error occurred. Reference: " + context.TraceIdentifier))
		};

		if (status == StatusCodes.Status500InternalServerError)
			logger.LogError(exception, "Unhandled exception on {Method} {Path} ({TraceId})",
				context.Request.Method, context.Request.Path, context.TraceIdentifier);
		else
			logger.LogWarning("{ExceptionType} on {Method} {Path}: {Message}",
				exception.GetType().Name, context.Request.Method, context.Request.Path, exception.Message);

		context.Response.Clear();
		context.Response.StatusCode = status;
		context.Response.ContentType = "application/json";

		await context.Response.WriteAsync(JsonSerializer.Serialize(response,
			new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
	}
}
