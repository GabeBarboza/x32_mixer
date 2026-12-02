namespace X32Mixer.Protocol.Conversions;

/// <summary>
/// Sanitizes and resolves display names for X32/M32 channels and master strip.
/// </summary>
public static class ChannelNameSanitizer
{
    public const int MaxLength = 12;

    /// <summary>
    /// Removes characters outside printable ASCII (0x20..0x7E) and truncates to 12 characters.
    /// </summary>
    public static string Sanitize(string? input)
    {
        if (string.IsNullOrEmpty(input))
        {
            return string.Empty;
        }

        Span<char> buffer = stackalloc char[MaxLength];
        int count = 0;

        foreach (char c in input)
        {
            if (c is >= (char)0x20 and <= (char)0x7E)
            {
                buffer[count++] = c;
                if (count == MaxLength)
                {
                    break;
                }
            }
        }

        return new string(buffer[..count]);
    }

    /// <summary>
    /// Returns the sanitized channel name or the fallback "CH N" (without leading zero) when empty/whitespace.
    /// </summary>
    public static string ResolveDisplayName(int channel, string? rawName)
    {
        string sanitized = Sanitize(rawName);
        return string.IsNullOrWhiteSpace(sanitized) ? $"CH {channel}" : sanitized;
    }

    /// <summary>
    /// Returns the sanitized master name or "MASTER" when empty/whitespace.
    /// </summary>
    public static string ResolveMasterDisplayName(string? rawName)
    {
        string sanitized = Sanitize(rawName);
        return string.IsNullOrWhiteSpace(sanitized) ? "MASTER" : sanitized;
    }
}
