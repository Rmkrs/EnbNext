using EnbNext.RetailMath;
using Xunit;

namespace EnbNext.RetailRender.Tests;

/// <summary>What stood in a BCL collection without a container in retail: the texture table's walks and the 0x100-entry batch of
/// 0048F1A0, the tap block of 008E8FF8, the buffer of the CRT's float scan.</summary>
[Collection("RetailRenderStatics")]
public sealed unsafe class EnbWallStackBufferTests
{
    private static uint Used => EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;

    private static EnbW3DAssetManager Manager(int textures)
    {
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() };
        var manager = new EnbW3DAssetManager { Dx8 = dx8 };
        for (int i = 0; i < textures; i++) manager.GetTexture("t" + i + ".tga", 1, 0, false)!.ReleaseRef();
        return manager;
    }

    private static int Walk(EnbW3DAssetManager manager)
    {
        int n = 0;
        foreach (var texture in manager.WalkTextures()) n += texture.RefCount;
        return n;
    }

    [Fact]
    public void AWalkSeesEachTextureOnceInTheTablesOrderAndTakesNoMemory()
    {
        Assert.Equal(0, Walk(new EnbW3DAssetManager()));
        var manager = Manager(20);
        var names = manager.NamedTextures().ConvertAll(e => e.Texture.Name);
        var walked = new List<string>();
        foreach (var texture in manager.WalkTextures()) walked.Add(texture.Name);
        Assert.Equal(20, walked.Count);
        Assert.Equal(names, walked);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++) Walk(manager);
        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
    }

    [Theory]
    [InlineData(5)]
    [InlineData(0x100)]
    [InlineData(0x101)]
    [InlineData(700)]
    public void EveryTextureOnlyTheTableHoldsGoesInBatches(int count)
    {
        var manager = Manager(count);
        var held = manager.GetTexture("t3.tga", 1, 0, false)!;
        manager.ReleaseUnusedTextures();
        int left = 0;
        foreach (var texture in manager.WalkTextures())
        {
            Assert.Same(held, texture);
            left++;
        }
        Assert.Equal(1, left);
        held.ReleaseRef();
        manager.ReleaseUnusedTextures();
        Assert.Equal(0, Walk(manager));
    }

    /// <summary>A device texture that runs a method when it is released.</summary>
    public class ReleasedTexture : System.Reflection.DispatchProxy
    {
        public Action? Released;

        protected override object? Invoke(System.Reflection.MethodInfo? method, object?[]? args)
        {
            if (method!.Name == "Release") Released?.Invoke();
            return method.ReturnType == typeof(void) || !method.ReturnType.IsValueType ? null : Activator.CreateInstance(method.ReturnType);
        }
    }

    [Fact]
    public void ABatchHasRoomFor256()
    {
        // The first texture's end gives the 256th a user more. It is in the batch already, so it leaves the table all the same.
        var manager = Manager(0x100);
        var textures = manager.NamedTextures();
        var last = textures[0xFF].Texture;
        var device = System.Reflection.DispatchProxy.Create<IEnbDX8Texture, ReleasedTexture>();
        ((ReleasedTexture)(object)device).Released = last.AddRef;
        textures[0].Texture.Surface = device;
        textures[0].Texture.RefCount = 1;
        manager.ReleaseUnusedTextures();
        Assert.Equal(1, last.RefCount);
        Assert.Empty(manager.NamedTextures());
    }

    [Fact]
    public void AStretchGivesItsTapBlocksBack()
    {
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() };
        var source = EnbSurfaceClass.Create(dx8, 4, 4, 1);
        var target = EnbSurfaceClass.Create(dx8, 2, 2, 1);
        uint used = Used;
        target.LoadStretched(0, 0, 2, 2, 0, 0, 4, 4, source);
        Assert.Equal(used, Used);
    }

    [Fact]
    public void ATgaOf16BitsGivesItsConversionBufferBack()
    {
        string dir = Path.Combine(Path.GetTempPath(), "enb-tga-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            byte[] tga = new byte[18 + 32 * 32 * 2];
            tga[2] = 2;
            tga[12] = tga[14] = 32;
            tga[16] = 16;
            tga[17] = 1;
            File.WriteAllBytes(Path.Combine(dir, "a.tga"), tga);
            var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() };
            uint used = Used;
            var surface = dx8.LoadSurfaceImmediate(new EnbRawFileFactory(dir), "a.tga", 0, false)!;
            Assert.Equal((32, 32), ((int)surface.GetDesc().Width, (int)surface.GetDesc().Height));
            Assert.Equal(used, Used);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Theory]
    [InlineData(4, 2, false)]
    [InlineData(4, 2, true)]
    [InlineData(3, 7, false)]
    [InlineData(3, 7, true)]
    [InlineData(256, 100, true)]
    [InlineData(1, 1, false)]
    public void TheTapsLieBehindEachOtherInOneBlockThatHoldsThem(int from, int to, bool wrap)
    {
        uint used = Used;
        var block = EnbD3DXBlit.ResampleTaps((uint)from, (uint)to, wrap)!.Value;
        int total = *(int*)block.Block;
        // The heap's header is the size asked for plus its own 4.
        Assert.True(total <= (int)*(uint*)(block.Block - 4) - 4);
        byte* part = block.First;
        var weights = new float[to];
        for (int i = 0; i < from; i++)
            foreach (var tap in EnbD3DXBlit.ResampleBlock.Taps(part, out part)) weights[tap.Index] += tap.Weight;
        Assert.True(part == block.Block + total);
        // Every destination place gets the weight of one source step.
        foreach (float w in weights) Assert.Equal(1f, w, 0.001f);
        block.Free();
        Assert.Equal(used, Used);
    }

    [Fact]
    public void TheFloatScanTakesNoMemory()
    {
        if (EnbNext.Assets.EnbInstalledAssetLocator.TryLocate() is null) return;
        var scan = EnbCrtFloatScan.Installed;
        byte[] text = "  -12.5e1 7\0"u8.ToArray();
        Assert.Equal(1, scan.ScanFloat(text, 0, out uint bits, out int end));
        Assert.Equal((-125f, 9), (BitConverter.UInt32BitsToSingle(bits), end));
        EnbNext.RetailRender.Tests.EnbAllocations.None(1000, () => scan.ScanFloat(text, 0, out bits, out end));
    }
}
