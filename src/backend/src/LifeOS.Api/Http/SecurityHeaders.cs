namespace LifeOS.Api.Http;

/// <summary>
/// Headers sent with every API response: the browser never guesses a type other than the one served
/// (stored images and health files keep their checked type), no page of the API is shown inside a frame
/// of another site, and no address of the API leaks to the sites it links to.
/// </summary>
public static class SecurityHeaders
{
    public static void UseLifeOSSecurityHeaders(this WebApplication app) => app.Use(async (context, next) =>
    {
        var headers = context.Response.Headers;
        headers.XContentTypeOptions = "nosniff";
        headers.XFrameOptions = "DENY";
        headers["Referrer-Policy"] = "no-referrer";
        await next(context);
    });
}
