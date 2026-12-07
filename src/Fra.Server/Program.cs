using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<CorporateDirectory>();
builder.Services.AddSingleton<TokenStore>();
var app = builder.Build();

app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "FRA Corporate Server", version = 2 }));

app.MapGet("/api/me", (HttpRequest http, TokenStore tokens) =>
{
    var token = tokens.Authenticate(http, "admin", "host", "user");
    return token is null ? Results.Unauthorized() : Results.Ok(new { token.Id, token.Name, token.Role });
});

app.MapPost("/api/hosts/register", (HostRegistration request, HttpRequest http, TokenStore tokens, CorporateDirectory directory) =>
{
    var token = tokens.Authenticate(http, "host", "admin");
    if (token is null) return Results.Unauthorized();
    if (string.IsNullOrWhiteSpace(request.DeviceId) || request.DeviceId.Length > 100 ||
        string.IsNullOrWhiteSpace(request.DisplayName) || request.DisplayName.Length > 120)
        return Results.BadRequest(new { error = "Invalid device registration." });
    if (token.Role == "host" && !string.IsNullOrWhiteSpace(token.DeviceId) &&
        !token.DeviceId.Equals(request.DeviceId.Trim(), StringComparison.OrdinalIgnoreCase))
        return Results.Forbid();

    directory.Register(request.DeviceId.Trim(), request.DisplayName.Trim());
    return Results.Ok(new { registered = true, heartbeatSeconds = 15 });
});

app.MapPost("/api/hosts/heartbeat", (HostHeartbeat request, HttpRequest http, TokenStore tokens, CorporateDirectory directory) =>
{
    var token = tokens.Authenticate(http, "host", "admin");
    if (token is null) return Results.Unauthorized();
    if (token.Role == "host" && !string.IsNullOrWhiteSpace(token.DeviceId) &&
        !token.DeviceId.Equals(request.DeviceId, StringComparison.OrdinalIgnoreCase))
        return Results.Forbid();
    return directory.Heartbeat(request.DeviceId) ? Results.Ok(new { ok = true }) : Results.NotFound();
});

app.MapGet("/api/devices", (HttpRequest http, TokenStore tokens, CorporateDirectory directory) =>
{
    if (tokens.Authenticate(http, "admin") is null) return Results.Unauthorized();
    return Results.Ok(directory.List());
});

app.MapPost("/api/requests", (CreateSupportRequest request, HttpRequest http, TokenStore tokens, CorporateDirectory directory) =>
{
    if (tokens.Authenticate(http, "admin") is null) return Results.Unauthorized();
    if (string.IsNullOrWhiteSpace(request.DeviceId) || request.DeviceId.Length > 100 ||
        string.IsNullOrWhiteSpace(request.OperatorName) || request.OperatorName.Length > 120 ||
        (request.Organization?.Length ?? 0) > 120)
        return Results.BadRequest(new { error = "Invalid support request." });

    var item = directory.CreateRequest(request.DeviceId.Trim(), request.OperatorName.Trim(),
        string.IsNullOrWhiteSpace(request.Organization) ? "Фридом" : request.Organization.Trim());
    return item is null ? Results.NotFound(new { error = "Computer is not registered or offline." }) : Results.Ok(item);
});

app.MapGet("/api/hosts/{deviceId}/requests/next", (string deviceId, HttpRequest http, TokenStore tokens, CorporateDirectory directory) =>
{
    var token = tokens.Authenticate(http, "host", "admin");
    if (token is null) return Results.Unauthorized();
    if (token.Role == "host" && !string.IsNullOrWhiteSpace(token.DeviceId) &&
        !token.DeviceId.Equals(deviceId, StringComparison.OrdinalIgnoreCase))
        return Results.Forbid();
    var item = directory.NextRequest(deviceId);
    return item is null ? Results.NoContent() : Results.Ok(item);
});

app.MapPost("/api/requests/{requestId:guid}/decision", (Guid requestId, ConsentDecision decision, HttpRequest http, TokenStore tokens, CorporateDirectory directory) =>
{
    var token = tokens.Authenticate(http, "host", "admin");
    if (token is null) return Results.Unauthorized();
    return directory.Decide(requestId, decision.Approved, token.Role == "host" ? token.DeviceId : null)
        ? Results.Ok(new { accepted = true })
        : Results.NotFound(new { error = "Request not found, expired, outside token scope or already answered." });
});

app.Run();

public sealed record TokenRecord(string Id, string Name, string Role, string Hash, DateTimeOffset CreatedUtc,
    DateTimeOffset? RevokedUtc = null, string? DeviceId = null);

public sealed class TokenStore
{
    private readonly string _path;
    private readonly object _gate = new();
    public TokenStore(IConfiguration configuration) => _path = configuration["FRA_TOKEN_FILE"] ?? "/data/tokens.json";

