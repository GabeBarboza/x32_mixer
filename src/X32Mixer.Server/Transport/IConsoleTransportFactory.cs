using X32Mixer.Protocol.Domain;

namespace X32Mixer.Server.Transport;

/// <summary>
/// Factory for creating real X32/M32 console transports.
/// </summary>
public interface IConsoleTransportFactory
{
    IConsoleTransport CreateRealTransport();
}

/// <summary>
/// Default factory used before the real UDP transport (H-007) is registered.
/// </summary>
public sealed class UnconfiguredConsoleTransportFactory : IConsoleTransportFactory
{
    public IConsoleTransport CreateRealTransport()
    {
        throw new NotSupportedException("Real X32 UDP transport is not configured yet.");
    }
}
