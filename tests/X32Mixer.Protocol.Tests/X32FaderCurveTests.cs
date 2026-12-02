using X32Mixer.Protocol.Conversions;
using Xunit;

namespace X32Mixer.Protocol.Tests;

public class X32FaderCurveTests
{
    [Theory]
    [InlineData(0.0f, float.NegativeInfinity)]
    [InlineData(0.0625f, -60.0f)]
    [InlineData(0.25f, -30.0f)]
    [InlineData(0.50f, -10.0f)]
    [InlineData(0.75f, 0.0f)]
    [InlineData(1.0f, 10.0f)]
    public void FloatToDb_ReturnsExpectedCanonicalValues(float fader, float expectedDb)
    {
        float db = X32FaderCurve.FloatToDb(fader);
        if (float.IsNegativeInfinity(expectedDb))
        {
            Assert.True(float.IsNegativeInfinity(db));
        }
        else
        {
            Assert.Equal(expectedDb, db, precision: 4);
        }
    }

    [Theory]
    [InlineData(float.NegativeInfinity, 0.0f)]
    [InlineData(-60.0f, 0.0625f)]
    [InlineData(-30.0f, 0.25f)]
    [InlineData(-10.0f, 0.50f)]
    [InlineData(0.0f, 0.75f)]
    [InlineData(10.0f, 1.0f)]
    public void DbToFloat_PreservesPrecisionWithinOneStep(float db, float expectedFader)
    {
        float actual = X32FaderCurve.DbToFloat(db);
        Assert.InRange(MathF.Abs(actual - expectedFader), 0f, 1f / 1023f + 1e-6f);
    }
}
