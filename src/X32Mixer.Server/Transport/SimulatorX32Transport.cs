using X32Mixer.Protocol.Conversions;
using X32Mixer.Protocol.Domain;

namespace X32Mixer.Server.Transport;

/// <summary>
/// In-memory X32 console simulator with 32 channels, master strip, and 20 Hz meter generator.
/// </summary>
public sealed class SimulatorX32Transport : IConsoleTransport
{
    private static readonly string[] DefaultChannelNames =
    [
        "Kick", "Snare", "Hi-Hat", "Tom 1", "Tom 2", "Floor Tom", "Overhead L", "Overhead R",
        "Baixo", "Guitarra L", "Guitarra R", "Teclado L", "Teclado R", "Violao", "Voz Lead", "Back Vox 1",
        "Back Vox 2", "Sax", "Trompete", "Percussao", "Click", "Track L", "Track R", "Bumbo 2",
        "Caixa 2", "Ambient", "", "", "", "", "", ""
    ];

    private readonly ChannelStripState[] _channels = new ChannelStripState[32];
    private MasterStripState _master;
    private ConsoleSession _session;
    private CancellationTokenSource? _meterCts;
    private Task? _meterTask;
    private long _tick;

    public event Action<ConsoleSession>? SessionChanged;
    public event Action<ChannelStripState>? ChannelChanged;
    public event Action<MasterStripState>? MasterChanged;
    public event Action<MeterFrame>? MeterFrameReceived;

    public SimulatorX32Transport()
    {
        for (int i = 0; i < 32; i++)
        {
            float fader = i < 26 ? 0.55f + (i % 5) * 0.05f : 0.0f;
            float pan = i % 3 == 0 ? 0.5f : (i % 2 == 0 ? 0.35f : 0.65f);
            _channels[i] = new ChannelStripState(
                Index: i + 1,
                Name: DefaultChannelNames[i],
                Color: i % 16,
                Fader: fader,
                FaderDb: X32FaderCurve.FloatToDb(fader),
                Pan: pan,
                Muted: i >= 26,
                Solo: false);
        }

        _master = new MasterStripState(
            Name: "Main LR",
            Fader: 0.75f,
            FaderDb: X32FaderCurve.FloatToDb(0.75f),
            Pan: 0.5f,
            Muted: false);

        _session = new ConsoleSession(
            Mode: ConsoleMode.Simulator,
            Status: ConnectionStatus.Disconnected,
            IpAddress: "127.0.0.1",
            Port: 10023,
            ConsoleModel: "X32-SIM",
            FirmwareVersion: "4.09-SIM",
            AnySoloActive: false,
            LastActivityUtc: DateTimeOffset.UtcNow,
            ErrorMessage: null);
    }

    public ConsoleSession CurrentSession => _session;
    public IReadOnlyList<ChannelStripState> Channels => _channels;
    public MasterStripState Master => _master;

    public Task ConnectAsync(string ipAddress, int port, CancellationToken cancellationToken = default)
    {
        _session = _session with
        {
            Mode = ConsoleMode.Simulator,
            Status = ConnectionStatus.Connected,
            IpAddress = string.IsNullOrWhiteSpace(ipAddress) ? "127.0.0.1" : ipAddress,
            Port = port > 0 ? port : 10023,
            LastActivityUtc = DateTimeOffset.UtcNow,
            ErrorMessage = null
        };

        SessionChanged?.Invoke(_session);
        StartMeterLoop();
        return Task.CompletedTask;
    }

