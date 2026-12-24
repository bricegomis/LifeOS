using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace LifeOS.Api.IntegrationTests;

// Version diagnostics do not touch the database, so test them without a PostgreSQL container.
public sealed class VersionTests
{
    [Theory]
    [InlineData(null, null, null, "local")]
    [InlineData("", "", "", "")]
    [InlineData("123", "987654321", "1", "abcdef0123456789")]
    [InlineData("123", "987654321", "2", "abcdef0123456789")]
    public async Task Version_returns_its_own_artifact_metadata_without_authentication_or_caching(
        string? number, string? runId, string? attempt, string commit)
    {
        var hasCiBuild = !string.IsNullOrWhiteSpace(number);
        await using var factory = new VersionApiFactory(new Dictionary<string, string?>
        {
            ["LifeOS:BuildId"] = commit,
            ["LifeOS:BuildNumber"] = number,
            ["LifeOS:RunId"] = runId,
            ["LifeOS:RunAttempt"] = attempt,
            ["LifeOS:Repository"] = hasCiBuild ? "bricegomis/LifeOS" : null,
            ["LifeOS:ServerUrl"] = hasCiBuild ? "https://github.com" : null,
            ["LifeOS:Workflow"] = hasCiBuild ? "Build & Push Docker Images" : null,
        });
        using var client = factory.CreateClient();
        var response = await client.GetAsync("/api/version");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        using var document = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        var root = document.RootElement;
        Assert.Equal("api", root.GetProperty("component").GetString());
        Assert.Equal(string.IsNullOrWhiteSpace(commit) ? "local" : commit, root.GetProperty("buildId").GetString());
        Assert.Equal(hasCiBuild ? number : null, root.GetProperty("buildNumber").GetString());
        Assert.Equal(hasCiBuild ? runId : null, root.GetProperty("runId").GetString());
        Assert.Equal(hasCiBuild ? attempt : null, root.GetProperty("runAttempt").GetString());
        Assert.Equal(hasCiBuild ? "bricegomis/LifeOS" : null, root.GetProperty("repository").GetString());
        Assert.Equal(hasCiBuild ? "https://github.com" : null, root.GetProperty("serverUrl").GetString());
        Assert.Equal(hasCiBuild ? "Build & Push Docker Images" : null, root.GetProperty("workflow").GetString());
    }

    [Fact]
    public async Task Every_response_forbids_type_guessing_framing_and_referrers()
    {
        await using var factory = new VersionApiFactory(new Dictionary<string, string?>());
        using var client = factory.CreateClient();

        foreach (var path in new[] { "/api/version", "/api/households/current" })
        {
            var response = await client.GetAsync(path);
            Assert.Equal("nosniff", string.Join(",", response.Headers.GetValues("X-Content-Type-Options")));
            Assert.Equal("DENY", string.Join(",", response.Headers.GetValues("X-Frame-Options")));
            Assert.Equal("no-referrer", string.Join(",", response.Headers.GetValues("Referrer-Policy")));
        }
    }

    [Fact]
    public async Task Only_the_json_of_the_api_is_sent_compressed()
    {
        await using var factory = new VersionApiFactory(new Dictionary<string, string?>());
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.AcceptEncoding.ParseAdd("gzip");

        Assert.Equal(["gzip"], (await client.GetAsync("/api/version")).Content.Headers.ContentEncoding);
        foreach (var path in new[] { "/healthz", "/.well-known/openid-configuration" })
            Assert.Empty((await client.GetAsync(path)).Content.Headers.ContentEncoding);
    }

    [Fact]
    public async Task The_health_check_fails_while_the_database_cannot_be_reached()
    {
        await using var factory = new VersionApiFactory(new Dictionary<string, string?>());
        using var client = factory.CreateClient();
        var response = await client.GetAsync("/healthz");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("{\"status\":\"database\"}", await response.Content.ReadAsStringAsync());
    }

    private sealed class VersionApiFactory(Dictionary<string, string?> metadata) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, config) =>
            {
                metadata["SkipDatabaseMigration"] = "true";
                metadata["ConnectionStrings:Postgres"] = "Host=127.0.0.1;Port=1;Database=unused;Username=unused;Password=unused";
                config.AddInMemoryCollection(metadata);
            });
        }
    }
}
