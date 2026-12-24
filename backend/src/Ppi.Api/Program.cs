using Microsoft.EntityFrameworkCore;
using Ppi.Api.Data;
using Ppi.Api.Parts;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<PpiDbContext>((services, options) =>
    options.UseNpgsql(services.GetRequiredService<IConfiguration>().GetConnectionString("Ppi")
        ?? throw new InvalidOperationException("Set the ConnectionStrings:Ppi setting to a Postgres connection string.")));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddProblemDetails();
builder.Services.AddValidation();
builder.Services.AddHealthChecks();

var app = builder.Build();

// The app is one process next to one database, so it brings the schema up to date itself.
await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<PpiDbContext>().Database.MigrateAsync();
}

app.UseExceptionHandler();
app.UseStatusCodePages();

// The Docker image carries the built frontend in wwwroot. In development, Vite serves it instead.
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapHealthChecks("/health");
app.MapPartEndpoints();
app.Map("/api/{**path}", () => TypedResults.NotFound());
app.MapFallbackToFile("index.html");

app.Run();
