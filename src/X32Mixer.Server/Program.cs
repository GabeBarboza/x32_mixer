using System.Net.Sockets;
using System.Text.Json.Serialization;
using X32Mixer.OscClient;
using X32Mixer.Server.Hubs;
using X32Mixer.Server.Session;
using X32Mixer.Server.Transport;
using X32Mixer.Storage;

var builder = WebApplication.CreateBuilder(args);

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
    options.SerializerOptions.NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals;
});

builder.Services.AddSignalR()
    .AddJsonProtocol(options =>
    {
        options.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter());
        options.PayloadSerializerOptions.NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals;
    });

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy
            .AllowAnyHeader()
            .AllowAnyMethod()
            .SetIsOriginAllowed(_ => true)
            .AllowCredentials();
    });
});

builder.Services.AddSingleton<IConnectionStore>(sp =>
{
    string connectionsPath = sp.GetRequiredService<IConfiguration>()["Storage:ConnectionsFilePath"]
        ?? Path.Combine("data", "connections.json");
    return new JsonConnectionStore(connectionsPath);
});
builder.Services.AddSingleton(_ => new X32TransportOptions());
builder.Services.AddSingleton<IConsoleTransportFactory, RealX32TransportFactory>();
builder.Services.AddSingleton<MixerSessionManager>();

var app = builder.Build();

app.Lifetime.ApplicationStopping.Register(() =>
{
    var sessionManager = app.Services.GetRequiredService<MixerSessionManager>();
    sessionManager.DisposeAsync().AsTask().GetAwaiter().GetResult();
});

app.UseCors();
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapHub<MixerHub>("/hubs/mixer");

app.MapGet("/api/connections", async (IConnectionStore store, CancellationToken ct) =>
{
    var items = await store.ListAsync(ct).ConfigureAwait(false);
    return Results.Ok(items);
});

app.MapPost("/api/connections", async (ConnectionUpsertRequest request, IConnectionStore store, CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(request.IpAddress))
    {
        return Results.BadRequest(new { error = "IpAddress is required." });
    }

    var connection = new SavedConsoleConnection
    {
        Id = request.Id ?? Guid.Empty,
        Label = string.IsNullOrWhiteSpace(request.Label) ? request.IpAddress : request.Label.Trim(),
        IpAddress = request.IpAddress.Trim(),
        Port = request.Port is > 0 ? request.Port.Value : 10023,
        LastConnectedAt = DateTimeOffset.UtcNow
    };

    var saved = await store.UpsertAsync(connection, ct).ConfigureAwait(false);
    return Results.Ok(saved);
});

app.MapDelete("/api/connections/{id:guid}", async (Guid id, IConnectionStore store, CancellationToken ct) =>
{
    bool deleted = await store.DeleteAsync(id, ct).ConfigureAwait(false);
    return deleted ? Results.NoContent() : Results.NotFound();
});

app.MapGet("/api/session", (MixerSessionManager sessionManager) =>
{
    return Results.Ok(sessionManager.CurrentSession);
});

app.MapPost("/api/session/simulator", async (MixerSessionManager sessionManager, CancellationToken ct) =>
{
    var session = await sessionManager.StartSimulatorAsync(ct).ConfigureAwait(false);
    return Results.Ok(session);
});

app.MapPost("/api/session/connect", async (
    ConnectSessionRequest request,
    MixerSessionManager sessionManager,
    IConnectionStore connectionStore,
    CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(request.IpAddress))
    {
        return Results.BadRequest(new { error = "IpAddress is required." });
    }

    int port = request.Port ?? 10023;
    if (port is < 1 or > 65535)
    {
        return Results.BadRequest(new { error = "Port must be between 1 and 65535." });
    }

    string ipAddress = request.IpAddress.Trim();
    try
    {
        var session = await sessionManager.ConnectRealAsync(ipAddress, port, request.Label, ct).ConfigureAwait(false);

        string label = string.IsNullOrWhiteSpace(request.Label)
            ? $"{session.ConsoleModel ?? "X32"} @ {ipAddress}"
            : request.Label.Trim();

        await connectionStore.UpsertAsync(new SavedConsoleConnection
        {
            Id = Guid.Empty,
            IpAddress = ipAddress,
            Port = port,
            Label = label,
            ConsoleModel = session.ConsoleModel,
            FirmwareVersion = session.FirmwareVersion,
            LastConnectedAt = DateTimeOffset.UtcNow
        }, ct).ConfigureAwait(false);

        return Results.Ok(session);
    }
    catch (TimeoutException)
    {
        return Results.Json(
            new { error = $"Console não respondeu em {ipAddress}:{port}" },
            statusCode: StatusCodes.Status504GatewayTimeout);
    }
    catch (SocketException)
    {
        return Results.Json(
            new { error = $"Console não respondeu em {ipAddress}:{port}" },
            statusCode: StatusCodes.Status502BadGateway);
    }
    catch (OperationCanceledException) when (!ct.IsCancellationRequested)
    {
        return Results.Json(
            new { error = $"Console não respondeu em {ipAddress}:{port}" },
            statusCode: StatusCodes.Status504GatewayTimeout);
    }
    catch (NotSupportedException ex)
    {
        return Results.Json(new { error = ex.Message }, statusCode: StatusCodes.Status501NotImplemented);
    }
});

app.MapPost("/api/session/disconnect", async (MixerSessionManager sessionManager, CancellationToken ct) =>
{
    var session = await sessionManager.DisconnectAsync(ct).ConfigureAwait(false);
    return Results.Ok(session);
});

app.MapFallbackToFile("index.html");

app.Run();

public sealed record ConnectionUpsertRequest(Guid? Id, string? Label, string IpAddress, int? Port);
public sealed record ConnectSessionRequest(string IpAddress, int? Port, string? Label);

public partial class Program { }
