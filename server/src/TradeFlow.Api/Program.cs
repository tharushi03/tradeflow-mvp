// TradeFlow API (ASP.NET Core). Skeleton: only /health for now.
// Trade endpoints are ported from backend/ (FastAPI) in the commits that follow.

using Microsoft.EntityFrameworkCore;
using TradeFlow.Data;

var builder = WebApplication.CreateBuilder(args);

// PostgreSQL. Override with the ConnectionStrings__TradeFlow environment variable (Docker, CI).
var connectionString = builder.Configuration.GetConnectionString("TradeFlow")
    ?? TradeFlowDatabase.DefaultConnectionString;
builder.Services.AddDbContext<TradeFlowDbContext>(options => options.UseNpgsql(connectionString));

var corsOrigins = (builder.Configuration["CORS_ORIGINS"] ?? "http://localhost:3000")
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

builder.Services.AddCors(options =>
    options.AddDefaultPolicy(policy =>
        policy.WithOrigins(corsOrigins).AllowAnyMethod().AllowAnyHeader()));

var app = builder.Build();

app.UseCors();

// Liveness probe. The database check is added with the EF Core commit.
app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.Run();

// Lets the test project start the API in memory (WebApplicationFactory<Program>).
public partial class Program;
