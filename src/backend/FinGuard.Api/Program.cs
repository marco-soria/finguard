using System.Diagnostics;
using FinGuard.Advisory;
using FinGuard.Api.ApiDocs;
using FinGuard.Api.Cors;
using FinGuard.Api.DevAuth;
using FinGuard.Api.Errors;
using FinGuard.Api.Messaging;
using FinGuard.Api.Persistence;
using FinGuard.Api.RateLimiting;
using FinGuard.Api.Versioning;
using FinGuard.BuildingBlocks.Persistence;
using FinGuard.Compliance;
using FinGuard.Portfolio;
using FinGuard.Tenancy;
using FinGuard.Tenancy.Development;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.Services.AddSingleton(TimeProvider.System);
// One data source for EF, Dapper and Wolverine: Entra tokens when the connection string has no password (D-351).
builder.AddAzureNpgsqlDataSource(ModuleDbContextOptions.ConnectionName);

builder.AddTenancyModule();
builder.AddPortfolioModule();
builder.AddComplianceModule();
builder.AddAdvisoryModule();
builder.AddFinGuardAuthentication();

builder.AddFinGuardMessaging();
builder.AddFinGuardApiDocs();
builder.AddFinGuardRateLimiting();
builder.AddFinGuardForwardedHeaders();
builder.AddFinGuardCors();

Dapper.DefaultTypeMap.MatchNamesWithUnderscores = true;

builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
    context.ProblemDetails.Extensions["traceId"] = Activity.Current?.Id ?? context.HttpContext.TraceIdentifier);
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

var app = builder.Build();

app.UseFinGuardForwardedHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();

await app.ApplyModuleMigrationsAsync();
if (app.Environment.IsDevelopment())
{
    await app.Services.SeedDevelopmentTenantsAsync(app.Lifetime.ApplicationStopping);
}

// Before authentication and rate limiting: preflights need no token, and a 429 keeps its CORS headers (D-395).
app.UseFinGuardCors();
app.UseAuthentication();
app.UseTenancy();
// After tenancy so the tenant is known; before authorization so anonymous floods are counted before the 401 (D-313).
app.UseRateLimiter();
app.UseAuthorization();

app.MapDefaultEndpoints();
app.MapFinGuardApiDocs();
app.MapVersionEndpoints();
if (app.Environment.IsDevelopment() && app.UsesDevTokenIssuer())
{
    app.MapDevTokenEndpoints();
}

app.MapTenancyEndpoints();
app.MapPortfolioEndpoints();
app.MapComplianceEndpoints();
app.MapAdvisoryEndpoints();

await app.RunAsync();

public partial class Program;