    public TokenRecord? Authenticate(HttpRequest request, params string[] allowedRoles)
    {
        var header = request.Headers.Authorization.ToString();
        if (!header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)) return null;
        var secret = header[7..].Trim();
        if (secret.Length < 32 || secret.Length > 512) return null;
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(secret)));
        lock (_gate)
        {
            try
            {
                var records = File.Exists(_path)
                    ? JsonSerializer.Deserialize<List<TokenRecord>>(File.ReadAllText(_path)) ?? []
                    : [];
                var record = records.FirstOrDefault(x => x.RevokedUtc is null &&
                    CryptographicOperations.FixedTimeEquals(Convert.FromHexString(x.Hash), Convert.FromHexString(hash)));
                if (record is not null)
                    return allowedRoles.Contains(record.Role, StringComparer.Ordinal) ? record : null;

                // Temporary compatibility: keep the old shared credentials working only
                // until the first individual token is provisioned. Once the token store
                // contains any record, shared environment credentials are disabled.
                if (records.Count == 0)
                {
                    var legacyRole = MatchesLegacy(secret, "FRA_HOST_TOKEN") ? "host" :
                        MatchesLegacy(secret, "FRA_OPERATOR_TOKEN") ? "admin" : null;
                    if (legacyRole is not null && allowedRoles.Contains(legacyRole, StringComparer.Ordinal))
                        return new TokenRecord("legacy", "Legacy shared credential", legacyRole, hash, DateTimeOffset.UtcNow);
                }
                return null;
            }
            catch (Exception ex) when (ex is IOException or JsonException or FormatException)
            {
                throw new InvalidOperationException("FRA token store cannot be read safely.", ex);
            }
        }
    }

    private static bool MatchesLegacy(string supplied, string key)
    {
        var expected = Environment.GetEnvironmentVariable(key);
        if (string.IsNullOrWhiteSpace(expected)) return false;
        var a = Encoding.UTF8.GetBytes(supplied);
        var b = Encoding.UTF8.GetBytes(expected);
        return a.Length == b.Length && CryptographicOperations.FixedTimeEquals(a, b);
    }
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
        lock (_gate) { _devices[id] = new DeviceInfo(id, name, DateTimeOffset.UtcNow, true); Save(); }
    }

    public bool Heartbeat(string id)
    {
        lock (_gate)
        {
            if (!_devices.TryGetValue(id, out var item)) return false;
            _devices[id] = item with { LastSeenUtc = DateTimeOffset.UtcNow, Online = true };
            Save(); return true;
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
            if (!_devices.Values.Any(d => d.DeviceId.Equals(id, StringComparison.OrdinalIgnoreCase) && d.LastSeenUtc >= cutoff)) return null;
            var now = DateTimeOffset.UtcNow;
            var item = new SupportRequest(Guid.NewGuid(), id, operatorName, organization, now, now + RequestLifetime);
            _requests[item.RequestId] = item; Save(); return item;
        }
    }

    public SupportRequest? NextRequest(string id)
    {
        lock (_gate)
        {
            RemoveExpiredRequests();
            return _requests.Values.Where(r => r.DeviceId.Equals(id, StringComparison.OrdinalIgnoreCase) &&
                !_decisions.ContainsKey(r.RequestId)).OrderBy(r => r.CreatedUtc).FirstOrDefault();
        }
    }

    public bool Decide(Guid id, bool approved, string? scopedDeviceId)
    {
        lock (_gate)
        {
            RemoveExpiredRequests();
            if (!_requests.TryGetValue(id, out var request) || _decisions.ContainsKey(id)) return false;
            if (!string.IsNullOrWhiteSpace(scopedDeviceId) &&
                !request.DeviceId.Equals(scopedDeviceId, StringComparison.OrdinalIgnoreCase)) return false;
            _decisions[id] = approved; Save(); return true;
        }
    }

    private void RemoveExpiredRequests()
    {
        var expired = _requests.Values.Where(r => r.ExpiresUtc <= DateTimeOffset.UtcNow).Select(r => r.RequestId).ToArray();
        foreach (var id in expired) { _requests.Remove(id); _decisions.Remove(id); }
        if (expired.Length > 0) Save();
    }

    private void Load()
    {
        if (!File.Exists(_storagePath)) return;
        try
        {
            var state = JsonSerializer.Deserialize<DirectoryState>(File.ReadAllText(_storagePath));
            if (state is null) return;
            foreach (var d in state.Devices) _devices[d.DeviceId] = d;
            foreach (var r in state.Requests) if (r.ExpiresUtc > DateTimeOffset.UtcNow) _requests[r.RequestId] = r;
            foreach (var d in state.Decisions) if (_requests.ContainsKey(d.RequestId)) _decisions[d.RequestId] = d.Approved;
        }
        catch (JsonException ex) { throw new InvalidOperationException($"FRA directory data is invalid: {_storagePath}", ex); }
    }

    private void Save()
    {
        var dir = Path.GetDirectoryName(_storagePath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var state = new DirectoryState(_devices.Values.ToArray(), _requests.Values.ToArray(),
            _decisions.Select(x => new DecisionEntry(x.Key, x.Value)).ToArray());
        var temp = _storagePath + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(state));
        File.Move(temp, _storagePath, true);
    }

    private sealed record DirectoryState(DeviceInfo[] Devices, SupportRequest[] Requests, DecisionEntry[] Decisions);
    private sealed record DecisionEntry(Guid RequestId, bool Approved);
}
