using RateLimitingBackendGuildProject.ApiService.Config;
using RateLimitingBackendGuildProject.ApiService.Endpoints;
using RateLimitingBackendGuildProject.ApiService.Middleware;
using RateLimitingBackendGuildProject.ApiService.Services;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.Services.AddProblemDetails();
builder.Services.AddSingleton<ClientStore>();
builder.Services.AddSingleton<RateLimiterService>();
builder.Services.AddOpenApi();

var app = builder.Build();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
app.UseMiddleware<ApiKeyMiddleware>();
app.UseMiddleware<RateLimitingMiddleware>();

app.MapWeatherEndpoints();
app.MapDefaultEndpoints();

app.Run();