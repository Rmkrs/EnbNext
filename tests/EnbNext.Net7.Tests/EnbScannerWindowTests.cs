using System.Numerics;
using System.Text;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The scanner (ui_scan.cpp) with the gauges of a skill that can be interrupted (ui_interrupt.cpp) and the names of the factions (cfaction_database.cpp), on the installed models;
/// and what 10a and 10b owe: the names of the verbs' models, and the picture of an object that has no size but its particles.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbScannerWindowTests
{
    private static readonly Vector3 Grey = new(0.7f), Green = new(0.1f, 1f, 0.1f), Yellow = new(1f, 1f, 0.1f), Red = new(1f, 0.1f, 0.1f);

    private sealed class View : EnbClientView;

    private sealed class Client : EnbSClient, IEnbInterfaceClient
    {
        public readonly List<string> Sent = [];
        public EnbVerbManager? Manager;
        public bool HasTargeting = true, IsSClient = true;
        public int? Count;

        IEnbInterfaceClient? IEnbInterfaceClient.GetSClient() => IsSClient ? this : null;
        EnbVerbManager? IEnbInterfaceClient.Verbs1294 => Manager;
        int? IEnbInterfaceClient.RadarCount1354 => Count;
        bool IEnbInterfaceClient.SelectTarget12A4(bool next, bool ofKind)
        {
            if (HasTargeting) Sent.Add((next ? "next" : "last") + (ofKind ? " of its kind" : " of all"));
            return HasTargeting;
        }
        void IEnbInterfaceClient.SendVerbRequest(uint target, int kind) => Sent.Add($"verbs {target} {kind}");
    }

    private sealed class Stage : IDisposable
    {
        private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _soundBefore = EnbRslSoundSystem.LoadAudioResource;
        private readonly uint _flagsBefore = EnbGadget.EventFlags;
        private readonly EnbInputEvent _eventBefore = EnbGadget.LastEvent;
        public readonly Rig Rig;
        public readonly Client Client = new() { FrameTime = 1000, PlayerObjectId = 7 };
        public readonly View View;
        public readonly EnbClientGameObject Player;
        public EnbScannerWindow Scanner;

        public Stage(Rig rig)
        {
            Rig = rig;
            EnbRslSoundSystem.LoadAudioResource = (name, _) =>
            {
                Client.Sent.Add("sound " + Encoding.Latin1.GetString(name[..name.IndexOf((byte)0)]));
                return null;
            };
            EnbFactionNames.Forget();
            EnbPlayerRelationship.Forget();
            EnbPlayerRelationship.LoadGutterColours(new EnbIniTestDocs.TextFiles(string.Concat(new[] { "Neutral", "Attacking", "Group", "PVPAttackable", "Player", "KOS", "Shun", "Friendly", "Adore" }
                .Select((name, i) => $"[{name}]\r\nTarget1={i + 1},1,0\r\nTarget2={i + 1},1,8\r\nMouse1={i + 1},2,0\r\nNotTarget1={i + 1},3,0\r\nJumpStart1={i + 1},4,0\r\n"))), "gutter_color.ini");
            Client.LocalPlayer.Initialize(7);
            Client.Manager = new EnbVerbManager(Client);
            View = new View { Client4C = Client };
            View.InitializeClientViewRenderResources();
            Player = Object(7, 1);
            Client.AddGameObject(Player);
            Scanner = MakeScanner();
        }

        public EnbScannerWindow MakeScanner()
        {
            var layer = new EnbRenderLayer();
            layer.SetScene(View.GetScene());
            layer.SetCamera(View.GetUiCamera());
            var scanner = new EnbScannerWindow(View, in layer);
            layer.Release();
            scanner.Load();
            View.Attach(scanner);
            return scanner;
        }

        public static void Free(EnbInterfaceWindow window)
        {
            window.SetView(null, false);
            window.Release();
        }

        public EnbClientGameObject Object(uint id, byte type) => EnbClientGameObject.Create(Client, type, id);

        /// <summary>One with a look.</summary>
        public EnbClientGameObject Seen(uint id, byte type, EnbRenderObjClass? look = null)
        {
            var obj = Object(id, type);
            using (EnbTestJets.Make()) obj.SetRenderObj(look ?? EnbW3DAssetManager.Instance!.CreateRenderObj("vb_scan")!, 0, 1f);
            Rig.Said.Clear();
            return obj;
        }

        public void Drop(EnbClientGameObject obj)
        {
            obj.Destroy();
            Rig.Said.RemoveAll(x => x == "635");
        }

        /// <summary>A frame of the window, on its own layer, as the view runs it.</summary>
        public void Step(uint milliseconds = 0)
        {
            Rig.Pass(milliseconds);
            Client.FrameTime += milliseconds;
            var sort = new EnbLocalInterfaceSort(Scanner);
            try { Scanner.Step(); }
            finally { sort.Close(); }
        }

        public string[] Took()
        {
            string[] sent = [.. Client.Sent];
            Client.Sent.Clear();
            return sent;
        }

        public void Tell(EnbClientGameObject? target, string danger, string sound, int level)
        {
            EnbHeapString a = default, b = default;
            fixed (byte* p = Encoding.Latin1.GetBytes(danger + "\0")) a.Construct(p);
            fixed (byte* p = Encoding.Latin1.GetBytes(sound + "\0")) b.Construct(p);
            Scanner.SetTarget(target, in a, in b, level);
            a.Destruct();
            b.Destruct();
        }

        /// <summary>What a text shows; null while it is hidden.</summary>
        public static string? Shown(EnbInterfaceTextElementRenderObj? text) => text is null || text.IsHidden() ? null : Rig.TextOf(text).TrimEnd(); // an empty one is a space once it had another
        public string? Danger => Shown(Scanner.Danger1A8);
        public string? Faction => Shown(Scanner.Faction1AC);
        public string? Skill => Shown(Scanner.SkillText14);

        public EnbReputationAuxData* Reputation => &((EnbLocalPlayerAuxData*)Client.LocalPlayer.Player)->Reputation;

        public void SetReaction(int place, string faction, float value)
        {
            var one = (EnbFactionAuxData*)Reputation->Faction.Begin[place];
            Set(&one->Name, faction);
            EnbScannerWindowTests.Set(&one->Reaction, value);
            Reputation->Object.Property.State = 2;
        }

        public void Dispose()
        {
            Free(Scanner);
            Client.Destroy();
            Client.LocalPlayer.Destroy();
            View.ReleaseClientViewRenderResources();
            View.Destroy();
            Client.Manager!.Destroy();
            EnbFactionNames.Forget();
            EnbPlayerRelationship.Forget();
            EnbRslSoundSystem.LoadAudioResource = _soundBefore;
            (EnbGadget.EventFlags, EnbGadget.LastEvent) = (_flagsBefore, _eventBefore);
        }
    }

    // The value came with an update.
    private static void Set<T>(EnbAuxDataValue<T>* value, T to) where T : unmanaged
    {
        value->Value = to;
        value->Property.State = 2;
    }

    private static void Set(EnbAuxDataString* text, string to)
    {
        EnbRuntimeHeap.Free(text->Value);
        fixed (byte* p = Encoding.Latin1.GetBytes(to + "\0")) text->Value = EnbRuntimeHeap.StrDup(p);
        text->Property.State = 2;
    }

    private static EnbShipAuxData* ShipOf(EnbClientGameObject obj) => (EnbShipAuxData*)obj.AuxDataTree;
    private static Vector3 ColourOf(EnbInterfaceTextElementRenderObj text)
    {
        Assert.Equal(text.Colour494, text.Colour4A4);
        return new(text.Colour494.X, text.Colour494.Y, text.Colour494.Z);
    }

    private static string TextOf(byte* text) => text == null ? "" : Encoding.Latin1.GetString(EnbGadget.TextOf(text));

    private static void On(Action<Stage> body) => Rig.With(rig =>
    {
        using var stage = new Stage(rig);
        rig.Said.Clear();
        stage.Took();
        body(stage);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void What_is_on_the_installed_model() => On(s =>
    {
        var w = s.Scanner;
        var model = w.Mesh188!.Model1C!;
        Assert.Same(model, w.ModelA0);
        Assert.Equal(new Vector3(248f, -162f, 0f), EnbTargetMonitor.PlaceOf(model));
        Assert.Equal((25, 25), (w.Danger1A8!.GetStaticSortLevel(), w.Faction1AC!.GetStaticSortLevel()));
        Assert.Equal(5 + 2, w.Gadgets64.Count); // the display's three buttons and two gauges, and the two of the scanner
        void Has(EnbRenderObjClass on, string name)
        {
            var part = on.GetSubObjectByName(name);
            Assert.True(part is not null, name);
            part!.ReleaseRef();
        }
        foreach (string name in new[] { "PREV_TARGET", "NEXT_TARGET", "FRAME_SELECT" }) Has(model, name);
        foreach (string bone in new[] { "BONE_INTER", "button00", "button01", "button02", "button03", "button04" })
            Assert.True(model.GetBoneIndex(bone) > 0, bone);
        for (int i = 0; i < 5; i++)
        {
            var anim = EnbW3DAssetManager.Instance!.GetHAnim($"TSI08A.TSI08A-{i}");
            Assert.True(anim is not null, "TSI08A-" + i);
            anim!.ReleaseRef();
        }
        var bars = EnbW3DAssetManager.Instance!.CreateRenderObj("tsi08c")!;
        foreach (string name in new[] { "inter_bar0", "inter_bar1", "inter2_bar0", "inter2_bar1" }) Has(bars, name);
        bars.ReleaseRef();
        var places = new List<string>();
        foreach (string name in new[] { "MFD_CON", "MFD_FACTION", "MFD_INTERRUPT" })
        {
            var style = EnbTextStyleManager.Instance!.FindStyle(Encoding.Latin1.GetBytes(name + "\0"));
            Assert.True(style is not null, name);
            string place = Encoding.Latin1.GetString(style!.String10.Text);
            places.Add(place + " " + (model.GetBoneIndex(place) > 0));
        }
        // The danger's style names a bone the installed model does not have, so it stands on the model's root.
        Assert.Equal(["info00 False", "SCANNER_CLICK True", "SCANNER_CLICK True"], places);
        // One row for each of the five verbs; the verbs are in the view, which counts them too.
        Assert.Equal((5, 2), (w.Mesh188.Count6C, w.Verbs19C!.Count3C));
        Assert.Equal((0x55u, 0x55u), (w.Previous190!.EventMask10, w.Next194!.EventMask10));
        // What was looked up is given back: the parts are held as in a model nobody has touched, a button's once more.
        var fresh = EnbW3DAssetManager.Instance.CreateRenderObj("TSI08A")!;
        foreach (var (name, more) in new[] { ("FRAME_SELECT", 0), ("PREV_TARGET", 1), ("NEXT_TARGET", 1) })
        {
            var ours = model.GetSubObjectByName(name)!;
            var theirs = fresh.GetSubObjectByName(name)!;
            Assert.Equal((name, theirs.RefCount + more), (name, ours.RefCount));
            ours.ReleaseRef();
            theirs.ReleaseRef();
        }
        fresh.ReleaseRef();
        // Every tooltip is in the installed file.
        Assert.All(new[] { TextOf(w.Previous190!.GetTooltip()), TextOf(w.Next194!.GetTooltip()) }, t => Assert.True(t.Length > 0 && !t.Contains("not found"), t));
        // Each has the text of its own name.
        var (previous, next) = (TextOf(w.Previous190.GetTooltip()), TextOf(w.Next194.GetTooltip()));
        Assert.NotEqual(previous, next);
        w.Next194.SetLocalizedTooltip("UI_SCAN\0"u8, "PREV_TARGET\0"u8);
        Assert.Equal(previous, TextOf(w.Next194.GetTooltip()));
        w.Next194.SetLocalizedTooltip("UI_SCAN\0"u8, "NEXT_TARGET\0"u8);
        Assert.Equal(next, TextOf(w.Next194.GetTooltip()));
        Assert.Empty(s.Rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void Every_verb_has_its_installed_model() => Rig.With(rig =>
    {
        // 10a: "vb_" and the name of the verb; what has none gets vb_def.
        var assets = EnbW3DAssetManager.Instance!;
        var without = new List<string>();
        Span<byte> room = stackalloc byte[EnbVerbs.TextSize];
        for (uint kind = 1; kind <= 13; kind++)
        {
            string name = "vb_" + Encoding.Latin1.GetString(EnbVerbs.Format(room, kind << 16)[..^1]);
            var robj = assets.CreateRenderObj(name);
            if (robj is null) without.Add(name);
            else
            {
                Assert.Equal(name, robj.GetName(), true);
                robj.ReleaseRef();
            }
        }
        Assert.Empty(without);
        var plain = assets.CreateRenderObj("vb_def");
        Assert.NotNull(plain);
        plain!.ReleaseRef();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_buttons_choose_a_target() => On(s =>
    {
        bool Do(int id, uint flags, ushort key = 0)
        {
            (EnbGadget.EventFlags, EnbGadget.LastEvent) = (flags, new EnbInputEvent { Key = key });
            return s.Scanner.OnAction(id);
        }
        Assert.True(Do(6, 1));
        Assert.Equal(["last of its kind", "sound ButtonClick02.wav"], s.Took());
        Assert.True(Do(6, 1) && Do(7, 1) && Do(6, 0x10) && Do(7, 0x40) && Do(7, 0x20));
        Assert.Equal(["last of its kind", "next of its kind", "last of all", "next of all", "next of all"], s.Took().Where(x => x != "sound ButtonClick02.wav"));
        // The wheel, on any other gadget.
        Assert.True(Do(1, 1, 0x101) && Do(1, 1, 0x102) && Do(2, 0x801, 0x101) && Do(3, 0x800, 0x102) && Do(6, 0x800, 0x101));
        Assert.Equal(["next of its kind", "last of its kind", "next of all", "last of all", "last of its kind"], s.Took().Where(x => x != "sound ButtonClick02.wav"));
        // All else is the display's.
        Assert.True(Do(1, 1));
        Assert.False(Do(9, 1));
        Assert.Empty(s.Took());
        Assert.Empty(s.Rig.Said);
        s.Client.HasTargeting = false;
        Assert.False(Do(7, 1));
        Assert.Equal(["739", "468"], s.Rig.Said);
        s.Rig.Said.Clear();
        s.Client.IsSClient = false;
        Assert.False(Do(7, 1));
        Assert.Equal(["736", "468"], s.Rig.Said);
        s.Rig.Said.Clear();
        s.Scanner.Client40 = null;
        Assert.False(Do(6, 1));
        Assert.Equal(["733", "468"], s.Rig.Said);
        s.Rig.Said.Clear();
        s.Scanner.Client40 = s.Client;
        s.Client.IsSClient = true;
        Assert.Empty(s.Took());
        // The tooltip has the radar's number, under the mouse only.
        s.Scanner.Open();
        // Each button's own event comes to it.
        (EnbGadget.EventFlags, EnbGadget.LastEvent, s.Client.HasTargeting) = (1, default, true);
        foreach (var button in new[] { s.Scanner.Previous190!, s.Scanner.Next194! })
        {
            var e = new EnbInputEvent { Key = (ushort)button.GetNumber() };
            Assert.True(s.View.Dispatcher04.Dispatch(in e));
        }
        Assert.Equal(["last of its kind", "next of its kind"], s.Took().Where(x => x != "sound ButtonClick02.wav"));
        string before = TextOf(s.Scanner.Next194!.GetTooltip());
        s.Client.Count = 4711;
        s.Step();
        Assert.Equal(before, TextOf(s.Scanner.Next194.GetTooltip()));
        s.Scanner.Previous190!.Flags2C |= 0x100;
        s.Step();
        Assert.Contains("4711", TextOf(s.Scanner.Previous190.GetTooltip()));
        Assert.Equal(before, TextOf(s.Scanner.Next194.GetTooltip()));
        s.Scanner.Next194.Flags2C |= 0x100;
        s.Client.Count = 4712;
        s.Step(); // the next one alone
        Assert.Contains("4712", TextOf(s.Scanner.Next194.GetTooltip()));
        Assert.Contains("4711", TextOf(s.Scanner.Previous190.GetTooltip()));
        s.Client.Count = null;
        s.Step();
        Assert.Contains("4712", TextOf(s.Scanner.Next194.GetTooltip()));
        string counted = TextOf(s.Scanner.Previous190.GetTooltip());
        s.Scanner.Next194.SetLocalizedTooltip("UI_SCAN\0"u8, "NEXT_TARGET\0"u8, 4711);
        Assert.NotEqual(counted, TextOf(s.Scanner.Next194.GetTooltip()));
        s.Scanner.Next194.SetLocalizedTooltip("UI_SCAN\0"u8, "PREV_TARGET\0"u8, 4711);
        Assert.Equal(counted, TextOf(s.Scanner.Next194.GetTooltip()));
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void It_opens_with_its_model() => On(s =>
    {
        var w = s.Scanner;
        Assert.Null(w.ModelA0!.PeekScene());
        w.Close();
        w.Open();
        Assert.Same(s.View.GetScene(), w.ModelA0.PeekScene());
        w.Open();
        Assert.True(w.Open7C);
        w.Close();
        Assert.Null(w.ModelA0.PeekScene());
        w.Close();
        // One that is in the scene already stays as it is.
        var sort = new EnbLocalInterfaceSort(w);
        w.ModelA0.AddToScene(s.View.GetScene()!);
        sort.Close();
        int held = w.ModelA0.RefCount;
        w.Close(); // not open: nothing
        Assert.NotNull(w.ModelA0.PeekScene());
        w.Open();
        Assert.Equal(held, w.ModelA0.RefCount);
        // Its rows work with each frame.
        w.Mesh188!.QueueAnimation(3, 3, "TSI08A.TSI08A-3", 0, 0, 0, 0, -1);
        Assert.False(w.Mesh188.IsIdle(3));
        Assert.Equal(0, w.Mesh188.HAnimCombo2C!.Count);
        s.Step(10);
        Assert.Equal(1, w.Mesh188.HAnimCombo2C.Count);
        w.ModelA0.RemoveFromScene();
        w.Close();
        // Opened while it is open: it stays on its page.
        var rock = s.Seen(50, 0x26);
        ((EnbHarvestableAuxData*)rock.AuxDataTree)->HarvestableResources.Property.State = 0;
        EnbSkillNames.Forget();
        fixed (byte* name = "Prospect\0"u8)
            Set(&((EnbSkillAuxData*)((EnbLocalPlayerAuxData*)s.Client.LocalPlayer.Player)->RPGInfo.Skills.Begin[EnbSkillNames.Find(name)])->Level, 1);
        ((EnbLocalPlayerAuxData*)s.Client.LocalPlayer.Player)->RPGInfo.Skills.Property.State = 1;
        w.Open();
        w.SetTarget(rock);
        (EnbGadget.EventFlags, EnbGadget.LastEvent) = (1, default);
        Assert.Equal(1, w.PageE0);
        w.OnAction(1);
        Assert.Equal(2, w.PageE0);
        w.Open();
        Assert.Equal(2, w.PageE0);
        EnbSkillNames.Forget();
        s.Drop(rock);
        Assert.Empty(s.Rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void How_dangerous_the_target_is() => On(s =>
    {
        var w = s.Scanner;
        w.Open();
        var ship = s.Seen(40, 0);
        s.Tell(ship, "Suicidal", "threat_1.wav", -1);
        Assert.Equal(["sound targety1.wav", "verbs 40 1", "sound threat_1.wav"], s.Took());
        Assert.Equal("Suicidal", s.Danger);
        Assert.Equal(2, w.Danger1A8!.Field440);
        Assert.Same(ship, w.Verbs19C!.Target88);
        Assert.True(w.Verbs19C.Open7C);
        s.Tell(ship, "Suicidal", "", 0);
        Assert.Equal("Combat Level 0", s.Danger);
        Assert.Empty(s.Took());
        s.Tell(ship, "Suicidal", "", int.MaxValue);
        Assert.Equal("Combat Level 2147483647", s.Danger);
        s.Tell(ship, "", "threat_1.wav", 5);
        Assert.Null(s.Danger);
        Assert.Equal(1, w.Danger1A8.Field440);
        Assert.Empty(s.Took());
        s.Tell(ship, "Easy", "", -5);
        Assert.Equal("Easy", s.Danger);
        // Its colour is the one it has on the radar, and follows what it is to the player.
        Vector3 shun = new(7f, 1f, 0f);
        Assert.Equal(shun, ColourOf(w.Danger1A8));
        ship.SetRelationship(new() { Reaction = EnbReaction.KillOnSight });
        Vector3 kos = new(6f, 1f, 0f);
        Assert.Equal(kos, ColourOf(w.Danger1A8));
        var e = new EnbRelationshipChangeEvent { Object = ship };
        EnbSignalMap.Game.Emit(ship.Address, s.Player, ref e);
        Assert.Equal(["661"], s.Rig.Said);
        s.Rig.Said.Clear();
        s.Client.IsSClient = false;
        ship.SetRelationship(new() { Reaction = EnbReaction.Adore });
        Assert.Equal(["723"], s.Rig.Said);
        s.Rig.Said.Clear();
        w.Client40 = null;
        ship.SetRelationship(new() { Reaction = EnbReaction.Adore });
        Assert.Equal(["720"], s.Rig.Said);
        s.Rig.Said.Clear();
        Assert.Equal(kos, ColourOf(w.Danger1A8));
        (w.Client40, s.Client.IsSClient) = (s.Client, true);
        // Another one: of the first it hears no more.
        var other = s.Seen(41, 0);
        s.Tell(other, "Even", "", -1);
        Assert.Equal(shun, ColourOf(w.Danger1A8));
        ship.SetRelationship(new() { Reaction = EnbReaction.KillOnSight });
        Assert.Equal(shun, ColourOf(w.Danger1A8));
        // One whose tree is called "Earth": nothing, whatever the server says, and the text stays as it was. No tree this client makes is: a planet's is "Planet".
        var planet = s.Seen(42, 3);
        Assert.Equal("Planet", TextOf(planet.AuxDataTree->Property.FullName.Text));
        s.Tell(planet, "Huge", "threat_1.wav", 3);
        Assert.Equal("Combat Level 3", s.Danger);
        s.Took();
        byte* own = planet.AuxDataTree->Property.FullName.Text;
        planet.AuxDataTree->Property.FullName.Text = EnbInternedText.Intern("Earth"u8);
        s.Tell(planet, "Huge", "threat_1.wav", 3);
        planet.AuxDataTree->Property.FullName.Text = own;
        Assert.Null(s.Danger);
        Assert.Equal(2, w.Danger1A8.Field440);
        Assert.Empty(s.Took());
        // The target goes.
        s.Tell(ship, "Easy", "", -1);
        uint heard = EnbSignalMap.Game.Count;
        s.Drop(ship);
        Assert.Null(w.Target88);
        Assert.Equal(1, w.Danger1A8.Field440);
        Assert.Null(w.Verbs19C.Target88);
        Assert.Null(s.Danger);
        Assert.True(EnbSignalMap.Game.Count < heard);
        s.Tell(null, "Easy", "", -1);
        Assert.Null(s.Danger);
        s.Drop(other);
        s.Drop(planet);
        Assert.Empty(s.Rig.Said);
        // One that is not open says so, as in retail.
        w.Close();
        var last = s.Seen(43, 0);
        w.SetTarget(last);
        Assert.Equal(["321", "332"], s.Rig.Said);
        Assert.Same(last, w.Target88);
        s.Drop(last);
        s.Rig.Said.Clear();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void Whose_the_target_is() => On(s =>
    {
        var w = s.Scanner;
        w.Open();
        // A faction of the installed file: its key and its name.
        var ini = new EnbIniClass();
        ini.LoadFile(s.Rig.Files, "cfaction_t.ini");
        string? key = null, name = null;
        int count = 0;
        for (var node = ini.FirstSection; node is { } section; node = section.Next)
        {
            count++;
            EnbHeapString of = default;
            fixed (byte* p = section.Name) of.Construct(p);
            string own = of.ToString();
            string Text(string entry) => EnbIniClass.FindEntry(section, Encoding.Latin1.GetBytes(entry)) is { } e
                ? Encoding.Latin1.GetString(e.Value) : own;
            Assert.Equal(Text("Name"), EnbFactionNames.FindName(&of)->ToString());
            Assert.Equal(Text("Description"), EnbFactionNames.FindDescription(&of)->ToString());
            if (Text("Name") != own) (key, name) = (own, Text("Name"));
            of.Destruct();
        }
        Assert.True(count > 5 && key is not null, count.ToString());

        var ship = s.Seen(40, 0);
        Set(&ShipOf(ship)->FactionIdentifier, key!);
        s.SetReaction(3, key!, 1999.9f);
        w.SetTarget(ship);
        Assert.Equal((name, Yellow), (s.Faction, ColourOf(w.Faction1AC!)));
        // Again only when something new has come.
        Vector3 At(float reaction)
        {
            s.SetReaction(3, key!, reaction);
            s.Step(10);
            return ColourOf(w.Faction1AC!);
        }
        Assert.Equal([Green, Yellow, Yellow, Red, Green, Yellow], new[] { At(2000f), At(1999.9f), At(-2000.9f), At(-2001f), At(1e6f), At(0f) });
        uint blocks = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        for (int i = 0; i < 50; i++) s.Step(10);
        Assert.Equal(blocks, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
        s.Reputation->Object.Property.State = 1;
        ((EnbFactionAuxData*)s.Reputation->Faction.Begin[3])->Reaction.Value = 5000f;
        s.Step(10);
        Assert.Equal(Yellow, ColourOf(w.Faction1AC!));
        w.SetTarget(null);
        Assert.Null(s.Faction);
        w.SetTarget(ship);
        Assert.Equal(Green, ColourOf(w.Faction1AC!));
        // One the player's data does not have is grey; the capitals count. One the file does not have has no name.
        Set(&ShipOf(ship)->FactionIdentifier, key!.ToUpperInvariant() == key ? key.ToLowerInvariant() : key.ToUpperInvariant());
        s.Reputation->Object.Property.State = 2;
        s.Step(10);
        Assert.Equal(("", Grey), (s.Faction, ColourOf(w.Faction1AC!)));
        // Nothing of the player's data: nothing.
        s.Reputation->Object.Property.State = 0;
        w.SetTarget(null);
        w.SetTarget(ship);
        Assert.Null(s.Faction);

        // The tech level takes its place.
        Set(&ShipOf(ship)->FactionIdentifier, key);
        Assert.Equal(Green, At(5000f));
        var hulk = s.Seen(41, 0x26);
        var level = &((EnbHarvestableAuxData*)hulk.AuxDataTree)->TechLevel;
        Set(level, 4);
        level->Property.State = 1;
        w.SetTarget(hulk);
        Assert.Equal(("Tech Level: 4", Grey), (s.Faction, ColourOf(w.Faction1AC!)));
        level->Value = 5;
        s.Step(10);
        Assert.Equal("Tech Level: 4", s.Faction);
        level->Property.State = 2;
        s.Step(10);
        Assert.Equal("Tech Level: 5", s.Faction);
        level->Value = 0;
        s.Step(10);
        Assert.Equal("Tech Level: 5", s.Faction);
        w.SetTarget(ship);
        w.SetTarget(hulk);
        Assert.Null(s.Faction);

        // Who is not there is reported.
        Set(&ShipOf(ship)->FactionIdentifier, key);
        w.SetTarget(ship);
        s.Rig.Said.Clear();
        s.Client.IsSClient = false;
        s.Step(10);
        Assert.Equal(["835"], s.Rig.Said);
        s.Rig.Said.Clear();
        w.Client40 = null;
        s.Step(10);
        Assert.Equal(["833"], s.Rig.Said);
        s.Rig.Said.Clear();
        (w.Client40, s.Client.IsSClient) = (s.Client, true);
        var player = s.Client.LocalPlayer.Player;
        s.Client.LocalPlayer.Player = null;
        s.Step(10);
        Assert.Equal(["838"], s.Rig.Said);
        s.Rig.Said.Clear();
        s.Client.LocalPlayer.Player = player;
        EnbHeapString unknown = default;
        fixed (byte* p = "no such faction\0"u8) unknown.Construct(p);
        Assert.Equal(("", ""), (EnbFactionNames.FindName(&unknown)->ToString(), EnbFactionNames.FindDescription(&unknown)->ToString()));
        unknown.Destruct();
        Assert.Equal(["98"], s.Rig.Said);
        s.Rig.Said.Clear();
        // Let go, they are read again; what has no name and no description is called by its key.
        EnbHeapString known = default, plain = default;
        fixed (byte* p = Encoding.Latin1.GetBytes(key + "\0")) known.Construct(p);
        fixed (byte* p = "plain\0"u8) plain.Construct(p);
        EnbFactionNames.Forget();
        Assert.Equal(name, EnbFactionNames.FindName(&known)->ToString());
        EnbFactionNames.Forget();
        var files = EnbClientGameObject.Files;
        EnbClientGameObject.Files = new EnbIniTestDocs.TextFiles("[plain]\r\nOther=1\r\n");
        try { Assert.Equal(("plain", "plain"), (EnbFactionNames.FindName(&plain)->ToString(), EnbFactionNames.FindDescription(&plain)->ToString())); }
        finally { EnbClientGameObject.Files = files; }
        EnbFactionNames.Forget();
        known.Destruct();
        plain.Destruct();
        s.Drop(ship);
        s.Drop(hulk);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_skill_that_can_be_interrupted() => On(s =>
    {
        var w = s.Scanner;
        w.Open();
        var ship = s.Seen(40, 0);
        var aux = ShipOf(ship);
        Set(&aux->FactionIdentifier, "nobody");
        s.SetReaction(0, "nobody", 0f);
        w.SetTarget(ship);
        Assert.Equal("", s.Faction);
        s.Took();
        Set(&aux->InterruptibleAbilityName, "Hull Patch");
        aux->InterruptibleActivationTime.Value = 3020;
        aux->InterruptibleActivationTime.Property.State = 2;
        Set(&aux->InterruptState, (EnbInterruptState)1);
        s.Step(10); // 1010: made; the state goes back to 0
        Assert.Equal(0, w.SkillState28);
        Assert.Equal(("Hull Patch", (string?)null), (s.Skill, s.Faction));
        var bars = w.SkillModel30!;
        var model = w.ModelA0!;
        Assert.Equal(model.GetBoneIndex("BONE_INTER"), model.GetSubObjectBoneIndex(bars));
        var bar = bars.GetSubObjectByName("inter_bar0")!; // (the model keeps no level of its own, so its parts have the whole one)
        Assert.Equal((0, 8), (bars.GetStaticSortLevel(), bar.GetStaticSortLevel()));
        bar.ReleaseRef();
        Assert.Equal(8, w.SkillText14!.GetStaticSortLevel());
        s.Step(10); // 1020: and once more
        var gauges = w.Gauges2C!;
        Assert.True(gauges.Interruption1C.Present60 && gauges.Skill20.Present60);
        Assert.Equal((1, 1020L, 3020L, 9), (w.SkillState28, gauges.Start28, gauges.End30, w.Gadgets64.Count));
        w.SetTarget(ship); // the same: nothing
        Assert.Same(gauges, w.Gauges2C);
        Assert.Equal((-1, -1), (gauges.Interruption1C.Sort0C, gauges.Skill20.Sort0C));
        int meshes = 0;
        for (int i = 0; i < bars.GetNumSubObjects(); i++)
        {
            var part = bars.GetSubObject(i)!;
            if (part is EnbMeshClass mesh)
            {
                meshes++;
                for (int j = 0; j < mesh.Model!.MaterialInfo.VertexMaterials.Count; j++)
                    Assert.True(mesh.Model.MaterialInfo.VertexMaterials[j].Reserved64 != 0, part.GetName());
            }
            part.ReleaseRef();
        }
        Assert.True(meshes >= 4, meshes.ToString());
        s.Step(500);
        Assert.Equal((0.25f, 0.25f, 0f), (gauges.Part3C, gauges.Skill20.Value68, gauges.Interruption1C.Value68));
        Set(&aux->InterruptProgress, 0.5f);
        s.Step(500);
        Assert.Equal((0.5f, 0.5f), (gauges.Skill20.Value68, gauges.Interruption1C.Value68));
        // The tooltips, under the mouse.
        string first = TextOf(gauges.Interruption1C.GetTooltip()), second = TextOf(gauges.Skill20.GetTooltip());
        Assert.True(!first.Contains("not found") && !second.Contains("not found") && first != second, first + second);
        gauges.Interruption1C.Flags2C |= 0x100;
        aux->InterruptProgress.Value = 0.379f;
        s.Step(250);
        Assert.Contains("37", TextOf(gauges.Interruption1C.GetTooltip()));
        Assert.Equal(second, TextOf(gauges.Skill20.GetTooltip()));
        gauges.Interruption1C.Flags2C &= ~0x100u;
        gauges.Skill20.Flags2C |= 0x100;
        aux->InterruptProgress.Value = 7f;
        s.Step(250);
        Assert.Contains("37", TextOf(gauges.Interruption1C.GetTooltip()));
        Assert.Contains("75", TextOf(gauges.Skill20.GetTooltip()));
        Assert.Equal((0.75f, 1f), (gauges.Skill20.Value68, gauges.Interruption1C.Value68));
        aux->InterruptProgress.Value = -1f;
        s.Step(9000);
        Assert.Equal((1f, 0f), (gauges.Skill20.Value68, gauges.Interruption1C.Value68));
        aux->InterruptProgress.Value = 0.5f;
        s.Step(10);
        Assert.Equal(0.5f, gauges.Interruption1C.Value68);
        aux->InterruptProgress.Property.State = 0;
        s.Step(10);
        Assert.Equal(0f, gauges.Interruption1C.Value68);
        Assert.Empty(s.Rig.Said);
        EnbAllocations.None(300, () => s.Step(7));

        // How it ends, for two seconds; then whose the target is, once more, though nothing new has come.
        s.Reputation->Object.Property.State = 1;
        string?[] End(int state)
        {
            aux->InterruptState.Value = (EnbInterruptState)1;
            s.Step(10);
            s.Step(10);
            Assert.Equal(1, w.SkillState28);
            aux->InterruptState.Value = (EnbInterruptState)state;
            s.Step(10);
            string? told = s.Skill;
            Assert.Equal((state, state), (w.SkillState28, w.Gauges2C!.State38));
            float part = w.Gauges2C.Part3C;
            s.Step(1999);
            Assert.NotNull(w.Gauges2C);
            Assert.Equal(state == 3, part != w.Gauges2C.Part3C);
            Assert.Null(s.Faction);
            aux->InterruptState.Property.State = 0;
            s.Step(1);
            Assert.Equal((null, null, null, 0), (w.Gauges2C, w.SkillModel30, s.Skill, w.SkillState28));
            Assert.Equal(7, w.Gadgets64.Count);
            aux->InterruptState.Property.State = 2;
            aux->InterruptibleActivationTime.Value = s.Client.FrameTime + 10000;
            return [told, s.Faction];
        }
        Assert.Equal([["Interrupted!", ""], ["Interruption Failed!", ""], ["Skill Activated!", ""], ["Skill Deactivated", ""]], new[] { End(2), End(3), End(4), End(5) });
        Assert.Equal(-1, model.GetSubObjectBoneIndex(bars) is var on && on > 0 ? on : -1);
        aux->InterruptState.Value = (EnbInterruptState)1;
        s.Step(10);
        s.Step(10);
        gauges = w.Gauges2C!;
        Set(&aux->InterruptProgress, 0.9f);
        gauges.Interruption1C.Flags2C |= 0x100;
        gauges.Skill20.Flags2C |= 0x100;
        s.Step(8000);
        Assert.True(gauges.Skill20.Shown70 > 0.5f && gauges.Interruption1C.Shown70 > 0.5f);
        Assert.True(first != TextOf(gauges.Interruption1C.GetTooltip()) && second != TextOf(gauges.Skill20.GetTooltip()));
        gauges.Interruption1C.Flags2C &= ~0x100u;
        gauges.Skill20.Flags2C &= ~0x100u;
        aux->InterruptProgress.Property.State = 0;
        aux->InterruptState.Value = (EnbInterruptState)2;
        s.Step(10);
        aux->InterruptState.Value = (EnbInterruptState)1;
        aux->InterruptibleActivationTime.Value = s.Client.FrameTime + 10000;
        s.Step(1000);
        Assert.Same(gauges, w.Gauges2C);
        Assert.Equal((0f, 0f, s.Client.FrameTime), (gauges.Skill20.Value68, gauges.Skill20.Shown70, gauges.Start28));
        Assert.Equal((0f, 0f), (gauges.Interruption1C.Value68, gauges.Interruption1C.Shown70));
        Assert.Equal((first, second), (TextOf(gauges.Interruption1C.GetTooltip()), TextOf(gauges.Skill20.GetTooltip())));
        s.Step(3000);
        Assert.Same(gauges, w.Gauges2C);
        Assert.Equal("Hull Patch", s.Skill);
        aux->InterruptState.Value = (EnbInterruptState)2;
        s.Step(10);
        s.Step(2000);
        // An end without a start does nothing; a state nobody knows is asserted.
        s.Step(10);
        Assert.Null(w.Gauges2C);
        Assert.Empty(s.Rig.Said);
        aux->InterruptState.Value = (EnbInterruptState)6;
        s.Step(10);
        aux->InterruptState.Value = (EnbInterruptState)(-1);
        s.Step(10);
        Assert.Equal(["807", "807"], s.Rig.Said);
        s.Rig.Said.Clear();

        // Without a name and with an end that is over already.
        aux->InterruptibleAbilityName.Property.State = 0;
        aux->InterruptibleActivationTime.Value = 5;
        aux->InterruptState.Value = 0;
        s.Step(10);
        Assert.Null(w.Gauges2C); // 0 is nothing
        aux->InterruptState.Value = (EnbInterruptState)1;
        s.Step(10);
        Assert.Equal("Unknown Skill", s.Skill);
        Assert.Empty(s.Rig.Said);
        s.Step(10);
        Assert.Equal(["125"], s.Rig.Said);
        s.Rig.Said.Clear();
        aux->InterruptibleActivationTime.Value = s.Client.FrameTime + 100000;
        // Another target in the middle of it; and back, which covers a covered window, as in retail.
        var other = s.Seen(41, 0);
        w.SetTarget(other);
        Assert.Equal((null, null, null), (w.Gauges2C, w.SkillModel30, s.Skill));
        Assert.Empty(s.Rig.Said);
        aux->InterruptibleActivationTime.Property.State = 0;
        w.SetTarget(ship);
        Assert.Equal(0, w.Gauges2C!.End30);
        aux->InterruptibleActivationTime.Property.State = 2;
        Assert.Equal(["320", "332"], s.Rig.Said);
        Assert.NotNull(w.Gauges2C);
        Assert.Null(w.Cover80);
        s.Rig.Said.Clear();
        s.Drop(ship);
        Assert.Equal((null, null), (w.Gauges2C, w.SkillModel30));
        s.Drop(other);
        Assert.Empty(s.Rig.Said);
    });

    // The model of the gauges, a part of which throws.
    private sealed class Bars : EnbInterfaceElementRenderObj
    {
        public static string Fails = "";
        public static Bars? Last;
        public Bars() : base(2, 4) => Last = this;
        public override EnbRenderObjClass? GetSubObjectByName(ReadOnlySpan<char> name)
            => Fails.Length != 0 && name.StartsWith(Fails, StringComparison.OrdinalIgnoreCase) ? throw new InvalidOperationException(Fails) : base.GetSubObjectByName(name);
        public override void SetStaticSortLevel(int level)
        {
            if (Fails == "level") throw new InvalidOperationException(Fails);
            base.SetStaticSortLevel(level);
        }
    }

    private sealed class BarsProto : EnbPrototypeClass
    {
        public override string? GetName() => "tsi08c";
        public override int GetClassId() => 0;
        public override EnbRenderObjClass Create() => new Bars();
        public override void Destroy() { }
    }

    /// <summary>A part of the gauges cannot be made. Nothing of them is left, the window is not covered any more, and the next skill has them.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void A_skill_whose_gauges_cannot_be_made() => On(s =>
    {
        var w = s.Scanner;
        w.Open();
        var ship = s.Seen(40, 0);
        w.SetTarget(ship);
        var aux = ShipOf(ship);
        int gadgets = w.Gadgets64.Count, parts = w.ModelA0!.GetNumSubObjects();
        s.Rig.Assets.AddPrototype(new BarsProto());
        foreach (string fails in new[] { "inter_bar", "inter2_bar", "level" })
        {
            Set(&aux->InterruptState, (EnbInterruptState)1);
            Bars.Fails = fails;
            Assert.Throws<InvalidOperationException>(() => s.Step(10));
            Bars.Fails = "";
            Assert.Equal(0, Bars.Last!.RefCount);         // nobody has it any more
            Assert.Equal((null, null, null, 1), (w.SkillModel30, w.Gauges2C, w.Cover80, w.SkillState28));
            Assert.Equal((gadgets, parts), (w.Gadgets64.Count, w.ModelA0.GetNumSubObjects()));
            s.Step(10);
            Assert.Null(w.SkillModel30);
            aux->InterruptState.Value = (EnbInterruptState)4;
            s.Step(10);
            aux->InterruptState.Property.State = 0;
            s.Step(5000);
        }

        Set(&aux->InterruptState, (EnbInterruptState)1);
        s.Step(10);
        s.Step(10);
        Assert.True(w.Gauges2C is not null && w.SkillModel30 is not null);
        Assert.Equal((gadgets + 2, parts + 2), (w.Gadgets64.Count, w.ModelA0.GetNumSubObjects()));        // the bars, and the name of the skill
        w.SetTarget(null);
        s.Drop(ship);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_skill_without_the_model_of_its_gauges() => On(s =>
    {
        var w = s.Scanner;
        w.Open();
        var ship = s.Seen(40, 0);
        w.SetTarget(ship);
        s.Rig.Assets.AutoLoad = false; // so the model does not come
        for (int state = 1; state < 6; state++)
        {
            Set(&ShipOf(ship)->InterruptState, (EnbInterruptState)1);
            s.Step(10);
            Assert.Equal((1, null, null, null), (w.SkillState28, w.SkillModel30, w.Gauges2C, w.SkillText14));
            ShipOf(ship)->InterruptState.Value = (EnbInterruptState)state;
            s.Step(10);
            s.Step(5000);
            Assert.Equal(state, w.SkillState28);
        }
        s.Rig.Assets.AutoLoad = true;
        w.SetTarget(null);
        Assert.Equal(0, w.SkillState28);
        s.Drop(ship);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_gauges_by_themselves() => On(s =>
    {
        var layer = new EnbRenderLayer();
        layer.SetScene(s.View.GetScene());
        layer.SetCamera(s.View.GetUiCamera());
        var bars = EnbW3DAssetManager.Instance!.CreateRenderObj("tsi08c")!;
        var ship = s.Seen(40, 0);
        int before = s.Scanner.Gadgets64.Count;
        var gauges = new EnbInterruptGauges(bars, in layer, s.Scanner, ship, 3);
        Assert.Equal(before + 2, s.Scanner.Gadgets64.Count);
        Assert.EndsWith("inter_bar0", gauges.Interruption1C.Object30!.GetName(), StringComparison.OrdinalIgnoreCase);
        Assert.EndsWith("inter2_bar0", gauges.Skill20.Object30!.GetName(), StringComparison.OrdinalIgnoreCase);
        foreach (var gauge in new[] { gauges.Interruption1C, gauges.Skill20 })
        {
            Assert.Same(s.View.GetScene(), gauge.Layer38.Scene1C);
            Assert.Same(s.View.GetUiCamera(), gauge.Layer38.Camera20);
            Assert.Equal(3, gauge.Sort0C);
        }
        // No time at all for the skill: 0 of 0.
        (gauges.State38, gauges.Start28, gauges.End30) = (1, s.Client.FrameTime, s.Client.FrameTime);
        gauges.Step();
        Assert.Equal(["125"], s.Rig.Said);
        s.Rig.Said.Clear();
        Assert.Equal(0f, gauges.Part3C);
        // And one that is over already is whole.
        (gauges.Start28, gauges.End30) = (s.Client.FrameTime - 200, s.Client.FrameTime - 100);
        gauges.Step();
        Assert.Equal(1f, gauges.Part3C);
        // Who prepares it goes: nothing more.
        s.Drop(ship);
        Assert.Null(gauges.Target04);
        gauges.Progress40 = 1f;
        gauges.Step();
        Assert.Equal(0f, gauges.Interruption1C.Value68);
        gauges.LeaveWindow();
        Assert.Equal(before, s.Scanner.Gadgets64.Count);
        gauges.Destroy();
        bars.ReleaseRef();
        layer.Release();
        Assert.Empty(s.Rig.Said);
    });

    /// <summary>A thing that has no size of its own, with an emitter in it.</summary>
    private sealed class Cloud(EnbRenderObjClass emitter) : EnbRenderObjClass
    {
        private readonly EnbSphereClass _none = new() { Center = new Vector3(5f, 0f, 0f), Radius = 0f };
        public override int GetClassId() => 0;
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override int GetNumSubObjects() => 1;
        public override EnbRenderObjClass? GetSubObject(int index)
        {
            emitter.AddRef();
            return emitter;
        }
        public override ref readonly EnbSphereClass GetBoundingSphere() => ref _none;
        public override void GetObjectSphere(ref EnbSphereClass sphere) => sphere = _none;
        public override void GetObjectBox(ref EnbAABoxClass box) => box = new EnbAABoxClass { Center = _none.Center };
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void What_has_no_size_is_seen_by_its_particles() => On(s =>
    {
        static EnbParticleProperty<float> F(float start) => new() { Start = start };
        var emitter = new EnbParticleEmitterClass(200f, 20, new EnbSolidSphereRandomizer(40f), Vector3.Zero, new EnbSolidSphereRandomizer(1f), 0f, 0f,
            new EnbParticleProperty<Vector3> { Start = Vector3.One }, F(1f), F(1f), F(0f), 0f, F(0f), F(0f), Vector3.Zero, 100f, 0f, null, 0, 0, 0, false, 0, 0, null, false);
        emitter.Restart();
        s.Rig.Pass(500);
        emitter.Buffer!.OnFrameUpdate();
        s.Rig.Pass(500);
        emitter.Buffer.OnFrameUpdate();
        var particles = emitter.Buffer.GetBoundingSphere();
        Assert.True(particles.Radius > 1f, particles.Radius.ToString());
        var cloud = new Cloud(emitter);
        var thing = s.Seen(50, 0, cloud);
        s.Scanner.Open();
        s.Scanner.SetTarget(thing);
        s.Step(10);
        var picture = (EnbTargetSceneMonitor)s.Scanner.Monitors[1];
        var sphere = new EnbSphereClass { Center = new Vector3(5f, 0f, 0f), Radius = 0f };
        EnbTargetSceneMonitor.Grow(ref sphere, emitter.Buffer.GetBoundingSphere());
        Assert.True(sphere.Radius > particles.Radius * 0.99f);
        Assert.Equal(sphere.Radius * 1.8f, Vector3.Distance(EnbTargetMonitor.PlaceOf(picture.Camera08), sphere.Center), sphere.Radius * 0.001f);
        s.Scanner.SetTarget(null);
        s.Drop(thing);
        emitter.ReleaseRef();
        Assert.Empty(s.Rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_hundred_scanners_leave_nothing_behind() => On(s =>
    {
        var ship = s.Seen(40, 0);
        var other = s.Seen(41, 0);
        var aux = ShipOf(ship);
        Set(&aux->FactionIdentifier, "nobody");
        s.SetReaction(0, "nobody", 0f);
        Set(&aux->InterruptibleAbilityName, "Hull Patch");
        aux->InterruptibleActivationTime.Value = 1L << 40;
        aux->InterruptibleActivationTime.Property.State = 1;
        Set(&aux->InterruptState, (EnbInterruptState)1);
        var scene = (EnbClientUiView)s.View.GetScene()!;
        (int, int, uint, uint, uint, int, int, int, int) before = default;
        uint heard = EnbSignalMap.Game.Count;
        var stage = s.Scanner;
        for (int i = 0; i < 102; i++)
        {
            var w = s.Scanner = s.MakeScanner();
            var model = w.ModelA0!;
            model.AddRef();
            var verbs = w.Verbs19C!;
            w.Open();
            w.SetTarget(i % 2 == 0 ? ship : other);
            s.Step(20);
            s.Step(20);
            if (i % 3 == 0) w.SetTarget(i % 2 == 0 ? other : ship);
            s.View.UpdateView();
            if (i % 5 == 1) w.Close();
            if (i % 7 == 1) w.SetTarget(null);
            Stage.Free(w);
            Assert.Equal((1, 0u), (model.RefCount, (uint)verbs.Key));
            model.ReleaseRef();
            Assert.Equal(heard, EnbSignalMap.Game.Count);
            var now = (EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks(), EnbSignalMap.Interface.Count, EnbSignalMap.Game.Count, s.View.Dispatcher04.Count, s.View.Gadgets2C!.GroupCount,
                scene.RefCount, EnbManagedHandles.Live);
            if (i == 7) before = now;
            else if (i > 7) Assert.Equal(before, now);
        }
        s.Scanner = stage;
        Assert.Null(ship.FirstListener);
        Assert.Null(other.FirstListener);
        s.Drop(ship);
        s.Drop(other);
        Assert.All(s.Rig.Said, x => Assert.Contains(x, new[] { "320", "321", "332" })); // the reports of a target that prepares a skill already
    });
}
