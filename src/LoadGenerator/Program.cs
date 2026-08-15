// See https://aka.ms/new-console-template for more information
using System.Net;
using System.ServiceModel;
using LoadGenerator.Wcf;

// Walks up from the current directory looking for a .env file (repo root, when launched via the
// capture script or `dotnet run` from the repo root); silently does nothing if none is found.
DotNetEnv.Env.TraversePath().Load();

var httpBase = GetArg(args, "--http-base") ?? Environment.GetEnvironmentVariable("DUMPLAB_HTTP_BASE") ?? "http://127.0.0.1:5080";
var httpsBase = GetArg(args, "--https-base") ?? Environment.GetEnvironmentVariable("DUMPLAB_HTTPS_BASE") ?? "https://127.0.0.1:5443";
var holdSeconds = int.Parse(GetArg(args, "--hold-seconds") ?? Environment.GetEnvironmentVariable("DUMPLAB_HOLD_SECONDS") ?? "60");
var slowCount = int.Parse(GetArg(args, "--slow-count") ?? Environment.GetEnvironmentVariable("DUMPLAB_SLOW_COUNT") ?? "3");
// Deliberately longer than --hold-seconds: these calls must still be "Running" when the dump is captured.
var slowDelaySeconds = int.Parse(GetArg(args, "--slow-delay-seconds") ?? Environment.GetEnvironmentVariable("DUMPLAB_SLOW_DELAY_SECONDS") ?? (holdSeconds + 60).ToString());

// This tool only ever talks to the ScenarioHost it just started on localhost with a Kestrel dev cert
// that is not OS-trusted on Linux, so certificate validation is intentionally bypassed here.
var httpsHandler = new HttpClientHandler
{
    ServerCertificateCustomValidationCallback = (_, _, _, _) => true,
};

using var anonymousClient = new HttpClient(httpsHandler) { BaseAddress = new Uri(httpBase) };
using var httpsClient = new HttpClient(httpsHandler) { BaseAddress = new Uri(httpsBase) };

var pendingSlowCalls = new List<Task>();
var results = new List<string>();

async Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string path, HttpContent? content = null)
{
    using var request = new HttpRequestMessage(method, path) { Content = content };
    var response = await client.SendAsync(request);
    lock (results)
    {
        results.Add($"{method} {path} -> {(int)response.StatusCode}");
    }
    return response;
}

Task FireAndForgetSlowCall(HttpClient client, string path)
{
    var task = SendAsync(client, HttpMethod.Get, path).ContinueWith(t =>
    {
        if (t.IsFaulted)
        {
            Console.WriteLine($"[LoadGenerator] slow call {path} ended with: {t.Exception?.GetBaseException().Message}");
        }
    });
    pendingSlowCalls.Add(task);
    return task;
}

Task<ClientSession> CreateSessionAsync(string upn, string role) => ClientSession.SignInAsync(httpBase, httpsHandler, upn, role);

Console.WriteLine($"[LoadGenerator] targeting {httpBase} / {httpsBase}, firing concurrent HTTP/HTTPS/WCF calls...");

// A handful of order ids to exercise 200/201/404 across GET/POST/PUT/DELETE.
var missingOrderId = Guid.NewGuid();
var orderToCreate = new { id = Guid.NewGuid(), name = "LoadGenerator-Order", amount = 42.5m };

var quickCalls = new List<Task>
{
    SendAsync(anonymousClient, HttpMethod.Get, $"/api/orders/{missingOrderId}"),
    SendAsync(anonymousClient, HttpMethod.Get, "/api/secure"),
    SendAsync(anonymousClient, HttpMethod.Get, "/api/boom"),
    SendAsync(anonymousClient, HttpMethod.Get, "/api/missing-route"),
    SendAsync(httpsClient, HttpMethod.Get, "/health"),
    SendAsync(httpsClient, HttpMethod.Get, "/health"),
};

var createTask = SendAsync(anonymousClient, HttpMethod.Post, "/api/orders", JsonContent(orderToCreate));
quickCalls.Add(createTask);

var sessionTasks = new[]
{
    CreateSessionAsync("contoso\\alice", "Users"),
    CreateSessionAsync("contoso\\bob", "Administrators"),
};

