using CAS.CoreTrack.Application;
using CAS.CoreTrack.Infrastructure;
using CAS.CoreTrack.Web.Server.Extensions;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, configuration) =>
	configuration.ReadFrom.Configuration(context.Configuration));

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration, builder.Environment);
builder.Services.AddWebServer(builder.Configuration, builder.Environment);

var app = builder.Build();

app.UseSerilogRequestLogging();
app.UseWebServerPipeline();

app.Run();

// Visible to the pipeline smoke tests (WebApplicationFactory<Program>).
public partial class Program;
