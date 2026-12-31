using System.Text;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The row of the player's buffs (ui_buff.cpp) and what there are (buff_database.cpp), with the installed buffdef.ini and models.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbBuffWindowTests
{
    private sealed class View : EnbClientView;

    private sealed class Pointer : EnbMouseHandler
    {
        public float X = -1f, Y = -1f;
        public override void GetPosition(out float x, out float y) => (x, y) = (X, Y);
    }

    private sealed class Client : EnbSClient, IEnbInterfaceClient
    {
        IEnbInterfaceMouse IEnbInterfaceClient.Mouse1274 => null!; // the tooltip asks whether it moved
    }

    private sealed class Options : IEnbMainViewOptions
    {
        public bool GetBoolean(string name) => false;
        public float GetFloat(string name) => 100f;
    }

    private sealed class Stage : IDisposable
    {
        private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _soundBefore = EnbRslSoundSystem.LoadAudioResource;
        public readonly Rig Rig;
        public readonly List<string> Sounds = [];
        public readonly Client Client = new() { FrameTime = 1000, PlayerObjectId = 7 };
        public readonly View View;
        public readonly EnbClientGameObject Player;
        public readonly Pointer Mouse = new();
        public EnbBuffWindow Window;
        /// <summary>How often it was reported that a kind stands twice in buffdef.ini, when that was read: see <see cref="What_is_installed"/>.</summary>
        public int Twice;

        public Stage(Rig rig)
        {
            Rig = rig;
            EnbRslSoundSystem.LoadAudioResource = (name, _) =>
            {
                Sounds.Add(Encoding.Latin1.GetString(name[..name.IndexOf((byte)0)]));
                return null;
            };
            EnbInputHandlers.Mouse = Mouse; // the rig puts the one from before back
            EnbBuffDatabase.Forget();
            Client.LocalPlayer.Initialize(7);
            View = new View { Client4C = Client };
            View.InitializeClientViewRenderResources();
            Player = EnbClientGameObject.Create(Client, 1, 7);
            Client.AddGameObject(Player);
            Window = MakeWindow();
        }

        public EnbBuffWindow MakeWindow()
        {
            var layer = new EnbRenderLayer();
            layer.SetScene(View.GetScene());
            layer.SetCamera(View.GetUiCamera());
            var window = new EnbBuffWindow(View, in layer);
            layer.Release();
            window.Load();
            View.Attach(window);
            window.Open();
            return window;
        }

        public static void Free(EnbInterfaceWindow window)
        {
            window.SetView(null, false);
            window.Release();
        }

        public EnbAuxDataObject* List => &((EnbShipAuxData*)Player.AuxDataTree)->BuffArray;
        public EnbBuffAuxData* Buff(int place) => (EnbBuffAuxData*)List->Begin[place];

        /// <summary>The server tells of a place.</summary>
        public void Tell(int place, string type, long until = 0, bool permanent = false, string scrub = "")
        {
            var buff = Buff(place);
            Set(&buff->BuffType, type);
            Set(&buff->ScrubTypeName, scrub);
            buff->IsPermanent.Value = (byte)(permanent ? 1 : 0);
            buff->BuffRemovalTime.Value = until;
            buff->Object.Property.State = List->Property.State = 2;
        }

        public void Part(int place, int part, string from, string what, int amount, bool active = false, long until = 0)
        {
            var one = (EnbBuffElementAuxData*)Buff(place)->Elements.Begin[part];
            Set(&one->SourceEntity, from);
            Set(&one->SourceObject, what);
            one->Magnitude.Value = amount;
            one->IsActive.Value = (byte)(active ? 1 : 0);
            one->ExpirationTime.Value = until;
            Buff(place)->Object.Property.State = List->Property.State = 2;
        }

        /// <summary>A frame, after which nothing is new any more.</summary>
        public void Step(uint milliseconds = 10)
        {
            Rig.Pass(milliseconds);
            Client.FrameTime += milliseconds;
            var sort = new EnbLocalInterfaceSort(Window);
            try { Window.Step(); }
            finally { sort.Close(); }
            Twice += Rig.Said.RemoveAll(x => x == "78");
            List->Property.State = 1;
            for (int i = 0; i < 15; i++) Buff(i)->Object.Property.State = 1;
        }

        public string[] Took()
        {
            string[] sounds = [.. Sounds];
            Sounds.Clear();
            return sounds;
        }

        /// <summary>How much is seen of a picture.</summary>
        public static float Opacity(EnbRenderObjClass? robj)
        {
            if (robj is null) return -1f;
            var info = robj.GetMaterialInfo();
            if (!info.IsNull)
            {
                float seen = info.VertexMaterials[0]!.Material.Diffuse.W;
                info.ReleaseRef();
                return seen;
            }
            for (int i = 0; i < robj.GetNumSubObjects(); i++)
            {
                var sub = robj.GetSubObject(i);
                float seen = Opacity(sub);
                sub?.ReleaseRef();
                if (seen >= 0f) return seen;
            }
            return -1f;
        }

        public string There => string.Join(" ", Enumerable.Range(0, 15).Where(i => Window.Buffs[i] is not null));
        public bool Framed
        {
            get
            {
                var frame = Window.Mesh84.Model1C!.GetSubObjectByName("frame")!;
                bool hidden = frame.IsHidden();
                frame.ReleaseRef();
                return !hidden;
            }
        }

        public void Dispose()
        {
            Free(Window);
            Client.Destroy();
            Client.LocalPlayer.Destroy();
            View.ReleaseClientViewRenderResources();
            View.Destroy();
            EnbBuffDatabase.Forget();
            EnbRslSoundSystem.LoadAudioResource = _soundBefore;
        }
    }

    private static void Set(EnbAuxDataString* text, string to)
    {
        EnbRuntimeHeap.Free(text->Value);
        fixed (byte* p = Encoding.Latin1.GetBytes(to + "\0")) text->Value = EnbRuntimeHeap.StrDup(p);
    }

    private static string TextOf(byte* text) => text == null ? "" : Encoding.Latin1.GetString(EnbGadget.TextOf(text));

    private static EnbBuffInfo* Find(string name)
    {
        fixed (byte* p = Encoding.Latin1.GetBytes(name + "\0")) return EnbBuffDatabase.Find(p);
    }

    private static void On(Action<Stage> body) => Rig.With(rig =>
    {
        using var stage = new Stage(rig);
        rig.Said.Clear();
        stage.Took();
        body(stage);
    });

    // The names of the installed file, as the server gives them: a good one and a bad one whose models are there.
    internal static (string Good, string Bad) Kinds()
    {
        string? good = null, bad = null;
        foreach (string type in Types())
        {
            var info = Find(type);
            if (info->Good10) good ??= type;
            else bad ??= type;
        }
        return (good!, bad!);
    }

    private static List<string> Types()
    {
        var types = new List<string>();
        using var ini = new EnbIniClass();
        ini.LoadFile(EnbClientGameObject.Files!, "buffdef.ini");
        for (int i = 0; ini.FindSection(Encoding.Latin1.GetBytes("BUFF-" + i)) is { } section; i++)
        {
            var value = EnbIniClass.FindEntry(section, "BuffType"u8)!.Value;
            types.Add(Encoding.Latin1.GetString(value.Value));
        }
        return types;
    }

    // What the first section of that kind says.
    private static string Entry(string type, string entry)
    {
        using var ini = new EnbIniClass();
        ini.LoadFile(EnbClientGameObject.Files!, "buffdef.ini");
        var section = ini.FindSection(Encoding.Latin1.GetBytes("BUFF-" + Types().IndexOf(type)))!.Value;
        return EnbIniClass.FindEntry(section, Encoding.Latin1.GetBytes(entry)) is { } found ? Encoding.Latin1.GetString(found.Value) : "";
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void What_is_installed() => On(s =>
    {
        var model = s.Window.Mesh84.Model1C!;
        for (int i = 0; i < 15; i++) Assert.True(model.GetBoneIndex($"buff{i:00}") > 0, i.ToString());
        Assert.False(s.Framed && s.There.Length != 0);
        // client.exe asks for "fc_buff.ini" (00B7C11C); the installed client has the style of the number in "fa_buff.ini", which nothing names. So retail has no style for it, and nor has this one.
        using (var ini = new EnbIniClass())
        {
            Assert.False(ini.LoadFile(s.Rig.Files, "fc_buff.ini"));
            Assert.True(ini.LoadFile(s.Rig.Files, "fa_buff.ini"));
        }
        Assert.Null(EnbTextStyleManager.Instance!.FindStyle("BuffCount\0"u8));
        Assert.Empty(s.Rig.Said);
        var types = Types();
        Assert.Equal(types.Distinct().Count(), EnbBuffDatabase.Count);
        // One that stands there twice is told.
        Assert.Equal(Enumerable.Repeat("78", types.Count - types.Distinct().Count()), s.Rig.Said);
        s.Rig.Said.Clear();
        Assert.True(types.Count > 20, types.Count.ToString());
        var missing = new List<string>();
        foreach (string type in types.Distinct())
        {
            var info = Find(type);
            Assert.Equal(type, TextOf(info->Key00));
            Assert.Equal((Entry(type, "BuffToolTip"), Entry(type, "BuffAltToolTip")), (TextOf(info->Text08), TextOf(info->LongText0C)));
            Assert.NotEqual(0, info->Text08[0]);
            var robj = EnbW3DAssetManager.Instance!.CreateRenderObj(TextOf(info->Model04));
            if (robj is null) missing.Add(type + " " + TextOf(info->Model04));
            robj?.ReleaseRef();
        }
        Assert.Equal([], missing);
        Assert.True(Find("no such buff") == null);
        Assert.True(Find(types[0].ToUpperInvariant() == types[0] ? types[0].ToLowerInvariant() : types[0].ToUpperInvariant()) == null);
        Assert.Equal(2, s.Window.Layer74);
        Assert.Empty(s.Rig.Said);
    });

    /// <summary>Of a file that says little: what is not said, a file that is not there, and nothing left of it.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void A_file_that_says_little() => On(s =>
    {
        var files = EnbClientGameObject.Files;
        EnbBuffDatabase.Forget();
        try
        {
            EnbClientGameObject.Files = new EnbIniTestDocs.TextFiles("[BUFF-0]\r\nBuffType=One\r\nBuffAsset=a\r\nBuffToolTip=short\r\nBuffAltToolTip=" + new string('l', 300) + "\r\n[BUFF-1]\r\nBuffType=Two\r\nIsGoodBuff=TRUE\r\n");
            Assert.Equal((2, false, true), (EnbBuffDatabase.Count, Find("One")->Good10, Find("Two")->Good10));
            EnbBuffDatabase.Forget();
            uint used = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
            for (int i = 0; i < 10; i++)
            {
                Assert.Equal(2, EnbBuffDatabase.Count);
                EnbBuffDatabase.Forget();
            }
            Assert.Equal(used, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
            Assert.Empty(s.Rig.Said);
            EnbClientGameObject.Files = new Nothing();
            Assert.Equal(0, EnbBuffDatabase.Count);
            Assert.Equal([$"{0x2F}"], s.Rig.Said);
            s.Rig.Said.Clear();
        }
        finally
        {
            EnbClientGameObject.Files = files;
            EnbBuffDatabase.Forget();
        }
    });

    private sealed class Nothing : IEnbFileFactory
    {
        public IEnbFileClass? GetFile(string name) => null;
        public void ReturnFile(IEnbFileClass file) { }
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void They_come_and_go() => On(s =>
    {
        var (good, bad) = Kinds();
        s.Step();
        Assert.False(s.Framed);
        s.Tell(0, good, until: 60000);
        s.Tell(14, bad, permanent: true, scrub: "Virus");
        s.Step();
        Assert.Equal("0 14", s.There);
        Assert.True(s.Framed);
        Assert.Equal(["click1c.wav", "cost.wav"], s.Took());
        var model = s.Window.Mesh84.Model1C!;
        var first = s.Window.Buffs[0]!;
        var last = s.Window.Buffs[14]!;
        Assert.Equal((model.GetBoneIndex("buff00"), model.GetBoneIndex("buff14")), (model.GetSubObjectBoneIndex(first.Object30!), model.GetSubObjectBoneIndex(last.Object30!)));
        Assert.Equal((2, true), (s.Window.Gadgets64.Count, s.Window.Open7C));
        Assert.Equal((10u * 0.001f, 1f), (Stage.Opacity(first.Object30), Stage.Opacity(last.Object30))); // it flashes up; one without an end is there at once
        Assert.StartsWith(TextOf(Find(good)->Text08), TextOf(first.GetTooltip()));
        Assert.EndsWith("(Virus)", TextOf(last.GetTooltip()));
        // Nothing new: they stay what they are, whatever the data say.
        s.Buff(0)->BuffRemovalTime.Value = 1;
        s.Step();
        Assert.Equal(60000, first.State88.Until18);
        Assert.Empty(s.Took());
        // The same kind: the same picture. A later end is told, an earlier one is not.
        s.Tell(0, good, until: 70000);
        s.Step();
        Assert.Same(first, s.Window.Buffs[0]);
        Assert.Equal(["click1c.wav"], s.Took());
        s.Tell(0, good, until: 50000);
        s.Step();
        Assert.Equal(50000, first.State88.Until18);
        Assert.Empty(s.Took());
        // The list is new, but not this place.
        s.Tell(0, good, until: 90000);
        s.Buff(0)->Object.Property.State = 1;
        s.Step();
        Assert.Equal(50000, first.State88.Until18);
        // This place is new, but not the list.
        s.Tell(0, good, until: 90000);
        s.List->Property.State = 1;
        s.Step();
        Assert.Equal(50000, first.State88.Until18);
        // Another kind.
        s.Tell(0, bad, until: 50000);
        s.Step();
        Assert.NotSame(first, s.Window.Buffs[0]);
        Assert.Equal(["cost.wav"], s.Took());
        Assert.Equal(2, s.Window.Gadgets64.Count);
        // The server takes one away.
        var gone = last.Object30!;
        gone.AddRef();
        s.Tell(14, "", permanent: true);
        s.Step();
        Assert.Equal(("0", true), (s.There, s.Window.Open7C));
        Assert.Equal(1, gone.RefCount); // nor is it on the model any more
        gone.ReleaseRef();
        s.Tell(13, "", permanent: true);
        s.Step();
        Assert.Equal("0", s.There);
        // Time does: at its end it is still there, a millisecond later it goes; the frame one frame after it.
        s.Step(50000 - s.Client.FrameTime);
        Assert.Equal("0", s.There);
        s.Step(1);
        Assert.Equal(("", true), (s.There, s.Framed));
        s.Step(1);
        Assert.False(s.Framed);
        Assert.Equal(0, s.Window.Gadgets64.Count);
        // One that has ended is not made; one that ends now is.
        s.Took();
        s.Tell(1, good, until: s.Client.FrameTime + 9);
        s.Tell(2, good, until: s.Client.FrameTime + 10);
        s.Step();
        Assert.Equal("2", s.There);
        Assert.Equal(["click1c.wav"], s.Took());
        // Two of one kind: each has a look of its own.
        s.Tell(5, good, permanent: true);
        s.Tell(6, good, until: 1L << 40);
        s.Step();
        Assert.Equal((1f, 10u * 0.001f), (Stage.Opacity(s.Window.Buffs[5]!.Object30), Stage.Opacity(s.Window.Buffs[6]!.Object30)));
        s.Tell(5, "");
        s.Tell(6, "");
        s.Step();
        // What the file does not have, and what has no model.
        Assert.Empty(s.Rig.Said);
        s.Tell(3, "no such buff", permanent: true);
        s.Step();
        Assert.Equal(["133"], s.Rig.Said);
        s.Rig.Said.Clear();
        byte* named = Find(good)->Model04;
        fixed (byte* none = "no_such_model\0"u8)
        {
            Find(good)->Model04 = none;
            s.Tell(3, good, permanent: true);
            s.Step();
            Find(good)->Model04 = named;
        }
        Assert.Equal("139", s.Rig.Said[^1]);
        s.Rig.Said.Clear();
        Assert.Equal(("", true), (s.There, s.Window.Open7C));
        s.Window.Client40 = null;
        s.Tell(3, good, permanent: true);
        s.Step();
        Assert.Equal("", s.There);
        s.Window.Client40 = s.Client;
        Assert.Empty(s.Rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void What_gives_it() => On(s =>
    {
        var (good, _) = Kinds();
        s.Tell(4, good, until: 60000);
        s.Part(4, 0, "Bogeril", "10%", 10);
        s.Part(4, 2, "", "25%", 25, until: 5);
        s.Part(4, 3, "Jenquai", "5%", 5, active: true);
        s.Step();
        var buff = s.Window.Buffs[4]!;
        Assert.Equal("3", Rig.TextOf(buff.Count));
        Assert.EndsWith("\n +Jenquai: 5%\n  (unknown): 25%\n  Bogeril: 10%", TextOf(buff.GetTooltip()));
        Assert.Equal((5L, 25), (buff.State88.Sources20.First[1].Until20, buff.State88.Sources20.First[1].Value28));
        Assert.Equal(["click1c.wav"], s.Took());
        // One more: it is told.
        s.Part(4, 4, "Progen", "1%", 1);
        s.Step();
        Assert.Equal("4", Rig.TextOf(buff.Count));
        Assert.Equal(["click1c.wav"], s.Took());
        Assert.Empty(s.Rig.Said);
        // An amount that nothing gives, and the other way round.
        s.Part(4, 4, "Progen", "", 1);
        s.Part(4, 0, "Bogeril", "10%", 0);
        s.Step();
        Assert.Equal(["205", "205"], s.Rig.Said);
        Assert.Equal(3, buff.State88.Sources20.Count);
        s.Rig.Said.Clear();
        var parts = &s.Buff(4)->Elements;
        parts->End--;
        s.Buff(4)->Object.Property.State = s.List->Property.State = 2;
        s.Step();
        parts->End++;
        Assert.Equal("197", s.Rig.Said[0]);
        s.Rig.Said.Clear();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_click_shows_more() => On(s =>
    {
        string? kind = Types().FirstOrDefault(t => Find(t)->LongText0C[0] != 0);
        Assert.NotNull(kind);
        s.Tell(0, kind!, permanent: true);
        s.Step();
        var buff = s.Window.Buffs[0]!;
        string shorter = TextOf(buff.GetTooltip()), longer = TextOf(Find(kind!)->LongText0C);
        buff.GetBox(out var box);
        float x = (box.Center.X + 320f) / 640f, y = (240f - box.Center.Y) / 480f;
        Assert.True(buff.HitTest(x, y));
        (s.Mouse.X, s.Mouse.Y) = (x, y);
        s.Step();
        Assert.Equal((false, shorter), (buff.LongText84, TextOf(buff.GetTooltip())));
        var tooltip = s.View.Tooltip30!;
        var options = EnbInterfaceTooltip.Options;
        EnbInterfaceTooltip.Options = new Options();
        buff.Flags2C |= 4;
        s.View.Gadgets2C!.UnderMouse3C.PushBack(buff);
        for (int i = 0; i < 3; i++) tooltip.Update();
        Assert.Equal((buff, false), (tooltip.Gadget04, tooltip.IsShown)); // its time has not come
        buff.Pressed64 = true;
        s.Step();
        tooltip.Update();
        Assert.True(tooltip.IsShown);
        EnbInterfaceTooltip.Options = options;
        s.View.Gadgets2C.UnderMouse3C.Erase(0, 1);
        Assert.Equal((true, longer, false), (buff.LongText84, TextOf(buff.GetTooltip()), buff.Pressed64));
        s.Step();
        Assert.True(buff.LongText84);
        (s.Mouse.X, s.Mouse.Y) = (y + 0.5f, x + 0.5f);
        s.Step();
        Assert.Equal((false, shorter), (buff.LongText84, TextOf(buff.GetTooltip())));
        Assert.Empty(s.Rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_frame_makes_nothing_and_a_hundred_windows_leave_nothing() => On(s =>
    {
        var (good, bad) = Kinds();
        s.Tell(0, good, permanent: true);
        s.Tell(1, bad, until: 1L << 40);
        s.Tell(2, bad, until: 20000); // it pulses
        s.Step();
        s.Step();
        EnbAllocations.None(300, () => s.Step(7));
        s.Took();
        var stage = s.Window;
        var scene = (EnbClientUiView)s.View.GetScene()!;
        (int, int, int, uint, int, int, int, int, uint) before = default;
        for (int i = 0; i < 102; i++)
        {
            var w = s.Window = s.MakeWindow();
            var model = w.Mesh84.Model1C!;
            model.AddRef();
            s.Tell(0, good, permanent: true, scrub: "A name that is longer than any room in the string itself");
            s.Part(0, 1, "Someone with a long name, too, to be sure", "and a long thing that gives it", 3);
            s.Tell(9, bad, permanent: true);
            var frame = model.GetSubObjectByName("frame")!;
            int held = frame.RefCount;
            s.Step(1);
            Assert.Equal(held, frame.RefCount);
            frame.ReleaseRef();
            Assert.Equal("0 9", s.There);
            Assert.Equal(2, w.Mesh84.Chain20.Count());
            if (i % 2 == 0)
            {
                s.Tell(9, "");
                s.Step(1);
                Assert.Equal(1, w.Mesh84.Chain20.Count());
            }
            if (i % 3 == 0) w.Close();
            if (i % 3 == 1) w.Open();
            Stage.Free(w);
            Assert.Equal(1, model.RefCount);
            model.ReleaseRef();
            Assert.Equal(1, EnbInterfaceLayoutMap.Instance!.Files.Find("fc_buff.ini")!.UseCount);
            var now = (EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, EnbRuntimeHeap.LiveOfThread, EnbSignalMap.Interface.Count, s.View.Dispatcher04.Count, s.View.Gadgets2C!.GroupCount, scene.RefCount, EnbManagedHandles.Live, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
            if (i == 7) before = now;
            else if (i > 7) Assert.Equal(before, now);
        }
        s.Window = stage;
        Assert.Empty(s.Rig.Said);
    });
}
