using System.Buffers;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using X32Mixer.Protocol.Addresses;
using X32Mixer.Protocol.Conversions;
using X32Mixer.Protocol.Domain;
using X32Mixer.Protocol.Osc;

namespace X32Mixer.OscClient;

/// <summary>
/// Real UDP OSC transport for Behringer X32 and Midas M32 consoles over a single reused UDP socket.
/// </summary>
public sealed class RealX32Transport : IConsoleTransport
{
    private readonly X32TransportOptions _options;
    private readonly SemaphoreSlim _lifecycleLock = new(1, 1);
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private readonly object _stateLock = new();

    private readonly ChannelStripState[] _channels = new ChannelStripState[X32Addresses.MaxChannel];
    private MasterStripState _master = new("Master", 0f, float.NegativeInfinity, 0.5f, false);
    private readonly float[] _latestMeterChannels = new float[MetersBlobDecoder.ChannelCount];
    private float _latestMainLeft;
    private float _latestMainRight;

    private UdpClient? _udpClient;
    private CancellationTokenSource? _sessionCts;
    private Task? _receiveTask;
    private Task? _keepAliveTask;
    private Task? _watchdogTask;

    private ConsoleSession _session = new(
        ConsoleMode.Real,
        ConnectionStatus.Disconnected,
        string.Empty,
        10023,
        null,
        null,
        false,
        DateTimeOffset.MinValue,
        null);

    private TaskCompletionSource<ConsoleInfo>? _pendingInfoTcs;
    private volatile bool _isReconnecting;

    public RealX32Transport(X32TransportOptions? options = null)
    {
        _options = options ?? new X32TransportOptions();
        ResetState();
    }

    public event Action<ConsoleSession>? SessionChanged;
    public event Action<ChannelStripState>? ChannelChanged;
    public event Action<MasterStripState>? MasterChanged;
    public event Action<MeterFrame>? MeterFrameReceived;

    public ConsoleSession CurrentSession
    {
        get
        {
            lock (_stateLock)
            {
                return _session;
            }
        }
    }

