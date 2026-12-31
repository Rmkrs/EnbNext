using System.Numerics;
using EnbNext.Rendering;
using EnbNext.Rendering.OpenGL;

namespace EnbNext.Net7.Tests;

public sealed class EnbR6LRandomizedMapperGpuTests
{
    [Fact]
    public void RetailMapperRandomSourceMatchesSeedExpansionTwistAndFirstTemperedWords()
    {
        var source = new EnbW3dRetailMapperRandomSource();
        uint[] expected =
        [
            0xD13C8AF5u, 0xFFC27482u, 0x82A6958Bu,
            0x21AC240Au, 0x09110BBAu, 0xFE127BC0u,
            0xA02E7212u, 0x10060698u, 0x692452F5u,
        ];

        foreach (uint value in expected)
            Assert.Equal(value, source.NextUInt32());

        source.Reseed(0u);
        var zeroFallback = new EnbW3dRetailMapperRandomSource(EnbW3dRetailMapperRandomSource.ZeroSeedFallback);
        Assert.Equal(zeroFallback.NextUInt32(), source.NextUInt32());
    }

    private static float FmodOne(double value)
        => (float)(value % 1.0);

    private static void AssertVector(Vector2 expected, Vector2 actual, float tolerance = 1e-6f)
        => Assert.InRange(Vector2.Distance(expected, actual), 0f, tolerance);

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? current = new(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "EnbNext.slnx")))
                return current.FullName;
            current = current.Parent;
        }
        throw new DirectoryNotFoundException("Could not locate EnbNext repository root.");
    }
}
