using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbRetailStaticMeshesFlushTests
{
    [Fact]
    public void AFrameOfOnlyStaticMeshesDrawsThemInItsOneFlush()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            using var host = new EnbRetailStaticMeshes(new EnbRetailStaticMeshesTests.Files("box.w3d", EnbRetailStaticMeshesTests.BoxFile(sortLevel: 3)), device);
            host.Dx8.Caps = new EnbDX8Caps(new EnbRetailStaticMeshesTests.NoD3D8(),
                new EnbDX8Wrapper(new EnbRetailStaticMeshesTests.CapsOnlyDevice()), 0, default);
            var meshes = Enumerable.Range(0, 2).Select(i => host.Create("BOX.BOX", "box.w3d", out _)!).ToArray();
            for (int frame = 0; frame < 2; frame++)
            {
                EnbRetailStaticMeshesTests.BeginFrame(host);
                EnbOpenGlDX8DeviceTests.Calls.Clear();
                host.Render(meshes[0], Matrix4x4.CreateTranslation(10, 1, 0));
                host.Render(meshes[1], Matrix4x4.CreateTranslation(10, -1, 0));
                host.Flush();
                // Both draw in the frame they were rendered in: the bucket is walked by the same flush.
                Assert.Equal(2, EnbOpenGlDX8DeviceTests.Calls.Count(c => c.StartsWith("DrawElements", StringComparison.Ordinal)));
                Assert.Empty(((EnbStaticSortList)EnbWW3D.StaticSortList!).Buckets[3].Items());
            }
            // A frame that renders nothing flushes nothing.
            EnbRetailStaticMeshesTests.BeginFrame(host);
            EnbOpenGlDX8DeviceTests.Calls.Clear();
            host.Flush();
            Assert.DoesNotContain(EnbOpenGlDX8DeviceTests.Calls, c => c.StartsWith("DrawElements", StringComparison.Ordinal));
        });

}
