using LifeOS.Api.Assistant;
using LifeOS.Api.Authentication;
using LifeOS.Api.ErrorHandling;
using LifeOS.Api.Food;
using LifeOS.Api.Food.Foods;
using LifeOS.Api.Food.Needs;
using LifeOS.Api.Food.Products;
using LifeOS.Api.Food.Receipts;
using LifeOS.Api.Food.Recipes;
using LifeOS.Api.Food.Reviews;
using LifeOS.Api.Food.Stores;
using LifeOS.Api.Households;
using LifeOS.Api.Http;
using LifeOS.Api.Sports;
using LifeOS.Api.Budget;
using LifeOS.Api.Reminders;
using LifeOS.Api.Health;
using LifeOS.Api.Reading;
using LifeOS.Api.Notes;
using LifeOS.Api.Games;
using LifeOS.Api.VideoGames;
using LifeOS.Api.Planning;
using LifeOS.Api.Screen;
using LifeOS.Api.Tasks;
using LifeOS.Infrastructure;
using LifeOS.Infrastructure.Files;
using LifeOS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddApiCompression();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddFoodLibraries();
builder.Services.AddScoped<GarminLinks>();
builder.Services.AddSportLibraries();
builder.Services.AddTaskLibraries();
builder.Services.AddNoteLibraries(builder.Configuration);
builder.Services.AddHealthLibraries();
builder.Services.AddReadingLibraries();
builder.Services.AddScoped<HouseholdProfilesReader>();
builder.Services.AddScreenLibraries();
builder.Services.AddGameLibraries();
builder.Services.AddVideoGameLibraries();
builder.Services.AddPlanningLibraries();
builder.Services.AddBudgetLibraries();
builder.Services.AddReminders(builder.Configuration);

builder.AddLifeOSAuthentication();
builder.AddLifeOSAssistant();

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        var allowedOrigins = builder.Configuration
            .GetSection("Cors:AllowedOrigins")
            .Get<string[]>()?
            .Where(origin => !string.IsNullOrWhiteSpace(origin))
            .ToArray() ?? [];

        policy.WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

var app = builder.Build();

// Health files are refused without their encryption key (ADR 0018); say so at startup rather than at the first upload.
if (string.IsNullOrWhiteSpace(builder.Configuration["HealthFiles:EncryptionKey"]))
{
    app.Logger.LogWarning("HealthFiles:EncryptionKey is not set: health documents and supplement photos will be refused.");
}

// In a container, every file storage must be a mounted volume (named in docker-compose.yaml):
// otherwise uploads land in the container layer or an anonymous volume and vanish when the
// container is recreated. Refuse to start rather than lose files silently.
if (Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER") == "true"
    && !app.Environment.IsDevelopment()
    && !builder.Configuration.GetValue<bool>("Storage:AllowUnmountedPaths"))
{
    var unmounted = StorageVolumes.FindUnmounted(builder.Configuration, StorageVolumes.ReadMountPoints());
    if (unmounted.Count > 0)
    {
        var message = "File storage folders are not mounted volumes: " + string.Join(", ", unmounted)
            + ". Mount the named volumes listed in docker-compose.yaml (Storage__AllowUnmountedPaths=true bypasses this check).";
        app.Logger.LogCritical("{Message}", message);
        throw new InvalidOperationException(message);
    }
}

// The shared marker catalogue (ADR 0033) is checked now: a broken file stops the start, not a later request.
app.Services.GetRequiredService<LifeOS.Api.Health.MarkerCatalogData>();

// Applies pending EF Core migrations at startup so the schema is always up to date with the
// deployed code (ADR 0001). Skipped when explicitly disabled, e.g. by integration tests that
// manage migrations themselves against an ephemeral test database.
if (!builder.Configuration.GetValue<bool>("SkipDatabaseMigration"))
{
    using var migrationScope = app.Services.CreateScope();
    var dbContext = migrationScope.ServiceProvider.GetRequiredService<LifeOSDbContext>();
    dbContext.Database.Migrate();
    await OAuthClients.SynchronizeAsync(migrationScope.ServiceProvider);
    await ExerciseCatalogSync.SynchronizeAsync(migrationScope.ServiceProvider);
}

