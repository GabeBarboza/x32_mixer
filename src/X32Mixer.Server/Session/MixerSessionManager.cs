using Microsoft.AspNetCore.SignalR;
using X32Mixer.Protocol.Domain;
using X32Mixer.Server.Hubs;
using X32Mixer.Server.Transport;

namespace X32Mixer.Server.Session;

/// <summary>
/// Full state snapshot sent to SignalR clients upon connection or mode switch.
/// </summary>
public sealed record StateSnapshot(
    ConsoleSession Session,
    ChannelStripState[] Channels,
    MasterStripState Master);

/// <summary>
/// Coordinates the single active console session (Simulator or real X32) and broadcasts updates via SignalR.
/// </summary>
public sealed class MixerSessionManager : IAsyncDisposable
{
    private readonly IHubContext<MixerHub> _hubContext;
    private readonly IConsoleTransportFactory _transportFactory;
    private readonly ILogger<MixerSessionManager> _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);

    private readonly ChannelStripState[] _channels = new ChannelStripState[32];
    private MasterStripState _master;
    private ConsoleSession _session;
    private IConsoleTransport? _activeTransport;
    private int _connectedClients;
    private int _disposed;

    public MixerSessionManager(
        IHubContext<MixerHub> hubContext,
        IConsoleTransportFactory transportFactory,
        ILogger<MixerSessionManager> logger)
    {
        _hubContext = hubContext;
        _transportFactory = transportFactory;
        _logger = logger;

        for (int i = 0; i < 32; i++)
        {
            _channels[i] = new ChannelStripState(
                Index: i + 1,
                Name: string.Empty,
                Color: 0,
                Fader: 0f,
                FaderDb: float.NegativeInfinity,
                Pan: 0.5f,
                Muted: false,
                Solo: false);
        }

        _master = new MasterStripState("Main LR", 0.75f, 0f, 0.5f, false);
        _session = new ConsoleSession(
            Mode: ConsoleMode.Real,
            Status: ConnectionStatus.Disconnected,
            IpAddress: string.Empty,
            Port: 10023,
            ConsoleModel: null,
            FirmwareVersion: null,
            AnySoloActive: false,
            LastActivityUtc: DateTimeOffset.UtcNow,
            ErrorMessage: null);
    }

    public ConsoleSession CurrentSession => _session;

    public StateSnapshot GetSnapshot()
    {
        return new StateSnapshot(_session, (ChannelStripState[])_channels.Clone(), _master);
    }

    public void OnClientConnected()
    {
        int count = Interlocked.Increment(ref _connectedClients);
        _logger.LogInformation("SignalR client connected. Active clients: {ClientCount}", count);
    }

    public void OnClientDisconnected()
    {
        int count = Interlocked.Decrement(ref _connectedClients);
        _logger.LogInformation("SignalR client disconnected. Active clients: {ClientCount}", Math.Max(0, count));
    }

    public async Task<ConsoleSession> StartSimulatorAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await CloseActiveTransportLockedAsync(cancellationToken).ConfigureAwait(false);

            var simulator = new SimulatorX32Transport();
            for (int i = 0; i < 32; i++)
            {
                _channels[i] = simulator.Channels[i];
            }
            _master = simulator.Master;
            _session = simulator.CurrentSession;

            SubscribeTransport(simulator);
            _activeTransport = simulator;

            _logger.LogInformation("Starting Simulator X32 session.");
            await simulator.ConnectAsync("127.0.0.1", 10023, cancellationToken).ConfigureAwait(false);

            await _hubContext.Clients.All.SendAsync("StateSnapshot", GetSnapshot(), cancellationToken).ConfigureAwait(false);
            return _session;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<ConsoleSession> ConnectRealAsync(
        string ipAddress,
        int port,
        string? label,
        CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await CloseActiveTransportLockedAsync(cancellationToken).ConfigureAwait(false);

            _session = _session with
            {
                Mode = ConsoleMode.Real,
                Status = ConnectionStatus.Connecting,
                IpAddress = ipAddress,
                Port = port,
                ConsoleModel = null,
                FirmwareVersion = null,
                AnySoloActive = false,
                LastActivityUtc = DateTimeOffset.UtcNow,
                ErrorMessage = null
            };
            await _hubContext.Clients.All.SendAsync("SessionUpdated", _session, cancellationToken).ConfigureAwait(false);

            var transport = _transportFactory.CreateRealTransport();
            SubscribeTransport(transport);
            _activeTransport = transport;

            _logger.LogInformation("Connecting to real X32 console at {IpAddress}:{Port} ({Label}).", ipAddress, port, label ?? "unnamed");
            await transport.ConnectAsync(ipAddress, port, cancellationToken).ConfigureAwait(false);

            await _hubContext.Clients.All.SendAsync("StateSnapshot", GetSnapshot(), cancellationToken).ConfigureAwait(false);
            await _hubContext.Clients.All.SendAsync("SessionUpdated", _session, cancellationToken).ConfigureAwait(false);
            return _session;
        }
        catch (Exception ex) when (ex is not NotSupportedException)
        {
            _logger.LogError(ex, "Failed to connect to real X32 console at {IpAddress}:{Port}.", ipAddress, port);
            await CloseActiveTransportLockedAsync(CancellationToken.None).ConfigureAwait(false);

            _session = _session with
            {
                Mode = ConsoleMode.Real,
                Status = ConnectionStatus.Error,
                IpAddress = ipAddress,
                Port = port,
                LastActivityUtc = DateTimeOffset.UtcNow,
                ErrorMessage = $"Console não respondeu em {ipAddress}:{port}"
            };
            await BroadcastSafeAsync("SessionUpdated", _session).ConfigureAwait(false);
            throw;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<ConsoleSession> DisconnectAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await CloseActiveTransportLockedAsync(cancellationToken).ConfigureAwait(false);
            _session = _session with
            {
                Status = ConnectionStatus.Disconnected,
                AnySoloActive = false,
                LastActivityUtc = DateTimeOffset.UtcNow,
                ErrorMessage = null
            };
            _logger.LogInformation("Console session disconnected.");
            await _hubContext.Clients.All.SendAsync("SessionUpdated", _session, cancellationToken).ConfigureAwait(false);
            return _session;
        }
        finally
        {
            _gate.Release();
        }
    }

    public Task SetChannelFaderAsync(int channel, float value, CancellationToken cancellationToken = default) =>
        ExecuteTransportCommandAsync(t => t.SetChannelFaderAsync(channel, value, cancellationToken), "SetChannelFader", cancellationToken);

    public Task SetChannelPanAsync(int channel, float value, CancellationToken cancellationToken = default) =>
        ExecuteTransportCommandAsync(t => t.SetChannelPanAsync(channel, value, cancellationToken), "SetChannelPan", cancellationToken);

    public Task SetChannelMuteAsync(int channel, bool muted, CancellationToken cancellationToken = default) =>
        ExecuteTransportCommandAsync(t => t.SetChannelMuteAsync(channel, muted, cancellationToken), "SetChannelMute", cancellationToken);

    public Task SetChannelSoloAsync(int channel, bool solo, CancellationToken cancellationToken = default) =>
        ExecuteTransportCommandAsync(t => t.SetChannelSoloAsync(channel, solo, cancellationToken), "SetChannelSolo", cancellationToken);

    public Task SetChannelNameAsync(int channel, string name, CancellationToken cancellationToken = default) =>
        ExecuteTransportCommandAsync(t => t.SetChannelNameAsync(channel, name, cancellationToken), "SetChannelName", cancellationToken);

    public Task SetMasterFaderAsync(float value, CancellationToken cancellationToken = default) =>
        ExecuteTransportCommandAsync(t => t.SetMasterFaderAsync(value, cancellationToken), "SetMasterFader", cancellationToken);

    public Task SetMasterMuteAsync(bool muted, CancellationToken cancellationToken = default) =>
        ExecuteTransportCommandAsync(t => t.SetMasterMuteAsync(muted, cancellationToken), "SetMasterMute", cancellationToken);

    public Task ClearSoloAsync(CancellationToken cancellationToken = default) =>
        ExecuteTransportCommandAsync(t => t.ClearSoloAsync(cancellationToken), "ClearSolo", cancellationToken);

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            await CloseActiveTransportLockedAsync(CancellationToken.None).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
            _gate.Dispose();
        }
    }

    private async Task ExecuteTransportCommandAsync(
        Func<IConsoleTransport, Task> command,
        string commandName,
        CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_activeTransport is null)
            {
                _logger.LogWarning("Ignored command {CommandName}: no active console session.", commandName);
                return;
            }

            await command(_activeTransport).ConfigureAwait(false);
        }
        catch (ArgumentOutOfRangeException ex)
        {
            _logger.LogWarning(ex, "Invalid arguments for command {CommandName}.", commandName);
            throw;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task CloseActiveTransportLockedAsync(CancellationToken cancellationToken)
    {
        if (_activeTransport is null)
        {
            return;
        }

        var old = _activeTransport;
        _activeTransport = null;
        UnsubscribeTransport(old);

        try
        {
            await old.DisconnectAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error while disconnecting previous transport.");
        }

        await old.DisposeAsync().ConfigureAwait(false);
    }

    private void SubscribeTransport(IConsoleTransport transport)
    {
        transport.SessionChanged += OnSessionChanged;
        transport.ChannelChanged += OnChannelChanged;
        transport.MasterChanged += OnMasterChanged;
        transport.MeterFrameReceived += OnMeterFrameReceived;
    }

    private void UnsubscribeTransport(IConsoleTransport transport)
    {
        transport.SessionChanged -= OnSessionChanged;
        transport.ChannelChanged -= OnChannelChanged;
        transport.MasterChanged -= OnMasterChanged;
        transport.MeterFrameReceived -= OnMeterFrameReceived;
    }

    private void OnSessionChanged(ConsoleSession session)
    {
        bool reconnected = _session.Status == ConnectionStatus.Connecting && session.Status == ConnectionStatus.Connected;
        _session = session;
        if (reconnected)
        {
            _ = BroadcastSafeAsync("StateSnapshot", GetSnapshot());
        }
        _ = BroadcastSafeAsync("SessionUpdated", session);
    }

    private void OnChannelChanged(ChannelStripState channel)
    {
        if (channel.Index >= 1 && channel.Index <= 32)
        {
            _channels[channel.Index - 1] = channel;
        }
        _ = BroadcastSafeAsync("ChannelUpdated", channel);
    }

    private void OnMasterChanged(MasterStripState master)
    {
        _master = master;
        _ = BroadcastSafeAsync("MasterUpdated", master);
    }

    private void OnMeterFrameReceived(MeterFrame frame)
    {
        _ = BroadcastSafeAsync("MeterFrame", frame);
    }

    private async Task BroadcastSafeAsync(string method, object payload)
    {
        try
        {
            await _hubContext.Clients.All.SendAsync(method, payload).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Failed to broadcast {Method} to SignalR clients.", method);
        }
    }
}
