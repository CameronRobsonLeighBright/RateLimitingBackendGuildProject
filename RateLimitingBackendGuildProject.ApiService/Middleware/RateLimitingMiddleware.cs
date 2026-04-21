using RateLimitingBackendGuildProject.ApiService.Config;
using RateLimitingBackendGuildProject.ApiService.Services;

namespace RateLimitingBackendGuildProject.ApiService.Middleware;

public class RateLimitingMiddleware(RequestDelegate next, ILogger<RateLimitingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context, RateLimiterService rateLimiter)
    {
        // Skip rate limiting for health check endpoints
        if (context.Request.Path.StartsWithSegments("/health") ||
            context.Request.Path.StartsWithSegments("/alive"))
        {
            await next(context);
            return;
        }

        // Get the client ID and config set by ApiKeyMiddleware
        var clientId = context.Items["ClientId"] as string;
        var clientConfig = context.Items["ClientConfig"] as ClientConfig;

        if (string.IsNullOrEmpty(clientId) || clientConfig == null)
        {
            // If no client ID, something went wrong in authentication
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsync("Authentication required.");
            return;
        }

        // Check rate limit based on client tier
        var rateLimitInfo = rateLimiter.GetRateLimitInfo(clientId, clientConfig.Subscription);
        var isAllowed = rateLimiter.IsAllowed(clientId, clientConfig.Subscription);

        // Add rate limit headers
        context.Response.Headers["X-RateLimit-Limit"] = rateLimitInfo.Limit.ToString();
        context.Response.Headers["X-RateLimit-Remaining"] = rateLimitInfo.Remaining.ToString();
        context.Response.Headers["X-RateLimit-Reset"] = new DateTimeOffset(rateLimitInfo.ResetAt).ToUnixTimeSeconds().ToString();

        if (!isAllowed)
        {
            context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
            context.Response.Headers["Retry-After"] = ((int)(rateLimitInfo.ResetAt - DateTime.UtcNow).TotalSeconds).ToString();
            await context.Response.WriteAsync("Rate limit exceeded. Please try again later.");
            return;
        }

        await next(context);
    }
}
