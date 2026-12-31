using System.Reflection;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The walled renderer's process globals (the WW3D statics, the dazzle tables, the asset manager instance, the
/// DX8 wrapper / device state the OpenGL device tests record into): every test class that touches them runs in this one
/// collection, alone (merged from the OpenGL DX8 device, dazzle-globals, MainView bound-objects and client-game-object
/// collections).</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class EnbSharedGlobalsCollection
{
    public const string Name = "EnbSharedGlobals";
}

/// <summary>A test class that reads, writes or takes the address of a changeable static of the walled renderer, of
/// EnbNext.RetailMath or of a test class of this collection, itself or through a helper of this project, must be in the shared-globals
/// collection, or in another collection that runs alone.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbSharedGlobalsCollectionCheck
{
    [Fact]
    public void EveryTestClassThatTouchesTheRendererGlobalsIsInTheSharedCollection()
    {
        var tests = typeof(EnbSharedGlobalsCollectionCheck).Assembly;
        Assembly[] retail = [typeof(EnbWW3D).Assembly, typeof(EnbNext.RetailMath.EnbTimerOrigin).Assembly];
        var shared = tests.GetTypes().Where(t => SharedStaticsScan.CollectionOf(t) == EnbSharedGlobalsCollection.Name).ToHashSet();
        var users = SharedStaticsScan.Users(tests, f => retail.Contains(f.DeclaringType!.Assembly) || shared.Contains(Outer(f.DeclaringType)));
        Assert.Contains(typeof(EnbMainViewBoundObjectsTests), users.Keys);
        Assert.Contains(typeof(EnbRetailStaticMeshesFlushTests), users.Keys);
        Assert.Contains(typeof(EnbAvatarFrameStepTests), users.Keys);   // EnbRetailReport.DiagnosticManager
        var solo = SharedStaticsScan.Defined(tests, solo: true);
        Assert.Contains(EnbSharedGlobalsCollection.Name, solo);
        Assert.Empty(users.Where(u => SharedStaticsScan.CollectionOf(u.Key) is not { } c || !solo.Contains(c))
            .Select(u => u.Key.Name + ": " + u.Value).Order(StringComparer.Ordinal));
        // A collection named here but defined only in another test assembly runs in parallel with everything.
        Assert.Empty(SharedStaticsScan.InUndefinedCollections(tests));
    }

    /// <summary>A background collection adds up to 8 KB to the count of a thread that allocates nothing (EnbSharedStaticsCollectionTests
    /// in EnbNext.RetailRender.Tests).</summary>
    [Fact]
    public void NoBackgroundCollectionRunsBesideAnExactAllocationTest()
        => Assert.Equal(System.Runtime.GCLatencyMode.Batch, System.Runtime.GCSettings.LatencyMode);

    private static Type Outer(Type type)
    {
        while (type.DeclaringType is { } d) type = d;
        return type;
    }
}
