using CoreWCF;
using CoreWCF.Configuration;
using Microsoft.AspNetCore.Authentication.Cookies;
using ScenarioHost.Fixtures;
using ScenarioHost.Web;
using ScenarioHost.Wcf;

var builder = WebApplication.CreateBuilder(args);

builder.Configuration.AddEnvironmentVariables(prefix: "DUMPLAB_");

var httpPort = builder.Configuration.GetValue<int?>("http-port") ?? 5080;
var httpsPort = builder.Configuration.GetValue<int?>("https-port") ?? 5443;
var readyFilePath = builder.Configuration["ready-file"] ?? "scenario-host.ready";
var sqlConnectionString = builder.Configuration["sql-connection-string"] ?? builder.Configuration["SQL_CONNSTRING"];

builder.WebHost.UseUrls($"http://127.0.0.1:{httpPort}", $"https://127.0.0.1:{httpsPort}");

builder.Services.AddSingleton<CollectionsFixtures>();
builder.Services.AddSingleton<ExceptionFixtures>();
builder.Services.AddSingleton<XmlFixtures>();
builder.Services.AddSingleton<GcHandleFixtures>();
builder.Services.AddSingleton<SocketFixtures>();
builder.Services.AddSingleton<AppDomainFixtures>();
builder.Services.AddSingleton<ThreadingFixtures>();
builder.Services.AddSingleton<ClaimsTokenFixtures>();
builder.Services.AddSingleton(_ => new SqlFixtures(sqlConnectionString));
builder.Services.AddSingleton<OrderService>();

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.Cookie.Name = "ScenarioHost.Auth";
        o.LoginPath = "/api/login";
        // API-style 401 instead of a login-page redirect, to match the !whttp docs' status-code shape.
        o.Events.OnRedirectToLogin = ctx =>
        {
            ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        };
    });
builder.Services.AddAuthorization();

builder.Services.AddServiceModelServices();

var app = builder.Build();

// Root every fixture up front (via GetRequiredService on singletons) so nothing is collectible before the dump is taken.
var collections = app.Services.GetRequiredService<CollectionsFixtures>();
var exceptions = app.Services.GetRequiredService<ExceptionFixtures>();
var xml = app.Services.GetRequiredService<XmlFixtures>();
var gcHandles = app.Services.GetRequiredService<GcHandleFixtures>();
var sockets = app.Services.GetRequiredService<SocketFixtures>();
var appDomains = app.Services.GetRequiredService<AppDomainFixtures>();
var threading = app.Services.GetRequiredService<ThreadingFixtures>();
var claimsTokens = app.Services.GetRequiredService<ClaimsTokenFixtures>();
var sql = app.Services.GetRequiredService<SqlFixtures>();
await sql.StartAsync(CancellationToken.None);

app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<ExceptionRecordingMiddleware>();

app.MapScenarioEndpoints();

app.UseServiceModel(serviceBuilder =>
{
    serviceBuilder.AddService<OrderService>();
    serviceBuilder.AddServiceEndpoint<OrderService, IOrderService>(new BasicHttpBinding(), "/soap/OrderService.svc");
});

// Signal readiness only after Kestrel is actually listening, so the capture script's poll loop is reliable.
app.Lifetime.ApplicationStarted.Register(() =>
{
    var pid = Environment.ProcessId;
    File.WriteAllText(readyFilePath, $"pid={pid} http={httpPort} https={httpsPort}\n");
    Console.WriteLine($"SCENARIO_READY pid={pid} http={httpPort} https={httpsPort}");
});

app.Lifetime.ApplicationStopping.Register(() =>
{
    if (File.Exists(readyFilePath))
    {
        File.Delete(readyFilePath);
    }
});

app.Run();
