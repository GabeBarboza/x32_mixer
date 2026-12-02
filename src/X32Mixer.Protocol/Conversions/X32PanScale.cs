using System.Globalization;

namespace X32Mixer.Protocol.Conversions;

/// <summary>
/// Conversions for X32/M32 pan control (linf [-100.0, 100.0, 2.0]).
/// </summary>
public static class X32PanScale
{
    public static float FloatToPan(float f)
    {
        float clamped = Math.Clamp(f, 0f, 1f);
        float raw = clamped * 200f - 100f;
        return MathF.Round(raw / 2f) * 2f;
    }

    public static float PanToFloat(float pan)
    {
        float clamped = Math.Clamp(pan, -100f, 100f);
        float quantized = MathF.Round(clamped / 2f) * 2f;
        return (quantized + 100f) / 200f;
    }

    public static string FormatPan(float f)
    {
        float pan = FloatToPan(f);
        if (pan == 0f)
        {
            return "C";
        }

        int abs = (int)MathF.Abs(pan);
        return pan < 0f
            ? string.Create(CultureInfo.InvariantCulture, $"{abs}L")
            : string.Create(CultureInfo.InvariantCulture, $"{abs}R");
    }
}
