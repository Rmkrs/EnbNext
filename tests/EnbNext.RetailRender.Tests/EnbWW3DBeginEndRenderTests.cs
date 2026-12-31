using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>Run with no other collection in parallel: the WW3D globals are shared with the scene-render tests.</summary>
[CollectionDefinition("EnbWW3DBeginEndRender", DisableParallelization = true)]
public sealed class EnbWW3DBeginEndRenderCollection;

/// <summary>WW3DBeginRender 00917AC0 / WW3DEndRender 00918120 and the wrapper's 00924870 / 00924890.</summary>
[Collection("EnbWW3DBeginEndRender")]
public sealed class EnbWW3DBeginEndRenderTests : IDisposable
{
    private readonly RecordingDX8Device _device = new();
    private readonly EnbDX8Wrapper _dx8;

    public EnbWW3DBeginEndRenderTests()
    {
        _dx8 = new EnbDX8Wrapper(_device) { Caps = TestCaps.Make() };
        EnbWW3D.Initialized = true;
        EnbWW3D.MeshRenderer = new EnbMeshRenderer(_dx8);
        EnbWW3D.SortingRenderer = new EnbSortingRenderer();
        _dx8.ResolutionWidth = 640;
        _dx8.ResolutionHeight = 480;
        EnbWW3D.FrameCount = 0;
    }

    public void Dispose()
    {
        EnbWW3D.Initialized = false;
        EnbWW3D.MeshRenderer = null;
        EnbWW3D.SortingRenderer = null;
        EnbWW3D.InRender = false;
        EnbWW3D.FrameCount = 0;
    }

    private sealed class Host(List<string> log, int begin = 0) : IEnbDX8BrowserHost
    {
        public int BeginScene() { log.Add("host begin"); return begin; }
        public int EndScene(int flag) { log.Add($"host end {flag}"); return 0; }
    }

    [Fact]
    public void BeginWithAClearSetsTheWholeTargetViewportThenBeginsTheScene()
    {
        Assert.Equal(0, EnbWW3D.BeginRender(true, true, new Vector3(0.5f, 0f, 0f), null));
        Assert.True(EnbWW3D.InRender);
        var viewport = Assert.Single(_device.Viewports);
        Assert.Equal((0u, 0u, 640u, 480u, 0f, 1f), (viewport.X, viewport.Y, viewport.Width, viewport.Height, viewport.MinZ, viewport.MaxZ));
        int clear = _device.Calls.FindIndex(c => c.StartsWith("Clear", StringComparison.Ordinal));
        int begin = _device.Calls.IndexOf("BeginScene");
        Assert.True(clear >= 0 && begin > clear);
    }

    [Fact]
    public void BeginTakesTheMemoryCountersAndResetsThem()
    {
        (EnbMemoryStatistics.AllocationCount, EnbMemoryStatistics.FreeCount) = (12, 5);
        EnbWW3D.Initialized = false;
        EnbWW3D.BeginRender(false, false, Vector3.Zero, null);
        Assert.Equal((12u, 5u), (EnbMemoryStatistics.GetAllocationCount(), EnbMemoryStatistics.GetFreeCount()));
        EnbWW3D.Initialized = true;
        EnbWW3D.BeginRender(false, false, Vector3.Zero, null);
        Assert.Equal((12u, 5u), (EnbWW3D.LastFrameAllocations, EnbWW3D.LastFrameFrees));
        Assert.Equal((0u, 0u), (EnbMemoryStatistics.AllocationCount, EnbMemoryStatistics.FreeCount));
        EnbWW3D.BeginRender(false, false, Vector3.Zero, null);
        Assert.Equal((0u, 0u), (EnbWW3D.LastFrameAllocations, EnbWW3D.LastFrameFrees));
    }

    [Fact]
    public void BeginWithoutAClearSetsNoViewport()
    {
        EnbWW3D.BeginRender(false, false, Vector3.Zero, null);
        Assert.Empty(_device.Viewports);
        Assert.DoesNotContain(_device.Calls, c => c.StartsWith("Clear", StringComparison.Ordinal));
        Assert.Contains("BeginScene", _device.Calls);
    }

    [Fact]
    public void NothingBeforeInit()
    {
        EnbWW3D.Initialized = false;
        Assert.Equal(0, EnbWW3D.BeginRender(true, true, Vector3.Zero, null));
        Assert.Equal(0, EnbWW3D.EndRender(true));
        Assert.Empty(_device.Calls);
        Assert.Equal(0, EnbWW3D.FrameCount);
    }

    [Fact]
    public void TheBrowserHostBracketsTheDeviceScene()
    {
        var log = new List<string>();
        _dx8.BrowserHost = new Host(log);
        EnbWW3D.BeginRender(false, false, Vector3.Zero, null);
        EnbWW3D.EndRender(true);
        Assert.Equal(["host begin", "host end 0"], log);
        _dx8.BrowserHost = new Host(log, unchecked((int)0x8876086C));
        // 00920560: 00A401FE _com_issue_errorex, retail's own throw.
        Assert.Equal(unchecked((int)0x8876086C), Assert.Throws<System.Runtime.InteropServices.COMException>(() => _dx8.BeginScene()).HResult);
    }

    [Fact]
    public void EndPresentsCountsTheFrameAndDropsTheBindings()
    {
        var material = new EnbVertexMaterialClass();
        material.AddRef();
        _dx8.CachedMaterial = material;
        _dx8.Dirty = 0;
        _dx8.ValidateBeforeDraw = true;
        EnbWW3D.BeginRender(false, false, Vector3.Zero, null);
        EnbWW3D.EndRender(true);
        Assert.False(EnbWW3D.InRender);
        Assert.Equal(1, EnbWW3D.FrameCount);
        Assert.Equal(1, _dx8.PresentedFrames);
        Assert.False(_dx8.DeviceLost);
        Assert.False(_dx8.ValidateBeforeDraw);
        int end = _device.Calls.IndexOf("EndScene");
        Assert.True(end >= 0 && _device.Calls.IndexOf("Present") > end);
        Assert.Null(_dx8.CachedMaterial);
        Assert.Equal(1, material.RefCount);
        Assert.True((_dx8.Dirty & EnbDX8DirtyMask.Material) != 0);
    }

    [Fact]
    public void EndWithoutPresentDoesNotPresent()
    {
        EnbWW3D.EndRender(false);
        Assert.Contains("EndScene", _device.Calls);
        Assert.DoesNotContain("Present", _device.Calls);
        Assert.Equal(0, _dx8.PresentedFrames);
    }
}
