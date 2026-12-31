using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbRetailStaticMeshesSortTests
{
    [Fact]
    public void TheHostMakesTheStaticSortListAndSetsAdmissionAsInitAndRunClientDo()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            using var host = new EnbRetailStaticMeshes(new EnbRetailStaticMeshesTests.Files("box.w3d", EnbRetailStaticMeshesTests.BoxFile()), device);
            Assert.Same(host.Renderer, EnbWW3D.MeshRenderer);
            Assert.NotNull(EnbWW3D.StaticSortList);
            Assert.True(EnbWW3D.StaticSortAdmissionEnabled);
            host.Dispose();
            Assert.Null(EnbWW3D.StaticSortList);
            Assert.Null(EnbWW3D.MeshRenderer);
        });

    [Fact]
    public void ASortLevelledMeshWaitsInItsBucketAndDrawsInTheFlush()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            using var host = new EnbRetailStaticMeshes(new EnbRetailStaticMeshesTests.Files("box.w3d", EnbRetailStaticMeshesTests.BoxFile(sortLevel: 5)), device);
            host.Dx8.Caps = new EnbDX8Caps(new EnbRetailStaticMeshesTests.NoD3D8(),
                new EnbDX8Wrapper(new EnbRetailStaticMeshesTests.CapsOnlyDevice()), 0, default);
            var sorted = host.Create("BOX.BOX", "box.w3d", out _)!;
            Assert.Equal(5, sorted.Model!.SortLevel);
            EnbRetailStaticMeshesTests.BeginFrame(host);
            EnbOpenGlDX8DeviceTests.Calls.Clear();
            host.Render(sorted, Matrix4x4.CreateTranslation(10, 0, 0));
            // 0093F390 with 00BFAE50 set: the mesh goes to bucket 5 (00919000) and nothing is queued for the renderer.
            Assert.Equal([sorted], ((EnbStaticSortList)EnbWW3D.StaticSortList!).Buckets[5].Items());
            host.Renderer.Flush();
            Assert.DoesNotContain(EnbOpenGlDX8DeviceTests.Calls, c => c.StartsWith("DrawElements", StringComparison.Ordinal));
            host.Flush();
            // 0097D0A0 renders it with admission cleared, so it draws instead of going back to its bucket.
            Assert.Single(EnbOpenGlDX8DeviceTests.Calls, c => c.StartsWith("DrawElements", StringComparison.Ordinal));
            Assert.Empty(((EnbStaticSortList)EnbWW3D.StaticSortList!).Buckets[5].Items());
            Assert.True(EnbWW3D.StaticSortAdmissionEnabled);
        });
}
