namespace StockTrack.Api.Security;

public static class SecurityHeaders
{
    // The API only returns JSON, so a browser never needs to load or frame anything from it.
    private const string ApiContentPolicy = "default-src 'none'; frame-ancestors 'none'";

    // The documentation page, served in development only, needs its own scripts and styles.
    private const string DocsContentPolicy =
        "default-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; frame-ancestors 'none'";

    public static void UseSecurityHeaders(this IApplicationBuilder app) => app.Use((context, next) =>
    {
        // Added just before the response is sent, because the error handler clears earlier headers.
        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;
            var isDocs = context.Request.Path.StartsWithSegments("/swagger");

            headers.ContentSecurityPolicy = isDocs ? DocsContentPolicy : ApiContentPolicy;
            headers.XContentTypeOptions = "nosniff";
            headers.XFrameOptions = "DENY";
            headers["Referrer-Policy"] = "no-referrer";
            headers["Permissions-Policy"] = "camera=(), geolocation=(), microphone=()";
            headers["Cross-Origin-Resource-Policy"] = "same-origin";

            // Stock data and tokens should not stay in a browser or proxy cache.
            headers.CacheControl = "no-store";

            return Task.CompletedTask;
        });

        return next(context);
    });
}
