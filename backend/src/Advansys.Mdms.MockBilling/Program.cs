// Mock billing receiver (test/demo only). Accepts determinants with an Idempotency-Key and applies each key at most
// once: a repeated key returns the original receipt without a second billing effect. Outage mode returns 503 so the
// MDMS retry path can be exercised. The contract is a PROPOSAL (Q-06); it is not an agreed billing interface.
using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Nodes;

var builder = WebApplication.CreateBuilder(args);
// Runs under the Windows Service Control Manager when started as a service; console and container hosting are unchanged.
builder.Host.UseWindowsService(o => o.ServiceName = "Advansys MDMS Mock Billing");
builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole(o => o.UseUtcTimestamp = true);
var dataDir = builder.Configuration["MockBilling:DataDirectory"] ?? Path.Combine(AppContext.BaseDirectory, "data");
var apiKey = builder.Configuration["MockBilling:ApiKey"];
var store = new ReceiptStore(Path.Combine(dataDir, "receipts.jsonl"));
var outage = new OutageState();
var app = builder.Build();

app.Use(async (ctx, next) =>
{
    if (!string.IsNullOrEmpty(apiKey) && ctx.Request.Path.StartsWithSegments("/api", StringComparison.Ordinal) && ctx.Request.Headers["X-Api-Key"] != apiKey)
    {
        ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return;
    }

    await next(ctx);
});

app.MapGet("/health/live", () => Results.Text("Healthy", "text/plain"));
app.MapGet("/health/ready", () =>
{
    // Ready when the receipt store directory can be written, so acknowledged receipts can be persisted.
    try
    {
        var probe = Path.Combine(dataDir, ".ready-" + Guid.NewGuid().ToString("N"));
        File.WriteAllText(probe, string.Empty);
        File.Delete(probe);
        return Results.Json(new { status = "Ready", store = "Writable" });
    }
    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
    {
        return Results.Json(new { status = "NotReady", store = "NotWritable", error = ex.GetType().Name }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapPost("/api/billing/determinants", async (HttpRequest req) =>
{
    var key = req.Headers["Idempotency-Key"].FirstOrDefault();
    if (string.IsNullOrWhiteSpace(key) || key.Length > 120)
    {
        return Results.Problem("Idempotency-Key header is required (max 120).", statusCode: 400);
    }

    if (outage.ShouldFail())
    {
        return Results.Problem("Billing is unavailable (simulated outage).", statusCode: 503);
    }

    JsonNode? body;
    try
    {
        body = await JsonNode.ParseAsync(req.Body);
    }
    catch (JsonException)
    {
        return Results.Problem("Body must be JSON.", statusCode: 400);
    }

    var (receipt, replay) = store.Apply(key, body?.ToJsonString() ?? "{}", req.Headers["X-Correlation-ID"].FirstOrDefault());
    return Results.Json(new { receiptId = receipt.ReceiptId, replay, receivedAtUtc = receipt.ReceivedAtUtc }, statusCode: replay ? 200 : 201);
});

app.MapGet("/api/billing/received", () => Results.Json(store.All()));
app.MapGet("/api/billing/stats", () => Results.Json(new { received = store.Requests, billingEffects = store.Count, replays = store.Replays }));
app.MapGet("/admin/outage", () => Results.Json(outage.Snapshot()));
app.MapPost("/admin/outage", (OutageRequest r) =>
{
    outage.Set(r.Enabled, r.FailNext);
    return Results.Json(outage.Snapshot());
});

await app.RunAsync();

internal sealed record OutageRequest(bool Enabled, int? FailNext);

internal sealed class OutageState
{
    private readonly Lock gate = new();
    private bool enabled;
    private int failNext;

    public void Set(bool on, int? next)
    {
        lock (this.gate)
        {
            this.enabled = on;
            this.failNext = next ?? 0;
        }
    }

    public bool ShouldFail()
    {
        lock (this.gate)
        {
            if (this.failNext > 0)
            {
                this.failNext--;
                return true;
            }

            return this.enabled;
        }
    }

    public object Snapshot()
    {
        lock (this.gate)
        {
            return new { enabled = this.enabled, failNext = this.failNext };
        }
    }
}

internal sealed record Receipt(string Key, string ReceiptId, DateTime ReceivedAtUtc, string Payload, string? CorrelationId);

/// <summary>Append-only JSON-lines store; one billing effect per idempotency key, survives restarts.</summary>
internal sealed class ReceiptStore
{
    private readonly ConcurrentDictionary<string, Receipt> receipts = new(StringComparer.Ordinal);
    private readonly string path;
    private readonly Lock gate = new();
    private long requests;
    private long replays;

    public ReceiptStore(string path)
    {
        this.path = path;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        if (File.Exists(path))
        {
            foreach (var line in File.ReadLines(path).Where(l => l.Length > 0))
            {
                var r = JsonSerializer.Deserialize<Receipt>(line)!;
                this.receipts[r.Key] = r;
            }
        }
    }

    public long Count => this.receipts.Count;

    public long Requests => Interlocked.Read(ref this.requests);

    public long Replays => Interlocked.Read(ref this.replays);

    public (Receipt Receipt, bool Replay) Apply(string key, string payload, string? corr)
    {
        Interlocked.Increment(ref this.requests);
        lock (this.gate)
        {
            if (this.receipts.TryGetValue(key, out var existing))
            {
                Interlocked.Increment(ref this.replays);
                return (existing, true);
            }

            var r = new Receipt(key, "BIL-" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant(), DateTime.UtcNow, payload, corr);
            File.AppendAllText(this.path, JsonSerializer.Serialize(r) + "\n");
            this.receipts[key] = r;
            return (r, false);
        }
    }

    public IReadOnlyList<Receipt> All() => this.receipts.Values.OrderBy(r => r.ReceivedAtUtc).ToList();
}
