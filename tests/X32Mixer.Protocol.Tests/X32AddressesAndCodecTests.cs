using X32Mixer.Protocol.Addresses;
using X32Mixer.Protocol.Osc;
using Xunit;

namespace X32Mixer.Protocol.Tests;

public class X32AddressesAndCodecTests
{
    [Fact]
    public void X32Addresses_FormatsChannelsAndMasterCorrectly()
    {
        Assert.Equal("/ch/01/mix/fader", X32Addresses.ChannelFader(1));
        Assert.Equal("/ch/32/mix/on", X32Addresses.ChannelMixOn(32));
        Assert.Equal("/-stat/solosw/01", X32Addresses.ChannelSolo(1));
        Assert.Equal("/-stat/solosw/32", X32Addresses.ChannelSolo(32));
        Assert.Equal("/main/st/mix/fader", X32Addresses.MasterFader);
        Assert.Equal("/-action/clearsolo", X32Addresses.ClearSolo);
    }

    [Theory]
    [InlineData("/ch/01/mix/fader")]
    [InlineData("/ch/32/mix/on")]
    [InlineData("/-stat/solosw/01")]
    [InlineData("/-stat/solosw/32")]
    [InlineData("/main/st/mix/fader")]
    [InlineData("/-action/clearsolo")]
    public void OscPacketCodec_Produces4ByteAlignedPackets(string address)
    {
        byte[] buffer = new byte[128];
        int len = OscPacketCodec.EncodeFloat(buffer, address, 0.75f);

        Assert.Equal(0, len % 4);
        Assert.True(OscPacketCodec.TryRead(buffer.AsSpan(0, len), out OscPacketReader reader));
        Assert.Equal(address, reader.GetAddress());
        Assert.True(reader.TryGetFloat32(0, out float val));
        Assert.Equal(0.75f, val);
    }
}
