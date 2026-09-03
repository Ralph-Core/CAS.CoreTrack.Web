using System.Text.Json.Serialization;
using CAS.SystemTemplate.Application.Common.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.IdentityModel.Tokens;

namespace CAS.SystemTemplate.Web.Server.Extensions;

public static class ServiceCollectionExtensions
{
	public const string CorsPolicy = "AllowSpaClient";

	/// <summary>Configuration key holding the origins CORS accepts outside Development.
	/// A deployed project must populate it; an absent or empty array allows no origin.</summary>
	private const string AllowedOriginsKey = "Cors:AllowedOrigins";

	public static IServiceCollection AddWebServer(
		this IServiceCollection services, IConfiguration configuration, IWebHostEnvironment environment)
	{
		services.AddControllers(options =>
			{
				// Keeps non-nullable strings from being treated as implicitly [Required],
				// so optional DTO fields can be null.
				options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
				options.Filters.Add<Filters.ValidationFilter>();
			})
			.AddJsonOptions(options =>
			{
				options.JsonSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
				options.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
				options.JsonSerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles;
			})
			.ConfigureApiBehaviorOptions(options =>
			{
				// [ApiController] answers a model-binding failure (malformed JSON, an
				// unparseable enum) with an RFC-7807 ProblemDetails body by default, which
				// would be the one response shape the client cannot unwrap. Rebuild it as
				// the same ApiResponse envelope ValidationException produces.
				options.InvalidModelStateResponseFactory = context =>
				{
					var errors = context.ModelState
						.Where(entry => entry.Value?.Errors.Count > 0)
						.ToDictionary(
							entry => entry.Key,
							entry => entry.Value!.Errors.Select(ErrorMessage).ToArray());

					return new BadRequestObjectResult(
						ApiResponses.Fail("One or more validation errors occurred.", errors));
				};
			});

		services.AddAuthentication("Bearer")
			.AddJwtBearer("Bearer", options =>
			{
				options.Authority = configuration["Authentication:Authority"];
				options.RequireHttpsMetadata = true;
				options.TokenValidationParameters = new TokenValidationParameters
				{
					ValidateAudience = true,
					ValidAudience = configuration["Authentication:Audience"]
				};
			});

		services.AddAuthorization();

		// The permissive localhost predicate is Development-only. Registering it in
		// every environment would let any page on any localhost port of a deployed
		// host make cross-origin calls to this API.
		services.AddCors(options => options.AddPolicy(CorsPolicy, policy =>
		{
			if (environment.IsDevelopment())
			{
				// Total, not partial: a hand-crafted non-URI Origin header must return
				// false, not throw UriFormatException and hand an unauthenticated caller
				// a 500 on every endpoint.
				policy.SetIsOriginAllowed(origin =>
						Uri.TryCreate(origin, UriKind.Absolute, out var uri) && uri.Host == "localhost")
					.AllowAnyHeader()
					.AllowAnyMethod();

				return;
			}

			var allowedOrigins = configuration.GetSection(AllowedOriginsKey).Get<string[]>() ?? [];

			// No configured origins means no cross-origin caller is allowed. Falling back
			// to something permissive here is how a template ships a hole into every
			// project generated from it.
			policy.WithOrigins(allowedOrigins)
				.AllowAnyHeader()
				.AllowAnyMethod();
		}));

		services.AddEndpointsApiExplorer();
		services.AddSwaggerGen(options => options.SwaggerDoc("v1",
			new Microsoft.OpenApi.Models.OpenApiInfo { Title = "CAS System Template API", Version = "v1" }));

		return services;
	}

	/// <summary>Prefers the binder's own message; substitutes a neutral one when the
	/// binder recorded an exception with no message, so no internal detail leaks.</summary>
	private static string ErrorMessage(ModelError error) =>
		string.IsNullOrWhiteSpace(error.ErrorMessage)
			? "The value supplied is not valid for this field."
			: error.ErrorMessage;
}
