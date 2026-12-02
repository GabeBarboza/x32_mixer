using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using X32Mixer.Protocol.Domain;
using X32Mixer.Server.Session;
using X32Mixer.Storage;

namespace X32Mixer.Server.Tests;

public sealed class ServerIntegrationTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _connectionsFile;
    private readonly WebApplicationFactory<Program> _factory;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals
    };

    public ServerIntegrationTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"x32_server_tests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
        _connectionsFile = Path.Combine(_tempDir, "connections.json");

        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Development");
                builder.ConfigureAppConfiguration((_, config) =>
                {
                    config.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["Storage:ConnectionsFilePath"] = _connectionsFile
                    });
                });
            });
    }

    public void Dispose()
    {
        _factory.Dispose();
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    private HubConnection CreateHubConnection()
    {
        var server = _factory.Server;
        return new HubConnectionBuilder()
            .WithUrl(new Uri(server.BaseAddress, "/hubs/mixer"), options =>
            {
                options.HttpMessageHandlerFactory = _ => server.CreateHandler();
            })
            .AddJsonProtocol(options =>
            {
                options.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter());
                options.PayloadSerializerOptions.NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals;
            })
            .Build();
    }

    [Fact]
    public async Task CA1_StartSimulator_ReturnsConnectedAndBroadcastsStateSnapshot()
    {
        using var client = _factory.CreateClient();

        var response = await client.PostAsync("/api/session/simulator", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>(JsonOptions);
        Assert.Equal("Simulator", body.GetProperty("mode").GetString());
        Assert.Equal("Connected", body.GetProperty("status").GetString());

        var snapshotTcs = new TaskCompletionSource<StateSnapshot>(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var hub = CreateHubConnection();
        hub.On<StateSnapshot>("StateSnapshot", snapshot => snapshotTcs.TrySetResult(snapshot));

        await hub.StartAsync();
        var snapshot = await snapshotTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(ConsoleMode.Simulator, snapshot.Session.Mode);
        Assert.Equal(ConnectionStatus.Connected, snapshot.Session.Status);
        Assert.Equal(32, snapshot.Channels.Length);
        Assert.Contains(snapshot.Channels, c => c.Name == string.Empty);
        Assert.Equal("Main LR", snapshot.Master.Name);
        Assert.Equal(0.0f, snapshot.Master.FaderDb, precision: 2);
    }

    [Fact]
    public async Task CA2_MultiClientSignalR_SyncsChannelUpdates()
    {
        using var client = _factory.CreateClient();
        await client.PostAsync("/api/session/simulator", null);

        await using var hubA = CreateHubConnection();
        await using var hubB = CreateHubConnection();

        var ch1Updated = new TaskCompletionSource<ChannelStripState>(TaskCreationOptions.RunContinuationsAsynchronously);
        var ch2Updated = new TaskCompletionSource<ChannelStripState>(TaskCreationOptions.RunContinuationsAsynchronously);
        var ch3Updated = new TaskCompletionSource<ChannelStripState>(TaskCreationOptions.RunContinuationsAsynchronously);

        hubB.On<ChannelStripState>("ChannelUpdated", ch =>
        {
            if (ch.Index == 1 && Math.Abs(ch.Fader - 0.75f) < 0.001f) ch1Updated.TrySetResult(ch);
            if (ch.Index == 2 && ch.Muted) ch2Updated.TrySetResult(ch);
            if (ch.Index == 3 && ch.Name == "Guitarra Sol") ch3Updated.TrySetResult(ch);
        });

        await hubA.StartAsync();
        await hubB.StartAsync();

        await hubA.InvokeAsync("SetChannelFader", 1, 0.75f);
        await hubA.InvokeAsync("SetChannelMute", 2, true);
        await hubA.InvokeAsync("SetChannelName", 3, "Guitarra Solo Extra");

        var c1 = await ch1Updated.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var c2 = await ch2Updated.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var c3 = await ch3Updated.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(0.0f, c1.FaderDb, precision: 2);
        Assert.True(c2.Muted);
        Assert.Equal("Guitarra Sol", c3.Name);
    }

    [Fact]
    public async Task CA3_ClearSolo_ResetsAllChannelsAndUpdatesSession()
    {
        using var client = _factory.CreateClient();
        await client.PostAsync("/api/session/simulator", null);

        await using var hub = CreateHubConnection();
        var soloClearedTcs = new TaskCompletionSource<ConsoleSession>(TaskCreationOptions.RunContinuationsAsynchronously);
        var soloActiveTcs = new TaskCompletionSource<ConsoleSession>(TaskCreationOptions.RunContinuationsAsynchronously);

        hub.On<ConsoleSession>("SessionUpdated", session =>
        {
            if (session.AnySoloActive) soloActiveTcs.TrySetResult(session);
            else if (soloActiveTcs.Task.IsCompleted) soloClearedTcs.TrySetResult(session);
        });

        await hub.StartAsync();

        await hub.InvokeAsync("SetChannelSolo", 1, true);
        await hub.InvokeAsync("SetChannelSolo", 5, true);
        var activeSession = await soloActiveTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.True(activeSession.AnySoloActive);

        await hub.InvokeAsync("ClearSolo");
        var clearedSession = await soloClearedTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.False(clearedSession.AnySoloActive);

        // Reconnect a new client to verify all 32 channels have solo == false in snapshot
        var snapshotTcs = new TaskCompletionSource<StateSnapshot>(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var hub2 = CreateHubConnection();
        hub2.On<StateSnapshot>("StateSnapshot", s => snapshotTcs.TrySetResult(s));
        await hub2.StartAsync();
        var snapshot = await snapshotTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.All(snapshot.Channels, ch => Assert.False(ch.Solo));
    }

    [Fact]
    public async Task CA4_Simulator_EmitsMeterFramesAt20Hz()
    {
        using var client = _factory.CreateClient();
        await client.PostAsync("/api/session/simulator", null);

        var frames = new ConcurrentBag<MeterFrame>();
        await using var hub = CreateHubConnection();
        hub.On<MeterFrame>("MeterFrame", frame => frames.Add(frame));

        await hub.StartAsync();
        await Task.Delay(500);

        Assert.True(frames.Count >= 7, $"Expected at least 7 MeterFrame events in 500ms, got {frames.Count}.");
        var sample = frames.First();
        Assert.Equal(32, sample.Channels.Length);
        Assert.InRange(sample.MainLeft, 0f, 1f);
        Assert.InRange(sample.MainRight, 0f, 1f);
    }

    [Fact]
    public async Task CA5_ConnectionsCrud_PersistsAndDeletes()
    {
        using var client = _factory.CreateClient();

        var createResp = await client.PostAsJsonAsync("/api/connections", new
        {
            label = "Igreja Sede",
            ipAddress = "192.168.1.50",
            port = 10023
        });
        Assert.Equal(HttpStatusCode.OK, createResp.StatusCode);

        var created = await createResp.Content.ReadFromJsonAsync<SavedConsoleConnection>(JsonOptions);
        Assert.NotNull(created);
        Assert.NotEqual(Guid.Empty, created!.Id);
        Assert.Equal("Igreja Sede", created.Label);

        var list = await client.GetFromJsonAsync<List<SavedConsoleConnection>>("/api/connections", JsonOptions);
        Assert.NotNull(list);
        Assert.Single(list!);
        Assert.Equal(created.Id, list[0].Id);

        var deleteResp = await client.DeleteAsync($"/api/connections/{created.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResp.StatusCode);

        var listAfterDelete = await client.GetFromJsonAsync<List<SavedConsoleConnection>>("/api/connections", JsonOptions);
        Assert.NotNull(listAfterDelete);
        Assert.Empty(listAfterDelete!);
    }
}
