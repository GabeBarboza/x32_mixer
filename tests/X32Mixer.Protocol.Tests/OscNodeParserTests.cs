using X32Mixer.Protocol.Osc;
using Xunit;

namespace X32Mixer.Protocol.Tests;

public class OscNodeParserTests
{
    [Fact]
    public void TryParseNodePacket_AcceptsNodeAddressWithoutLeadingSlash()
    {
        byte[] buffer = new byte[256];
        int len = OscPacketCodec.EncodeString(buffer, "node", "/ch/01/config \"Kick\" 1 RD 1");

        bool ok = OscNodeParser.TryParseNodePacket(buffer.AsSpan(0, len), out string nodeText);

        Assert.True(ok);
        Assert.Equal("/ch/01/config \"Kick\" 1 RD 1", nodeText);
    }

    [Fact]
    public void TryParseChannelConfig_ExtractsNameAndColor()
    {
        bool ok = OscNodeParser.TryParseChannelConfig("/ch/01/config \"Kick\" 3 RD 1", out int ch, out string name, out int color);

        Assert.True(ok);
        Assert.Equal(1, ch);
        Assert.Equal("Kick", name);
        Assert.Equal(3, color);
    }

    [Fact]
    public void TryParseChannelMix_ExtractsMutedFaderAndPan()
    {
        bool okOn = OscNodeParser.TryParseChannelMix("/ch/01/mix ON 0.7500 0.50", out int ch1, out bool muted1, out float fader1, out float pan1);
        bool okOff = OscNodeParser.TryParseChannelMix("/ch/01/mix OFF 0.2500 -50.0", out int ch2, out bool muted2, out float fader2, out float pan2);

        Assert.True(okOn);
        Assert.Equal(1, ch1);
        Assert.False(muted1);
        Assert.Equal(0.75f, fader1, precision: 4);
        Assert.Equal(0.50f, pan1, precision: 4);

        Assert.True(okOff);
        Assert.Equal(1, ch2);
        Assert.True(muted2);
        Assert.Equal(0.25f, fader2, precision: 4);
        Assert.Equal(0.25f, pan2, precision: 4);
    }

    [Fact]
    public void TryParseInfo_ExtractsFourStrings()
    {
        byte[] buffer = new byte[256];
        int offset = OscPacketCodec.WritePaddedString(buffer, "/info");
        offset += OscPacketCodec.WritePaddedString(buffer.AsSpan(offset), ",ssss");
        offset += OscPacketCodec.WritePaddedString(buffer.AsSpan(offset), "V2.07");
        offset += OscPacketCodec.WritePaddedString(buffer.AsSpan(offset), "osc-server");
        offset += OscPacketCodec.WritePaddedString(buffer.AsSpan(offset), "X32");
        offset += OscPacketCodec.WritePaddedString(buffer.AsSpan(offset), "4.09");

        bool ok = OscNodeParser.TryParseInfo(buffer.AsSpan(0, offset), out ConsoleInfo? info);

        Assert.True(ok);
        Assert.NotNull(info);
        Assert.Equal("V2.07", info!.ServerVersion);
        Assert.Equal("osc-server", info.ServerName);
        Assert.Equal("X32", info.ConsoleModel);
        Assert.Equal("4.09", info.FirmwareVersion);
    }
}
