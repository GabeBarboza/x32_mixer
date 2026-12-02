using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using X32Mixer.Protocol.Osc;

namespace X32Mixer.OscClient.Tests;

internal sealed record ReceivedOscMessage(string Address, byte[] RawPacket, DateTimeOffset ReceivedAtUtc);

internal sealed class FakeX32UdpServer : IAsyncDisposable
{
    private readonly UdpClient _udp;
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _loopTask;
    private IPEndPoint? _lastClientEndpoint;

    public FakeX32UdpServer()
    {
        _udp = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        Port = ((IPEndPoint)_udp.Client.LocalEndPoint!).Port;
        _loopTask = Task.Run(() => ReceiveLoopAsync(_cts.Token));
    }

    public int Port { get; }
    public bool RespondToInfo { get; set; } = true;
    public bool RespondToNodes { get; set; } = true;
    public ConcurrentQueue<ReceivedOscMessage> ReceivedMessages { get; } = new();

    public async Task SendToClientAsync(byte[] packet)
    {
        IPEndPoint endpoint = _lastClientEndpoint ?? throw new InvalidOperationException("No client has connected yet.");
        await _udp.SendAsync(packet, packet.Length, endpoint).ConfigureAwait(false);
    }

    public async Task SendFloatAsync(string address, float value)
    {
        byte[] buf = new byte[128];
        int len = OscPacketCodec.EncodeFloat(buf, address, value);
        await SendToClientAsync(buf[..len]).ConfigureAwait(false);
    }

    public async Task SendIntAsync(string address, int value)
    {
        byte[] buf = new byte[128];
        int len = OscPacketCodec.EncodeInt(buf, address, value);
        await SendToClientAsync(buf[..len]).ConfigureAwait(false);
    }

    public async Task SendMeters1Async(float[] channels32)
    {
        byte[] blob = new byte[4 + MetersBlobDecoder.Meters1FloatCount * 4];
        BinaryPrimitives.WriteUInt32LittleEndian(blob.AsSpan(0, 4), MetersBlobDecoder.Meters1FloatCount);
        for (int i = 0; i < Math.Min(channels32.Length, MetersBlobDecoder.ChannelCount); i++)
        {
            BinaryPrimitives.WriteSingleLittleEndian(blob.AsSpan(4 + i * 4, 4), channels32[i]);
        }

        byte[] packet = new byte[4 + 4 + 4 + blob.Length + 32];
        int len = OscPacketCodec.EncodeBlob(packet, "/meters/1", blob);
        await SendToClientAsync(packet[..len]).ConfigureAwait(false);
    }

    public async Task SendMeters2Async(float mainLeft, float mainRight)
    {
        byte[] blob = new byte[4 + MetersBlobDecoder.Meters2FloatCount * 4];
        BinaryPrimitives.WriteUInt32LittleEndian(blob.AsSpan(0, 4), MetersBlobDecoder.Meters2FloatCount);
        BinaryPrimitives.WriteSingleLittleEndian(blob.AsSpan(4 + MetersBlobDecoder.MainLeftIndex * 4, 4), mainLeft);
        BinaryPrimitives.WriteSingleLittleEndian(blob.AsSpan(4 + MetersBlobDecoder.MainRightIndex * 4, 4), mainRight);

        byte[] packet = new byte[4 + 4 + 4 + blob.Length + 32];
        int len = OscPacketCodec.EncodeBlob(packet, "/meters/2", blob);
        await SendToClientAsync(packet[..len]).ConfigureAwait(false);
    }

    private async Task ReceiveLoopAsync(CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                UdpReceiveResult result = await _udp.ReceiveAsync(ct).ConfigureAwait(false);
                _lastClientEndpoint = result.RemoteEndPoint;

                if (!OscPacketCodec.TryRead(result.Buffer, out OscPacketReader reader))
                {
                    continue;
                }

                string address = System.Text.Encoding.ASCII.GetString(reader.AddressBytes);
                ReceivedMessages.Enqueue(new ReceivedOscMessage(address, result.Buffer, DateTimeOffset.UtcNow));

                if (address == "/info" && RespondToInfo)
                {
                    byte[] infoPacket = BuildInfoPacket("V2.05", "osc-server", "X32", "4.06");
                    await _udp.SendAsync(infoPacket, infoPacket.Length, result.RemoteEndPoint).ConfigureAwait(false);
                }
                else if (address == "/node" && RespondToNodes && reader.TryGetString(0, out string nodePath))
                {
                    string? responseLine = nodePath switch
                    {
                        var p when p.StartsWith("ch/", StringComparison.Ordinal) && p.EndsWith("/config", StringComparison.Ordinal)
                            => $"/{p} \"Ch {p.Substring(3, 2)}\" 1 RD 1",
                        var p when p.StartsWith("ch/", StringComparison.Ordinal) && p.EndsWith("/mix", StringComparison.Ordinal)
                            => $"/{p} ON 0.7500 +0.0 OFF -oo",
                        "main/st/config" => "/main/st/config \"Main\" 7 WH 1",
                        "main/st/mix" => "/main/st/mix ON 0.7500 +0.0",
                        _ => null
                    };

                    if (responseLine is not null)
                    {
                        byte[] buf = new byte[256];
                        int len = OscPacketCodec.EncodeString(buf, "node", responseLine);
                        await _udp.SendAsync(buf, len, result.RemoteEndPoint).ConfigureAwait(false);
                    }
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

    private static byte[] BuildInfoPacket(string serverVersion, string serverName, string consoleModel, string firmwareVersion)
    {
        byte[] buf = new byte[256];
        int offset = OscPacketCodec.WritePaddedString(buf, "/info");
        offset += OscPacketCodec.WritePaddedString(buf.AsSpan(offset), ",ssss");
        offset += OscPacketCodec.WritePaddedString(buf.AsSpan(offset), serverVersion);
        offset += OscPacketCodec.WritePaddedString(buf.AsSpan(offset), serverName);
        offset += OscPacketCodec.WritePaddedString(buf.AsSpan(offset), consoleModel);
        offset += OscPacketCodec.WritePaddedString(buf.AsSpan(offset), firmwareVersion);
        return buf[..offset];
    }

    public async ValueTask DisposeAsync()
    {
        await _cts.CancelAsync().ConfigureAwait(false);
        _udp.Close();
        _udp.Dispose();
        try
        {
            await _loopTask.ConfigureAwait(false);
        }
        catch
        {
        }
        _cts.Dispose();
    }
}
