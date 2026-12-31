using System.Text;
using System.Text.RegularExpressions;
using EnbNext.Assets;

namespace EnbNext.RetailRender.Tests;

/// <summary>EnvironmentMapBuildReflectionTextures 0041390D over every sector environment the installed envmaps.ini names (each
/// BACK-&lt;id&gt; section and BACK-DEFAULT for any other id), in both LandFlag states, on a device whose texture formats are
/// the OpenGL adapter's (EnbOpenGlD3D8.CheckDeviceFormat: A8R8G8B8, X8R8G8B8, R5G6B5, X1R5G5B5, A1R5G5B5, A4R4G4B4, A8, L8,
/// A8L8 and DXT1..DXT5): every D3DX codec the surfaces reach is ported.</summary>
[Collection("RetailRenderStatics")]
public sealed unsafe class EnbEnvironmentMapInstalledTests
{
    private sealed class GlFormats : IEnbD3D8
    {
        public uint Release() => 0;
        private static readonly uint[] Supported =
        [
            0x15, 0x16, 0x17, 0x18, 0x19, 0x1A, 0x1C, 0x32, 0x33,
            0x31545844, 0x32545844, 0x33545844, 0x34545844, 0x35545844,
        ];
        public int GetAdapterIdentifier(uint adapter, uint flags, ref EnbD3DAdapterIdentifier identifier) => 0;
        public bool CheckDeviceFormat(uint adapter, uint deviceType, uint adapterFormat, uint usage, uint resourceType, uint checkFormat)
            => usage == 0 && Supported.Contains(checkFormat);
        public uint GetAdapterDisplayMode(uint adapter) => 0;
        public uint GetAdapterModeCount(uint adapter) => 0;
        public EnbD3DDisplayMode EnumAdapterModes(uint adapter, uint mode) => default;
        public bool CheckDepthStencilMatch(uint adapter, uint deviceType, uint adapterFormat, uint renderTargetFormat, uint depthStencilFormat) => false;
        public int GetDeviceCaps(uint adapter, uint deviceType, out EnbD3DCaps8 caps) { caps = default; return 0; }
        public int CreateDevice(uint adapter, uint deviceType, nint focusWindow, uint behaviorFlags, ref EnbDX8PresentParameters parameters, out IEnbDX8Device? device) { device = null; return unchecked((int)0x8876086A); }
    }

    private static (EnbDX8Wrapper Dx8, RecordingDX8Device Device) Wrapper()
    {
        var device = new RecordingDX8Device();
        var dx8 = new EnbDX8Wrapper(device) { BitDepth = 32, InGame = false, MissingTexture = new RecordingDX8Device.Texture(2, 2, 1, 21) };
        dx8.Caps = new EnbDX8Caps(new GlFormats(), new EnbDX8Wrapper(new RecordingDX8Device()), 0, default);
        dx8.Caps.DeviceCaps = dx8.Caps.DeviceCaps with { MaxTextureWidth = 2048, MaxTextureHeight = 2048, TextureCaps = 0x4000 };
        device.CapsSource = () => dx8.Caps.DeviceCaps;
        return (dx8, device);
    }

    private static string ReadAll(IEnbFileClass file)
    {
        file.Open(1);
        var bytes = new byte[file.Size()];
        int read = file.Read(bytes);
        file.Close();
        return Encoding.Latin1.GetString(bytes, 0, read);
    }

