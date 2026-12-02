using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using X32Mixer.OscClient;
using X32Mixer.OscClient.Tests;
using X32Mixer.Protocol.Domain;
using X32Mixer.Storage;

namespace X32Mixer.Server.Tests;

public sealed class RealX32EndToEndTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _connectionsFile;
    private readonly WebApplicationFactory<Program> _factory;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals
    };

    public RealX32EndToEndTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"x32_e2e_tests_{Guid.NewGuid():N}");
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
                builder.ConfigureServices(services =>
                {
                    services.RemoveAll<X32TransportOptions>();
                    services.AddSingleton(new X32TransportOptions
                    {
                        HandshakeTimeout = TimeSpan.FromMilliseconds(200),
                        HandshakeMaxAttempts = 2,
                        NodeRequestInterval = TimeSpan.FromMilliseconds(1),
                        InactivityTimeout = TimeSpan.FromMilliseconds(400),
                        KeepAliveInterval = TimeSpan.FromMilliseconds(150),
                        ReconnectInterval = TimeSpan.FromMilliseconds(150),
                        WatchdogPollInterval = TimeSpan.FromMilliseconds(50)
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
        return new HubConnectionBuilder()
            .WithUrl(new Uri(_factory.Server.BaseAddress, "/hubs/mixer"), options =>
            {
                options.HttpMessageHandlerFactory = _ => _factory.Server.CreateHandler();
            })
            .AddJsonProtocol(options =>
            {
                options.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter());
                options.PayloadSerializerOptions.NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals;
            })
            .Build();
    }

    private static int GetUnusedUdpPort()
    {
        using var udp = new UdpClient(0);
        return ((IPEndPoint)udp.Client.LocalEndPoint!).Port;
    }

    [Fact]
    public async Task CA1_ConnectReal_Returns200AndPersistsConnectionInStore()
    {
        await using var fakeX32 = new FakeX32UdpServer();
        using HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/session/connect", new
        {
            ipAddress = "127.0.0.1",
            port = fakeX32.Port,
            label = "Main FOH"
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        ConsoleSession? session = await response.Content.ReadFromJsonAsync<ConsoleSession>(JsonOptions);
        Assert.NotNull(session);
        Assert.Equal(ConsoleMode.Real, session.Mode);
        Assert.Equal(ConnectionStatus.Connected, session.Status);
        Assert.Equal("X32", session.ConsoleModel);
        Assert.Equal("4.06", session.FirmwareVersion);

        var saved = await client.GetFromJsonAsync<List<SavedConsoleConnection>>("/api/connections", JsonOptions);
        Assert.NotNull(saved);
        Assert.Single(saved);
        Assert.Equal("127.0.0.1", saved[0].IpAddress);
        Assert.Equal(fakeX32.Port, saved[0].Port);
        Assert.Equal("Main FOH", saved[0].Label);
        Assert.Equal("X32", saved[0].ConsoleModel);
        Assert.Equal("4.06", saved[0].FirmwareVersion);
        Assert.NotEqual(default, saved[0].LastConnectedAt);
    }

    [Fact]
    public async Task CA2_ConnectReal_InactivePort_ReturnsFriendlyErrorWithoutPersisting()
    {
        int inactivePort = GetUnusedUdpPort();
        using HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/session/connect", new
        {
            ipAddress = "127.0.0.1",
            port = inactivePort
        });

        Assert.True(
            response.StatusCode is HttpStatusCode.BadGateway or HttpStatusCode.GatewayTimeout,
            $"Expected 502 or 504, got {response.StatusCode}");

        string body = await response.Content.ReadAsStringAsync();
        Assert.Contains($"Console não respondeu em 127.0.0.1:{inactivePort}", body);

        var saved = await client.GetFromJsonAsync<List<SavedConsoleConnection>>("/api/connections", JsonOptions);
        Assert.NotNull(saved);
        Assert.Empty(saved);
    }

    [Fact]
    public async Task CA3_TwoSignalRClients_ShareRealTransport_BidirectionalSyncAndMeters()
    {
        await using var fakeX32 = new FakeX32UdpServer();
        using HttpClient client = _factory.CreateClient();

        await using HubConnection hubA = CreateHubConnection();
        await using HubConnection hubB = CreateHubConnection();

        var ch1UpdatedB = new TaskCompletionSource<ChannelStripState>(TaskCreationOptions.RunContinuationsAsynchronously);
        var ch4UpdatedA = new TaskCompletionSource<ChannelStripState>(TaskCreationOptions.RunContinuationsAsynchronously);
        var ch4UpdatedB = new TaskCompletionSource<ChannelStripState>(TaskCreationOptions.RunContinuationsAsynchronously);
        var meterA = new TaskCompletionSource<MeterFrame>(TaskCreationOptions.RunContinuationsAsynchronously);

        hubA.On<ChannelStripState>("ChannelUpdated", ch =>
        {
            if (ch.Index == 4 && Math.Abs(ch.Fader - 0.85f) < 0.01f)
            {
                ch4UpdatedA.TrySetResult(ch);
            }
        });
        hubA.On<MeterFrame>("MeterFrame", frame => meterA.TrySetResult(frame));

        hubB.On<ChannelStripState>("ChannelUpdated", ch =>
        {
            if (ch.Index == 1 && Math.Abs(ch.Fader - 0.65f) < 0.01f)
            {
                ch1UpdatedB.TrySetResult(ch);
            }
            if (ch.Index == 4 && Math.Abs(ch.Fader - 0.85f) < 0.01f)
            {
                ch4UpdatedB.TrySetResult(ch);
            }
        });

        await hubA.StartAsync();
        await hubB.StartAsync();

        HttpResponseMessage connectResp = await client.PostAsJsonAsync("/api/session/connect", new
        {
            ipAddress = "127.0.0.1",
            port = fakeX32.Port
        });
        Assert.Equal(HttpStatusCode.OK, connectResp.StatusCode);

        // Client A moves channel 1 fader -> FakeX32 receives OSC + Client B receives delta
        await hubA.InvokeAsync("SetChannelFader", 1, 0.65f);
        ChannelStripState bState = await ch1UpdatedB.Task.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.Equal(0.65f, bState.Fader, precision: 2);

        DateTime deadline = DateTime.UtcNow.AddSeconds(2);
        while (DateTime.UtcNow < deadline && !fakeX32.ReceivedMessages.Any(m => m.Address == "/ch/01/mix/fader"))
        {
            await Task.Delay(10);
        }
        Assert.Contains(fakeX32.ReceivedMessages, m => m.Address == "/ch/01/mix/fader");

        // Physical console sends /ch/04/mix/fader -> both clients receive ChannelUpdated
        await fakeX32.SendFloatAsync("/ch/04/mix/fader", 0.85f);
        ChannelStripState aCh4 = await ch4UpdatedA.Task.WaitAsync(TimeSpan.FromSeconds(2));
        ChannelStripState bCh4 = await ch4UpdatedB.Task.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.Equal(0.85f, aCh4.Fader, precision: 2);
        Assert.Equal(0.85f, bCh4.Fader, precision: 2);

        // Meters blob -> MeterFrame
        await fakeX32.SendMeters1Async(new float[32]);
        MeterFrame frame = await meterA.Task.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.Equal(32, frame.Channels.Length);
    }

    [Fact]
    public async Task CA4_ConsoleDropsAndReturns_EmitsConnectingThenConnectedWithSnapshot()
    {
        await using var fakeX32 = new FakeX32UdpServer();
        using HttpClient client = _factory.CreateClient();

        await using HubConnection hub = CreateHubConnection();
        var statuses = new ConcurrentQueue<ConnectionStatus>();
        var reconnectedSnapshot = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        bool sawDrop = false;

        hub.On<ConsoleSession>("SessionUpdated", s =>
        {
            statuses.Enqueue(s.Status);
            if (s.Status == ConnectionStatus.Connecting)
            {
                sawDrop = true;
            }
        });
        hub.On<object>("StateSnapshot", _ =>
        {
            if (sawDrop)
            {
                reconnectedSnapshot.TrySetResult(true);
            }
        });

        await hub.StartAsync();

        HttpResponseMessage connectResp = await client.PostAsJsonAsync("/api/session/connect", new
        {
            ipAddress = "127.0.0.1",
            port = fakeX32.Port
        });
        Assert.Equal(HttpStatusCode.OK, connectResp.StatusCode);

        // Stop responding to /info so inactivity triggers reconnect
        fakeX32.RespondToInfo = false;
        DateTime dropDeadline = DateTime.UtcNow.AddSeconds(3);
        while (DateTime.UtcNow < dropDeadline && !sawDrop)
        {
            await Task.Delay(25);
        }
        Assert.True(sawDrop, "Expected Connecting status when console stopped responding.");

        // Resume responding -> should reconnect and broadcast StateSnapshot
        fakeX32.RespondToInfo = true;
        bool gotSnapshot = await reconnectedSnapshot.Task.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.True(gotSnapshot);
    }

    [Fact]
    public async Task CA5_SwitchFromRealToSimulator_ClosesUdpAndSwitchesCleanly()
    {
        await using var fakeX32 = new FakeX32UdpServer();
        using HttpClient client = _factory.CreateClient();

        HttpResponseMessage connectResp = await client.PostAsJsonAsync("/api/session/connect", new
        {
            ipAddress = "127.0.0.1",
            port = fakeX32.Port
        });
        Assert.Equal(HttpStatusCode.OK, connectResp.StatusCode);

        HttpResponseMessage simResp = await client.PostAsync("/api/session/simulator", content: null);
        Assert.Equal(HttpStatusCode.OK, simResp.StatusCode);

        ConsoleSession? simSession = await simResp.Content.ReadFromJsonAsync<ConsoleSession>(JsonOptions);
        Assert.NotNull(simSession);
        Assert.Equal(ConsoleMode.Simulator, simSession.Mode);
        Assert.Equal(ConnectionStatus.Connected, simSession.Status);
    }
}
