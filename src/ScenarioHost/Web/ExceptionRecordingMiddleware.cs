using ScenarioHost.Fixtures;

namespace ScenarioHost.Web;

/// <summary>Catches request-pipeline exceptions, roots them in ExceptionFixtures for !wdae, and returns a 500.</summary>
public sealed class ExceptionRecordingMiddleware
{
    private readonly RequestDelegate _next;

    public ExceptionRecordingMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, ExceptionFixtures exceptions)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            exceptions.RecordFromRequest(ex);
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            await context.Response.WriteAsJsonAsync(new { error = ex.Message });
        }
    }
}
