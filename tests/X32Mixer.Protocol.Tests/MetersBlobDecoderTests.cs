using System.Buffers.Binary;
using System.Diagnostics;
using X32Mixer.Protocol.Osc;
using Xunit;

namespace X32Mixer.Protocol.Tests;

public class MetersBlobDecoderTests
{
    [Fact]
    public void TryDecodeMeters1_ExtractsAll32ChannelsExactly()
    {
        float[] input = new float[MetersBlobDecoder.Meters1FloatCount];
        for (int i = 0; i < input.Length; i++)
        {
            input[i] = (i + 1) / 100f;
        }

        byte[] packet = BuildMetersPacket("/meters/1", input);
        Span<float> decoded = stackalloc float[32];

        bool ok = MetersBlobDecoder.TryDecodeMeters1(packet, decoded);

        Assert.True(ok);
        for (int i = 0; i < 32; i++)
        {
            Assert.Equal(input[i], decoded[i]);
        }
    }

    [Fact]
    public void TryDecodeMeters2_ExtractsMainLeftAndMainRightExactly()
    {
        float[] input = new float[MetersBlobDecoder.Meters2FloatCount];
        input[22] = 0.8125f;
        input[23] = 0.625f;

        byte[] packet = BuildMetersPacket("/meters/2", input);

        bool ok = MetersBlobDecoder.TryDecodeMeters2(packet, out float mainL, out float mainR);

        Assert.True(ok);
        Assert.Equal(0.8125f, mainL);
        Assert.Equal(0.625f, mainR);
    }

    [Fact]
    public void TryDecodeMeters1_1000Iterations_CompletesWellUnder1MsPerFrame()
    {
        float[] input = new float[MetersBlobDecoder.Meters1FloatCount];
        for (int i = 0; i < input.Length; i++)
        {
            input[i] = 0.5f;
        }

        byte[] packet = BuildMetersPacket("/meters/1", input);
        Span<float> decoded = stackalloc float[32];

        // Warmup
        MetersBlobDecoder.TryDecodeMeters1(packet, decoded);

        var sw = Stopwatch.StartNew();
        for (int i = 0; i < 1000; i++)
        {
            bool ok = MetersBlobDecoder.TryDecodeMeters1(packet, decoded);
            Assert.True(ok);
        }
        sw.Stop();

        double avgMs = sw.Elapsed.TotalMilliseconds / 1000.0;
        Assert.True(avgMs < 1.0, $"Expected average < 1.0 ms, got {avgMs:F4} ms");
    }

    private static byte[] BuildMetersPacket(string address, float[] floats)
    {
        byte[] blob = new byte[4 + floats.Length * 4];
        BinaryPrimitives.WriteUInt32LittleEndian(blob.AsSpan(0, 4), (uint)floats.Length);
        for (int i = 0; i < floats.Length; i++)
        {
            BinaryPrimitives.WriteSingleLittleEndian(blob.AsSpan(4 + i * 4, 4), floats[i]);
        }

        byte[] packet = new byte[64 + blob.Length];
        int len = OscPacketCodec.EncodeBlob(packet, address, blob);
        return packet[..len];
    }
}