await Task.WhenAll(quickCalls);
var sessions = await Task.WhenAll(sessionTasks);

// Each session repeats a couple of calls with the SAME cookie, mirroring the docs' !wcookie "-min 2" example.
var sessionCalls = sessions.SelectMany(session => new[]
{
    session.CallAsync("/api/whoami"),
    session.CallAsync("/api/secure"),
    session.CallAsync("/api/whoami"),
});
await Task.WhenAll(sessionCalls);

var createdOrderId = orderToCreate.id;
await SendAsync(anonymousClient, HttpMethod.Put, $"/api/orders/{createdOrderId}", JsonContent(orderToCreate with { name = "LoadGenerator-Order-Updated" }));
await SendAsync(anonymousClient, HttpMethod.Get, $"/api/orders/{createdOrderId}");
await SendAsync(anonymousClient, HttpMethod.Delete, $"/api/orders/{createdOrderId}");

// Left deliberately in-flight so the dump captures "Running" requests, like the docs' !whttp example.
for (var i = 0; i < slowCount; i++)
{
    _ = FireAndForgetSlowCall(anonymousClient, $"/api/slow?delaySeconds={slowDelaySeconds}");
}

// A CoreWCF channel that also stays open past the dump capture, for !wservice.
var wcfBinding = new BasicHttpBinding();
var wcfEndpoint = new EndpointAddress($"{httpBase}/soap/OrderService.svc");
var channelFactory = new ChannelFactory<IOrderServiceClient>(wcfBinding, wcfEndpoint);
IOrderServiceClient wcfChannel = channelFactory.CreateChannel();

var wcfOrderId = wcfChannel.PutOrder(Guid.NewGuid(), "Wcf-LoadGenerator-Order", 99.99m);
var wcfOrder = wcfChannel.GetOrder(wcfOrderId);
Console.WriteLine($"[LoadGenerator] WCF GetOrder({wcfOrderId}) -> {wcfOrder.CustomerName} / {wcfOrder.Amount}");

IOrderServiceClient slowWcfChannel = channelFactory.CreateChannel();
var slowWcfTask = Task.Run(() =>
{
    try
    {
        slowWcfChannel.GetOrderSlow(wcfOrderId, slowDelaySeconds);
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[LoadGenerator] slow WCF call ended with: {ex.Message}");
    }
});
pendingSlowCalls.Add(slowWcfTask);

Console.WriteLine("[LoadGenerator] quick call results:");
foreach (var line in results.OrderBy(r => r))
{
    Console.WriteLine($"  {line}");
}

Console.WriteLine($"[LoadGenerator] {pendingSlowCalls.Count} slow HTTP/WCF calls left in flight; holding for {holdSeconds}s so a dump can be captured while they're still running...");
await Task.Delay(TimeSpan.FromSeconds(holdSeconds));

Console.WriteLine("[LoadGenerator] hold period elapsed, exiting.");

static string? GetArg(string[] args, string name)
{
    for (var i = 0; i < args.Length - 1; i++)
    {
        if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
        {
            return args[i + 1];
        }
    }

    return null;
}

static HttpContent JsonContent(object value) => System.Net.Http.Json.JsonContent.Create(value);

/// <summary>A cookie-carrying HttpClient wrapper so repeated calls reuse the same auth cookie.</summary>
sealed class ClientSession
{
    private readonly HttpClient _client;

    private ClientSession(HttpClient client)
    {
        _client = client;
    }

    public static async Task<ClientSession> SignInAsync(string baseUrl, HttpClientHandler sharedCertHandler, string upn, string role)
    {
        var handler = new HttpClientHandler
        {
            CookieContainer = new CookieContainer(),
            ServerCertificateCustomValidationCallback = sharedCertHandler.ServerCertificateCustomValidationCallback,
        };
        var client = new HttpClient(handler) { BaseAddress = new Uri(baseUrl) };
        await client.PostAsync($"/api/login?upn={Uri.EscapeDataString(upn)}&role={Uri.EscapeDataString(role)}", content: null);
        return new ClientSession(client);
    }

    public async Task CallAsync(string path)
    {
        var response = await _client.GetAsync(path);
        Console.WriteLine($"[LoadGenerator] session call GET {path} -> {(int)response.StatusCode}");
    }
}

