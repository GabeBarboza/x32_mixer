namespace X32Mixer.Protocol.Domain;

/// <summary>
/// Operating mode for the console transport.
/// </summary>
public enum ConsoleMode
{
    Real,
    Simulator
}

/// <summary>
/// Connection lifecycle status for a console session.
/// </summary>
public enum ConnectionStatus
{
    Disconnected,
    Connecting,
    Connected,
    Error
}

/// <summary>
/// Represents the active or last-known console session state.
/// </summary>
public sealed record ConsoleSession(
    ConsoleMode Mode,
    ConnectionStatus Status,
    string IpAddress,
    int Port,
    string? ConsoleModel,
    string? FirmwareVersion,
    bool AnySoloActive,
    DateTimeOffset LastActivityUtc,
    string? ErrorMessage);

/// <summary>
/// Represents the state of a single input channel strip (1..32).
/// </summary>
public sealed record ChannelStripState(
    int Index,
    string Name,
    int Color,
    float Fader,
    float FaderDb,
    float Pan,
    bool Muted,
    bool Solo);

/// <summary>
/// Represents the state of the stereo master strip.
/// </summary>
public sealed record MasterStripState(
    string Name,
    float Fader,
    float FaderDb,
    float Pan,
    bool Muted);

/// <summary>
/// Represents a decoded frame of input channel and master meter levels.
/// </summary>
public sealed record MeterFrame(
    long TimestampMs,
    float[] Channels,
    float MainLeft,
    float MainRight);

/// <summary>
/// Abstraction over a real X32/M32 UDP console or an in-memory simulator.
/// </summary>
public interface IConsoleTransport : IAsyncDisposable
{
    event Action<ConsoleSession>? SessionChanged;
    event Action<ChannelStripState>? ChannelChanged;
    event Action<MasterStripState>? MasterChanged;
    event Action<MeterFrame>? MeterFrameReceived;

    Task ConnectAsync(string ipAddress, int port, CancellationToken cancellationToken = default);
    Task DisconnectAsync(CancellationToken cancellationToken = default);

    Task SetChannelFaderAsync(int channel, float fader, CancellationToken cancellationToken = default);
    Task SetChannelMuteAsync(int channel, bool muted, CancellationToken cancellationToken = default);
    Task SetChannelPanAsync(int channel, float pan, CancellationToken cancellationToken = default);
    Task SetChannelSoloAsync(int channel, bool solo, CancellationToken cancellationToken = default);
    Task SetChannelNameAsync(int channel, string name, CancellationToken cancellationToken = default);

    Task SetMasterFaderAsync(float fader, CancellationToken cancellationToken = default);
    Task SetMasterMuteAsync(bool muted, CancellationToken cancellationToken = default);
    Task SetMasterPanAsync(float pan, CancellationToken cancellationToken = default);
    Task SetMasterNameAsync(string name, CancellationToken cancellationToken = default);

    Task ClearSoloAsync(CancellationToken cancellationToken = default);
}
