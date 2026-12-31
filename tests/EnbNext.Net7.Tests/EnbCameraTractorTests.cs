using EnbNext.Engine;

namespace EnbNext.Net7.Tests;

/// <summary>The cameras of the warp and of the tractor beam.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbCameraTractorTests
{
    public static IEnumerable<object[]> Scripts => EnbCameraTestWorld.Names(EnbCameraTraceDTests.Trace);

    [Theory]
    [MemberData(nameof(Scripts))]
    public void TheCameraIsWhereRetailHasIt(string script) => EnbCameraTestWorld.Replay(EnbCameraTraceDTests.Trace, script);
}
