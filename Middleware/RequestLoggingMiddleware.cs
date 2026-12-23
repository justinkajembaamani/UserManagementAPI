namespace UserManagementAPI.Middleware;

public sealed class RequestLoggingMiddleware(RequestDelegate next, ILogger<RequestLoggingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var method = context.Request.Method;
        var path = context.Request.Path;

        await next(context);

        var statusCode = context.Response.StatusCode;
        logger.LogInformation("HTTP {Method} {Path} responded {StatusCode}", method, path, statusCode);
    }
}