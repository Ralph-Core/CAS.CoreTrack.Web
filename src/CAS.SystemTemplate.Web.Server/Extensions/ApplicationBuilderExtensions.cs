using CAS.SystemTemplate.Web.Server.Middleware;

namespace CAS.SystemTemplate.Web.Server.Extensions;

public static class ApplicationBuilderExtensions
{
	public static WebApplication UseWebServerPipeline(this WebApplication app)
	{
		// First in the pipeline, so it catches everything downstream including MVC filters.
		app.UseMiddleware<ExceptionHandlingMiddleware>();

		if (app.Environment.IsDevelopment())
		{
			app.UseSwagger();
			app.UseSwaggerUI();
		}

		app.UseHttpsRedirection();
		app.UseRouting();

		// CORS must precede authentication.
		app.UseCors(ServiceCollectionExtensions.CorsPolicy);
		app.UseAuthentication();
		app.UseAuthorization();

		app.MapControllers();
		app.MapFallbackToFile("/index.html");

		return app;
	}
}
