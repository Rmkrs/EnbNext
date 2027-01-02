using System.Text;
using System.Text.Json;
using EnbNext.App;
using EnbNext.Assets;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using Who = EnbNext.Net7.Tests.EnbControlKeysTests.Client;
using Disk = EnbNext.Net7.Tests.EnbControlKeysTests.Disk;

namespace EnbNext.Net7.Tests;

/// <summary>The keys of Next's own actions (EnbRetailKeyBindings, EnbRetailControlOptions), with the installed control_keys.ini.</summary>
[Collection(EnbSharedGlobalsCollection.Name)] // EnbNextControls.Directory and the statics of the keys
[NextFixed]
public sealed unsafe class NextKeysTests : IDisposable
{
    private const uint Me = 7;
    private static readonly string[] s_groups = ["Targeting", "Navigation", "Camera", "Activation", "Chat", "General"];
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enb-keys-" + Guid.NewGuid().ToString("N"));
    private readonly string? _before = EnbNextControls.Directory;
    private readonly EnbRetailReport.DiagnosticQueue? _reportBefore = EnbRetailReport.DiagnosticManager;
    private readonly IEnbNextKeyKeeper? _ownBefore = EnbControlKeysManager.Own;
    private readonly List<string> _log = [], _reports = [];
    private readonly Disk _disk = new();
    private readonly NextKeyFile _file;
    private readonly EnbRetailIniDocument _definitions;
    private bool _modern = true;

