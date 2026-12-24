// TradeFlow API (ASP.NET Core). Replaces backend/ (FastAPI).
// /health (TMS-07), POST /trades (TMS-12). More endpoints are ported in the commits that follow.

using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TradeFlow.Api.Endpoints;
using TradeFlow.Api.Imports;
using TradeFlow.Data;

var builder = WebApplication.CreateBuilder(args);

// PostgreSQL. Override with the ConnectionStrings__TradeFlow environment variable (Docker, CI, tests).
// Read when the context is created, so test hosts can change it.
builder.Services.AddDbContext<TradeFlowDbContext>((services, options) =>
    options.UseNpgsql(
        services.GetRequiredService<IConfiguration>().GetConnectionString("TradeFlow")
        ?? TradeFlowDatabase.DefaultConnectionString));

// Saves imported files (TMS-19). The upload endpoint (TMS-22) will use it.
builder.Services.AddScoped(services => new ImportService(services.GetRequiredService<TradeFlowDbContext>()));

// snake_case JSON (trade_id, created_at), the same as the Python API and the website expect.
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower);

var corsOrigins = (builder.Configuration["CORS_ORIGINS"] ?? "http://localhost:3000")
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

builder.Services.AddCors(options =>
    options.AddDefaultPolicy(policy =>
        policy.WithOrigins(corsOrigins).AllowAnyMethod().AllowAnyHeader()));

var app = builder.Build();

// In Docker the API brings the database schema up to date when it starts
// (Database__MigrateOnStartup=true in docker-compose.yml). Locally, use "dotnet ef database update".
if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    using var scope = app.Services.CreateScope();
    scope.ServiceProvider.GetRequiredService<TradeFlowDbContext>().Database.Migrate();
}

app.UseCors();

app.MapHealthEndpoints();
app.MapTradeEndpoints();
app.MapImportEndpoints();
app.MapDataQualityEndpoints();

app.Run();

// Lets the test project start the API in memory (WebApplicationFactory<Program>).
public partial class Program;
