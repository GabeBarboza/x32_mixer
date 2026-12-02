using System.Buffers.Binary;
using System.Text;

namespace X32Mixer.Protocol.Osc;

/// <summary>
/// Zero-allocation OSC 1.0 binary packet encoder and reader.
/// </summary>
public static class OscPacketCodec
{
    public static int GetPaddedStringLength(string value)
    {
        int byteCount = Encoding.UTF8.GetByteCount(value);
        return (byteCount + 4) & ~3;
    }

    public static int WritePaddedString(Span<byte> destination, string value)
    {
        int byteCount = Encoding.UTF8.GetBytes(value, destination);
        int paddedLength = (byteCount + 4) & ~3;
        destination.Slice(byteCount, paddedLength - byteCount).Clear();
        return paddedLength;
    }

    public static int Encode(Span<byte> destination, string address)
    {
        int offset = WritePaddedString(destination, address);
        offset += WritePaddedString(destination[offset..], ",");
        return offset;
    }

    public static int EncodeInt(Span<byte> destination, string address, int value)
    {
        int offset = WritePaddedString(destination, address);
        offset += WritePaddedString(destination[offset..], ",i");
        BinaryPrimitives.WriteInt32BigEndian(destination[offset..], value);
        return offset + 4;
    }

    public static int EncodeFloat(Span<byte> destination, string address, float value)
    {
        int offset = WritePaddedString(destination, address);
        offset += WritePaddedString(destination[offset..], ",f");
        BinaryPrimitives.WriteSingleBigEndian(destination[offset..], value);
        return offset + 4;
    }

    public static int EncodeString(Span<byte> destination, string address, string value)
    {
        int offset = WritePaddedString(destination, address);
        offset += WritePaddedString(destination[offset..], ",s");
        offset += WritePaddedString(destination[offset..], value);
        return offset;
    }

    public static int EncodeBlob(Span<byte> destination, string address, ReadOnlySpan<byte> blob)
    {
        int offset = WritePaddedString(destination, address);
        offset += WritePaddedString(destination[offset..], ",b");
        BinaryPrimitives.WriteInt32BigEndian(destination[offset..], blob.Length);
        offset += 4;
        blob.CopyTo(destination[offset..]);
        int paddedLength = (blob.Length + 3) & ~3;
        if (paddedLength > blob.Length)
        {
            destination.Slice(offset + blob.Length, paddedLength - blob.Length).Clear();
        }
        return offset + paddedLength;
    }

    public static bool TryRead(ReadOnlySpan<byte> packet, out OscPacketReader reader)
    {
        reader = default;
        if (packet.Length < 4 || (packet.Length & 3) != 0)
        {
            return false;
        }

        if (!TryReadPaddedString(packet, 0, out ReadOnlySpan<byte> addressBytes, out int offset))
        {
            return false;
        }

        if (addressBytes.Length == 0)
        {
            return false;
        }

        bool isSlashAddress = addressBytes[0] == (byte)'/';
        bool isNodeAddress = addressBytes.SequenceEqual("node"u8);
        if (!isSlashAddress && !isNodeAddress)
        {
            return false;
        }

        ReadOnlySpan<byte> typeTagBytes = ReadOnlySpan<byte>.Empty;
        if (offset < packet.Length)
        {
            if (!TryReadPaddedString(packet, offset, out ReadOnlySpan<byte> tags, out int nextOffset))
            {
                return false;
            }

            if (tags.Length > 0 && tags[0] == (byte)',')
            {
                typeTagBytes = tags[1..];
                offset = nextOffset;
            }
        }

        reader = new OscPacketReader(packet, addressBytes, typeTagBytes, offset);
        return true;
    }

    internal static bool TryReadPaddedString(
        ReadOnlySpan<byte> buffer,
        int offset,
        out ReadOnlySpan<byte> stringBytes,
        out int nextOffset)
    {
        stringBytes = default;
        nextOffset = offset;

        if (offset >= buffer.Length)
        {
            return false;
        }

        int nullIndex = buffer[offset..].IndexOf((byte)0);
        if (nullIndex < 0)
        {
            return false;
        }

        stringBytes = buffer.Slice(offset, nullIndex);
        int paddedLength = (nullIndex + 4) & ~3;
        if (offset + paddedLength > buffer.Length)
        {
            return false;
        }

        nextOffset = offset + paddedLength;
        return true;
    }
}

