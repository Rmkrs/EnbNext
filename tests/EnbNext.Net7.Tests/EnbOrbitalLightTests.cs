using EnbNext.Assets;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

public sealed class EnbOrbitalLightTests
{
    private sealed class Client : IEnbOrbitalClient
    {
        public bool FindColour(string name, ref EnbSplineCurve? red, ref EnbSplineCurve? green, ref EnbSplineCurve? blue) => false;
        public EnbRenderStateListStore? Definitions => null;
        public bool OverbrightOnCreate => false;
    }

    private sealed class View(int sector) : IEnbOrbitalViewInterface
    {
        public IEnbSceneClass? GetScene() => null;
        public int GetSectorNumber() => sector;
    }

    private static EnbOrbitalManager Manager(int sector) => new(new Client(), new View(sector), EnbRetailIniDocument.Parse(""));

    [Fact]
    public void LightSectorFallsBackToTheGivenDocumentOrFails()
    {
        var manager = Manager(12);
        string folder = Path.Combine(Path.GetTempPath(), "enb-light-" + Guid.NewGuid().ToString("N"));
        var none = new EnbRawFileFactory(folder);
        Assert.False(manager.LoadLightSector(none, null));
        Assert.Equal(0.5f, manager.Picker[0]);
        var fallback = EnbRetailIniDocument.Parse("[LIGHTS]\nKEYR=0.25\nKEYZ=-1\nAMBIENTI=2\n[PICKER]\nPAZ=0.75\n");
        Assert.True(manager.LoadLightSector(none, fallback));
        Assert.Equal(0.25f, manager.GetLightColor(0)[0]);
        Assert.Equal(-1f, manager.GetLightDirection(0)[2]);
        Assert.Equal(2f, manager.GetLightColor(4)[3]);
        Assert.Equal(0.5f, manager.GetPicker(4)[0]);
        Assert.Equal(0.75f, manager.GetPicker(4)[2]);
        Assert.Equal(0f, manager.GetPicker(0)[2]);

        // Its own file goes before the other.
        Directory.CreateDirectory(folder);
        try
        {
            File.WriteAllText(Path.Combine(folder, "light_sector0012.ini"), "[LIGHTS]\nKEYR=0.5\n");
            Assert.True(manager.LoadLightSector(none, fallback));
            Assert.Equal((0.5f, 0f), (manager.GetLightColor(0)[0], manager.GetLightColor(4)[3]));
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact]
    public void AccessorsAddressTheGroupsAndSaveWritesEveryKey()
    {
        var manager = Manager(7);
        manager.SetLightColor(2, [1f, 2f, 3f, 4f]);
        manager.SetLightDirection(3, [5f, 6f, 7f]);
        manager.SetPicker(1, [8f, 9f, 10f]);
        Assert.Equal([1f, 2f, 3f, 4f], manager.LightColors[8..12]);
        Assert.Equal([5f, 6f, 7f], manager.LightDirections[9..12]);
        Assert.Equal([8f, 9f, 10f], manager.Picker[3..6]);
        string? file = null;
        IReadOnlyList<(string Section, string Key, string Value)>? saved = null;
        manager.SaveLights((name, entries) => { file = name; saved = entries; });
        Assert.Equal("light_sector0007.ini", file);
        Assert.Equal(47, saved!.Count);
        Assert.Equal(("LIGHTS", "KEYR", "0.000000"), saved[0]);
        Assert.Equal(("LIGHTS", "KEYX", "0.000000"), saved[4]);
        Assert.Contains(("LIGHTS", "CAMERAR", "1.000000"), saved);
        Assert.Contains(("LIGHTS", "RCAMERAZ", "7.000000"), saved);
        Assert.Equal(("PICKER", "PKX", "0.500000"), saved[32]);
        Assert.Contains(("PICKER", "PRKZ", "10.000000"), saved);
        var reread = Manager(7);
        reread.ReadLights(EnbRetailIniDocument.Parse(string.Concat(saved.GroupBy(e => e.Section)
            .Select(g => $"[{g.Key}]\n" + string.Concat(g.Select(e => $"{e.Key}={e.Value}\n"))))));
        Assert.Equal(manager.LightColors, reread.LightColors);
        Assert.Equal(manager.LightDirections, reread.LightDirections);
        Assert.Equal(manager.Picker, reread.Picker);
    }

    [Fact]
    [Xunit.Trait("Category", "Heavy")]
    public void InstalledLightSectorIsRead()
    {
        var paths = EnbInstalledAssetLocator.TryLocate()!;
        Assert.True(paths.TryResolveRetailLooseResource("light_sector0973.ini", out string path));
        var doc = EnbRetailIniDocument.Load(path);
        var manager = Manager(973);
        Assert.True(manager.LoadLightSector(new EnbRawFileFactory(Path.GetDirectoryName(path)!), null));
        string[] colors = ["KEY", "RKEY", "CAMERA", "RCAMERA", "AMBIENT"];
        for (int g = 0; g < 5; g++)
        {
            Assert.Equal(EnbRetailIni.GetFloat(doc, "LIGHTS", colors[g] + "I", 0f), manager.GetLightColor(g)[3]);
            if (g < 4) Assert.Equal(EnbRetailIni.GetFloat(doc, "LIGHTS", colors[g] + "X", 0f), manager.GetLightDirection(g)[0]);
        }
        Assert.Equal(EnbRetailIni.GetFloat(doc, "PICKER", "PCY", 0.5f), manager.GetPicker(2)[1]);
    }
}
