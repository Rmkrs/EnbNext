using System.Buffers.Binary;
using EnbNext.Assets;
using Xunit.Abstractions;

namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbInstalledW3dLoadTests(ITestOutputHelper output)
{
    /// <summary>Every installed .w3d goes through Load_3D_Assets (0091D220 / 0091D270) with AutoLoad on and loads whole:
    /// no exception from the routing, the animation manager or the loaders deeper in.</summary>
    [InstalledRetailFact]
    public void EveryInstalledW3dLoadsThroughTheRouting()
    {
        var paths = EnbInstalledAssetLocator.TryLocate()!;
        var catalog = EnbMixResourceCatalog.LoadRetailPackages(paths.MixFilesDirectory)!;
        var resolver = new EnbRetailFileResolver(Path.GetDirectoryName(paths.ClientExecutablePath)!, catalog);
        var saved = EnbW3DAssetManager.Instance;
        var assets = new EnbW3DAssetManager
        {
            FileFactory = new EnbRetailFileFactory(resolver),
            AutoLoad = true,
            Dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() },
        };
        EnbW3DAssetManager.Instance = assets;
        try
        {
            uint[] kinds = [0x100, 0x200, 0x280, 0x2C0];
            var having = new int[kinds.Length];
            var loaded = new int[kinds.Length];
            var routing = new List<string>();
            var deeper = new SortedDictionary<string, int>(StringComparer.Ordinal);
            int files = 0;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var location in catalog.AllResources)
            {
                if (!location.Name.EndsWith(".w3d", StringComparison.OrdinalIgnoreCase) || !seen.Add(location.Name)) continue;
                if (!catalog.TryReadResource(location, out byte[] bytes)) continue;
                files++;
                var has = new bool[kinds.Length];
                for (int o = 0; o + 8 <= bytes.Length;)
                {
                    uint type = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(o));
                    uint size = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(o + 4)) & 0x7FFFFFFF;
                    int k = Array.IndexOf(kinds, type);
                    if (k >= 0) has[k] = true;
                    if (size > bytes.Length - o - 8) break;
                    o += 8 + (int)size;
                }
                bool ok = true;
                try { assets.Load3DAssets(location.Name); }
                catch (Exception ex)
                {
                    ok = false;
                    if (ex.Message.Contains("0091D270", StringComparison.Ordinal) || ex.Message.Contains("00964930", StringComparison.Ordinal))
                        routing.Add(location.Name + ": " + ex.Message);
                    string key = ex.GetType().Name + ": " + ex.Message.Split('"')[0];
                    deeper[key] = deeper.GetValueOrDefault(key) + 1;
                }
                for (int k = 0; k < kinds.Length; k++)
                {
                    if (!has[k]) continue;
                    having[k]++;
                    if (ok) loaded[k]++;
                }
            }
            output.WriteLine("files " + files);
            for (int k = 0; k < kinds.Length; k++) output.WriteLine($"0x{kinds[k]:X}: {loaded[k]} of {having[k]} load");
            foreach (var (message, count) in deeper) output.WriteLine(count + " x " + message);
            Assert.True(routing.Count == 0 && deeper.Count == 0, string.Join("\n", routing.Concat(deeper.Select(d => d.Value + " x " + d.Key))));
            for (int k = 0; k < kinds.Length; k++) Assert.Equal(having[k], loaded[k]);
        }
        finally { EnbW3DAssetManager.Instance = saved; }
    }
}