/// <summary>
/// Stack-only zero-allocation reader over an OSC packet's address, type tags, and arguments.
/// </summary>
public readonly ref struct OscPacketReader
{
    private readonly ReadOnlySpan<byte> _packet;
    private readonly int _argsOffset;

    internal OscPacketReader(
        ReadOnlySpan<byte> packet,
        ReadOnlySpan<byte> addressBytes,
        ReadOnlySpan<byte> typeTagBytes,
        int argsOffset)
    {
        _packet = packet;
        AddressBytes = addressBytes;
        TypeTagBytes = typeTagBytes;
        _argsOffset = argsOffset;
    }

    public ReadOnlySpan<byte> AddressBytes { get; }
    public ReadOnlySpan<byte> TypeTagBytes { get; }
    public int ArgumentCount => TypeTagBytes.Length;

    public string GetAddress() => Encoding.UTF8.GetString(AddressBytes);

    public bool TryGetInt32(int argIndex, out int value)
    {
        value = 0;
        if (!TrySeekArgument(argIndex, (byte)'i', out int offset) || offset + 4 > _packet.Length)
        {
            return false;
        }

        value = BinaryPrimitives.ReadInt32BigEndian(_packet.Slice(offset, 4));
        return true;
    }

    public bool TryGetFloat32(int argIndex, out float value)
    {
        value = 0f;
        if (!TrySeekArgument(argIndex, (byte)'f', out int offset) || offset + 4 > _packet.Length)
        {
            return false;
        }

        value = BinaryPrimitives.ReadSingleBigEndian(_packet.Slice(offset, 4));
        return true;
    }

    public bool TryGetString(int argIndex, out string value)
    {
        value = string.Empty;
        if (!TrySeekArgument(argIndex, (byte)'s', out int offset))
        {
            return false;
        }

        if (!OscPacketCodec.TryReadPaddedString(_packet, offset, out ReadOnlySpan<byte> bytes, out _))
        {
            return false;
        }

        value = Encoding.UTF8.GetString(bytes);
        return true;
    }

    public bool TryGetBlob(int argIndex, out ReadOnlySpan<byte> blob)
    {
        blob = default;
        if (!TrySeekArgument(argIndex, (byte)'b', out int offset) || offset + 4 > _packet.Length)
        {
            return false;
        }

        int length = BinaryPrimitives.ReadInt32BigEndian(_packet.Slice(offset, 4));
        if (length < 0 || offset + 4 + length > _packet.Length)
        {
            return false;
        }

        blob = _packet.Slice(offset + 4, length);
        return true;
    }

    private bool TrySeekArgument(int targetIndex, byte expectedTag, out int offset)
    {
        offset = _argsOffset;
        if ((uint)targetIndex >= (uint)TypeTagBytes.Length || TypeTagBytes[targetIndex] != expectedTag)
        {
            return false;
        }

        for (int i = 0; i < targetIndex; i++)
        {
            switch (TypeTagBytes[i])
            {
                case (byte)'i':
                case (byte)'f':
                    offset += 4;
                    break;
                case (byte)'s':
                    if (!OscPacketCodec.TryReadPaddedString(_packet, offset, out _, out offset))
                    {
                        return false;
                    }
                    break;
                case (byte)'b':
                    if (offset + 4 > _packet.Length)
                    {
                        return false;
                    }
                    int len = BinaryPrimitives.ReadInt32BigEndian(_packet.Slice(offset, 4));
                    if (len < 0)
                    {
                        return false;
                    }
                    offset += 4 + ((len + 3) & ~3);
                    break;
                default:
                    return false;
            }

            if (offset > _packet.Length)
            {
                return false;
            }
        }

        return true;
    }
}
