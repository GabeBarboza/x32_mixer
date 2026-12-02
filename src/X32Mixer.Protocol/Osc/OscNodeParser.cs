using System.Globalization;
using X32Mixer.Protocol.Conversions;

namespace X32Mixer.Protocol.Osc;

/// <summary>
/// Parsed response from /info (,ssss).
/// </summary>
public sealed record ConsoleInfo(
    string ServerVersion,
    string ServerName,
    string ConsoleModel,
    string FirmwareVersion);

/// <summary>
/// Parsers for /info and /node textual responses from X32/M32 consoles.
/// </summary>
public static class OscNodeParser
{
    public static bool TryParseInfo(ReadOnlySpan<byte> packet, out ConsoleInfo? info)
    {
        info = null;
        if (!OscPacketCodec.TryRead(packet, out OscPacketReader reader))
        {
            return false;
        }

        if (!reader.AddressBytes.SequenceEqual("/info"u8))
        {
            return false;
        }

        if (!reader.TryGetString(0, out string serverVersion) ||
            !reader.TryGetString(1, out string serverName) ||
            !reader.TryGetString(2, out string consoleModel) ||
            !reader.TryGetString(3, out string firmwareVersion))
        {
            return false;
        }

        info = new ConsoleInfo(serverVersion, serverName, consoleModel, firmwareVersion);
        return true;
    }

    public static bool TryParseNodePacket(ReadOnlySpan<byte> packet, out string nodeText)
    {
        nodeText = string.Empty;
        if (!OscPacketCodec.TryRead(packet, out OscPacketReader reader))
        {
            return false;
        }

        if (!reader.AddressBytes.SequenceEqual("node"u8) && !reader.AddressBytes.SequenceEqual("/node"u8))
        {
            return false;
        }

        return reader.TryGetString(0, out nodeText);
    }

    /// <summary>
    /// Parses a /ch/XX/config node line, e.g. `/ch/01/config "Kick" 1 RD 1`.
    /// </summary>
    public static bool TryParseChannelConfig(string nodeText, out int channel, out string name, out int color)
    {
        channel = 0;
        name = string.Empty;
        color = 0;

        if (string.IsNullOrWhiteSpace(nodeText))
        {
            return false;
        }

        List<string> tokens = TokenizeNodeLine(nodeText);
        if (tokens.Count < 3 || !TryExtractChannelIndex(tokens[0], "/ch/", "/config", out channel))
        {
            return false;
        }

        name = ChannelNameSanitizer.Sanitize(tokens[1]);
        if (!int.TryParse(tokens[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out color))
        {
            return false;
        }

        color = Math.Clamp(color, 0, 15);
        return true;
    }

    /// <summary>
    /// Parses a /ch/XX/mix node line, e.g. `/ch/01/mix ON 0.7500 +0.0 ...`.
    /// </summary>
    public static bool TryParseChannelMix(string nodeText, out int channel, out bool muted, out float fader, out float pan)
    {
        channel = 0;
        muted = false;
        fader = 0f;
        pan = 0.5f;

        if (string.IsNullOrWhiteSpace(nodeText))
        {
            return false;
        }

        List<string> tokens = TokenizeNodeLine(nodeText);
        if (tokens.Count < 4 || !TryExtractChannelIndex(tokens[0], "/ch/", "/mix", out channel))
        {
            return false;
        }

        if (!TryParseOnOff(tokens[1], out bool isOn) ||
            !float.TryParse(tokens[2], NumberStyles.Float, CultureInfo.InvariantCulture, out fader) ||
            !TryParsePanToken(tokens[3], out pan))
        {
            return false;
        }

        muted = !isOn;
        return true;
    }

    /// <summary>
    /// Parses a /main/st/config node line, e.g. `/main/st/config "Main" 1 WH`.
    /// </summary>
    public static bool TryParseMasterConfig(string nodeText, out string name)
    {
        name = string.Empty;
        if (string.IsNullOrWhiteSpace(nodeText))
        {
            return false;
        }

        List<string> tokens = TokenizeNodeLine(nodeText);
        if (tokens.Count < 2 || !string.Equals(tokens[0], "/main/st/config", StringComparison.Ordinal))
        {
            return false;
        }

        name = ChannelNameSanitizer.Sanitize(tokens[1]);
        return true;
    }

    /// <summary>
    /// Parses a /main/st/mix node line, e.g. `/main/st/mix ON 0.7500 +0.0`.
    /// </summary>
    public static bool TryParseMasterMix(string nodeText, out bool muted, out float fader, out float pan)
    {
        muted = false;
        fader = 0f;
        pan = 0.5f;

        if (string.IsNullOrWhiteSpace(nodeText))
        {
            return false;
        }

        List<string> tokens = TokenizeNodeLine(nodeText);
        if (tokens.Count < 4 || !string.Equals(tokens[0], "/main/st/mix", StringComparison.Ordinal))
        {
            return false;
        }

        if (!TryParseOnOff(tokens[1], out bool isOn) ||
            !float.TryParse(tokens[2], NumberStyles.Float, CultureInfo.InvariantCulture, out fader) ||
            !TryParsePanToken(tokens[3], out pan))
        {
            return false;
        }

        muted = !isOn;
        return true;
    }

    private static bool TryExtractChannelIndex(string address, string prefix, string suffix, out int channel)
    {
        channel = 0;
        if (!address.StartsWith(prefix, StringComparison.Ordinal) || !address.EndsWith(suffix, StringComparison.Ordinal))
        {
            return false;
        }

        ReadOnlySpan<char> numSpan = address.AsSpan(prefix.Length, address.Length - prefix.Length - suffix.Length);
        return int.TryParse(numSpan, NumberStyles.Integer, CultureInfo.InvariantCulture, out channel) &&
               channel is >= 1 and <= 32;
    }

    private static bool TryParseOnOff(string token, out bool isOn)
    {
        if (string.Equals(token, "ON", StringComparison.OrdinalIgnoreCase) || token == "1")
        {
            isOn = true;
            return true;
        }

        if (string.Equals(token, "OFF", StringComparison.OrdinalIgnoreCase) || token == "0")
        {
            isOn = false;
            return true;
        }

        isOn = false;
        return false;
    }

    private static bool TryParsePanToken(string token, out float panNormalized)
    {
        if (!float.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out float val))
        {
            panNormalized = 0.5f;
            return false;
        }

        // /node returns pan either as [-100..100] or normalized [0..1] depending on firmware/context;
        // if outside [0..1], convert from [-100..100] using X32PanScale.
        panNormalized = val is < 0f or > 1f ? X32PanScale.PanToFloat(val) : val;
        return true;
    }

    private static List<string> TokenizeNodeLine(string line)
    {
        var tokens = new List<string>();
        int i = 0;
        while (i < line.Length)
        {
            while (i < line.Length && char.IsWhiteSpace(line[i]))
            {
                i++;
            }

            if (i >= line.Length)
            {
                break;
            }

            if (line[i] == '"')
            {
                i++;
                int start = i;
                while (i < line.Length && line[i] != '"')
                {
                    i++;
                }
                tokens.Add(line[start..i]);
                if (i < line.Length && line[i] == '"')
                {
                    i++;
                }
            }
            else
            {
                int start = i;
                while (i < line.Length && !char.IsWhiteSpace(line[i]))
                {
                    i++;
                }
                tokens.Add(line[start..i]);
            }
        }

        return tokens;
    }
}