    public NextKeysTests()
    {
        string path = Path.Combine(EnbInstalledAssetLocator.TryLocate()!.ClientIniDirectory, "control_keys.ini");
        _disk.Files["control_keys.ini"] = File.ReadAllBytes(path);
        _definitions = EnbRetailIniDocument.Load(path);
        EnbNextControls.Directory = _root;
        EnbControlKeysManager.Forget();
        EnbControlKeysManager.Own = _file = new(_root, () => _modern, _log.Add);
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, text) => _reports.Add(text.Address.ToString("X") + " " + line);
    }

    public void Dispose()
    {
        EnbControlKeysManager.Forget();
        EnbControlKeysManager.Own = _ownBefore;
        EnbRetailReport.DiagnosticManager = _reportBefore;
        EnbNextControls.Directory = _before;
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    private EnbClientKeys Keys(uint who = Me)
    {
        EnbControlKeysManager.Forget();
        var client = new Who(who);
        Assert.True(EnbControlKeysManager.Add(client, _disk));
        return EnbControlKeysManager.Find(client)!;
    }

    // Every action with its two keys, by the names.
    private static SortedDictionary<string, string> Of(EnbClientKeys keys)
    {
        var all = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (ref var mapping in keys.Keys) all.Add(mapping.Definition->Name.ToString(), EnbControlKeysManager.TextOf(mapping.First) + " " + EnbControlKeysManager.TextOf(mapping.Second));
        return all;
    }

    private static void Same(EnbClientKeys keys, string what)
    {
        var mine = Of(keys);
        Assert.All(EnbNextControls.Definitions, d => Assert.True(mine.ContainsKey(d.Action), d.Action));
    }

    private void Map(string text) => _disk.Files["keymap.ini"] = Encoding.Latin1.GetBytes(text);
    private void Own(string section, params (string Action, string First, string Second)[] keys)
    {
        string path = NextKeyFile.PathFor(_root, section);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(keys.ToDictionary(k => k.Action, k => new[] { k.First, k.Second })));
    }

    /// <summary>Whatever the files say, Next's actions have their keys: their defaults where retail's leave them free, those that were saved, and those of who saved last for one who has none.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheyHaveTodaysKeys()
    {
        Same(Keys(), "no files");
        Assert.Equal("B ", Of(Keys())[EnbNextControls.Local]);
        Assert.Equal("@Z ", Of(Keys())[EnbNextControls.HideInterface]);
        Assert.Equal(", ", Of(Keys())[EnbNextControls.UseTarget]);
        var second = Keys();
        second.SetToDefaults(true);
        Assert.Equal((", ", ". "), (Of(second)["Formation"], Of(second)[EnbNextControls.UseTarget]));

        Map("[7]\r\n1_Formation=,\r\n");
        Assert.Equal((", ", ". "), (Of(Keys())["Formation"], Of(Keys())[EnbNextControls.UseTarget])); // one who has the second set already
        Map("[7]\r\n1_Formation=,\r\n1_Cargo=.\r\n");
        Assert.Equal(" ", Of(Keys())[EnbNextControls.UseTarget]);
        Map("[7]\r\n1_Cargo=B\r\n2_Cargo=@3\r\n");
        Same(Keys(), "retail has two of them");
        Assert.Equal((" ", " ", "@Z "), (Of(Keys())[EnbNextControls.Local], Of(Keys())["Use Slot 9"], Of(Keys())[EnbNextControls.HideInterface]));

        Own("7", (EnbNextControls.Factions, "^$F5", "F6"), (EnbNextControls.Local, "", ""), ("Use Slot 8", "@8", ""), ("Gone", "Q", ""));
        Same(Keys(), "saved");
        Assert.Equal(("^$F5 F6", " "), (Of(Keys())[EnbNextControls.Factions], Of(Keys())[EnbNextControls.Local]));

        // Another one: without a section he has the keys of who saved last, Next's too, and not those of a file of his own.
        Map("[Default]\r\nUser=7\r\n[7]\r\n1_Cargo=I\r\n");
        Own("8", (EnbNextControls.Factions, "@^$F9", ""));
        Same(Keys(8), "of who saved last");
        Assert.Equal("^$F5 F6", Of(Keys(8))[EnbNextControls.Factions]);
        Map("");
        Same(Keys(8), "nobody has saved retail's");
        Assert.Equal("@^$F9 ", Of(Keys(8))[EnbNextControls.Factions]);
        Assert.Empty(_log);
    }

    /// <summary>One whose saved key something of retail's has by now goes without.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AKeyIsRetailsFirst()
    {
        Map("[7]\r\n1_Cargo=F6\r\n");
        Own("7", (EnbNextControls.Factions, "F6", "F7"), (EnbNextControls.Music, "F7", "F8"));
        var keys = Of(Keys());
        Assert.Equal(("F6 ", " F7", " F8"), (keys["Cargo"], keys[EnbNextControls.Factions], keys[EnbNextControls.Music]));
        Assert.DoesNotContain(_reports, static r => r.EndsWith(" " + 0x163, StringComparison.Ordinal)); // two with one key
    }

    /// <summary>The page of the keys has the rows of the earlier client's, in each group and both interfaces.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(true), InlineData(false)]
    public void ThePageHasTodaysRows(bool modern)
    {
        _modern = modern;
        var keys = Keys();
        EnbHeapVector<nint> list = default;
        list.Construct();
        int own = 0;
        for (int group = 0; group < s_groups.Length; group++)
        {
            keys.GetKeysOf(group, &list);
            var mine = list.Entries.ToArray().Select(m => ((EnbKeyMapping*)m)->Definition->Name.ToString() + "|" + ((EnbKeyMapping*)m)->Definition->Text.ToString()).ToArray();
            NextFixed.Is(mine);
            own += mine.Count(m => EnbNextControls.IsNext(m.Split('|')[0]));
        }

        Assert.Equal(modern ? EnbNextControls.Definitions.Length : 11, own);
        list.Destruct();
    }

    /// <summary>What the player saves goes into Next's file for Next's actions and into keymap.ini for retail's.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheyAreSavedAsToday()
    {
        var keys = Keys();
        fixed (EnbKeyMapping* first = keys.Keys)
        {
            var all = first;
            EnbKeyMapping* At(string name)
            {
                for (int i = 0; i < EnbControlKeysManager.Count; i++) if (all[i].Definition->Name.ToString() == name) return all + i;
                return null;
            }

            Assert.True(keys.SetKey(At(EnbNextControls.Local), 0, EnbControlKeysManager.ChordOf("@^$F5"), false) == null);
            Assert.True(keys.SetKey(At(EnbNextControls.Music), 1, EnbControlKeysManager.ChordOf("@^$F6"), false) == null);
            Assert.True(keys.SetKey(At("Cargo"), 0, EnbControlKeysManager.ChordOf("@Z"), false) == At(EnbNextControls.HideInterface)); // it is asked first
            Assert.True(keys.SetKey(At("Cargo"), 0, EnbControlKeysManager.ChordOf("@Z"), true) == null);
        }

        keys.Save(_disk, _disk);
        string map = Encoding.Latin1.GetString(_disk.Files["keymap.ini"]);
        Assert.All(EnbNextControls.Definitions, d => Assert.DoesNotContain(d.Action + "=", map));
        Assert.Contains("1_Cargo=@Z", map);
        Assert.Equal(EnbNextControls.Definitions.Select(static d => d.Action).Order(StringComparer.Ordinal), JsonSerializer.Deserialize<Dictionary<string, string[]>>(File.ReadAllText(NextKeyFile.PathFor(_root, "7")))!.Keys.Order(StringComparer.Ordinal)); // all of them
        Same(keys, "saved here");
        Same(Keys(), "read again");


        foreach (bool simulator in (bool[])[true, false])
        {
            keys = Keys();
            keys.SetToDefaults(simulator);
            Same(keys, "the defaults " + simulator);
        }

        Assert.Empty(_log);
    }

    /// <summary>His keys could not be read: the client has the defaults, and what he sets then is all that goes into his file. The next time his keys are read he has them all.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false), InlineData(true)]
    public void HisKeysAreHeld(bool freeWhenHeSaves)
    {
        Own("7", (EnbNextControls.Factions, "^$F5", "@^$F7"), (EnbNextControls.Local, "", ""), (EnbNextControls.Music, "@^$F8", ""));
        string path = NextKeyFile.PathFor(_root, "7");
        byte[] before = File.ReadAllBytes(path);
        EnbClientKeys keys;
        void Set(string name, string key)
        {
            fixed (EnbKeyMapping* all = keys.Keys)
                for (int i = 0; i < EnbControlKeysManager.Count; i++)
                    if (all[i].Definition->Name.ToString() == name) Assert.True(keys.SetKey(all + i, 0, EnbControlKeysManager.ChordOf(key), false) == null);
        }

        var held = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None);
        try
        {
            keys = Keys();
            Assert.Equal("B ", Of(keys)[EnbNextControls.Local]);
            Assert.Single(_log);
            if (freeWhenHeSaves) held.Dispose();
            Set(EnbNextControls.CaptainLog, "@^$F9");
            keys.Save(_disk, _disk);
            if (!freeWhenHeSaves)
            {
                held.Dispose();
                Assert.Equal(before, File.ReadAllBytes(path));
            }
        }
        finally { held.Dispose(); }

        // Once more, and one back to what it was.
        Set(EnbNextControls.Music, "@^$F10");
        keys.Save(_disk, _disk);
        Set(EnbNextControls.CaptainLog, "@^$F11");
        keys.Save(_disk, _disk);
        _file.Finish(TimeSpan.FromSeconds(30));
        var now = Of(Keys());
        Assert.Equal(("^$F5 @^$F7", " ", "@^$F10 ", "@^$F11 "), (now[EnbNextControls.Factions], now[EnbNextControls.Local], now[EnbNextControls.Music], now[EnbNextControls.CaptainLog]));
        Same(Keys(), "the earlier client reads the same");
    }

    /// <summary>Without Next's own beside the client there is nothing but control_keys.ini.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WithoutNextItIsRetails()
    {
        EnbControlKeysManager.Own = null;
        var mine = Of(Keys());
        Assert.DoesNotContain(EnbNextControls.HideInterface, mine.Keys);
        Assert.Equal(EnbControlKeysManager.RetailCount, mine.Count);
        Keys().Save(_disk, _disk);
        Assert.False(Directory.Exists(_root));
    }
}
