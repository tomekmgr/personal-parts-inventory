using Ppi.Application.Extensions;
using Ppi.Infrastructure.Extensions;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplication();
builder.Services.AddInfrastructure();
builder.Services.AddControllers();
builder.Services.AddProblemDetails();

var app = builder.Build();

// The app is one process next to one database, so it brings the schema up to date itself.
await app.Services.MigrateDatabaseAsync();

app.UseExceptionHandler();
app.UseStatusCodePages();

// The Docker image carries the built frontend in wwwroot. In development, Vite serves it instead.
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapHealthChecks("/health");
app.MapControllers();
app.Map("/api/{**path}", () => TypedResults.NotFound());
app.MapFallbackToFile("index.html");

app.Run();

// Lets the tests start the app.
public sealed partial class Program;
