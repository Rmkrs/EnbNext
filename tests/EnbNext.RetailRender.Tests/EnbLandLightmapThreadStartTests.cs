namespace EnbNext.RetailRender.Tests;

/// <summary>The per-frame relight 0046DDD0 with its lightmap thread (CreateThread on 0046D880, stored at +0x194).</summary>
public sealed class EnbLandLightmapThreadStartTests
{
    private static EnbLandClass Land(RecordingDX8Device device, uint size, int chunk)
    {
        var dx8 = new EnbDX8Wrapper(device) { Caps = TestCaps.Make() };
        dx8.Caps!.DeviceCaps = dx8.Caps.DeviceCaps with { MaxTextureWidth = 256, MaxTextureHeight = 256, TextureCaps = 0x4000 };
        device.CapsSource = () => dx8.Caps.DeviceCaps;
        int n = (int)(size * size);
        var land = new EnbLandClass
        {
            HeightField = new EnbLandHeightField { Size = size, Count = n },
            LightmapChunk = chunk,
            Field120C = new byte[n * 4],
            Field1E4 = new byte[n], Field1E8 = new byte[n * 2], Field1EC = new byte[n * 2],
            Field1F0 = new byte[n], Field1F4 = new byte[n], Field1F8 = new byte[n],
            ColorMapRgb = new byte[n * 3],
        };
        for (int i = 0; i < n; i++)
        {
            land.Field1E4[i] = (byte)(i * 37);
            land.Field1F0[i] = (byte)(i * 11 + 5);
            land.Field1F4[i] = (byte)(i * 13 + 7);
            land.Field1F8[i] = (byte)(i * 17 + 9);
            land.ColorMapRgb[i * 3] = (byte)(200 - i);
            land.ColorMapRgb[i * 3 + 1] = (byte)(100 + i);
            land.ColorMapRgb[i * 3 + 2] = (byte)(50 + 3 * i);
        }
        land.Textures118[0] = EnbTextureClass.CreateBlank(dx8, (int)size, (int)size, 2, 1, 0, false);
        land.Textures118[1] = EnbTextureClass.CreateBlank(dx8, (int)size, (int)size, 2, 1, 0, false);
        land.Texture120 = EnbTextureClass.CreateBlank(dx8, (int)size, (int)size, 2, 1, 2, false);
        return land;
    }

    private static int Uploads(RecordingDX8Device device) => device.Calls.Count(c => c == "UpdateTexture");

    private static readonly EnbLandLightBlock Block = new()
    {
        Color0 = 0.75f, Color1 = 0.5f, Color2 = 0.25f, Direction0 = 0.6f, Direction1 = 0f, Direction2 = -0.8f,
        Angle = 0.5f, Spread = 0.25f, Ambient0 = 0.2f, Ambient1 = 0.3f, Ambient2 = 0.4f, Lit = true,
    };

    // Drives the compute phase until the thread has been joined (WaitForSingleObject(+0x194, 0) == 0).
    private static int RunComputePhase(EnbLandClass land)
    {
        int calls = 0;
        while (!land.Field1E0)
        {
            land.UpdateLightmap(Block);
            calls++;
            if (land.LightmapThread is { } t)
                t.Join();
        }
        return calls;
    }

    [Fact]
    public void ABusyTextureRelightsTheWholeFieldWithoutAThread()
    {
        var device = new RecordingDX8Device();
        var land = Land(device, 4, 2);
        Assert.True(land.Textures118[0]!.RecoveryRegistered);
        land.UpdateLightmap(Block);
        Assert.Null(land.LightmapThread);
        Assert.False(land.Field1E0);
        Assert.Equal(new uint[] { 0, 0, 4, 4 }, land.Field1C8[..4]);
        Assert.Equal(1u, land.Field8C);
        Assert.Equal(1, Uploads(device));
        Assert.False(land.Field138);
        Assert.True(land.Field137);
    }

    [Fact]
    public void TheComputePhaseStartsTheThreadAndJoinsIt()
    {
        var device = new RecordingDX8Device();
        var land = Land(device, 4, 2);
        land.Textures118[0]!.RecoveryRegistered = false;
        land.UpdateLightmap(Block);
        // CreateThread's handle in +0x194, the block and rect taken before the thread starts.
        Assert.Equal(0.2f, land.Field1B8);
        Assert.Equal(new uint[] { 0, 0, 4, 4 }, land.Field1C8[..4]);
        land.LightmapThread?.Join();
        RunComputePhase(land);
        Assert.Null(land.LightmapThread);
        Assert.True(land.Field1E0);
        Assert.Equal(0, Uploads(device));
        Assert.Equal(0u, land.Field8C);
    }

