using Microsoft.AspNetCore.ResponseCompression;

namespace LifeOS.Api.Http;

/// <summary>
/// The JSON of `/api` is sent compressed (Brotli or gzip, as the client asks): a whole library weighs about ten times less on a
/// phone. Over HTTPS this is only safe where another site cannot make the browser send a signed-in request: `/api` takes a
/// bearer token, never a cookie. The sign-in pages, the OAuth server and `/mcp` stay as they are, and so do pictures and files.
/// </summary>
public static class ApiCompression
{
    public static void AddApiCompression(this IServiceCollection services) => services.AddResponseCompression(options =>
    {
        options.EnableForHttps = true;
        options.MimeTypes = ["application/json", "application/problem+json"];
    });

    public static void UseApiCompression(this WebApplication app) =>
        app.UseWhen(context => context.Request.Path.StartsWithSegments("/api"), api => api.UseResponseCompression());
}
