using System.Security.Cryptography;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<CorporateDirectory>();
var app = builder.Build();

app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "FRA Corporate Server", version = 1 }));

app.MapPost("/api/hosts/register", (HostRegistration request, HttpRequest http, CorporateDirectory directory) =>
{
    if (!Authorized(http, "FRA_HOST_TOKEN"))
        return Results.Unauthorized();
    if (string.IsNullOrWhiteSpace(request.DeviceId) || request.DeviceId.Length > 100 ||
        string.IsNullOrWhiteSpace(request.DisplayName) || request.DisplayName.Length > 120)
        return Results.BadRequest(new { error = "Invalid device registration." });

    directory.Register(request.DeviceId.Trim(), request.DisplayName.Trim());
    return Results.Ok(new { registered = true, heartbeatSeconds = 15 });
});

app.MapPost("/api/hosts/heartbeat", (HostHeartbeat request, HttpRequest http, CorporateDirectory directory) =>
{
    if (!Authorized(http, "FRA_HOST_TOKEN"))
        return Results.Unauthorized();
    return directory.Heartbeat(request.DeviceId) ? Results.Ok(new { ok = true }) : Results.NotFound();
});

app.MapGet("/api/devices", (HttpRequest http, CorporateDirectory directory) =>
{
    if (!Authorized(http, "FRA_OPERATOR_TOKEN"))
        return Results.Unauthorized();
    return Results.Ok(directory.List());
});

app.MapPost("/api/requests", (CreateSupportRequest request, HttpRequest http, CorporateDirectory directory) =>
{
    if (!Authorized(http, "FRA_OPERATOR_TOKEN"))
        return Results.Unauthorized();
    if (string.IsNullOrWhiteSpace(request.DeviceId) || request.DeviceId.Length > 100 ||
        string.IsNullOrWhiteSpace(request.OperatorName) || request.OperatorName.Length > 120 ||
        (request.Organization?.Length ?? 0) > 120)
        return Results.BadRequest(new { error = "Invalid support request." });

    var item = directory.CreateRequest(request.DeviceId.Trim(), request.OperatorName.Trim(),
        string.IsNullOrWhiteSpace(request.Organization) ? "Фридом" : request.Organization.Trim());
    return item is null ? Results.NotFound(new { error = "Computer is not registered or offline." }) : Results.Ok(item);
});

app.MapGet("/api/hosts/{deviceId}/requests/next", (string deviceId, HttpRequest http, CorporateDirectory directory) =>
{
    if (!Authorized(http, "FRA_HOST_TOKEN"))
        return Results.Unauthorized();
    var item = directory.NextRequest(deviceId);
    return item is null ? Results.NoContent() : Results.Ok(item);
});

app.MapPost("/api/requests/{requestId:guid}/decision", (Guid requestId, ConsentDecision decision, HttpRequest http, CorporateDirectory directory) =>
{
    if (!Authorized(http, "FRA_HOST_TOKEN"))
        return Results.Unauthorized();
    return directory.Decide(requestId, decision.Approved)
        ? Results.Ok(new { accepted = true })
        : Results.NotFound(new { error = "Request not found, expired or already answered." });
});

app.Run();

static bool Authorized(HttpRequest request, string keyName)
{
    var expected = Environment.GetEnvironmentVariable(keyName);
    if (string.IsNullOrWhiteSpace(expected)) return false;
    var supplied = request.Headers.Authorization.ToString();
    if (!supplied.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)) return false;

    var suppliedBytes = System.Text.Encoding.UTF8.GetBytes(supplied[7..]);
    var expectedBytes = System.Text.Encoding.UTF8.GetBytes(expected);
    return suppliedBytes.Length == expectedBytes.Length &&
           CryptographicOperations.FixedTimeEquals(suppliedBytes, expectedBytes);
}

public sealed record HostRegistration(string DeviceId, string DisplayName);
public sealed record HostHeartbeat(string DeviceId);
public sealed record CreateSupportRequest(string DeviceId, string OperatorName, string? Organization);
public sealed record ConsentDecision(bool Approved);
public sealed record DeviceInfo(string DeviceId, string DisplayName, DateTimeOffset LastSeenUtc, bool Online);
public sealed record SupportRequest(Guid RequestId, string DeviceId, string OperatorName,
    string Organization, DateTimeOffset CreatedUtc, DateTimeOffset ExpiresUtc);

