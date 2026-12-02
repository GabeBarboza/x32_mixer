using X32Mixer.OscClient;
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
/// Default factory that creates <see cref="RealX32Transport"/> instances configured via <see cref="X32TransportOptions"/>.
/// </summary>
public sealed class RealX32TransportFactory : IConsoleTransportFactory
{
    private readonly X32TransportOptions _options;

    public RealX32TransportFactory(X32TransportOptions options)
    {
        _options = options;
    }

    public IConsoleTransport CreateRealTransport() => new RealX32Transport(_options);
}
