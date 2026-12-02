namespace X32Mixer.Protocol.Conversions;

/// <summary>
/// Pure X32/M32 1024-step fader curve conversions between normalized [0.0..1.0] and dB [-∞..+10.0].
/// </summary>
public static class X32FaderCurve
{
    public const float StepsDivisor = 1023f;

    /// <summary>
    /// Quantizes a normalized fader value to the 1024-step X32 resolution.
    /// </summary>
    public static float Quantize(float f)
    {
        float clamped = Math.Clamp(f, 0f, 1f);
        return MathF.Round(clamped * StepsDivisor) / StepsDivisor;
    }

    /// <summary>
    /// Converts a normalized fader value [0.0..1.0] to decibels.
    /// </summary>
    public static float FloatToDb(float f)
    {
        float clamped = Math.Clamp(f, 0f, 1f);
        if (clamped <= 0f)
        {
            return float.NegativeInfinity;
        }

        if (clamped <= 0.0625f)
        {
            return clamped * 480f - 90f;
        }

        if (clamped <= 0.25f)
        {
            return clamped * 160f - 70f;
        }

        if (clamped <= 0.50f)
        {
            return clamped * 80f - 50f;
        }

        return clamped * 40f - 30f;
    }

    /// <summary>
    /// Converts a decibel value [-∞..+10.0] to a 1024-step quantized normalized fader value [0.0..1.0].
    /// </summary>
    public static float DbToFloat(float db)
    {
        if (float.IsNegativeInfinity(db) || db <= -90f)
        {
            return 0f;
        }

        float raw;
        if (db >= 10f)
        {
            raw = 1f;
        }
        else if (db >= -10f)
        {
            raw = (db + 30f) / 40f;
        }
        else if (db >= -30f)
        {
            raw = (db + 50f) / 80f;
        }
        else if (db >= -60f)
        {
            raw = (db + 70f) / 160f;
        }
        else
        {
            raw = (db + 90f) / 480f;
        }

        return Quantize(raw);
    }
}
