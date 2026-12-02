namespace X32Mixer.Protocol.Addresses;

/// <summary>
/// Canonical OSC addresses for Behringer X32 and Midas M32 consoles.
/// </summary>
public static class X32Addresses
{
    public const int MinChannel = 1;
    public const int MaxChannel = 32;

    public const string GlobalSolo = "/-stat/solo";
    public const string ClearSolo = "/-action/clearsolo";

    public const string MasterName = "/main/st/config/name";
    public const string MasterColor = "/main/st/config/color";
    public const string MasterMixOn = "/main/st/mix/on";
    public const string MasterFader = "/main/st/mix/fader";
    public const string MasterPan = "/main/st/mix/pan";

    public const string Info = "/info";
    public const string Node = "/node";
    public const string XRemote = "/xremote";
    public const string Renew = "/renew";
    public const string Meters = "/meters";
    public const string Meters1 = "/meters/1";
    public const string Meters2 = "/meters/2";

    public static string ChannelName(int channel) => $"/ch/{ValidateChannel(channel):D2}/config/name";
    public static string ChannelColor(int channel) => $"/ch/{ValidateChannel(channel):D2}/config/color";
    public static string ChannelMixOn(int channel) => $"/ch/{ValidateChannel(channel):D2}/mix/on";
    public static string ChannelFader(int channel) => $"/ch/{ValidateChannel(channel):D2}/mix/fader";
    public static string ChannelPan(int channel) => $"/ch/{ValidateChannel(channel):D2}/mix/pan";
    public static string ChannelSolo(int channel) => $"/-stat/solosw/{ValidateChannel(channel):D2}";

    private static int ValidateChannel(int channel)
    {
        if (channel is < MinChannel or > MaxChannel)
        {
            throw new ArgumentOutOfRangeException(nameof(channel), channel, $"Channel must be between {MinChannel} and {MaxChannel}.");
        }

        return channel;
    }
}
