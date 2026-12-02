using X32Mixer.Protocol.Conversions;
using Xunit;

namespace X32Mixer.Protocol.Tests;

public class ChannelNameSanitizerTests
{
    [Fact]
    public void Sanitize_TruncatesTo12PrintableAsciiChars()
    {
        Assert.Equal("Voz Principa", ChannelNameSanitizer.Sanitize("Voz Principal 12345"));
        Assert.Equal("udio#1", ChannelNameSanitizer.Sanitize("Áudio\n#1"));
    }

    [Fact]
    public void ResolveDisplayName_ReturnsFallbackWithoutLeadingZeroWhenEmptyOrWhitespace()
    {
        Assert.Equal("CH 3", ChannelNameSanitizer.ResolveDisplayName(3, ""));
        Assert.Equal("CH 3", ChannelNameSanitizer.ResolveDisplayName(3, "   "));
        Assert.Equal("MASTER", ChannelNameSanitizer.ResolveMasterDisplayName(""));
    }
}
