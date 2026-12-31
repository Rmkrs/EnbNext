using System.Reflection;
using System.Runtime;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender.Tests;

/// <summary>What makes the results of a whole run depend on which tests run at the same time.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbSharedStaticsCollectionTests
{
    /// <summary>Every test class that reads, writes or takes the address of a changeable static of the walled renderer or of
    /// EnbNext.RetailMath, itself or through a helper of this project, is in a collection that runs alone; a readonly one counts when its
    /// object changes, as the global Random3Class with each draw and the meshes the first sphere and the first ring fill.</summary>
    [Fact]
    public void EveryTestThatTouchesARetailStaticIsInACollectionThatRunsAlone()
    {
        var tests = typeof(EnbSharedStaticsCollectionTests).Assembly;
        Assembly[] retail = [typeof(EnbWW3D).Assembly, typeof(EnbTimerOrigin).Assembly];
        var users = SharedStaticsScan.Users(tests, f => retail.Contains(f.DeclaringType!.Assembly));
        Assert.Contains(typeof(EnbAggregateBaseTests), users.Keys);
        Assert.Contains(typeof(EnbWW3DSingleObjectRenderTests), users.Keys);
        Assert.Contains(typeof(EnbRingRenderObjTests), users.Keys); // the readonly LodMeshes
        var solo = SharedStaticsScan.Defined(tests, solo: true);
        Assert.Equal(3, solo.Count);
        Assert.Empty(users.Where(u => SharedStaticsScan.CollectionOf(u.Key) is not { } c || !solo.Contains(c))
            .Select(u => u.Key.Name + ": " + u.Value).Order(StringComparer.Ordinal));
        Assert.Empty(SharedStaticsScan.InUndefinedCollections(tests));
    }

    /// <summary>The exact-allocation tests count with GC.GetAllocatedBytesForCurrentThread. When a background collection ends, the
    /// runtime (10.0.16) takes the unused rest of every thread's allocation block away without taking it off that count, so the count
    /// of a thread that allocates nothing goes up by at most 8 KB; seen in 250 of 1.1 million measurements beside the whole project,
    /// in none of 420 thousand without background collections.</summary>
    [Fact]
    public void NoBackgroundCollectionRunsBesideAnExactAllocationTest()
        => Assert.Equal(GCLatencyMode.Batch, GCSettings.LatencyMode);

    /// <summary>The tables read from client.exe are one object, whoever asks first.</summary>
    [InstalledRetailFact]
    public void EveryThreadGetsTheSameTables()
    {
        var properties = typeof(EnbD3DXFormatTable).Assembly.GetTypes()
            .Select(t => t.GetProperty("Installed", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static))
            .Where(p => p is not null && !p.PropertyType.IsValueType).Select(p => p!).ToArray();
        Assert.True(properties.Length >= 7, properties.Length.ToString());
        foreach (var property in properties)
        {
            var kept = property.DeclaringType!.GetField("s_installed", BindingFlags.NonPublic | BindingFlags.Static)!;
            object before = property.GetValue(null)!;
            var get = property.GetMethod!.CreateDelegate<Func<object>>();
            // Each round forgets the tables and lets four threads ask at once. The tables that were there come back at the end.
            for (int round = 0; round < 5; round++)
            {
                kept.SetValue(null, null);
                var got = new object[4];
                using var start = new Barrier(got.Length);
                var threads = Enumerable.Range(0, got.Length).Select(i => new Thread(() =>
                {
                    start.SignalAndWait();
                    got[i] = get();
                })).ToArray();
                foreach (var t in threads) t.Start();
                foreach (var t in threads) t.Join();
                Assert.All(got, o => Assert.Same(got[0], o));
            }
            kept.SetValue(null, before);
        }
    }
}