var enableOpenApiUi = builder.Configuration.GetValue<bool?>("Api:EnableOpenApiUi")
    ?? app.Environment.IsDevelopment();

if (enableOpenApiUi)
{
    app.MapOpenApi();
    app.MapScalarApiReference(options => options.WithTitle("LifeOS API"));
}

app.MapGet("/api/version", (HttpContext context, IConfiguration configuration) =>
{
    string? ReadBuildValue(string key) =>
        configuration[$"LifeOS:{key}"]?.Trim() is { Length: > 0 } value ? value : null;

    context.Response.Headers.CacheControl = "no-store";
    return Results.Ok(new
    {
        component = "api",
        buildId = ReadBuildValue("BuildId") ?? "local",
        buildNumber = ReadBuildValue("BuildNumber"),
        runId = ReadBuildValue("RunId"),
        runAttempt = ReadBuildValue("RunAttempt"),
        repository = ReadBuildValue("Repository"),
        serverUrl = ReadBuildValue("ServerUrl"),
        workflow = ReadBuildValue("Workflow"),
    });
}).AllowAnonymous();

// Read every 30 s by the container's health check (Dockerfile): the API answers and reaches PostgreSQL. Says nothing more.
app.MapGet("/healthz", async (HttpContext context, LifeOSDbContext db, CancellationToken ct) =>
{
    context.Response.Headers.CacheControl = "no-store";
    using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
    limit.CancelAfter(TimeSpan.FromSeconds(4));
    var reached = false;
    try { reached = await db.Database.CanConnectAsync(limit.Token); }
    catch (OperationCanceledException) when (!ct.IsCancellationRequested) { }
    return reached ? Results.Ok(new { status = "ok" }) : Results.Json(new { status = "database" }, statusCode: StatusCodes.Status503ServiceUnavailable);
}).AllowAnonymous().ExcludeFromDescription();

app.UseLifeOSForwardedHeaders();
app.UseLifeOSSecurityHeaders();
app.UseApiCompression();
app.UseExceptionHandler();
app.UseHttpsRedirection();
app.UseCors();
app.UseClientMetadataRegistration();
app.UseAuthentication();
app.UseAuthorization();

// Sign-in and OAuth, connected assistants and the MCP endpoint (ADR 0011)
app.MapAuthEndpoints();
app.MapConnectionsEndpoints();
app.MapLifeOSAssistant();
// Household core
app.MapHouseholdEndpoints();
app.MapProfilesEndpoints();
app.MapGarminEndpoints();
// Food module
app.MapFoodsEndpoints();
app.MapRecipesEndpoints();
app.MapRecipeCostEndpoints();
app.MapReviewsEndpoints();
app.MapStoresEndpoints();
app.MapFoodNeedsEndpoints();
app.MapProductsEndpoints();
app.MapReceiptsEndpoints();
// Sports module
app.MapSportEndpoints();
// Tasks module
app.MapTaskEndpoints();
// Notes module (ADR 0046)
app.MapNoteEndpoints();
// Health module
app.MapHealthEndpoints();
// Reading module (ADR 0022)
app.MapReadingEndpoints();

// Films and series module (ADR 0025)
app.MapScreenEndpoints();
app.MapGamesEndpoints();
app.MapVideoGamesEndpoints();
app.MapPlanningEndpoints();

// Budget module (ADR 0020)
app.MapBudgetEndpoints();
// Reminders through Web Push (ADR 0024)
app.MapReminderEndpoints();

app.Run();

// Exposed for WebApplicationFactory-based integration tests.
public partial class Program;