public sealed class CorporateDirectory
{
    private static readonly TimeSpan DeviceOnlineWindow = TimeSpan.FromSeconds(45);
    private static readonly TimeSpan RequestLifetime = TimeSpan.FromMinutes(2);
    private readonly object _gate = new();
    private readonly string _storagePath;
    private readonly Dictionary<string, DeviceInfo> _devices = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<Guid, SupportRequest> _requests = new();
    private readonly Dictionary<Guid, bool> _decisions = new();

    public CorporateDirectory(IConfiguration configuration)
    {
        _storagePath = configuration["FRA_DATA_FILE"] ?? "/data/fra-directory.json";
        Load();
    }

    public void Register(string id, string name)
    {
        lock (_gate)
        {
            _devices[id] = new DeviceInfo(id, name, DateTimeOffset.UtcNow, true);
            Save();
        }
    }

    public bool Heartbeat(string id)
    {
        lock (_gate)
        {
            if (!_devices.TryGetValue(id, out var item)) return false;
            _devices[id] = item with { LastSeenUtc = DateTimeOffset.UtcNow, Online = true };
            Save();
            return true;
        }
    }

    public IReadOnlyCollection<DeviceInfo> List()
    {
        lock (_gate)
        {
            var cutoff = DateTimeOffset.UtcNow - DeviceOnlineWindow;
            return _devices.Values.Select(d => d with { Online = d.LastSeenUtc >= cutoff })
                .OrderBy(d => d.DisplayName).ToArray();
        }
    }

    public SupportRequest? CreateRequest(string id, string operatorName, string organization)
    {
        lock (_gate)
        {
            var cutoff = DateTimeOffset.UtcNow - DeviceOnlineWindow;
            var device = _devices.Values.FirstOrDefault(d =>
                d.DeviceId.Equals(id, StringComparison.OrdinalIgnoreCase) && d.LastSeenUtc >= cutoff);
            if (device is null) return null;

            var now = DateTimeOffset.UtcNow;
            var item = new SupportRequest(Guid.NewGuid(), id, operatorName, organization, now, now + RequestLifetime);
            _requests[item.RequestId] = item;
            Save();
            return item;
        }
    }

    public SupportRequest? NextRequest(string id)
    {
        lock (_gate)
        {
            RemoveExpiredRequests();
            return _requests.Values
                .Where(r => r.DeviceId.Equals(id, StringComparison.OrdinalIgnoreCase) &&
                            !_decisions.ContainsKey(r.RequestId))
                .OrderBy(r => r.CreatedUtc).FirstOrDefault();
        }
    }

    public bool Decide(Guid id, bool approved)
    {
        lock (_gate)
        {
            RemoveExpiredRequests();
            if (!_requests.ContainsKey(id) || _decisions.ContainsKey(id)) return false;
            _decisions[id] = approved;
            Save();
            return true;
        }
    }

    private void RemoveExpiredRequests()
    {
        var now = DateTimeOffset.UtcNow;
        var expired = _requests.Values.Where(r => r.ExpiresUtc <= now).Select(r => r.RequestId).ToArray();
        if (expired.Length == 0) return;
        foreach (var id in expired)
        {
            _requests.Remove(id);
            _decisions.Remove(id);
        }
        Save();
    }

    private void Load()
    {
        if (!File.Exists(_storagePath)) return;
        try
        {
            var json = File.ReadAllText(_storagePath);
            var state = JsonSerializer.Deserialize<DirectoryState>(json);
            if (state is null) return;
            foreach (var device in state.Devices) _devices[device.DeviceId] = device;
            foreach (var request in state.Requests)
                if (request.ExpiresUtc > DateTimeOffset.UtcNow) _requests[request.RequestId] = request;
            foreach (var decision in state.Decisions)
                if (_requests.ContainsKey(decision.RequestId)) _decisions[decision.RequestId] = decision.Approved;
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException($"FRA directory data is invalid: {_storagePath}", ex);
        }
    }

    private void Save()
    {
        var directory = Path.GetDirectoryName(_storagePath);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        var state = new DirectoryState(_devices.Values.ToArray(), _requests.Values.ToArray(),
            _decisions.Select(pair => new DecisionEntry(pair.Key, pair.Value)).ToArray());
        var temporaryPath = _storagePath + ".tmp";
        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(state));
        File.Move(temporaryPath, _storagePath, true);
    }

    private sealed record DirectoryState(DeviceInfo[] Devices, SupportRequest[] Requests, DecisionEntry[] Decisions);
    private sealed record DecisionEntry(Guid RequestId, bool Approved);
}
