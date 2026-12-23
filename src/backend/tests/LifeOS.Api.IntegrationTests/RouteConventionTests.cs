using System.Text.RegularExpressions;
using LifeOS.Api.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace LifeOS.Api.IntegrationTests;

/// <summary>
/// ADR 0031: every API route is <c>/api/{module}/{resource}[/{id}[/{sub-resource or action}]]</c>, under one prefix per
/// module, with kebab-case segments and no CRUD verb in the path; an external service imports through
/// <c>/api/{module}/import/{source}/…</c>, and only there. Routes outside the pattern are listed here, explicitly.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed partial class RouteConventionTests(PostgresContainerFixture postgres)
{
    /// <summary>One prefix per module. A new module adds its own here (checklist « nouveau module », src/backend/CLAUDE.md).</summary>
    private static readonly HashSet<string> Modules =
        ["account", "households", "food", "sport", "tasks", "notes", "health", "reading", "screen", "games", "video-games", "planning", "budget", "reminders"];

    /// <summary>Routes outside the pattern: sign-in (OAuth), the assistant (MCP), discovery, the public version and the container's health check.</summary>
    private static readonly string[] Exceptions =
        ["/api/version", "/healthz", "/mcp", "/connect/authorize", "/connect/token", "/.well-known/oauth-protected-resource", "/.well-known/oauth-protected-resource/mcp"];

    /// <summary>CRUD is said by the HTTP method, never by the path.</summary>
    private static readonly HashSet<string> CrudVerbs = ["create", "add", "get", "list", "update", "edit", "save", "delete", "remove"];

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex KebabCase();

    [GeneratedRegex(@"^\{[a-zA-Z]+(:[a-z]+)?\}$")]
    private static partial Regex Parameter();

    [Fact]
    public async Task Every_route_follows_the_module_pattern_or_is_a_listed_exception()
    {
        var problems = (await Routes()).Select(route => Problem(route.Pattern)).OfType<string>().Distinct().Order().ToList();
        Assert.Empty(problems);
    }

    [Fact]
    public async Task The_health_check_answers_without_an_account_once_the_database_is_reached()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString);
        using var client = factory.CreateClient();
        Assert.True((await client.GetAsync("/healthz")).IsSuccessStatusCode);
    }

    [Fact]
    public async Task Import_routes_and_only_them_take_the_import_token()
    {
        var problems = (await Routes())
            .Where(route => IsImport(route.Pattern) != route.ImportToken)
            .Select(route => route.ImportToken ? $"{route.Pattern}: import token outside /api/{{module}}/import/" : $"{route.Pattern}: import route without the import token")
            .Distinct().Order().ToList();
        Assert.Empty(problems);
    }

    [Theory]
    [InlineData("/api/food/foods/{id:guid}/image", null)]
    [InlineData("/api/sport/import/garmin/activities/{activityId:long}", null)]
    [InlineData("/api/foods", "unknown module")]
    [InlineData("/api/sport-templates", "unknown module")]
    [InlineData("/api/food/Foods", "not kebab-case")]
    [InlineData("/api/food/food_needs", "not kebab-case")]
    [InlineData("/api/food", "no resource")]
    [InlineData("/api/reminders/devices/remove", "CRUD verb")]
    [InlineData("/oauth/callback", "outside /api")]
    public void The_pattern_accepts_and_refuses_what_it_should(string route, string? problem)
    {
        var found = Problem(route);
        if (problem is null) Assert.Null(found);
        else Assert.Contains(problem, found);
    }

    private static string? Problem(string route)
    {
        var path = route.TrimEnd('/');
        if (Exceptions.Contains(path)) return null;
        if (!path.StartsWith("/api/", StringComparison.Ordinal)) return $"{route}: outside /api and not a listed exception";
        var segments = path["/api/".Length..].Split('/');
        if (!Modules.Contains(segments[0])) return $"{route}: unknown module '{segments[0]}'";
        if (segments.Length < 2) return $"{route}: no resource after the module";
        foreach (var segment in segments.Skip(1))
        {
            if (Parameter().IsMatch(segment)) continue;
            if (!KebabCase().IsMatch(segment)) return $"{route}: segment '{segment}' is not kebab-case";
            if (CrudVerbs.Contains(segment)) return $"{route}: CRUD verb '{segment}' in the path";
        }
        return null;
    }

    private static bool IsImport(string route)
    {
        var segments = route.Trim('/').Split('/');
        return segments.Length > 3 && segments[0] == "api" && segments[2] == "import";
    }

    private async Task<List<(string Pattern, bool ImportToken)>> Routes()
    {
        await using var factory = new LifeOSApiFactory(postgres.ConnectionString, enableOpenApiUi: false);
        using var _ = factory.CreateClient();
        var routes = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Select(endpoint => (endpoint.RoutePattern.RawText ?? "?",
                endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Any(data => data.Policy == ImportTokenAuthentication.Policy)))
            .ToList();
        Assert.NotEmpty(routes);
        return routes;
    }
}
