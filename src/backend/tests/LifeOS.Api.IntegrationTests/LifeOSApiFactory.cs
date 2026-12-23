using LifeOS.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LifeOS.Api.IntegrationTests;

/// <summary>
/// Boots the real API (with its EF Core migrations applied on startup, see <c>Program.cs</c>)
/// against a given PostgreSQL connection string, so integration tests exercise the actual
/// persistence path end-to-end (ADR 0001) rather than a fake in-memory substitute.
/// Authentication is swapped for <see cref="Authentication.TestAuthHandler"/> via the "Testing"
/// ASP.NET Core environment.
/// </summary>
public sealed class LifeOSApiFactory(
    string connectionString,
    bool enableOpenApiUi = true,
    string buildId = "local",
    string? receiptStoragePath = null,
    string? foodImageStoragePath = null,
    bool webPush = false)
    : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureAppConfiguration((_, configBuilder) =>
        {
            configBuilder.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Postgres"] = connectionString,
                ["Api:EnableOpenApiUi"] = enableOpenApiUi.ToString(),
                ["LifeOS:BuildId"] = buildId,
                ["Receipts:StoragePath"] = receiptStoragePath ?? Path.Combine(Path.GetTempPath(), $"lifeos-api-tests-{Guid.NewGuid():N}"),
                ["FoodImages:StoragePath"] = foodImageStoragePath ?? Path.Combine(Path.GetTempPath(), $"lifeos-food-images-{Guid.NewGuid():N}"),
                ["SportImages:StoragePath"] = Path.Combine(Path.GetTempPath(), $"lifeos-sport-images-{Guid.NewGuid():N}"),
                ["TaskImages:StoragePath"] = Path.Combine(Path.GetTempPath(), $"lifeos-task-images-{Guid.NewGuid():N}"),
                ["BookImages:StoragePath"] = Path.Combine(Path.GetTempPath(), $"lifeos-book-images-{Guid.NewGuid():N}"),
                ["ScreenImages:StoragePath"] = Path.Combine(Path.GetTempPath(), $"lifeos-screen-images-{Guid.NewGuid():N}"),
                ["GameImages:StoragePath"] = Path.Combine(Path.GetTempPath(), $"lifeos-game-images-{Guid.NewGuid():N}"),
                ["VideoGameImages:StoragePath"] = Path.Combine(Path.GetTempPath(), $"lifeos-video-game-images-{Guid.NewGuid():N}"),
                ["NoteFiles:StoragePath"] = Path.Combine(Path.GetTempPath(), $"lifeos-note-files-{Guid.NewGuid():N}"),
                ["HealthFiles:StoragePath"] = Path.Combine(Path.GetTempPath(), $"lifeos-health-files-{Guid.NewGuid():N}"),
                // The reminder sender runs by hand in the tests (ReminderSender.RunOnceAsync), never in the background.
                ["Reminders:Sender"] = "false",
                // Same for the Outlook sync (OutlookSyncLibrary.SyncAllAsync); no Microsoft application id, so it is off.
                ["Outlook:Sync"] = "false",
                // The titles of noted links are read by hand (LinkTitleWorker.RunOnceAsync), from a fake source.
                ["Notes:LinkTitles"] = "false",
                ["HealthFiles:EncryptionKey"] = Convert.ToBase64String(new byte[32].Select((_, i) => (byte)(i + 1)).ToArray()),
            });
            // Fake VAPID keys: devices can subscribe; nothing reaches a real push service in the tests.
            if (webPush)
                configBuilder.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["WebPush:PublicKey"] = "BTestPublicKey",
                    ["WebPush:PrivateKey"] = "TestPrivateKey",
                });
        });
    }

    /// <summary>
    /// Creates a scoped <see cref="LifeOSDbContext"/> for test setup/assertions that bypass the
    /// HTTP API (e.g. seeding another household's data to prove isolation).
    /// </summary>
    public LifeOSDbContext CreateDbContext()
    {
        var scope = Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<LifeOSDbContext>();
    }
}
