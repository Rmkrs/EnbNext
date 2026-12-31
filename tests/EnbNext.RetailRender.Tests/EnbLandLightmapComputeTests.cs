using System.Text.RegularExpressions;
using EnbNext.Assets;

namespace EnbNext.RetailRender.Tests;

// The lightmap compute after 0046EF60: 0046F120 (normal indices), 00473290 (horizons) and 00470F80 / 00472F80 (shades).
[Collection("RetailRenderStatics")]
public sealed class EnbLandLightmapComputeTests
{
    private static EnbLandClass Flat(uint size, ushort height)
    {
        int count = (int)(size * size);
        var field = new EnbLandHeightField
        {
            Size = size, Count = count, Mask = size - 1, LastIndex = count - 1, Shift = EnbLandHeightField.Log2(size),
            Heights = Enumerable.Repeat(height, count).ToArray(), MaxHeight = height, ScaleX = 10f, ScaleY = 10f, ScaleZ = 0.5f,
        };
        var land = new EnbLandClass
        {
            HeightField = field, FieldE4 = new float[size * 2 - 1],
            Field1E4 = new byte[count], Field1E8 = new byte[count * 2], Field1EC = new byte[count * 2],
            Field1F0 = new byte[count], Field1F4 = new byte[count], Field1F8 = new byte[count], ColorMapRgb = new byte[count * 3],
        };
        land.BuildShadeTables();
        return land;
    }

    [InstalledRetailFact]
    public void AFlatFieldTakesTheUpNormalAndTheStartingHorizons()
    {
        var land = Flat(16, 100);
        land.ComputeNormalIndices();
        // The table's entry 0 is (0, 0, 0.998): the nearest to straight up.
        Assert.All(land.Field1E4!, b => Assert.Equal(0, b));
        land.ComputeHorizons(out var up, out var down, out var sides);
        // Flat at +0x08: the limit is 0, so 004733C0 stops at once with 0.05; 00473780 / 00473BC0 never beat 0.05.
        ushort word = unchecked((ushort)((0x3D4CCCCDu >> 11) - 0x7000));
        byte b05 = unchecked((byte)((0x3D4CCCCDu >> 19) - 0x70));
        Assert.All(sides, w => Assert.Equal(word, w));
        Assert.All(up, b => Assert.Equal(b05, b));
        Assert.All(down, b => Assert.Equal(b05, b));
        land.ShadeVertices(up, down, sides);
        Assert.Equal(land.Field1E8![0..2], land.Field1E8[30..32]);
        Assert.Single(land.Field1F0!.Distinct());
    }

    [Fact]
    public void AHillRaisesTheHorizonsOfItsNeighbours()
    {
        var land = Flat(16, 0);
        var f = land.HeightField!;
        f.Heights[8 * 16 + 8] = 1000;
        f.MaxHeight = 1000;
        land.ComputeHorizons(out var up, out var down, out var sides);
        byte b05 = unchecked((byte)((0x3D4CCCCDu >> 19) - 0x70));
        // The cell row above the hill (row 6 to 7) sees it downwards; far rows keep the start value.
        Assert.True(down[(6 * 16 + 7) * 3 + 1] > b05 || down[(6 * 16 + 8) * 3 + 0] > b05 || down[(6 * 16 + 7) * 3 + 2] > b05);
        Assert.Equal(b05, down[(12 * 16 + 2) * 3 + 1]);
        // Left of the hill on its row pair (7..8) the rightwards word rises.
        ushort start = unchecked((ushort)((0x3D4CCCCDu >> 11) - 0x7000));
        Assert.NotEqual(start, sides[(7 * 16 + 5) * 2 + 1]);
    }

    private static byte[] ReadAll(IEnbFileClass file)
    {
        file.Open(1);
        var bytes = new byte[file.Size()];
        int read = file.Read(bytes);
        file.Close();
        return bytes[..read];
    }

    [InstalledRetailFact]
    public void AnInstalledSectorWithoutShadowCastersComputesItsLightmapThroughSetup()
        => EnbTextureLoadTests.WithFiles((dx8, device, factory) =>
        {
            var paths = EnbInstalledAssetLocator.TryLocate()!;
            var catalog = EnbMixResourceCatalog.LoadRetailPackages(paths.MixFilesDirectory)!;
            var retail = new EnbRetailFileFactory(new EnbRetailFileResolver(Path.GetDirectoryName(paths.ClientExecutablePath)!, catalog));
            var iniFile = retail.GetFile("LAND1309.INI")!;
            var ini = ReadAll(iniFile);
            string text = System.Text.Encoding.Latin1.GetString(ini);
            Assert.DoesNotContain("[SHADOW", text, StringComparison.OrdinalIgnoreCase);
            factory.Files["land.ini"] = new ByteFile(ini);
            dx8.MissingTexture = new RecordingDX8Device.Texture(); // the detail map lies in the packages as a DDS, which is no TGA
            foreach (Match m in Regex.Matches(text, @"=\s*([^\r\n=]+\.(?:pgm|tga|dds))", RegexOptions.IgnoreCase))
            {
                string name = m.Groups[1].Value.Trim();
                var file = retail.GetFile(name);
                if (file is not null && file.IsAvailable(0)) factory.Files[name] = new ByteFile(ReadAll(file));
            }
            string heightMap = Regex.Match(text, @"HEIGHT_MAP\s*=\s*([^\r\n]+)", RegexOptions.IgnoreCase).Groups[1].Value.Trim();
            string dir = Path.Combine(Path.GetTempPath(), "enb-pld-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string pldKey = heightMap.ToLowerInvariant()[..^3] + "pld";
                string pld = Path.Combine(dir, "sector.pld");
                factory.Files[pldKey] = new ByteFile([]) { Available = false, Name = pld };
                var land = new EnbLandClass();
                Assert.True(land.Setup(dx8, factory, "land.ini", false));
                int count = land.HeightField!.Count;
                Assert.Equal(4 + count * 8 + 0xC00, new FileInfo(pld).Length);
                Assert.True(land.Field1E4!.Distinct().Count() > 4);
                Assert.True(land.Field1F0!.Distinct().Count() > 4);
                Assert.True(land.Field1E8!.Distinct().Count() > 4);
                // The compute is deterministic: the same sector again writes the same bytes.
                var first = File.ReadAllBytes(pld);
                var again = new EnbLandClass();
                Assert.True(again.Setup(dx8, factory, "land.ini", false));
                Assert.Equal(first, File.ReadAllBytes(pld));
            }
            finally { Directory.Delete(dir, true); }
            return 0;
        });
}