    /// <summary>A fault on the thread is told once, uploads nothing and shows no other texture; the land is not lit again with the same
    /// light, and with another one the thread is started again.</summary>
    [Fact]
    public void AFaultOnTheThreadLeavesTheLandAsItIs()
    {
        var device = new RecordingDX8Device();
        var land = Land(device, 4, 2);
        land.Textures118[0]!.RecoveryRegistered = false;
        var good = land.Field1F0;
        var told = new List<string>();
        var saved = EnbNext.Assets.EnbThreadFaults.Report;
        try
        {
            EnbNext.Assets.EnbThreadFaults.Report = (what, fault) => told.Add($"{what}: {fault.GetType().Name}");
            land.Field1F0 = null;
            land.UpdateLightmap(Block);
            land.LightmapThread?.Join();
            land.UpdateLightmap(Block);
            for (int i = 0; i < 4; i++)
            {
                land.UpdateLightmap(Block);
                Assert.Null(land.LightmapThread);
            }
            var other = Block with { Angle = 0.6f };
            land.UpdateLightmap(other);
            land.LightmapThread?.Join();
            land.UpdateLightmap(other);
            Assert.Null(land.LightmapThread);
            Assert.Equal(["the light of a planet's land: NullReferenceException"], told);
            Assert.Equal((false, 0u, 0, false, true), (land.Field1E0, land.Field8C, Uploads(device), land.Field137, land.Field138));
            land.Field1F0 = good;
            land.UpdateLightmap(other);
            Assert.Null(land.LightmapThread);
            RunComputePhase(land); // the first light again: another than the one that failed last
            Assert.True(land.Field1E0);
            Assert.Single(told);
        }
        finally { EnbNext.Assets.EnbThreadFaults.Report = saved; }
    }

    [Fact]
    public void TheUploadPhaseStepsByTheChunkThenClosesThePass()
    {
        var device = new RecordingDX8Device();
        var land = Land(device, 4, 2);
        land.Textures118[0]!.RecoveryRegistered = false;
        RunComputePhase(land);
        var rows = new List<uint[]>();
        for (int i = 0; i < 4; i++)
        {
            land.UpdateLightmap(Block);
            rows.Add(land.Field1C8[4..6]);
        }
        Assert.Equal([[2, 0], [0, 2], [2, 2], [0, 4]], rows);
        Assert.Equal(4, Uploads(device));
        // The compute rect is not touched by the upload phase.
        Assert.Equal(new uint[] { 0, 0, 4, 4 }, land.Field1C8[..4]);
        Assert.Equal(0u, land.Field8C);
        land.UpdateLightmap(Block);
        Assert.Equal(4, Uploads(device));
        Assert.Equal(1u, land.Field8C);
        Assert.False(land.Field1E0);
        Assert.Equal(new uint[] { 0, 0 }, land.Field1C8[4..6]);
        Assert.False(land.Field138);
        Assert.True(land.Field137);
    }

    [Fact]
    public void TheThreadComputesWhatTheManualPathComputes()
    {
        var threadDevice = new RecordingDX8Device();
        var threaded = Land(threadDevice, 4, 2);
        threaded.Textures118[0]!.RecoveryRegistered = false;
        RunComputePhase(threaded);

        var manualDevice = new RecordingDX8Device();
        var manual = Land(manualDevice, 4, 2);
        manual.Relight(Block);

        Assert.Equal(manual.Field120C, threaded.Field120C);
        Assert.Equal(manual.Field1E8, threaded.Field1E8);
        Assert.Equal(manual.Field1EC, threaded.Field1EC);
        Assert.Equal(manual.ColorMapRgb, threaded.ColorMapRgb);
    }

    [Fact]
    public void TheThreadProcedureShadesAndModulatesTheRect()
    {
        var device = new RecordingDX8Device();
        var a = Land(device, 2, 2);
        var b = Land(device, 2, 2);
        a.CopyLightBlock(Block); a.BuildSunColours();
        b.CopyLightBlock(Block); b.BuildSunColours();
        a.Field1C8[2] = a.Field1C8[3] = 2;
        b.Field1C8[2] = b.Field1C8[3] = 2;
        EnbLandClass.LightmapThreadProc(a);
        b.ShadeRect();
        b.ModulateColorMap();
        Assert.Equal(b.Field120C, a.Field120C);
        Assert.Equal(b.Field1E8, a.Field1E8);
        Assert.Equal(b.Field1EC, a.Field1EC);
    }
}
