using System.Numerics;

namespace BfresStudio.Core.Tests;

public sealed class CurveFitTests
{
    [Fact]
    public void AFittedCurvePassesEverySampleWithFewerKeys()
    {
        float[] samples = [.. Enumerable.Range(0, 61).Select(f => MathF.Sin(f / 10f) * 3f)];
        Curve curve = CurveFit.Smooth(samples, 0.01f);
        Assert.True(curve.Keys.Count < samples.Length / 2, $"{curve.Keys.Count} keys");
        Assert.All(Enumerable.Range(0, samples.Length), f => Assert.InRange(curve.At(f), samples[f] - 0.011f, samples[f] + 0.011f));
    }

    [Fact]
    public void ASteppedCurveHasAKeyWhereTheValueChanges()
    {
        Curve curve = CurveFit.Stepped([2, 2, 2, 5, 5, 5, 5]);
        Assert.Equal([0f, 3f, 6f], curve.Keys.Select(k => k.Frame));
        Assert.Equal(2f, curve.At(2.9f));
        Assert.Equal(5f, curve.At(3f));
    }

    [Theory]
    [InlineData(0.3f, 0.2f, -0.4f)]
    [InlineData(0.2f, 1.5707f, 0.9f)]
    [InlineData(-2.9f, -1.5708f, 3.1f)]
    [InlineData(4.0f, 2.5f, -3.5f)]
    public void AnglesComeBackAsTheyWereNearThoseBefore(float x, float y, float z)
    {
        Vector3 angles = new(x, y, z);
        Quaternion rotation = BoneRotation.Euler(angles).Quaternion;
        Vector3 found = RotationSeries.Near(rotation, angles);
        Assert.True(Vector3.Distance(found, angles) < 2e-3f, $"{found} for {angles}");
        Assert.True(MathF.Abs(Quaternion.Dot(BoneRotation.Euler(found).Quaternion, rotation)) > 0.999999f);
    }
}
