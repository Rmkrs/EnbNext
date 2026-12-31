using System.Text;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The writer of the Lego definitions' cbasset.ini (DAT_00BE7D44) 00729BF0 and its teardown 00729D60, from
/// SClientAcquireSharedResources 00740F60 / SClientReleaseSharedResources 00741B70.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbLegoDefinitionIniTests : IDisposable
{
    private readonly EnbReadFiles _read = new();

    public void Dispose() => _read.Dispose();

    private sealed class IniFiles(params (string Name, string Text)[] files) : IEnbFileFactory
    {
        public int Gets;
        public IEnbFileClass? GetFile(string name)
        {
            Gets++;
            foreach (var (file, text) in files)
                if (string.Equals(file, name, StringComparison.OrdinalIgnoreCase))
                    return new EnbRetailStaticMeshesTests.Files(name, Encoding.Latin1.GetBytes(text.Replace("\n", "\r\n"))).GetFile(name);
            return null;
        }
        public void ReturnFile(IEnbFileClass file) { }
    }

    private const string Cbasset = "[BASE-7]\nRadius=4.0\nRadiusAdjust=0.5\n[BASE-7/Mount00]\nBoneName=gun\nBoneIndex=3\n";

    private static void Reset()
    {
        EnbSClientSharedResources.RefCount = 0;
        EnbReadFiles.Legos = null;
        EnbLegoDefinition.Registry.Clear();
        EnbLegoNode.ReportFailIfTriggered = null;
    }

    [Fact]
    public void LoadIniReplacesTheIniAndEmptiesTheRegistryWithRetailReports()
    {
        Reset();
        var reports = new List<int>();
        EnbLegoNode.ReportFailIfTriggered = (_, _, line) => reports.Add(line);
        try
        {
            EnbLegoDefinition.LoadIni(new IniFiles(("cbasset.ini", Cbasset)), "cbasset.ini");
            Assert.Empty(reports);
            var d = EnbLegoDefinition.Get(7);
            Assert.Equal(4.5f, d.Radius);
            Assert.Equal(3, d.Find("gun")!.BoneIndex);
            Assert.Single(EnbLegoDefinition.Registry);

            // A second load: the old ini reported (0x45) and replaced, the registry reported (0x4B) and emptied.
            EnbLegoDefinition.LoadIni(new IniFiles(("cbasset.ini", "[BASE-7]\nRadius=2.0\n")), "cbasset.ini");
            Assert.Equal([0x45, 0x4B], reports);
            Assert.Empty(EnbLegoDefinition.Registry);
            Assert.Equal(2f, EnbLegoDefinition.Get(7).Radius);

            // A missing file: IniDocumentCtorFromFile still makes a document, empty (Radius defaults to 1.0).
            reports.Clear();
            EnbLegoDefinition.LoadIni(new IniFiles(), "cbasset.ini");
            Assert.Equal([0x45, 0x4B], reports);
            Assert.NotNull(EnbLegoDefinition.Ini);
            Assert.Equal(1f, EnbLegoDefinition.Get(7).Radius);
        }
        finally { Reset(); }
    }

    [Fact]
    public void SharedResourcesLoadOnTheFirstAcquireAndTearDownOnTheLastRelease()
    {
        Reset();
        var assets = EnbW3DAssetManager.Instance;
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = EnbMainViewOptionsApplyTests.Dx8() };
        try
        {
            var files = new IniFiles(("cbasset.ini", Cbasset), ("gutter_color.ini", "[KOS]\nTarget1=1,2,3\n"));
            EnbSClientSharedResources.Acquire(files);
            // With the four files of the skills, which are not there.
            Assert.Equal((6, 1), (files.Gets, EnbPlayerRelationship.GutterColourCount));
            EnbSClientSharedResources.Acquire(files);
            Assert.Equal(6, files.Gets);
            Assert.Equal(2, EnbSClientSharedResources.RefCount);
            EnbLegoDefinition.Get(7);

            EnbSClientSharedResources.Release();
            Assert.NotNull(EnbLegoDefinition.Ini);
            Assert.Single(EnbLegoDefinition.Registry);
            Assert.Equal(1, EnbPlayerRelationship.GutterColourCount);

            EnbSClientSharedResources.Release();
            Assert.Equal(0, EnbPlayerRelationship.GutterColourCount);
            Assert.Null(EnbLegoDefinition.Ini);
            Assert.Empty(EnbLegoDefinition.Registry);
            Assert.Equal(0, EnbSClientSharedResources.RefCount);
        }
        finally
        {
            Reset();
            EnbW3DAssetManager.Instance = assets;
        }
    }
}
