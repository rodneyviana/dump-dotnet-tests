using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using ScenarioHost.Fixtures;

namespace ScenarioHost.Web;

/// <summary>Minimal-API endpoints covering the verb/status/cookie/claims/slow-request shapes !whttp, !wcookie and !wtoken need.</summary>
public static class ScenarioEndpoints
{
    public static void MapScenarioEndpoints(this WebApplication app)
    {
        var collections = app.Services.GetRequiredService<CollectionsFixtures>();
        var exceptions = app.Services.GetRequiredService<ExceptionFixtures>();

        app.MapGet("/api/orders/{id:guid}", (Guid id) =>
            collections.OrderDictionary.TryGetValue(id, out var order)
                ? Results.Ok(order)
                : Results.NotFound(new { message = $"Order {id} not found" }));

        app.MapPost("/api/orders", (OrderRecord order) =>
        {
            collections.OrderDictionary[order.Id] = order;
            return Results.Created($"/api/orders/{order.Id}", order);
        });

        app.MapPut("/api/orders/{id:guid}", (Guid id, OrderRecord order) =>
        {
            collections.OrderDictionary[id] = order with { Id = id };
            return Results.Ok(collections.OrderDictionary[id]);
        });

        app.MapDelete("/api/orders/{id:guid}", (Guid id) =>
            collections.OrderDictionary.Remove(id) ? Results.Ok() : Results.NotFound());

        app.MapGet("/api/secure", (HttpContext ctx) =>
            Results.Ok(new
            {
                name = ctx.User.Identity?.Name,
                claims = ctx.User.Claims.Select(c => new { c.Type, c.Value }),
            })).RequireAuthorization();

        app.MapGet("/api/boom", Boom);

        app.MapGet("/api/slow", async (int delaySeconds, CancellationToken ct) =>
        {
            await Task.Delay(TimeSpan.FromSeconds(Math.Clamp(delaySeconds, 1, 120)), ct);
            return Results.Ok(new { finishedAtUtc = DateTime.UtcNow });
        });

        app.MapPost("/api/login", async (string upn, string role, HttpContext ctx) =>
        {
            var principal = ClaimsTokenFixtures.BuildPrincipal(upn, role);
            await ctx.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal);
            return Results.Ok(new { message = $"Signed in as {upn}" });
        });

        app.MapGet("/api/whoami", (HttpContext ctx) => Results.Ok(new
        {
            authenticated = ctx.User.Identity?.IsAuthenticated ?? false,
            name = ctx.User.Identity?.Name,
        }));

        app.MapGet("/api/exceptions/count", () => Results.Ok(new { count = exceptions.Caught.Count }));

        app.MapGet("/health", () => Results.Ok("ready"));
    }

    private static IResult Boom() => throw new DownstreamServiceException("Simulated failure for !wpe/!wdae");
}
