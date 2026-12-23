using System.Text.Json;

namespace UserManagementAPI.Middleware;

public sealed class TokenAuthenticationMiddleware(RequestDelegate next, IConfiguration configuration)
{
    private const string BearerPrefix = "Bearer ";

    public async Task InvokeAsync(HttpContext context)
    {
        // Laisser passer Swagger en développement pour faciliter les tests
        if (context.Request.Path.StartsWithSegments("/swagger"))
        {
            await next(context);
            return;
        }

        var expectedToken = configuration["ApiAuth:Token"] ?? "dev-secret-token";
        var authHeader = context.Request.Headers.Authorization.ToString();

        if (string.IsNullOrWhiteSpace(authHeader) || !authHeader.StartsWith(BearerPrefix, StringComparison.OrdinalIgnoreCase))
        {
            await RejectUnauthorized(context);
            return;
        }

        var providedToken = authHeader[BearerPrefix.Length..].Trim();
        if (!string.Equals(providedToken, expectedToken, StringComparison.Ordinal))
        {
            await RejectUnauthorized(context);
            return;
        }

        await next(context);
    }

    private static async Task RejectUnauthorized(HttpContext context)
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsync(JsonSerializer.Serialize(new { error = "Unauthorized." }));
    }
}