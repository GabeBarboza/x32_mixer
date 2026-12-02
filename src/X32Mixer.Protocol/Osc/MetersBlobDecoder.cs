using System.Buffers.Binary;

namespace X32Mixer.Protocol.Osc;

/// <summary>
/// Zero-allocation decoder for X32/M32 hybrid-endian /meters/1 and /meters/2 OSC blobs.
/// </summary>
public static class MetersBlobDecoder
{
    public const int Meters1FloatCount = 96;
    public const int Meters2FloatCount = 49;
    public const int ChannelCount = 32;
    public const int MainLeftIndex = 22;
    public const int MainRightIndex = 23;

    /// <summary>
    /// Decodes a /meters/1 OSC packet into the provided 32-float channel span.
    /// </summary>
    public static bool TryDecodeMeters1(ReadOnlySpan<byte> packet, Span<float> channels32)
    {
        if (channels32.Length < ChannelCount)
        {
            return false;
        }

        if (!OscPacketCodec.TryRead(packet, out OscPacketReader reader))
        {
            return false;
        }

        if (!reader.AddressBytes.SequenceEqual("/meters/1"u8))
        {
            return false;
        }

        if (!reader.TryGetBlob(0, out ReadOnlySpan<byte> blob))
        {
            return false;
        }

        // Blob layout: [int2: LE uint32 floatCount] [payload: LE float32[]]
        if (blob.Length < 4 + Meters1FloatCount * 4)
        {
            return false;
        }

        uint floatCount = BinaryPrimitives.ReadUInt32LittleEndian(blob[..4]);
        if (floatCount < ChannelCount)
        {
            return false;
        }

        ReadOnlySpan<byte> payload = blob[4..];
        for (int i = 0; i < ChannelCount; i++)
        {
            channels32[i] = BinaryPrimitives.ReadSingleLittleEndian(payload.Slice(i * 4, 4));
        }

        return true;
    }

    /// <summary>
    /// Decodes a /meters/2 OSC packet extracting Main L (index 22) and Main R (index 23).
    /// </summary>
    public static bool TryDecodeMeters2(ReadOnlySpan<byte> packet, out float mainLeft, out float mainRight)
    {
        mainLeft = 0f;
        mainRight = 0f;

        if (!OscPacketCodec.TryRead(packet, out OscPacketReader reader))
        {
            return false;
        }

        if (!reader.AddressBytes.SequenceEqual("/meters/2"u8))
        {
            return false;
        }

        if (!reader.TryGetBlob(0, out ReadOnlySpan<byte> blob))
        {
            return false;
        }

        if (blob.Length < 4 + (MainRightIndex + 1) * 4)
        {
            return false;
        }

        uint floatCount = BinaryPrimitives.ReadUInt32LittleEndian(blob[..4]);
        if (floatCount <= MainRightIndex)
        {
            return false;
        }

        ReadOnlySpan<byte> payload = blob[4..];
        mainLeft = BinaryPrimitives.ReadSingleLittleEndian(payload.Slice(MainLeftIndex * 4, 4));
        mainRight = BinaryPrimitives.ReadSingleLittleEndian(payload.Slice(MainRightIndex * 4, 4));
        return true;
    }
}