    public async Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        await StopMeterLoopAsync().ConfigureAwait(false);
        _session = _session with
        {
            Status = ConnectionStatus.Disconnected,
            LastActivityUtc = DateTimeOffset.UtcNow
        };
        SessionChanged?.Invoke(_session);
    }

    public Task SetChannelFaderAsync(int channel, float fader, CancellationToken cancellationToken = default)
    {
        int idx = ValidateChannelIndex(channel);
        float clamped = Math.Clamp(fader, 0f, 1f);
        var updated = _channels[idx] with
        {
            Fader = clamped,
            FaderDb = X32FaderCurve.FloatToDb(clamped)
        };
        _channels[idx] = updated;
        TouchSession();
        ChannelChanged?.Invoke(updated);
        return Task.CompletedTask;
    }

    public Task SetChannelMuteAsync(int channel, bool muted, CancellationToken cancellationToken = default)
    {
        int idx = ValidateChannelIndex(channel);
        var updated = _channels[idx] with { Muted = muted };
        _channels[idx] = updated;
        TouchSession();
        ChannelChanged?.Invoke(updated);
        return Task.CompletedTask;
    }

    public Task SetChannelPanAsync(int channel, float pan, CancellationToken cancellationToken = default)
    {
        int idx = ValidateChannelIndex(channel);
        float clamped = Math.Clamp(pan, 0f, 1f);
        var updated = _channels[idx] with { Pan = clamped };
        _channels[idx] = updated;
        TouchSession();
        ChannelChanged?.Invoke(updated);
        return Task.CompletedTask;
    }

    public Task SetChannelSoloAsync(int channel, bool solo, CancellationToken cancellationToken = default)
    {
        int idx = ValidateChannelIndex(channel);
        var updated = _channels[idx] with { Solo = solo };
        _channels[idx] = updated;
        ChannelChanged?.Invoke(updated);
        UpdateAnySoloActive();
        return Task.CompletedTask;
    }

    public Task SetChannelNameAsync(int channel, string name, CancellationToken cancellationToken = default)
    {
        int idx = ValidateChannelIndex(channel);
        string sanitized = ChannelNameSanitizer.Sanitize(name);
        var updated = _channels[idx] with { Name = sanitized };
        _channels[idx] = updated;
        TouchSession();
        ChannelChanged?.Invoke(updated);
        return Task.CompletedTask;
    }

    public Task SetMasterFaderAsync(float fader, CancellationToken cancellationToken = default)
    {
        float clamped = Math.Clamp(fader, 0f, 1f);
        _master = _master with
        {
            Fader = clamped,
            FaderDb = X32FaderCurve.FloatToDb(clamped)
        };
        TouchSession();
        MasterChanged?.Invoke(_master);
        return Task.CompletedTask;
    }

    public Task SetMasterMuteAsync(bool muted, CancellationToken cancellationToken = default)
    {
        _master = _master with { Muted = muted };
        TouchSession();
        MasterChanged?.Invoke(_master);
        return Task.CompletedTask;
    }

    public Task SetMasterPanAsync(float pan, CancellationToken cancellationToken = default)
    {
        float clamped = Math.Clamp(pan, 0f, 1f);
        _master = _master with { Pan = clamped };
        TouchSession();
        MasterChanged?.Invoke(_master);
        return Task.CompletedTask;
    }

    public Task SetMasterNameAsync(string name, CancellationToken cancellationToken = default)
    {
        string sanitized = ChannelNameSanitizer.Sanitize(name);
        _master = _master with { Name = sanitized };
        TouchSession();
        MasterChanged?.Invoke(_master);
        return Task.CompletedTask;
    }

    public Task ClearSoloAsync(CancellationToken cancellationToken = default)
    {
        for (int i = 0; i < 32; i++)
        {
            if (_channels[i].Solo)
            {
                _channels[i] = _channels[i] with { Solo = false };
                ChannelChanged?.Invoke(_channels[i]);
            }
        }

        UpdateAnySoloActive();
        return Task.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        await StopMeterLoopAsync().ConfigureAwait(false);
    }

    private void StartMeterLoop()
    {
        if (_meterCts is not null)
        {
            return;
        }

        _meterCts = new CancellationTokenSource();
        var token = _meterCts.Token;
        _meterTask = Task.Run(async () =>
        {
            using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(50));
            try
            {
                while (await timer.WaitForNextTickAsync(token).ConfigureAwait(false))
                {
                    EmitMeterFrame();
                }
            }
            catch (OperationCanceledException)
            {
                // Expected on disconnect/dispose.
            }
        }, token);
    }

    private async Task StopMeterLoopAsync()
    {
        if (_meterCts is null)
        {
            return;
        }

        await _meterCts.CancelAsync().ConfigureAwait(false);
        if (_meterTask is not null)
        {
            try
            {
                await _meterTask.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // Expected.
            }
        }

        _meterCts.Dispose();
        _meterCts = null;
        _meterTask = null;
    }

    private void EmitMeterFrame()
    {
        long tick = Interlocked.Increment(ref _tick);
        double phase = tick * 0.25;
        var levels = new float[32];
        float sum = 0f;
        int activeCount = 0;

        for (int i = 0; i < 32; i++)
        {
            var ch = _channels[i];
            if (ch.Muted || ch.Fader <= 0.001f)
            {
                levels[i] = 0f;
                continue;
            }

            float wave = (float)(0.45 + 0.35 * Math.Sin(phase + i * 0.4));
            float level = Math.Clamp(wave * ch.Fader, 0f, 1f);

            // Periodic clip peak >= 0.995 on channel 1 and channel 9 every ~40 ticks
            if ((i == 0 || i == 8) && tick % 40 == 0)
            {
                level = 0.996f;
            }

            levels[i] = level;
            sum += level;
            activeCount++;
        }

        float avg = activeCount > 0 ? sum / activeCount : 0f;
        float mainBase = _master.Muted ? 0f : Math.Clamp(avg * _master.Fader * 1.15f, 0f, 1f);
        float mainLeft = Math.Clamp(mainBase * 0.98f, 0f, 1f);
        float mainRight = Math.Clamp(mainBase * 1.02f, 0f, 1f);

        var frame = new MeterFrame(
            TimestampMs: DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            Channels: levels,
            MainLeft: mainLeft,
            MainRight: mainRight);

        MeterFrameReceived?.Invoke(frame);
    }

    private void UpdateAnySoloActive()
    {
        bool anySolo = Array.Exists(_channels, c => c.Solo);
        _session = _session with
        {
            AnySoloActive = anySolo,
            LastActivityUtc = DateTimeOffset.UtcNow
        };
        SessionChanged?.Invoke(_session);
    }

    private void TouchSession()
    {
        _session = _session with { LastActivityUtc = DateTimeOffset.UtcNow };
    }

    private static int ValidateChannelIndex(int channel)
    {
        if (channel < 1 || channel > 32)
        {
            throw new ArgumentOutOfRangeException(nameof(channel), channel, "Channel must be between 1 and 32.");
        }

        return channel - 1;
    }
}