    [InstalledRetailFact]
    public void EverySectorEnvironmentBuildsItsReflectionTextures()
    {
        var paths = EnbInstalledAssetLocator.TryLocate()!;
        var catalog = EnbMixResourceCatalog.LoadRetailPackages(paths.MixFilesDirectory)!;
        var retail = new EnbRetailFileFactory(new EnbRetailFileResolver(Path.GetDirectoryName(paths.ClientExecutablePath)!, catalog));
        string ini = ReadAll(retail.GetFile("envmaps.ini")!);
        var ids = Regex.Matches(ini, @"(?im)^\s*\[BACK-(-?\d+)\]").Select(m => int.Parse(m.Groups[1].Value)).Distinct().ToList();
        // An id without its own section takes BACK-DEFAULT.
        int unlisted = -12345;
        while (ids.Contains(unlisted)) unlisted--;
        ids.Add(unlisted);
        Assert.True(ids.Count > 1);

        var failures = new List<string>();
        var saved = EnbW3DAssetManager.Instance;
        try
        {
            foreach (byte flag in new byte[] { 1, 0 })
                foreach (int id in ids)
                {
                    var (dx8, _) = Wrapper();
                    var assets = new EnbW3DAssetManager { Dx8 = dx8, FileFactory = retail };
                    EnbW3DAssetManager.Instance = assets;
                    var map = new EnbEnvironmentMap();
                    var fails = new List<(uint, int)>();
                    map.ReportFailIfTriggered = (t, l) => fails.Add((t, l));
                    try
                    {
                        map.LoadConfig(retail, dx8, "envmaps.ini");
                        map.BuildReflectionTextures(dx8, assets, id, flag);
                        if (fails.Count > 0) failures.Add($"BACK-{id} flag {flag}: reports {string.Join(", ", fails.Select(f => $"{f.Item1:X8}/0x{f.Item2:X}"))}");
                        if (map.Entries.Count == 0) failures.Add($"BACK-{id} flag {flag}: no grid entries");
                        foreach (var entry in map.Entries.AsSpan())
                        {
                            var grid = assets.GetTexture(entry.Name, 0, 0, false)!;
                            if (!grid.Byte0F) failures.Add($"BACK-{id} flag {flag}: {entry.Name} not rebuilt");
                            grid.ReleaseRef();
                        }
                    }
                    catch (Exception e) when (e is NotSupportedException or InvalidOperationException or NullReferenceException)
                    {
                        failures.Add($"BACK-{id} flag {flag}: {e.GetType().Name}: {e.Message}");
                    }
                    finally { map.Destroy(); }
                }
        }
        finally { EnbW3DAssetManager.Instance = saved; }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }

    private static EnbD3DXPixelBlock Block(byte[] bits, int width) => new()
    {
        Bits = bits,
        Format = 0x17,
        Pitch = width * 2,
        Right = width,
        Bottom = 1,
        Back = 1,
    };

    [Fact]
    public void TheR5G6B5CodecReadsAndWritesAsTheAsm()
    {
        // 0xF81F: r 31, g 0, b 31; 0x07E0: g 63; 0x0841: r 1, g 2, b 1.
        byte[] bits = [0x1F, 0xF8, 0xE0, 0x07, 0x41, 0x08];
        var codec = TestCodec.Make(Block(bits, 3))!;
        Assert.True(codec.Is(typeof(EnbD3DXR5G6B5Codec)));
        var row = new float[12];
        codec.ReadRow(0, 0, row, 0);
        float inv31 = BitConverter.Int32BitsToSingle(0x3D042108), inv63 = BitConverter.Int32BitsToSingle(0x3C820821);
        Assert.Equal([31f * inv31, 0f, 31f * inv31, 1f, 0f, 63f * inv63, 0f, 1f, 1f * inv31, 2f * inv63, 1f * inv31, 1f], row);

        // The writer: fistp(v * 31 + d) etc. under chop, the word ((r << 6 | g) << 5) | b.
        var outBits = new byte[6];
        var writer = TestCodec.Make(Block(outBits, 3))!;
        float* dither = stackalloc float[32];
        new Span<float>(dither, 32).Clear();
        dither[1] = 0.75f;
        writer.DitherTable = dither;
        float[] values = [1f, 0f, 1f, 1f, 0.5f, 0.5f, 0.5f, 1f, 0.03f, 0.04f, 0.05f, 1f];
        writer.WriteRow(0, 0, values, 0);
        // Pixel 0: d = 0: 31, 0, 31. Pixel 1: d = 0.75: chop(15.5 + 0.75) = 16, chop(31.5 + 0.75) = 32, 16.
        // Pixel 2: d = 0: chop(0.93) = 0, chop(2.52) = 2, chop(1.55) = 1.
        static ushort W(int r, int g, int b) => (ushort)((r << 6 | g) << 5 | b);
        Assert.Equal([W(31, 0, 31), W(16, 32, 16), W(0, 2, 1)],
            new[] { BitConverter.ToUInt16(outBits, 0), BitConverter.ToUInt16(outBits, 2), BitConverter.ToUInt16(outBits, 4) });
    }
}
