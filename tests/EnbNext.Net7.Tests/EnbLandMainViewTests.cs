using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>MainView's land: the creation 0046A3A0, the load 005137F0 (the land ini's sea fog / colour, the
/// land%04d.dcb decorations through 004795D0 and 0047A2F0 or 00479D00) and the release 00513FC0, over an installed
/// sector.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbLandMainViewTests
{
    private sealed class SClient(byte flag) : IEnbMainViewSClient
    {
        public EnbMainView? MainView1354 => null;
        public IEnbPresentedView? ActiveView1350 => null;
        public IEnbCockpitView? CockpitView135C => null;
        public IEnbMainViewBoundTarget? Target128C => null;
        public int DebugPage14EC => 0;
        public IEnbMainViewDebugOverlay DebugOverlay => EnbMainViewDebugOverlayUnwired.Instance;
        public uint Id112C => 0;
        public byte LandFlag => flag;
    }

    private sealed class Client(IEnbMainViewSClient? sclient) : IEnbMainViewClient
    {
        public int DefaultLandPoly => 0;
        public int DefaultLandDetail => 0;
        public int DefaultSpacePoly => 0;
        public int DefaultTextureReduction => 0;
        public int Calls;
        public IEnbMainViewSClient? GetSClient() { Calls++; return sclient; }
        public int Mode => 0;
        public void RebuildAvatarCache() { }
        public void FlushAudioCache() { }
        public void ReportAssertionFailure(uint message, uint file, int line) { }
    }

    // A .pld that is not there: its name points into a scratch folder, so the computed lightmap is saved there.
    private sealed class MissingFile(string path) : IEnbFileClass
    {
        public int Create() => 0;
        public int Delete() => 0;
        public void Error(int error, int canRetry, string? name) { }
        public bool SetDateTime(uint stamp) => false;
        public void Bias(int start, int length) { }
        public bool IsAvailable(int forced) => false;
        public bool IsOpen => false;
        public int Open(int mode) => 0;
        public int Read(Span<byte> buffer) => 0;
        public int Seek(int offset, int origin) => -1;
        public int Write(ReadOnlySpan<byte> buffer) => 0;
        public int Size() => 0;
        public int Tell() => 0;
        public void Close() { }
        public uint GetDateTime() => 0;
        public string FileName() => path;
    }

    // The installed files, with every .pld redirected (retail would fopen / write it beside the client).
    private sealed class Files(IEnbFileFactory retail, string scratch) : IEnbFileFactory
    {
        public readonly List<string> Asked = [];
        public IEnbFileClass? GetFile(string name)
        {
            Asked.Add(name);
            return name.EndsWith(".pld", StringComparison.OrdinalIgnoreCase)
                ? new MissingFile(Path.Combine(scratch, Path.GetFileName(name)))
                : retail.GetFile(name);
        }

        public void ReturnFile(IEnbFileClass file)
        {
            if (file is not MissingFile) retail.ReturnFile(file);
        }
    }

    private static unsafe (int Blocks, int Handles, uint Used) Held()
        => (EnbMaterialBlocks.LiveOfThread, EnbNext.RetailMath.EnbManagedHandles.Live, EnbNext.RetailMath.EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal);

    [Fact]
    public void TheNamesAreTheCrtFormatOfTheSector()
    {
        Assert.Equal("land1493.ini", EnbLandClass.FormatName(1493, ".ini"));
        Assert.Equal("land0007.dcb", EnbLandClass.FormatName(7, ".dcb"));
        Assert.Equal("land12345.ini", EnbLandClass.FormatName(12345, ".ini"));
        Assert.Equal("land-005.ini", EnbLandClass.FormatName(-5, ".ini"));
    }

    [Fact]
    public void WithoutAnSClientOrWithALandNothingIsLoaded()
    {
        var view = new EnbMainView { Client = new Client(null) };
        view.LoadLand(null!, null!, 1493, drawnByItsScene: true);
        Assert.Null(view.Land);
        var land = new EnbLandClass();
        var client = new Client(new SClient(1));
        view.Client = client;
        view.Land = land;
        view.LoadLand(null!, null!, 1493, drawnByItsScene: true);
        Assert.Same(land, view.Land);
        Assert.Equal(0, client.Calls);
        view.Client = new object();
        view.Land = null;
        Assert.Throws<NullReferenceException>(() => view.LoadLand(null!, null!, 1493, drawnByItsScene: true));
    }

    [Fact]
    [Xunit.Trait("Category", "Heavy")]
    public void AnInstalledSectorsLandLoadsThroughMainViewAndIsReleased()
    {
        // A client that has ended while it looked for its server lets go of its line, which lies on the same heap, up to five seconds later.
        Assert.True(SpinWait.SpinUntil(static () => EnbNext.Net7.Retail.EnbGlobalServerLink.LiveRooms == 0, 30000), "a line to a global server is still there");
        var paths = EnbInstalledAssetLocator.TryLocate()!;
        var catalog = EnbMixResourceCatalog.LoadRetailPackages(paths.MixFilesDirectory)!;
        var retail = new EnbRetailFileFactory(new EnbRetailFileResolver(Path.GetDirectoryName(paths.ClientExecutablePath)!, catalog));
        string scratch = Path.Combine(Path.GetTempPath(), "enb-land-mv-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(scratch);
        var files = new Files(retail, scratch);
        var device = new RecordingDX8Device();
        var dx8 = new EnbDX8Wrapper(device) { Caps = TestCaps.Make(maxWidth: 2048, maxHeight: 2048), BitDepth = 32, InGame = false };
        dx8.Caps!.TextureFormats[2] = true;
        dx8.Caps.DeviceCaps = dx8.Caps.DeviceCaps with { TextureCaps = 0x4000 };
        device.CapsSource = () => dx8.Caps.DeviceCaps;
        var saved = EnbW3DAssetManager.Instance;
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { FileFactory = files, AutoLoad = true, Dx8 = dx8 };
        var view = new EnbMainView { Client = new Client(new SClient(1)) };
        view.InitializeRenderResources(dx8, false, 0, new EnbTestMainViewOptions());
        try
        {
            view.LoadLand(dx8, files, 1493, drawnByItsScene: true);
            var land = Assert.IsType<EnbLandClass>(view.Land);
            Assert.Same(land, view.GameScene!.Land);
            Assert.True(land.Field135);
            Assert.NotNull(land.HeightField);
            Assert.Contains("land1493.ini", files.Asked);
            Assert.Contains("land1493.dcb", files.Asked);
            // The computed lightmap went to the redirected .pld.
            Assert.NotEmpty(Directory.GetFiles(scratch, "*.pld"));

            var ini = EnbRenderStateListStore.ReadIni(retail, "land1493.ini")!;
            Assert.Equal(EnbRetailIni.GetFloat(ini, "GENERAL", "SEAFOGNEAR", 100f), view.SeaFogNear);
            Assert.Equal(EnbRetailIni.GetFloat(ini, "GENERAL", "SEAFOGFAR", 3000f), view.SeaFogFar);
            Assert.Equal(EnbRetailIni.GetFloat(ini, "GENERAL", "SEACOLORR", 1f), view.SeaColorR);
            Assert.Equal(EnbRetailIni.GetFloat(ini, "GENERAL", "SEACOLORG", 1f), view.SeaColorG);
            Assert.Equal(EnbRetailIni.GetFloat(ini, "GENERAL", "SEACOLORB", 1f), view.SeaColorB);

            // The decoration file decides the path: its names and placements go through 0047A2F0, which fills the
            // patch slots' ".d" / ".s" buffers; the land's own +0x190 / +0x191 marks say which ran.
            var names = new EnbStdVector<string>();
            var placements = new EnbNext.RetailMath.EnbHeapVector<EnbLandDecorationPlacement>();
            EnbLandDecorationFile.Load(land.HeightField, retail, "land1493.dcb", names, ref placements);
            Assert.NotEmpty(names.AsSpan().ToArray());
            Assert.NotEqual(0, placements.Count);
            placements.Destruct();
            Assert.True(land.Field190 || land.Field191);
            Assert.Contains(land.PatchSlots!, slot => slot.Field10[0] != 0 || slot.Field10[2] != 0);

            // A second load with the land in place changes nothing.
            view.LoadLand(dx8, files, 1493, drawnByItsScene: true);
            Assert.Same(land, view.Land);

            int refs = land.RefCount;
            view.ReleaseLand();
            Assert.Null(view.Land);
            Assert.Null(view.GameScene!.Land);
            Assert.True(land.RefCount < refs);
            view.ReleaseLand();

            // Loaded and left again it leaves nothing: blocks, handles and bytes are what they were after the first time, which loaded the
            // textures and the models of the decorations.
            var held = Held();
            for (int i = 0; i < 3; i++)
            {
                view.LoadLand(dx8, files, 1493, drawnByItsScene: true);
                Assert.True(Assert.IsType<EnbLandClass>(view.Land).Field190 || view.Land!.Field191);
                view.ReleaseLand();
                Assert.Equal(held, Held());
            }
        }
        finally
        {
            view.ReleaseRenderResources();
            EnbW3DAssetManager.Instance = saved;
            Directory.Delete(scratch, true);
        }
    }
}
