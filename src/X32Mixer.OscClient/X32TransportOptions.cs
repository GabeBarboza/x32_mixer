namespace X32Mixer.OscClient;

/// <summary>
/// Configurable timings and retry policy for <see cref="RealX32Transport"/>.
/// </summary>
public sealed class X32TransportOptions
{
    public TimeSpan HandshakeTimeout { get; set; } = TimeSpan.FromMilliseconds(500);
    public int HandshakeMaxAttempts { get; set; } = 2;
    public TimeSpan NodeRequestInterval { get; set; } = TimeSpan.FromMilliseconds(3);
    public TimeSpan KeepAliveInterval { get; set; } = TimeSpan.FromSeconds(8);
    public TimeSpan InactivityTimeout { get; set; } = TimeSpan.FromSeconds(12);
    public TimeSpan ReconnectInterval { get; set; } = TimeSpan.FromSeconds(3);
    public TimeSpan WatchdogPollInterval { get; set; } = TimeSpan.FromMilliseconds(250);
}
