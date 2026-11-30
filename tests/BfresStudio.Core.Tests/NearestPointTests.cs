using System.Numerics;

namespace BfresStudio.Core.Tests;

public sealed class NearestPointTests
{
    [Fact]
    public void ASearchFindsWhatLookingAtEveryPointWould()
    {
        Random random = new(7);
        Vector3 Next() => new(random.Next(20), random.Next(20), random.Next(3));
        Vector3[] points = [.. Enumerable.Range(0, 500).Select(_ => Next())];
        NearestPoint tree = new(points);
        for (int i = 0; i < 200; i++)
        {
            Vector3 at = Next() + new Vector3(0.3f, -0.2f, 0.1f);
            Assert.Equal(points.Min(p => Vector3.DistanceSquared(p, at)), Vector3.DistanceSquared(points[tree.Nearest(at)], at));
            Assert.Equal(Enumerable.Range(0, points.Length).Where(p => Vector3.Distance(points[p], at) <= 2f), tree.Within(at, 2f).Order());
        }
    }

    [Fact]
    public void WithNoPointsThereIsNoNearest() => Assert.Equal(-1, new NearestPoint([]).Nearest(Vector3.Zero));
}
