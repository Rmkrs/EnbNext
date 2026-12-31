using EnbNext.Assets;

namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbRenderStateListTests : IDisposable
{
    private readonly IEnbRenderStateFactory _saved = EnbRenderStateFactory.Global;
    private readonly Recorder _recorder = new();

    private sealed class Recorder : IEnbRenderStateFactory
    {
        public readonly List<(EnbRenderStateListClass Definition, string Section, string Type, int Index, int Id)> Calls = [];
        public int CreateState(EnbRenderStateListClass definition, EnbRetailIniDocument ini, string section, string type, int index)
        {
            Calls.Add((definition, section, type, index, EnbRetailIni.GetInt(ini, section, "ID", index)));
            return 0;
        }
    }

    public EnbRenderStateListTests() => EnbRenderStateFactory.Global = _recorder;

    public void Dispose() => EnbRenderStateFactory.Global = _saved;

    [Fact]
    public void TheDefinitionReadsItsFlagsAndHandsEachTypedStateToTheFactory()
    {
        var ini = EnbRetailIniDocument.Parse(
            "[3]\nRST_USE_CULLING=1\nRST_SHADOW_SOURCE=Yes\nRST_HINT_STATIONARY=0\n" +
            "[3\\STATE0]\nTYPE=  Object \nID=7\n[3\\STATE1]\nID=2\n[3\\STATE2]\nTYPE=ANIM\n[3\\STATE4]\nTYPE=sound\n");
        var definition = new EnbRenderStateListClass(ini, "3", _recorder);
        Assert.Equal(0x08 | 0x28, definition.Flags);
        Assert.Null(definition.CurrentState);
        // STATE1 has no type (skipped); STATE3 is missing, so STATE4 is never read.
        Assert.Equal([("3\\STATE0", "object", 0, 7), ("3\\STATE2", "anim", 2, 2)],
            _recorder.Calls.Select(c => (c.Section, c.Type, c.Index, c.Id)).ToList());
        Assert.All(_recorder.Calls, c => Assert.Same(definition, c.Definition));
    }

    [Fact]
    public void LoadRenderSettingsIniFillsTheSlotsGrowingByTen()
    {
        var store = new EnbRenderStateListStore();
        store.LoadRenderSettingsIni(EnbRetailIniDocument.Parse(
            "[0\\STATE0]\nTYPE=object\n[1\\STATE0]\nTYPE=link\n[1]\nRST_SIMPLE_SHADOW=1\n[3\\STATE0]\nTYPE=object\n"));
        Assert.Equal(10, store.Length);
        Assert.NotNull(store.Get(0));
        Assert.Equal(0xA8, store.Get(1)!.Flags);
        Assert.Null(store.Get(2));
        Assert.Null(store.Get(3)); // the walk stops at the missing 2
        Assert.Null(store.Get(10));
        Assert.Equal(2, _recorder.Calls.Count);
    }

    [Fact]
    public void AnObjectDefinitionIsMadeOnDemandAtTheEnd()
    {
        var store = new EnbRenderStateListStore();
        store.Resize(4);
        var definition = store.CreateForObject("hull_a");
        Assert.Equal(5, store.Length);
        Assert.Same(definition, store.Get(4));
        var call = Assert.Single(_recorder.Calls);
        Assert.Equal(("4\\STATE0", "object", 0, 0), (call.Section, call.Type, call.Index, call.Id));
    }

    [Fact]
    public void TheRetailFactoryBuildsEveryKnownTypeAndNoOther()
    {
        var ini = EnbRetailIniDocument.Parse("[0\\STATE0]\nTYPE=object\nID=5\n");
        var factory = new EnbRenderStateFactory();
        var definition = new EnbRenderStateListClass(EnbRetailIniDocument.Parse(""), "9", factory);
        Assert.Equal(4, factory.CreateState(definition, ini, "0\\STATE0", "anim", 0));
        Assert.Equal(5, Assert.IsType<EnbRenderStateAnim>(definition.StateHead).Id);
        Assert.Equal(-1, factory.CreateState(definition, ini, "0\\STATE0", "particle", 0));
    }

    [InstalledRetailFact]
    public void TheInstalledRsIniLoads()
    {
        var paths = EnbInstalledAssetLocator.TryLocate()!;
        var catalog = EnbMixResourceCatalog.LoadRetailPackages(paths.MixFilesDirectory)!;
        var resolver = new EnbRetailFileResolver(Path.GetDirectoryName(paths.ClientExecutablePath)!, catalog);
        var store = new EnbRenderStateListStore();
        store.LoadRenderSettingsIni(new EnbRetailFileFactory(resolver), "rs.ini");
        int definitions = store.Slots.Count(s => s is not null);
        Assert.True(definitions > 0);
        Assert.NotNull(store.Get(0));
        string[] known = ["object", "message", "link", "bone", "effect_pass", "sound", "anim"];
        Assert.All(_recorder.Calls, c => Assert.Contains(c.Type, known));
        Assert.Contains(_recorder.Calls, c => c.Type == "object");
    }
}
