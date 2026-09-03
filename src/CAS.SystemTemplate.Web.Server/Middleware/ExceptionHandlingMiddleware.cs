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
			// Response.Clear() throws InvalidOperationException once headers are on the
			// wire - which is exactly what a query-translation failure surfacing mid-write
			// on a large table response looks like. No envelope can be written at that
			// point, so log and rethrow instead of throwing from inside the handler.
			if (context.Response.HasStarted)
			{
				logger.LogError(exception,
					"Response already started; cannot write error envelope for {Method} {Path} ({TraceId})",
					context.Request.Method, context.Request.Path, context.TraceIdentifier);
				throw;
			}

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