    public async Task ConnectAsync(string ipAddress, int port, CancellationToken cancellationToken = default)
    {
        await _lifecycleLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await DisconnectInternalAsync().ConfigureAwait(false);
            ResetState();

            var endpoint = new IPEndPoint(IPAddress.Parse(ipAddress), port);
            var udp = new UdpClient(0);
            udp.Connect(endpoint);
            _udpClient = udp;

            UpdateSession(s => s with
            {
                Status = ConnectionStatus.Connecting,
                IpAddress = ipAddress,
                Port = port,
                ConsoleModel = null,
                FirmwareVersion = null,
                ErrorMessage = null,
                LastActivityUtc = DateTimeOffset.UtcNow
            });

            _sessionCts = new CancellationTokenSource();
            CancellationToken sessionToken = _sessionCts.Token;
            _receiveTask = Task.Run(() => ReceiveLoopAsync(udp, sessionToken), CancellationToken.None);

            ConsoleInfo? info = await PerformHandshakeAsync(cancellationToken).ConfigureAwait(false);
            if (info is null)
            {
                await DisconnectInternalAsync().ConfigureAwait(false);
                string message = $"Console não respondeu em {ipAddress}:{port}";
                UpdateSession(s => s with
                {
                    Status = ConnectionStatus.Error,
                    ErrorMessage = message
                });
                throw new TimeoutException(message);
            }

            UpdateSession(s => s with
            {
                Status = ConnectionStatus.Connected,
                ConsoleModel = info.ConsoleModel,
                FirmwareVersion = info.FirmwareVersion,
                ErrorMessage = null,
                LastActivityUtc = DateTimeOffset.UtcNow
            });

            await LoadInitialNodesAsync(cancellationToken).ConfigureAwait(false);
            await SendSubscriptionsAsync(cancellationToken).ConfigureAwait(false);

            _keepAliveTask = Task.Run(() => KeepAliveLoopAsync(sessionToken), CancellationToken.None);
            _watchdogTask = Task.Run(() => WatchdogLoopAsync(sessionToken), CancellationToken.None);
        }
        finally
        {
            _lifecycleLock.Release();
        }
    }

    public async Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        await _lifecycleLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await DisconnectInternalAsync().ConfigureAwait(false);
            UpdateSession(s => s with
            {
                Status = ConnectionStatus.Disconnected,
                ErrorMessage = null
            });
        }
        finally
        {
            _lifecycleLock.Release();
        }
    }

    public async Task SetChannelFaderAsync(int channel, float fader, CancellationToken cancellationToken = default)
    {
        float clamped = Math.Clamp(fader, 0f, 1f);
        await SendFloatAsync(X32Addresses.ChannelFader(channel), clamped, cancellationToken).ConfigureAwait(false);

        ChannelStripState updated;
        lock (_stateLock)
        {
            ChannelStripState current = _channels[channel - 1];
            updated = current with
            {
                Fader = clamped,
                FaderDb = X32FaderCurve.FloatToDb(clamped)
            };
            _channels[channel - 1] = updated;
        }
        ChannelChanged?.Invoke(updated);
    }

    public async Task SetChannelMuteAsync(int channel, bool muted, CancellationToken cancellationToken = default)
    {
        await SendIntAsync(X32Addresses.ChannelMixOn(channel), muted ? 0 : 1, cancellationToken).ConfigureAwait(false);

        ChannelStripState updated;
        lock (_stateLock)
        {
            updated = _channels[channel - 1] with { Muted = muted };
            _channels[channel - 1] = updated;
        }
        ChannelChanged?.Invoke(updated);
    }

    public async Task SetChannelPanAsync(int channel, float pan, CancellationToken cancellationToken = default)
    {
        float clamped = Math.Clamp(pan, 0f, 1f);
        await SendFloatAsync(X32Addresses.ChannelPan(channel), clamped, cancellationToken).ConfigureAwait(false);

        ChannelStripState updated;
        lock (_stateLock)
        {
            updated = _channels[channel - 1] with { Pan = clamped };
            _channels[channel - 1] = updated;
        }
        ChannelChanged?.Invoke(updated);
    }

    public async Task SetChannelSoloAsync(int channel, bool solo, CancellationToken cancellationToken = default)
    {
        await SendIntAsync(X32Addresses.ChannelSolo(channel), solo ? 1 : 0, cancellationToken).ConfigureAwait(false);

        ChannelStripState updated;
        bool anySolo;
        lock (_stateLock)
        {
            updated = _channels[channel - 1] with { Solo = solo };
            _channels[channel - 1] = updated;
            anySolo = _channels.Any(c => c.Solo);
        }
        ChannelChanged?.Invoke(updated);
        UpdateSession(s => s with { AnySoloActive = anySolo });
    }

    public async Task SetChannelNameAsync(int channel, string name, CancellationToken cancellationToken = default)
    {
        string sanitized = ChannelNameSanitizer.Sanitize(name);
        await SendStringAsync(X32Addresses.ChannelName(channel), sanitized, cancellationToken).ConfigureAwait(false);

        ChannelStripState updated;
        lock (_stateLock)
        {
            updated = _channels[channel - 1] with { Name = sanitized };
            _channels[channel - 1] = updated;
        }
        ChannelChanged?.Invoke(updated);
    }

    public async Task SetMasterFaderAsync(float fader, CancellationToken cancellationToken = default)
    {
        float clamped = Math.Clamp(fader, 0f, 1f);
        await SendFloatAsync(X32Addresses.MasterFader, clamped, cancellationToken).ConfigureAwait(false);

        MasterStripState updated;
        lock (_stateLock)
        {
            updated = _master with
            {
                Fader = clamped,
                FaderDb = X32FaderCurve.FloatToDb(clamped)
            };
            _master = updated;
        }
        MasterChanged?.Invoke(updated);
    }

    public async Task SetMasterMuteAsync(bool muted, CancellationToken cancellationToken = default)
    {
        await SendIntAsync(X32Addresses.MasterMixOn, muted ? 0 : 1, cancellationToken).ConfigureAwait(false);

        MasterStripState updated;
        lock (_stateLock)
        {
            updated = _master with { Muted = muted };
            _master = updated;
        }
        MasterChanged?.Invoke(updated);
    }

    public async Task SetMasterPanAsync(float pan, CancellationToken cancellationToken = default)
    {
        float clamped = Math.Clamp(pan, 0f, 1f);
        await SendFloatAsync(X32Addresses.MasterPan, clamped, cancellationToken).ConfigureAwait(false);

        MasterStripState updated;
        lock (_stateLock)
        {
            updated = _master with { Pan = clamped };
            _master = updated;
        }
        MasterChanged?.Invoke(updated);
    }

    public async Task SetMasterNameAsync(string name, CancellationToken cancellationToken = default)
    {
        string sanitized = ChannelNameSanitizer.Sanitize(name);
        await SendStringAsync(X32Addresses.MasterName, sanitized, cancellationToken).ConfigureAwait(false);

        MasterStripState updated;
        lock (_stateLock)
        {
            updated = _master with { Name = sanitized };
            _master = updated;
        }
        MasterChanged?.Invoke(updated);
    }

    public async Task ClearSoloAsync(CancellationToken cancellationToken = default)
    {
        await SendIntAsync(X32Addresses.ClearSolo, 1, cancellationToken).ConfigureAwait(false);

        List<ChannelStripState> changed = [];
        lock (_stateLock)
        {
            for (int i = 0; i < _channels.Length; i++)
            {
                if (_channels[i].Solo)
                {
                    _channels[i] = _channels[i] with { Solo = false };
                    changed.Add(_channels[i]);
                }
            }
        }

        foreach (ChannelStripState ch in changed)
        {
            ChannelChanged?.Invoke(ch);
        }
        UpdateSession(s => s with { AnySoloActive = false });
    }

    public async ValueTask DisposeAsync()
    {
        await DisconnectAsync().ConfigureAwait(false);
        _lifecycleLock.Dispose();
        _sendLock.Dispose();
    }

    private async Task<ConsoleInfo?> PerformHandshakeAsync(CancellationToken cancellationToken)
    {
        int attempts = Math.Max(1, _options.HandshakeMaxAttempts);
        for (int attempt = 0; attempt < attempts; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var tcs = new TaskCompletionSource<ConsoleInfo>(TaskCreationOptions.RunContinuationsAsynchronously);
            _pendingInfoTcs = tcs;

            try
            {
                await SendSimpleAsync(X32Addresses.Info, cancellationToken).ConfigureAwait(false);

                using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeoutCts.CancelAfter(_options.HandshakeTimeout);

                try
                {
                    return await tcs.Task.WaitAsync(timeoutCts.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    // Handshake attempt timed out; retry if attempts remain.
                }
            }
            finally
            {
                if (ReferenceEquals(_pendingInfoTcs, tcs))
                {
                    _pendingInfoTcs = null;
                }
            }
        }

        return null;
    }

    private async Task LoadInitialNodesAsync(CancellationToken cancellationToken)
    {
        for (int ch = X32Addresses.MinChannel; ch <= X32Addresses.MaxChannel; ch++)
        {
            await SendNodeQueryAsync($"ch/{ch:D2}/config", cancellationToken).ConfigureAwait(false);
            await DelayNodeIntervalAsync(cancellationToken).ConfigureAwait(false);

            await SendNodeQueryAsync($"ch/{ch:D2}/mix", cancellationToken).ConfigureAwait(false);
            await DelayNodeIntervalAsync(cancellationToken).ConfigureAwait(false);

            await SendNodeQueryAsync($"-stat/solosw/{ch:D2}", cancellationToken).ConfigureAwait(false);
            await DelayNodeIntervalAsync(cancellationToken).ConfigureAwait(false);
        }

        await SendNodeQueryAsync("-stat/solo", cancellationToken).ConfigureAwait(false);
        await DelayNodeIntervalAsync(cancellationToken).ConfigureAwait(false);

        await SendNodeQueryAsync("main/st/config", cancellationToken).ConfigureAwait(false);
        await DelayNodeIntervalAsync(cancellationToken).ConfigureAwait(false);

        await SendNodeQueryAsync("main/st/mix", cancellationToken).ConfigureAwait(false);
    }

    private Task DelayNodeIntervalAsync(CancellationToken cancellationToken)
    {
        return _options.NodeRequestInterval > TimeSpan.Zero
            ? Task.Delay(_options.NodeRequestInterval, cancellationToken)
            : Task.CompletedTask;
    }

    private async Task SendSubscriptionsAsync(CancellationToken cancellationToken)
    {
        await SendSimpleAsync(X32Addresses.XRemote, cancellationToken).ConfigureAwait(false);
        await SendStringAsync(X32Addresses.Meters, X32Addresses.Meters1, cancellationToken).ConfigureAwait(false);
        await SendStringAsync(X32Addresses.Meters, X32Addresses.Meters2, cancellationToken).ConfigureAwait(false);
    }

    private async Task KeepAliveLoopAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var timer = new PeriodicTimer(_options.KeepAliveInterval);
            while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
            {
                if (!_isReconnecting)
                {
                    await SendSubscriptionsAsync(cancellationToken).ConfigureAwait(false);
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private async Task WatchdogLoopAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var timer = new PeriodicTimer(_options.WatchdogPollInterval);
            while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
            {
                TimeSpan elapsed = DateTimeOffset.UtcNow - CurrentSession.LastActivityUtc;
                if (!_isReconnecting && elapsed > _options.InactivityTimeout)
                {
                    _isReconnecting = true;
                    UpdateSession(s => s with
                    {
                        Status = ConnectionStatus.Connecting,
                        ErrorMessage = "Reconnecting"
                    });

                    await ReconnectLoopAsync(cancellationToken).ConfigureAwait(false);
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private async Task ReconnectLoopAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested && _isReconnecting)
        {
            ConsoleInfo? info = await PerformHandshakeAsync(cancellationToken).ConfigureAwait(false);
            if (info is not null)
            {
                _isReconnecting = false;
                UpdateSession(s => s with
                {
                    Status = ConnectionStatus.Connected,
                    ConsoleModel = info.ConsoleModel,
                    FirmwareVersion = info.FirmwareVersion,
                    ErrorMessage = null,
                    LastActivityUtc = DateTimeOffset.UtcNow
                });

                await LoadInitialNodesAsync(cancellationToken).ConfigureAwait(false);
                await SendSubscriptionsAsync(cancellationToken).ConfigureAwait(false);
                return;
            }

            await Task.Delay(_options.ReconnectInterval, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task ReceiveLoopAsync(UdpClient udp, CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                UdpReceiveResult result = await udp.ReceiveAsync(cancellationToken).ConfigureAwait(false);
                UpdateSession(s => s with { LastActivityUtc = DateTimeOffset.UtcNow });
                ProcessIncomingPacket(result.Buffer);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
        catch (SocketException)
        {
        }
    }

    private void ProcessIncomingPacket(ReadOnlySpan<byte> packet)
    {
        if (OscNodeParser.TryParseInfo(packet, out ConsoleInfo? info) && info is not null)
        {
            _pendingInfoTcs?.TrySetResult(info);
            return;
        }

        if (MetersBlobDecoder.TryDecodeMeters1(packet, _latestMeterChannels))
        {
            EmitMeterFrame();
            return;
        }

        if (MetersBlobDecoder.TryDecodeMeters2(packet, out float mainL, out float mainR))
        {
            _latestMainLeft = mainL;
            _latestMainRight = mainR;
            EmitMeterFrame();
            return;
        }

        if (OscNodeParser.TryParseNodePacket(packet, out string nodeText))
        {
            ProcessNodeLine(nodeText);
            return;
        }

        if (!OscPacketCodec.TryRead(packet, out OscPacketReader reader))
        {
            return;
        }

        string address = System.Text.Encoding.ASCII.GetString(reader.AddressBytes);
        ProcessOscDelta(address, reader);
    }

    private void EmitMeterFrame()
    {
        float[] copy = new float[MetersBlobDecoder.ChannelCount];
        Array.Copy(_latestMeterChannels, copy, copy.Length);
        MeterFrameReceived?.Invoke(new MeterFrame(
            DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            copy,
            _latestMainLeft,
            _latestMainRight));
    }

    private void ProcessNodeLine(string nodeText)
    {
        if (OscNodeParser.TryParseChannelConfig(nodeText, out int chCfg, out string name, out int color))
        {
            ChannelStripState updated;
            lock (_stateLock)
            {
                updated = _channels[chCfg - 1] with { Name = name, Color = color };
                _channels[chCfg - 1] = updated;
            }
            ChannelChanged?.Invoke(updated);
            return;
        }

        if (OscNodeParser.TryParseChannelMix(nodeText, out int chMix, out bool muted, out float fader, out float pan))
        {
            ChannelStripState updated;
            lock (_stateLock)
            {
                updated = _channels[chMix - 1] with
                {
                    Muted = muted,
                    Fader = fader,
                    FaderDb = X32FaderCurve.FloatToDb(fader),
                    Pan = pan
                };
                _channels[chMix - 1] = updated;
            }
            ChannelChanged?.Invoke(updated);
            return;
        }

        if (OscNodeParser.TryParseMasterConfig(nodeText, out string masterName))
        {
            MasterStripState updated;
            lock (_stateLock)
            {
                updated = _master with { Name = masterName };
                _master = updated;
            }
            MasterChanged?.Invoke(updated);
            return;
        }

        if (OscNodeParser.TryParseMasterMix(nodeText, out bool masterMuted, out float masterFader, out float masterPan))
        {
            MasterStripState updated;
            lock (_stateLock)
            {
                updated = _master with
                {
                    Muted = masterMuted,
                    Fader = masterFader,
                    FaderDb = X32FaderCurve.FloatToDb(masterFader),
                    Pan = masterPan
                };
                _master = updated;
            }
            MasterChanged?.Invoke(updated);
            return;
        }

        if (TryParseSoloSwitchNode(nodeText, out int chSolo, out bool solo))
        {
            ChannelStripState updated;
            bool anySolo;
            lock (_stateLock)
            {
                updated = _channels[chSolo - 1] with { Solo = solo };
                _channels[chSolo - 1] = updated;
                anySolo = _channels.Any(c => c.Solo);
            }
            ChannelChanged?.Invoke(updated);
            UpdateSession(s => s with { AnySoloActive = anySolo });
            return;
        }

        if (TryParseGlobalSoloNode(nodeText, out bool anySoloActive))
        {
            UpdateSession(s => s with { AnySoloActive = anySoloActive });
        }
    }

    private void ProcessOscDelta(string address, OscPacketReader reader)
    {
        if (address.StartsWith("/ch/", StringComparison.Ordinal))
        {
            if (address.Length < 8 || !int.TryParse(address.AsSpan(4, 2), NumberStyles.Integer, CultureInfo.InvariantCulture, out int ch))
            {
                return;
            }
            if (ch is < X32Addresses.MinChannel or > X32Addresses.MaxChannel)
            {
                return;
            }

            string suffix = address[6..];
            ChannelStripState? updated = null;
            lock (_stateLock)
            {
                ChannelStripState current = _channels[ch - 1];
                switch (suffix)
                {
                    case "/mix/fader" when reader.TryGetFloat32(0, out float fader):
                        updated = current with { Fader = fader, FaderDb = X32FaderCurve.FloatToDb(fader) };
                        break;
                    case "/mix/pan" when reader.TryGetFloat32(0, out float pan):
                        updated = current with { Pan = pan };
                        break;
                    case "/mix/on" when reader.TryGetInt32(0, out int onVal):
                        updated = current with { Muted = onVal == 0 };
                        break;
                    case "/config/name" when reader.TryGetString(0, out string name):
                        updated = current with { Name = ChannelNameSanitizer.Sanitize(name) };
                        break;
                    case "/config/color" when reader.TryGetInt32(0, out int color):
                        updated = current with { Color = Math.Clamp(color, 0, 15) };
                        break;
                }

                if (updated is not null)
                {
                    _channels[ch - 1] = updated;
                }
            }

            if (updated is not null)
            {
                ChannelChanged?.Invoke(updated);
            }
            return;
        }

        if (address.StartsWith("/main/st/", StringComparison.Ordinal))
        {
            MasterStripState? updated = null;
            lock (_stateLock)
            {
                switch (address)
                {
                    case X32Addresses.MasterFader when reader.TryGetFloat32(0, out float fader):
                        updated = _master with { Fader = fader, FaderDb = X32FaderCurve.FloatToDb(fader) };
                        break;
                    case X32Addresses.MasterPan when reader.TryGetFloat32(0, out float pan):
                        updated = _master with { Pan = pan };
                        break;
                    case X32Addresses.MasterMixOn when reader.TryGetInt32(0, out int onVal):
                        updated = _master with { Muted = onVal == 0 };
                        break;
                    case X32Addresses.MasterName when reader.TryGetString(0, out string name):
                        updated = _master with { Name = ChannelNameSanitizer.Sanitize(name) };
                        break;
                }

                if (updated is not null)
                {
                    _master = updated;
                }
            }

            if (updated is not null)
            {
                MasterChanged?.Invoke(updated);
            }
            return;
        }

        if (address.StartsWith("/-stat/solosw/", StringComparison.Ordinal) &&
            int.TryParse(address.AsSpan("/-stat/solosw/".Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out int soloCh) &&
            soloCh is >= X32Addresses.MinChannel and <= X32Addresses.MaxChannel &&
            reader.TryGetInt32(0, out int soloVal))
        {
            ChannelStripState updated;
            bool anySolo;
            lock (_stateLock)
            {
                updated = _channels[soloCh - 1] with { Solo = soloVal != 0 };
                _channels[soloCh - 1] = updated;
                anySolo = _channels.Any(c => c.Solo);
            }
            ChannelChanged?.Invoke(updated);
            UpdateSession(s => s with { AnySoloActive = anySolo });
            return;
        }

        if (address == X32Addresses.GlobalSolo && reader.TryGetInt32(0, out int globalSolo))
        {
            UpdateSession(s => s with { AnySoloActive = globalSolo != 0 });
        }
    }

    private static bool TryParseSoloSwitchNode(string nodeText, out int channel, out bool solo)
    {
        channel = 0;
        solo = false;
        const string prefix = "/-stat/solosw/";
        if (!nodeText.StartsWith(prefix, StringComparison.Ordinal))
        {
            return false;
        }

        string[] parts = nodeText.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2 ||
            !int.TryParse(parts[0].AsSpan(prefix.Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out channel) ||
            channel is < X32Addresses.MinChannel or > X32Addresses.MaxChannel)
        {
            return false;
        }

        solo = string.Equals(parts[1], "ON", StringComparison.OrdinalIgnoreCase) || parts[1] == "1";
        return true;
    }

    private static bool TryParseGlobalSoloNode(string nodeText, out bool anySolo)
    {
        anySolo = false;
        if (!nodeText.StartsWith(X32Addresses.GlobalSolo, StringComparison.Ordinal))
        {
            return false;
        }

        string[] parts = nodeText.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2)
        {
            return false;
        }

        anySolo = string.Equals(parts[1], "ON", StringComparison.OrdinalIgnoreCase) || parts[1] == "1";
        return true;
    }

    private Task SendNodeQueryAsync(string nodePath, CancellationToken cancellationToken) =>
        SendStringAsync(X32Addresses.Node, nodePath, cancellationToken);

    private Task SendSimpleAsync(string address, CancellationToken cancellationToken)
    {
        byte[] buffer = ArrayPool<byte>.Shared.Rent(128);
        int length = OscPacketCodec.Encode(buffer, address);
        return SendBufferAsync(buffer, length, cancellationToken);
    }

    private Task SendIntAsync(string address, int value, CancellationToken cancellationToken)
    {
        byte[] buffer = ArrayPool<byte>.Shared.Rent(128);
        int length = OscPacketCodec.EncodeInt(buffer, address, value);
        return SendBufferAsync(buffer, length, cancellationToken);
    }

    private Task SendFloatAsync(string address, float value, CancellationToken cancellationToken)
    {
        byte[] buffer = ArrayPool<byte>.Shared.Rent(128);
        int length = OscPacketCodec.EncodeFloat(buffer, address, value);
        return SendBufferAsync(buffer, length, cancellationToken);
    }

    private Task SendStringAsync(string address, string value, CancellationToken cancellationToken)
    {
        byte[] buffer = ArrayPool<byte>.Shared.Rent(256);
        int length = OscPacketCodec.EncodeString(buffer, address, value);
        return SendBufferAsync(buffer, length, cancellationToken);
    }

    private async Task SendBufferAsync(byte[] rentedBuffer, int length, CancellationToken cancellationToken)
    {
        try
        {
            await _sendLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                UdpClient? udp = _udpClient ?? throw new InvalidOperationException("Transport is not connected.");
                await udp.SendAsync(rentedBuffer.AsMemory(0, length), cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                _sendLock.Release();
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(rentedBuffer);
        }
    }

    private async Task DisconnectInternalAsync()
    {
        _isReconnecting = false;
        _pendingInfoTcs?.TrySetCanceled();
        _pendingInfoTcs = null;

        if (_sessionCts is not null)
        {
            await _sessionCts.CancelAsync().ConfigureAwait(false);
            _sessionCts.Dispose();
            _sessionCts = null;
        }

        if (_udpClient is not null)
        {
            _udpClient.Close();
            _udpClient.Dispose();
            _udpClient = null;
        }

        await Task.WhenAll(
            _receiveTask ?? Task.CompletedTask,
            _keepAliveTask ?? Task.CompletedTask,
            _watchdogTask ?? Task.CompletedTask).ConfigureAwait(false);

        _receiveTask = null;
        _keepAliveTask = null;
        _watchdogTask = null;
    }

    private void ResetState()
    {
        lock (_stateLock)
        {
            for (int i = 0; i < _channels.Length; i++)
            {
                _channels[i] = new ChannelStripState(i + 1, $"Ch {i + 1:D2}", 0, 0f, float.NegativeInfinity, 0.5f, false, false);
            }
            _master = new MasterStripState("Master", 0f, float.NegativeInfinity, 0.5f, false);
            Array.Clear(_latestMeterChannels);
            _latestMainLeft = 0f;
            _latestMainRight = 0f;
        }
    }

    private void UpdateSession(Func<ConsoleSession, ConsoleSession> updater)
    {
        ConsoleSession updated;
        lock (_stateLock)
        {
            updated = updater(_session);
            _session = updated;
        }
        SessionChanged?.Invoke(updated);
    }
}
