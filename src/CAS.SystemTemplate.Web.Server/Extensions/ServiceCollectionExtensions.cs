using System.Text.Json.Serialization;
using Microsoft.IdentityModel.Tokens;

namespace CAS.SystemTemplate.Web.Server.Extensions;

public static class ServiceCollectionExtensions
{
	public const string CorsPolicy = "AllowSpaClient";

	public static IServiceCollection AddWebServer(
		this IServiceCollection services, IConfiguration configuration)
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

		services.AddCors(options => options.AddPolicy(CorsPolicy, policy =>
			policy.SetIsOriginAllowed(origin => new Uri(origin).Host == "localhost")
			      .AllowAnyHeader()
			      .AllowAnyMethod()));

		services.AddEndpointsApiExplorer();
		services.AddSwaggerGen(options => options.SwaggerDoc("v1",
			new Microsoft.OpenApi.Models.OpenApiInfo { Title = "CAS System Template API", Version = "v1" }));

		return services;
	}
}
