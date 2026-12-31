using System.Numerics;
using System.Text;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using Xunit.Abstractions;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;
using W = EnbNext.Engine.EnbAvatarPurchaseInterface;

namespace EnbNext.Net7.Tests;

/// <summary>The station's window for the looks of the player (ui_avatar_cust.cpp 0054B7B0), with the installed model, texts, persons and palettes.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbAvatarPurchaseInterfaceTests : IDisposable
{
    private readonly ITestOutputHelper _output;
    private readonly IEnbInputHost? _host = EnbInputHandlers.Host;
    private readonly EnbMouseHandler? _mouse = EnbInputHandlers.Mouse;
    private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _sounds = EnbRslSoundSystem.LoadAudioResource;
    private readonly EnbPersonalityManager? _personalities = EnbPersonalityManager.Current;
    private readonly EnbReadFiles _read = new();

    public EnbAvatarPurchaseInterfaceTests(ITestOutputHelper output)
    {
        _output = output;
        EnbInputHandlers.Host = new EnbInputGadgetTests.Window();
        EnbInputGadget.ActiveUI = null;
    }

    public void Dispose()
    {
        EnbGadget.StickyLeft = EnbGadget.StickyRight = null;
        EnbInputHandlers.Host = _host;
        EnbInputHandlers.Mouse = _mouse;
        EnbInputGadget.ActiveUI = null;
        EnbRslSoundSystem.LoadAudioResource = _sounds;
        EnbPersonalityManager.Current = _personalities;
        _read.Dispose();
    }

    private sealed class Pointer : EnbMouseHandler
    {
        private float _x, _y;
        public override void GetPosition(out float x, out float y) => (x, y) = (_x, _y);
        public override void SetPosition(float x, float y) => (_x, _y) = (x, y);
    }

    /// <summary>The question of the view, answered by its name as retail's is.</summary>
    private sealed class Question : IEnbViewQuestion
    {
        public string Name = "", Text = "";
        public int Answer, Closed;
        public bool Open7C { get; set; }
        public void Ask(ReadOnlySpan<byte> kind, ReadOnlySpan<byte> text, int width)
        {
            Name = Encoding.Latin1.GetString(kind[..^1]);
            Text = (text.IsEmpty ? "" : Encoding.Latin1.GetString(text[..^1])) + "|" + width;
            Open7C = true;
        }
        public int TakeAnswer(ReadOnlySpan<byte> kind) => Encoding.Latin1.GetString(kind[..^1]) == Name ? Answer : 0;
        public void Close()
        {
            (Open7C, Answer, Name) = (false, 0, "");
            Closed++;
        }
    }

    private const string ClickSound = "Login_Mouse_Click 2", BeepSound = "ButtonClick02.wav 2";

    private sealed class Stage : IEnbStationShop, IDisposable
    {
        public readonly Rig Rig;
        public readonly EnbItemsTestWorld World;
        public readonly EnbUiView View;
        public readonly Question Question = new();
        public readonly List<string> Sounds = [], Calls = [];
        public readonly List<byte[]> Taken = [];
        public W Window = null!;
        public EnbEnvironmentMap Map = new();
        public EnbClientAvatarData Looks;
        public bool NoLooks;
        private readonly bool _inGame = EnbW3DAssetManager.Instance!.Dx8!.InGame;

        public EnbRenderObjClass Model => Window.Mesh84.Model1C!;
        public EnbClientAvatarObject Person => Window.PersonBC!;
        public byte[] Data => Person.AvatarData.Bytes;
        public EnbShipPip Pip => Window.PipB8!;

        public EnbEnvironmentMap? Mirror1338 => Map;
        public EnbClientAvatarData? PlayerLooks => NoLooks ? null : Looks;
        public void ShowBackground(bool on) => Calls.Add(on ? "background" : "no background");
        public void TakeLooks(EnbClientAvatarData looks)
        {
            Calls.Add("looks");
            Taken.Add((byte[])looks.Bytes.Clone());
        }
        public void CloseInterface()
        {
            Calls.Add("closed");
            Leave();
        }

        // As the station's view does it (0069F8F0, case 0xE): made, loaded (it opens itself then), attached, shown; the view keeps the reference until the window closes (0069F440).
        public void Come()
        {
            var layer = new EnbRenderLayer();
            layer.SetScene(View.GetScene());
            layer.SetCamera(View.GetUiCamera());
            Window = new W(View, in layer, this);
            layer.Release();
            Window.Load();
            View.Attach(Window);
            Window.SetView(View, true);
        }

        public void Leave()
        {
            Window.SetView(null, false);
            Window.Release();
            Window = null!;
        }

        public Stage(Rig rig, EnbItemsTestWorld world, EnbUiView view, int race, int profession, int gender, Action<EnbClientAvatarData>? change)
        {
            (Rig, World, View) = (rig, world, view);
            view.Object34 = Question;
            EnbReadFiles.Looks = null;
            EnbPersonalityManager.SetCurrent(new EnbPersonalityManager(rig.Files)); // the start of the client makes it
            Looks = EnbClientAvatarData.CreateDefault(race, profession, gender);
            change?.Invoke(Looks);
            EnbInputHandlers.Mouse = new Pointer();
            EnbRslSoundSystem.LoadAudioResource = (sound, priority) =>
            {
                int end = sound.IndexOf((byte)0);
                Sounds.Add(Encoding.Latin1.GetString(end < 0 ? sound : sound[..end]) + " " + priority);
                return null;
            };
            SetMoney(1000000);
            Come();
        }

        public void Dispose()
        {
            if (Window is not null) Leave();
            View.Object34 = null;
            Map.Destroy();
            Looks.Release();
            EnbW3DAssetManager.Instance!.Dx8!.InGame = _inGame;
        }

        public void SetMoney(ulong value)
        {
            var money = &((EnbLocalPlayerAuxData*)World.Tree)->Money;
            money->Value = value;
            money->Property.Vt->FinalizeIncomingUpdate(&money->Property, &money->Property);
        }

        /// <summary>The packet 0x83. Each price is a bit of its own: the cost says what has changed.</summary>
        public void Begin(Func<int, int>? price = null)
        {
            EnbAvatarCustomizeData prices;
            EnbAvatarCustomizeData.Construct(&prices);
            for (int i = 0; i < EnbAvatarCustomizeData.Count; i++) prices.Values[i] = price?.Invoke(i) ?? 1 << i;
            ((IEnbServerAvatarLooks)Window).Start(&prices);
        }

        public void Frame(uint time = 50)
        {
            Rig.Pass(time);
            View.UpdateView();
            View.Render(true);
        }

        public void Do(int action, string sound = BeepSound)
        {
            Sounds.Clear();
            Assert.True(Window.OnAction(action));
            Assert.Equal([sound], Sounds);
        }

        public void Pull(in EnbLooksField field, float x, float y, bool press = true)
        {
            var gadget = (EnbMovingButtonGadget)field.Gadget00!;
            gadget.GetBox(out var box);
            float sx = box.Center.X + (x * 2 - 1) * box.Extent.X, sy = box.Center.Y + (y * 2 - 1) * box.Extent.Y;
            EnbInputHandlers.Mouse!.SetPosition((sx + 320f) / 640f, (240f - sy) / 480f);
            if (press) gadget.Pressed64 = true;
            else gadget.Held65 = true;
            Frame();
            Assert.False(gadget.Pressed64 || gadget.Held65);
        }

        public Vector2 Of(in EnbLooksField field)
        {
            field.Gadget00!.GetBox(out var box);
            Model.ValidateTransform();
            Model.UpdateSubObjectTransforms();
            field.Puller04!.ValidateTransform();
            var at = field.Puller04.Transform;
            return new Vector2((at.M14 - box.Center.X + box.Extent.X) / (box.Extent.X * 2), (at.M24 - box.Center.Y + box.Extent.Y) / (box.Extent.Y * 2));
        }

        public EnbInterfaceTextElementRenderObj Text(string name) => EnbAttachedTexts.Instance!.Get(Encoding.ASCII.GetBytes(name + "\0"), Model);
        public string Words(string name) => Rig.TextOf(Text(name + "_buy_avatar00")).TrimEnd();
        public Vector3 Colour(int at) => new(BitConverter.ToSingle(Data, at), BitConverter.ToSingle(Data, at + 4), BitConverter.ToSingle(Data, at + 8));
        public int Int(int at) => BitConverter.ToInt32(Data, at);
        /// <summary>What was reported, but for the line 0x87A: a movement picked at random that the installed files do not have.</summary>
        public IEnumerable<string> Told => Rig.Said.Where(x => x != "2170");
    }

    private static void With(Action<Stage> body, int race = 1, int profession = 1, int gender = 0, Action<EnbClientAvatarData>? change = null) => EnbSlotWindowTests.With((rig, world, view) =>
    {
        using var stage = new Stage(rig, world, view, race, profession, gender, change);
        body(stage);
    });

    private static void Near(Vector2 expected, Vector2 actual, float within = 2e-3f) => Assert.True((expected - actual).Length() <= within, $"{expected} expected, {actual}");

    // As client.exe has them (00B7A324, 00B7A394, 00B7A40C).
    private static readonly string[] Parts = ("head_tab body_tab turn turn_left turn_right zoom_in zoom_out pan pan_up pan_down pan_left pan_right review_change cancel "
        + "hair_left hair_right beard_left beard_right tattoo_left tattoo_right eye_left eye_right ear_left ear_right hair_color p_eye_color p_skin_color scale_in scale_out "
        + "shirt_style_lef shirt_style_rig pant_style_left pant_style_righ p_shirt_color s_shirt_color p_pant_color s_pant_color metal00 metal01 metal02").Split(' ');
    private static readonly string[] HeadTexts = "style hair_title beard details glasses ear hair_color eye_color skin_color acc_title".Split(' ');
    private static readonly string[] BodyTexts = "shirt_style pant_style cloth_title p_shirt_color s_shirt_color p_pant_color s_pant_color metals".Split(' ');
    private static EnbUiButtonGadget[] All(W w) => [.. w.Buttons1CC!, .. w.Head204!, .. w.Body240!];
    private static EnbUiButtonGadget Button(W w, string part) => All(w)[Array.IndexOf(Parts, part)];
    private static string Lit(W w)
    {
        Assert.All(All(w), g => Assert.Equal((g.Flags2C & 0x800) != 0, g.Flash20.Present));
        return string.Join(",", Parts.Where((_, i) => All(w)[i].Flash20.Present));
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void Every_part_and_every_text_is_in_the_installed_model() => With(s =>
    {
        var w = s.Window;
        var all = All(w);
        Assert.Equal(40, all.Length);
        for (int i = 0; i < all.Length; i++)
        {
            var part = s.Model.GetSubObjectByName(Parts[i])!;
            Assert.Same(part, all[i].Object30);
            part.ReleaseRef();
            Assert.Equal((0x55u, 3u), (all[i].EventMask10, all[i].Looks60));
        }
        Assert.True(w.HeadField308.Gadget00 is not null && w.HeadField308.Puller04 is not null && w.ColourField31C.Gadget00 is not null && w.ColourField31C.Puller04 is not null);
        Assert.Equal(43, w.Gadgets64.Count);
        foreach (string text in HeadTexts.Concat(BodyTexts).Concat(["title", "credits", "cost"]))
            Assert.NotNull(EnbAttachedTexts.Instance!.Peek(s.Model)!.Find(Encoding.ASCII.GetBytes(text + "_buy_avatar00\0")));
        foreach (string name in (string[])["turn_down", "turn_up"])
        {
            var part = s.Model.GetSubObjectByName(name);
            part?.ReleaseRef();
            _output.WriteLine(name + (part is null ? " is not in the installed model" : " is there"));
            Assert.True(part?.IsHidden() ?? true);
        }
        Assert.Equal(["background"], s.Calls);
        Assert.Equal([(10, 0)], s.World.StationActions);
        Assert.False(EnbW3DAssetManager.Instance!.Dx8!.InGame);
        Assert.True(w.Open7C);
        Assert.Same(s.Person, s.Pip.Object54);
        Assert.NotSame(s.Looks, s.Person.AvatarData);
        Assert.Equal(s.Looks.Bytes, s.Data);
        Assert.Equal(new Vector3(0.3f, 0.75f, 0.8f), w.Tattoo30C);
        Assert.Equal("Old Hand", s.Words("title"));
        Assert.Equal("Credits: 1,000,000", s.Words("credits"));
        Assert.Empty(s.Told);
    }, change: looks =>
    {
        BitConverter.TryWriteBytes(looks.Bytes.AsSpan(0x30), 0.3f);
        BitConverter.TryWriteBytes(looks.Bytes.AsSpan(0x34), 0.25f);
        BitConverter.TryWriteBytes(looks.Bytes.AsSpan(0x38), 0.8f);
        looks.Bytes.AsSpan(0xD4, 0x28).Clear();
        "Old"u8.CopyTo(looks.Bytes.AsSpan(0xD4));
        "Hand"u8.CopyTo(looks.Bytes.AsSpan(0xE8));
    });

    private sealed class Recorder : IEnbInputAction
    {
        public readonly List<int> Ids = [];
        public bool Do(int id)
        {
            Ids.Add(id);
            return true;
        }
    }

    /// <summary>Each gadget's own event, asked of another taker: the actions are 1 to 0xE, 0x10 to 0x1E and 0x20 to 0x2A, that of the person and those of the two fields.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void Each_gadget_has_the_number_of_its_action() => With(s =>
    {
        var w = s.Window;
        var (keys, taker) = (new EnbInputDispatcher(), new Recorder());
        w.Gadgets64.Hide(s.View.Dispatcher04, w.Local78);
        w.Gadgets64.Show(keys, taker, w.Local78);
        EnbGadget[] all = [.. All(w), s.Pip, w.HeadField308.Gadget00!, w.ColourField31C.Gadget00!];
        foreach (var gadget in all)
        {
            var e = new EnbInputEvent { Key = (ushort)gadget.GetNumber() };
            Assert.True(keys.Dispatch(in e));
        }
        Assert.Equal([.. Enumerable.Range(W.ActionHead, w.Buttons1CC!.Length), .. Enumerable.Range(W.ActionHair, w.Head204!.Length), .. Enumerable.Range(W.ActionShirt, w.Body240!.Length), 0x2C, 0x2E, 0x2F], taker.Ids);
        w.Gadgets64.Hide(keys, w.Local78);
        keys.Destroy();
        w.Gadgets64.Show(s.View.Dispatcher04, w, w.Local78);
        Assert.Empty(s.Told);
    });

    // What the clothes and the skin look like: the materials that 0080FCE0 gives their colour.
    private static string Dyed(EnbRenderObjClass? from)
    {
        if (from is null) return "";
        string all = "";
        if (from.GetClassId() != 0)
        {
            for (int i = 0; i < from.GetNumSubObjects(); i++)
            {
                var part = from.GetSubObject(i)!;
                all += Dyed(part);
                part.ReleaseRef();
            }
            return all;
        }
        var info = from.GetMaterialInfo();
        if (info.IsNull) return "";
        for (int i = 0; i < info.VertexMaterials.Count; i++)
            if (info.VertexMaterials[i] is { } material && material.Name.StartsWith('~')) all += from.GetName() + " " + material.Name + material.Material.Diffuse + material.Material.Ambient + "\n";
        info.ReleaseRef();
        return all;
    }

    /// <summary>00780810 after each change: what is drawn has the colours of the looks at once.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void The_person_wears_what_was_picked_at_once() => With(s =>
    {
        string last = "";
        void Wears(string what, bool another = true)
        {
            string now = Dyed(s.Person.F2BC) + Dyed(s.Person.F2B8);
            s.Person.ApplyShipColours(s.Map);
            Assert.True(now == Dyed(s.Person.F2BC) + Dyed(s.Person.F2B8), what + " is not worn");
            if (another) Assert.True(now != last, what + " changes nothing");
            Assert.Contains("~", now);
            last = now;
        }
        Wears("the looks he came with");
        s.Begin();
        s.Do(W.ActionBodyColour);
        s.Pull(in s.Window.ColourField31C, 0.3f, 0.7f);
        Wears("the colour of the shirt");
        s.Do(W.ActionMetal + 1);
        Wears("a metal");
        s.Do(W.ActionShirt + 1);
        Wears("another shirt");
        s.Do(W.ActionHead, ClickSound);
        s.Do(W.ActionSkinColour);
        s.Pull(in s.Window.ColourField31C, 0.8f, 0.2f);
        Wears("the skin");
        s.Do(W.ActionHair + 1);
        Wears("another hair", another: false);
        Assert.Empty(s.Told);
    }, change: looks => BitConverter.TryWriteBytes(looks.Bytes.AsSpan(0x64), 0.111f));

    /// <summary>00550550 counts by itself: a tattoo that is only made larger costs.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void A_tattoo_that_only_grows_costs() => With(s =>
    {
        var w = s.Window;
        s.Begin();
        s.Do(W.ActionHead, ClickSound);
        for (int i = 0; i <= w.Tattoos370.Count20 && w.MostSize318 <= 1f; i++) s.Do(W.ActionTattoo + 1);
        Assert.True(w.MostSize318 > 1f);
        s.Data.CopyTo(w.BeforeC0!.Bytes, 0);
        s.Do(W.ActionEars + 1);
        s.Do(W.ActionEars);
        Assert.Equal(0, w.Cost388);
        EnbGadget.StickyLeft = Button(w, "scale_out");
        s.Frame();
        Assert.Equal(1 << 5, w.Cost388);
    });

    /// <summary>+0x214: with another page the person begins a new movement in the next frame.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void With_another_page_he_begins_anew() => With(s =>
    {
        Assert.Equal(1, s.Person.F214);
        s.Begin();
        foreach (int page in (int[])[W.ActionHead, W.ActionBody])
        {
            s.Person.F214 = 0;
            s.Do(page, ClickSound);
            Assert.Equal(1, s.Person.F214);
            s.Person.F214 = 0;
            s.Do(page, ClickSound);
            Assert.Equal(0, s.Person.F214); // the same page
        }
    });

    /// <summary>The window is moved: the metals go with it in the same frame.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void The_metals_go_with_the_window() => With(s =>
    {
        s.Begin();
        s.Frame();
        var metal = Button(s.Window, "metal01").Object30!;
        metal.ValidateTransform();
        var before = metal.Transform;
        var to = s.Model.Transform;
        to.M14 += 40f;
        s.Model.SetTransform(in to);
        s.Window.Step();
        var after = metal.Transform;
        Assert.Equal((before.M14 + 40f, before.M24), (after.M14, after.M24));
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void Until_the_prices_are_there_nothing_can_be_done() => With(s =>
    {
        s.Frame();
        s.Sounds.Clear();
        byte[] before = (byte[])s.Data.Clone();
        for (int action = 0; action < 0x40; action++) Assert.True(s.Window.OnAction(action));
        Assert.Empty(s.Sounds);
        Assert.Equal(["background"], s.Calls);
        Assert.Equal(W.PageBody, s.Window.PageB0);
        Assert.Equal(before, s.Data);
        Assert.False(s.Question.Open7C);
        s.Begin();
        Assert.False(s.Window.OnAction(0) || s.Window.OnAction(4) || s.Window.OnAction(0xF) || s.Window.OnAction(0x1D) || s.Window.OnAction(0x2B) || s.Window.OnAction(0x2C) || s.Window.OnAction(0x2E) || s.Window.OnAction(0x2F));
        s.Do(W.ActionCancel, ClickSound);
        Assert.Equal(["background", "closed", "no background"], s.Calls);
        // Without looks there is nothing to show, and nothing falls.
        s.NoLooks = true;
        s.Come();
        s.Begin();
        s.Frame();
        Assert.False(s.Window.OnAction(W.ActionCancel));
        Assert.Null(s.Window.PipB8);
        s.Leave();
        Assert.Empty(s.Told);
    });

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(0)]
    [InlineData(1)]
    public void Each_page_shows_what_belongs_to_it(int gender) => With(s =>
    {
        var w = s.Window;
        s.Begin();
        static string Seen(EnbUiButtonGadget?[] all) => string.Concat(all.Select(g => g!.IsEnabled() != g.Object30!.IsHidden() ? g.IsEnabled() ? '1' : '0' : '?'));
        static bool Up(in EnbLooksField f)
        {
            bool on = f.Gadget00!.IsEnabled();
            Assert.Equal((!on, !on), (f.Puller04!.IsHidden(), ((EnbMovingButtonGadget)f.Gadget00).Object30!.IsHidden()));
            return on;
        }
        void Is(int page, string head, string body, bool headField, string lit)
        {
            Assert.Equal((page, head, body, headField, true), (w.PageB0, Seen(w.Head204), Seen(w.Body240), Up(in w.HeadField308), Up(in w.ColourField31C)));
            Assert.Equal(lit, Lit(w));
            foreach (string text in HeadTexts) Assert.Equal(page != 1 || text == "beard" && gender == 1, s.Text(text + "_buy_avatar00").IsHidden());
            foreach (string text in BodyTexts) Assert.Equal(page != 2, s.Text(text + "_buy_avatar00").IsHidden());
            Assert.Equal((page == 1, page == 1 ? s.Pip.NearestB0 : s.Pip.FarthestAC, page == 1 ? 1 : 0), (s.Pip.NearDC, s.Pip.DistanceB4, s.Person.F231));
            var frame = s.Model.GetSubObjectByName("FRAME_COLOR")!;
            frame.ReleaseRef();
            Assert.False(frame.IsHidden());
        }
        string none15 = new('0', 15), none11 = new('0', 11), all11 = new('1', 11);
        Assert.All(w.Buttons1CC, b => Assert.True(b!.IsEnabled()));
        Is(2, none15, all11, false, "body_tab,p_shirt_color");
        var (movable, scale) = s.Person.AvatarData.GetFacialFeature();
        string head = (gender == 1 ? "1100" : "1111") + "111111111" + (scale > 1 ? "11" : "00");
        s.Do(W.ActionHead, ClickSound);
        Is(1, head, none11, movable, "head_tab,hair_color");
        s.Do(W.ActionSkinColour);
        Assert.Equal("head_tab,p_skin_color", Lit(w));
        s.Do(W.ActionHead, ClickSound); // the same page: the colour stays
        Is(1, head, none11, movable, "head_tab,p_skin_color");
        s.Do(W.ActionBody, ClickSound);
        Is(2, none15, all11, false, "body_tab,p_shirt_color");
        s.Do(W.ActionBodyColour + 3);
        Assert.Equal((6, "body_tab,s_pant_color"), (w.Colour358, Lit(w)));
        // Picked again, the first colour of the clothes begins its flash anew; another one goes on.
        var flash = Button(w, "s_pant_color").Flash20.Object4;
        s.Do(W.ActionBodyColour + 3);
        Assert.Same(flash, Button(w, "s_pant_color").Flash20.Object4);
        s.Do(W.ActionBodyColour);
        flash = Button(w, "p_shirt_color").Flash20.Object4;
        s.Do(W.ActionBodyColour);
        Assert.NotSame(flash, Button(w, "p_shirt_color").Flash20.Object4);
        Assert.Empty(s.Told);
    }, gender: gender);

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(2, 0)]
    public void The_arrows_change_the_parts_and_the_cost(int race, int gender) => With(s =>
    {
        var w = s.Window;
        s.Begin();
        s.Do(W.ActionHead, ClickSound);
        void Round(int action, int at, int count, int price, bool noNone = false)
        {
            sbyte Now() => (sbyte)s.Data[at];
            int first = Now();
            HashSet<int> seen = [];
            Assert.True(count > 1, $"{action:X}: {count}");
            for (int i = 0; i <= count + 1; i++)
            {
                int before = Now();
                s.Do(action + 1);
                Assert.Equal(before == count ? noNone ? 1 : 0 : before + 1, Now());
                Assert.Same(s.Person, s.Pip.Object54);
                if (Now() != first) Assert.Equal(1 << price, w.Cost388);
                else if (price != 5) Assert.Equal(0, w.Cost388);
                seen.Add(Now());
            }
            Assert.Equal(count + (noNone ? 0 : 1), seen.Count);
            while (Now() != first) s.Do(action + 1);
            s.Do(action);
            Assert.Equal(first == (noNone ? 1 : 0) ? count : first - 1, Now());
            s.Do(action + 1);
            Assert.Equal(first, Now());
        }
        Round(W.ActionHair, 0x25, w.Hair368.Count20, 0, gender == 1);
        if (gender == 0) Round(W.ActionBeard, 0x28, w.Beards36C.Count20, 1);
        Round(W.ActionGoggles, 0x27, w.Goggles374.Count20, 6);
        Round(W.ActionEars, 0x26, w.Ears378.Count20, 7);
        s.Do(W.ActionBody, ClickSound);
        foreach (var (action, at, price) in ((int, int, int)[])[(W.ActionShirt, 0x22, 8), (W.ActionTrousers, 0x23, 11)])
        {
            int other = s.Data[at ^ 1];
            var body = s.Person.F2BC;
            Assert.Equal(0, s.Data[at]);
            List<int> seen = [];
            for (int i = 0; i < 6; i++)
            {
                s.Do(i < 3 ? action + 1 : action);
                seen.Add(s.Data[at]);
                Assert.Equal(s.Data[at] == 0 ? 0 : 1 << price, w.Cost388);
            }
            Assert.Equal([1, 2, 0, 2, 1, 0], seen);
            Assert.Equal(other, s.Data[at ^ 1]);
            Assert.NotSame(body, s.Person.F2BC);
        }
        s.Do(W.ActionHead, ClickSound);
        Round(W.ActionTattoo, 0x2D, w.Tattoos370.Count20, 5);
        s.Frame();
        Assert.Empty(s.Told);
    }, race, 1, gender);

    private static Vector3 ColourAt(string palette, float x, float y)
    {
        var texture = EnbW3DAssetManager.Instance!.GetTexture(palette, 0, 0, true)!;
        if (!texture.Loaded) texture.LoadForeground();
        var surface = texture.GetSurfaceLevel(0);
        var (_, width, height) = surface.GetDescription();
        var colour = surface.GetPixel((int)(width * x), (int)(height * y));
        surface.ReleaseRef();
        texture.ReleaseRef();
        return colour;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void A_colour_is_picked_on_its_palette_and_costs() => With(s =>
    {
        var w = s.Window;
        s.Begin();
        int[] at = [0x3C, 0x54, 0x60, 0x6C, 0x78, 0x84, 0x90], price = [2, 4, 3, 9, 10, 12, 13];
        static string Palette(int i) => i == 2 ? "fa_skin_color.tga" : "fa_avatar_color.tga";
        Assert.All(w.Places320, p => Assert.Equal(new Vector2(0.5f), p));
        s.Do(W.ActionHead, ClickSound);
        long cost = 0;
        for (int i = 0; i < 7; i++)
        {
            if (i == 3) s.Do(W.ActionBody, ClickSound);
            s.Do(i < 3 ? W.ActionHairColour + i : W.ActionBodyColour + i - 3);
            Assert.Equal(i, w.Colour358);
            Assert.Contains(Palette(i)[..^4].ToUpperInvariant(), ((EnbMovingButtonGadget)w.ColourField31C.Gadget00!).GetTexture()!.Name.ToUpperInvariant());
            Near(new Vector2(0.5f), s.Of(in w.ColourField31C));
            var before = Enumerable.Range(0, 7).Select(k => s.Colour(at[k])).ToArray();
            s.Pull(in w.ColourField31C, 0.3f + i * 0.05f, 0.7f - i * 0.03f);
            var place = w.Places320[i];
            Near(new Vector2(0.3f + i * 0.05f, 0.7f - i * 0.03f), place);
            Near(place, s.Of(in w.ColourField31C));
            Assert.Equal(ColourAt(Palette(i), place.X, 1f - place.Y), s.Colour(at[i]));
            Assert.NotEqual(before[i], s.Colour(at[i]));
            for (int k = 0; k < 7; k++) if (k != i) Assert.Equal(before[k], s.Colour(at[k]));
            Assert.Equal(cost += 1 << price[i], w.Cost388);
            if (i >= 3) Assert.Equal((-1, -1), (w.Metal35C, s.Int(0x9C + (i - 3) * 4)));
        }
        // Beside the palette: its edge, less a hundredth. Held on, and then not begun on it.
        s.Pull(in w.ColourField31C, -3f, 9f, press: false);
        Assert.Equal(new Vector2(0.01f, 0.99f), w.Places320[6]);
        s.Pull(in w.ColourField31C, 1.5f, -0.5f, press: false);
        Assert.Equal(new Vector2(0.99f, 0.01f), w.Places320[6]);
        s.Frame();
        Assert.Equal("Cost: " + cost.ToString("N0", System.Globalization.CultureInfo.InvariantCulture), s.Words("cost"));
        s.Pull(in w.ColourField31C, 0.5f, 0.5f, press: false);
        Assert.Equal(new Vector2(0.99f, 0.01f), w.Places320[6]);
        // A colour picked again stands where it was left.
        s.Do(W.ActionBodyColour + 1);
        Near(w.Places320[4], s.Of(in w.ColourField31C));
        for (int m = 0; m < 3; m++)
        {
            s.Do(W.ActionMetal + m);
            Assert.Equal((m, m), (w.Metal35C, s.Int(0xA0)));
        }
        Assert.Equal((-1, -1, -1), (s.Int(0x9C), s.Int(0xA4), s.Int(0xA8)));
        s.Do(W.ActionBodyColour);
        Assert.Equal(-1, w.Metal35C);
        s.Do(W.ActionBodyColour + 1);
        Assert.Equal(2, w.Metal35C);
        // On the page of the head there are no metals.
        s.Do(W.ActionHead, ClickSound);
        s.Do(W.ActionMetal);
        Assert.Equal((2, 2), (w.Metal35C, s.Int(0xA0)));
        Assert.Empty(s.Told);
    });

    /// <summary>008494C0: the same metal is no change, whatever colour lies under it; a person's colour is another one from 0.0001 on, one of the clothes always; the place of a tattoo counts only if there was one.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void What_counts_as_a_change() => With(s =>
    {
        var w = s.Window;
        s.Begin();
        s.Do(W.ActionMetal + 1);
        Assert.Equal(0, w.Cost388);
        void Give(int at, float value) => BitConverter.TryWriteBytes(s.Data.AsSpan(at), value);
        void Is(int cost)
        {
            s.Window.OnAction(W.ActionShirt);
            s.Window.OnAction(W.ActionShirt + 1);
            Assert.Equal(cost, w.Cost388);
        }
        Give(0x6C, 0.123f);
        Is(0); // the shirt has the metal it had
        s.Do(W.ActionMetal);
        Assert.Equal(1 << 9, w.Cost388);
        s.Do(W.ActionMetal + 1);
        Assert.Equal(0, w.Cost388);
        // A metal on a colour that stays is one.
        s.Do(W.ActionBodyColour + 1);
        int metal = s.Int(0xA0);
        s.Do(W.ActionMetal + (metal + 1) % 3);
        Assert.Equal(1 << 10, w.Cost388);
        BitConverter.TryWriteBytes(s.Data.AsSpan(0xA0), metal);
        Is(0);
        float hair = BitConverter.ToSingle(s.Data, 0x44), trousers = BitConverter.ToSingle(s.Data, 0x8C);
        Give(0x44, hair + 0.00005f);
        Is(0);
        Give(0x44, hair + 0.0002f);
        Is(1 << 2);
        Give(0x44, hair);
        Give(0x8C, trousers + 0.00005f);
        Is(1 << 12);
        Give(0x8C, trousers);
        Give(0x38, 0.9f);
        Is(0); // he had no tattoo
        w.BeforeC0!.Bytes[0x2D] = s.Data[0x2D] = 1;
        Is(1 << 5);
        s.Data[0x2D] = 2;
        Give(0x38, BitConverter.ToSingle(w.BeforeC0.Bytes, 0x38));
        Is(1 << 5);
        Assert.Empty(s.Told);
        // A change that costs nothing is reported.
        s.Begin(_ => 0);
        Is(0);
        Assert.Equal("52", s.Told.Distinct().Single());
    }, change: looks =>
    {
        looks.Bytes[0x2D] = 0;
        BitConverter.TryWriteBytes(looks.Bytes.AsSpan(0x9C), 1);
    });

    // What the installed avatardef.ini says of a tattoo.
    private static (bool Movable, int Scale) InTheFile(int tattoo)
    {
        var ini = EnbRenderStateListStore.ReadIni(EnbClientGameObject.Files!, "avatardef.ini")!;
        if (!ini.TryGetSection($"FacialFeature-{tattoo:00}", out var section)) return (false, 1);
        return (section.TryGetValue("Movable", out string? movable) && (movable == "1" || movable.Equals("true", StringComparison.OrdinalIgnoreCase)), section.TryGetValue("Scale", out string? scale) ? int.Parse(scale) : 1);
    }

    /// <summary>The 25 of Net-7, of which avatardef.ini says nothing: in this window they are moved and sized as the first one, as net7proxy.exe has it; forward, back, and round.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void The_tattoos_of_Net7_are_moved_and_sized() => With(s =>
    {
        var w = s.Window;
        s.Begin();
        s.Do(W.ActionHead, ClickSound);
        var (smaller, larger) = (Button(w, "scale_in"), Button(w, "scale_out"));
        Assert.Equal((true, 16), InTheFile(1));
        Assert.Equal((false, 1), InTheFile(10));
        Assert.Equal(34, w.Tattoos370.Count20); // and none
        void Step(bool on, int to)
        {
            s.Do(W.ActionTattoo + (on ? 1 : 0));
            Assert.Equal(to, s.Data[0x2D]); // which is sent and kept
            var (movable, scale) = InTheFile(to < 10 ? to : 1);
            bool sized = scale > 1;
            Assert.Equal(((float)scale, movable, movable, sized, sized), (w.MostSize318, w.HeadField308.Gadget00!.IsEnabled(), !w.HeadField308.Puller04!.IsHidden(), smaller.IsEnabled() && !smaller.Object30!.IsHidden(), larger.IsEnabled() && !larger.Object30!.IsHidden()));
        }

        while (s.Data[0x2D] != 9) s.Do(W.ActionTattoo + 1);
        Step(true, 10);
        s.Pull(in w.HeadField308, 0.8f, 0.3f);
        w.Tattoo30C.Z = 3f;
        // Place and size go along from one to the next.
        void Stays()
        {
            Near(new Vector2(0.8f, 0.3f), new Vector2(w.Tattoo30C.X, w.Tattoo30C.Y));
            Assert.Equal(3f, w.Tattoo30C.Z);
            Assert.Equal(new Vector3(w.Tattoo30C.X, 1f - w.Tattoo30C.Y, 3f), s.Colour(0x30));
        }

        for (int i = 11; i < 35; i++)
        {
            Step(true, i);
            Stays();
        }
        for (int i = 33; i >= 10; i--)
        {
            Step(false, i);
            Stays();
        }
        Step(false, 9);
        Step(true, 10);
        for (int i = 11; i < 35; i++) Step(true, i);
        Step(true, 0);
        Step(false, 34);
        // The larger one, held, goes on to what the first one can have.
        EnbGadget.StickyLeft = larger;
        for (int i = 0; i < 300 && larger.IsEnabled(); i++) s.Frame();
        EnbGadget.StickyLeft = null;
        Assert.Equal((16f, (byte)34), (w.Tattoo30C.Z, s.Data[0x2D]));
        Assert.Empty(s.Told);
    });

    /// <summary>He comes with one of them, at its place and as large as it is; and it is sent as it is.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void He_comes_with_a_tattoo_of_Net7() => With(s =>
    {
        var w = s.Window;
        s.Begin(_ => 7);
        s.Do(W.ActionHead, ClickSound);
        Assert.Equal((16f, 5f), (w.MostSize318, w.Tattoo30C.Z));
        Near(new Vector2(0.2f, 0.7f), new Vector2(w.Tattoo30C.X, w.Tattoo30C.Y));
        s.Do(W.ActionHair + 1);
        s.SetMoney(100);
        s.Frame();
        s.Do(W.ActionBuy, ClickSound);
        s.Frame();
        s.Question.Answer = 1;
        s.Frame();
        byte[] sent = Assert.Single(s.World.SentLooks);
        Assert.Equal((byte)21, sent[0x2D]);
        Assert.Equal(5f, BitConverter.ToSingle(sent, 0x38));
    }, change: looks =>
    {
        looks.Bytes[0x2D] = 21;
        BitConverter.TryWriteBytes(looks.Bytes.AsSpan(0x30), 0.2f);
        BitConverter.TryWriteBytes(looks.Bytes.AsSpan(0x34), 0.3f);
        BitConverter.TryWriteBytes(looks.Bytes.AsSpan(0x38), 5f);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_tattoo_is_moved_and_sized() => With(s =>
    {
        var w = s.Window;
        s.Begin();
        s.Do(W.ActionHead, ClickSound);
        var (smaller, larger) = (Button(w, "scale_in"), Button(w, "scale_out"));
        static bool Up(EnbUiButtonGadget g) => g.IsEnabled() && !g.Object30!.IsHidden();
        int fixedOne = -1, grown = -1;
        for (int i = 0; i <= w.Tattoos370.Count20; i++)
        {
            s.Do(W.ActionTattoo + 1);
            var (movable, scale) = InTheFile(s.Data[0x2D] < 10 ? s.Data[0x2D] : 1);
            Assert.Equal(((float)scale, movable, scale > 1, scale > 1), (w.MostSize318, w.HeadField308.Gadget00!.IsEnabled(), Up(smaller), Up(larger)));
            Assert.Equal(!movable, w.HeadField308.Puller04!.IsHidden());
            if (!movable) fixedOne = s.Data[0x2D];
            else if (scale > 1) grown = s.Data[0x2D];
        }
        Assert.True(fixedOne >= 0 && grown >= 0);
        void To(int tattoo)
        {
            while (s.Data[0x2D] != tattoo) s.Do(W.ActionTattoo + 1);
        }
        To(grown);
        s.Pull(in w.HeadField308, 0.8f, 0.3f);
        Near(new Vector2(0.8f, 0.3f), new Vector2(w.Tattoo30C.X, w.Tattoo30C.Y));
        Near(new Vector2(0.8f, 0.3f), s.Of(in w.HeadField308), 0.012f);
        Assert.Equal(new Vector3(w.Tattoo30C.X, 1f - w.Tattoo30C.Y, w.Tattoo30C.Z), s.Colour(0x30));
        Assert.Equal(1 << 5, w.Cost388);

        // The two buttons, held: a thirtieth in each frame, down to a half and up to the most.
        float size = w.Tattoo30C.Z;
        EnbGadget.StickyLeft = larger;
        s.Frame();
        Assert.Equal(size + size / 30f, w.Tattoo30C.Z, 5);
        Assert.Equal(w.Tattoo30C.Z, s.Colour(0x30).Z);
        for (int i = 0; i < 200 && larger.IsEnabled(); i++) s.Frame();
        Assert.Equal((w.MostSize318, false, true, (EnbGadget?)null), (w.Tattoo30C.Z, larger.IsEnabled(), smaller.IsEnabled(), EnbGadget.StickyLeft));
        EnbGadget.StickyRight = smaller;
        s.Frame();
        Assert.Equal(w.MostSize318 - w.MostSize318 / 30f, w.Tattoo30C.Z, 5);
        Assert.True(larger.IsEnabled());
        for (int i = 0; i < 200 && smaller.IsEnabled(); i++) s.Frame();
        Assert.Equal((0.5f, true, false), (w.Tattoo30C.Z, larger.IsEnabled(), smaller.IsEnabled()));
        EnbGadget.StickyLeft = larger;
        EnbGadget.StickyRight = null;
        s.Frame();
        Assert.True(smaller.IsEnabled());
        EnbGadget.StickyLeft = null;

        // One that cannot be moved goes to the middle; a size that is too much is cut.
        To(fixedOne);
        Assert.Equal(new Vector2(0.5f), new Vector2(w.Tattoo30C.X, w.Tattoo30C.Y));
        w.Tattoo30C.Z = 99f;
        s.Do(W.ActionTattoo + 1);
        Assert.Equal(w.MostSize318 > 1f ? w.MostSize318 : 1f, w.Tattoo30C.Z);
        // One that does not grow has its own size.
        do
        {
            w.Tattoo30C.Z = 0.6f;
            s.Do(W.ActionTattoo + 1);
            Assert.Equal(w.MostSize318 > 1f ? 0.6f : 1f, w.Tattoo30C.Z);
        }
        while (w.MostSize318 > 1f);
        // On the page of the body its buttons do nothing.
        s.Do(W.ActionBody, ClickSound);
        size = w.Tattoo30C.Z;
        EnbGadget.StickyLeft = smaller;
        s.Frame();
        EnbGadget.StickyLeft = null;
        Assert.Equal(size, w.Tattoo30C.Z);
        Assert.Empty(s.Told);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void He_is_asked_before_he_buys() => With(s =>
    {
        var w = s.Window;
        s.Begin(i => i == 0 ? 12345 : 7);
        void Asked(string name, string text)
        {
            s.Do(W.ActionBuy, ClickSound);
            Assert.Equal((name, text), (s.Question.Name, s.Question.Text));
            s.Frame();
            Assert.True(w.Asks361);
            Assert.All(All(w), g => Assert.False(g.IsEnabled()));
            Assert.False(s.Pip.IsEnabled() || w.ColourField31C.Gadget00!.IsEnabled() || w.HeadField308.Gadget00!.IsEnabled());
            s.Sounds.Clear();
            Assert.False(w.OnAction(W.ActionHair + 1) || w.OnAction(W.ActionCancel));
            Assert.Empty(s.Sounds);
        }
        void Answer(int answer)
        {
            int closed = s.Question.Closed;
            s.Question.Answer = answer;
            s.Frame();
            Assert.Equal((closed + 1, false), (s.Question.Closed, s.Question.Open7C));
        }
        void Ready()
        {
            s.Frame();
            Assert.False(w.Asks361);
            Assert.All(All(w), g => Assert.True(g.IsEnabled()));
            Assert.True(s.Pip.IsEnabled() && w.ColourField31C.Gadget00!.IsEnabled() && w.HeadField308.Gadget00!.IsEnabled());
            Assert.Equal("body_tab,p_shirt_color", Lit(w));
        }
        Asked("NO_CHANGES", "|320");
        Answer(1);
        Ready();
        s.Do(W.ActionHair + 1);
        s.SetMoney(12344);
        s.Frame();
        Assert.Equal(("Credits: 12,344", "Cost: 12,345"), (s.Words("credits"), s.Words("cost")));
        Asked("NEED_FUNDS", "|320");
        Answer(1);
        Ready();
        s.SetMoney(12345);
        s.Frame();
        Asked("AVATAR_CONFIRMATION", "Total changes cost 12345 credits. Proceed with update?|320");
        Answer(2);
        Ready();
        Assert.Empty(s.World.SentLooks);
        Assert.Equal(["background"], s.Calls);
        Asked("AVATAR_CONFIRMATION", "Total changes cost 12345 credits. Proceed with update?|320");
        byte[] looks = (byte[])s.Data.Clone();
        Answer(1);
        Assert.Equal(["background", "looks", "closed", "no background"], s.Calls);
        Assert.Equal(looks, Assert.Single(s.World.SentLooks));
        Assert.Equal(looks, Assert.Single(s.Taken));
        Assert.NotEqual(s.Looks.Bytes[0x25], looks[0x25]);
        Assert.Null(s.Window);
        s.Frame();
        Assert.Empty(s.Told);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_buttons_turn_the_eye_and_the_metals_turn_themselves() => With(s =>
    {
        var w = s.Window;
        s.Begin();
        (string Button, Func<EnbShipPip, float> Of, float Value)[] all =
        [
            ("turn_right", p => p.TurnB8.X, 2f), ("turn_left", p => p.TurnB8.X, -2f), ("pan_right", p => p.MoveC0.X, -0.75f), ("pan_left", p => p.MoveC0.X, 0.75f),
            ("pan_up", p => p.MoveC0.Y, -0.75f), ("pan_down", p => p.MoveC0.Y, 0.75f), ("zoom_in", p => p.ZoomC8, -1f), ("zoom_out", p => p.ZoomC8, 1f),
        ];
        bool left = false;
        foreach (var (button, of, value) in all)
        {
            if (left = !left) EnbGadget.StickyLeft = Button(w, button);
            else EnbGadget.StickyRight = Button(w, button);
            s.Frame();
            Assert.Equal(value, of(s.Pip));
            EnbGadget.StickyLeft = EnbGadget.StickyRight = null;
            s.Frame();
            Assert.Equal((Vector2.Zero, Vector2.Zero, 0f), (s.Pip.TurnB8, s.Pip.MoveC0, s.Pip.ZoomC8));
        }
        s.Do(W.ActionPan);
        var rest = s.Pip.OffsetCC;
        s.Pip.MoveOffset(1f, 1f);
        Assert.NotEqual(rest, s.Pip.OffsetCC);
        s.Do(W.ActionPan);
        Assert.Equal(rest, s.Pip.OffsetCC);
        s.Pip.Zoom(-1f);
        Assert.NotEqual(s.Pip.FarthestAC, s.Pip.DistanceB4);
        s.Do(W.ActionTurn);
        Assert.Equal(s.Pip.FarthestAC, s.Pip.DistanceB4);

        EnbRenderObjClass[] metals = [.. Enumerable.Range(0, 3).Select(i => Button(w, "metal0" + i).Object30!)];
        Vector3 Place(int i)
        {
            metals[i].ValidateTransform();
            return new Vector3(metals[i].Transform.M14, metals[i].Transform.M24, metals[i].Transform.M34);
        }
        Vector3[] places = [Place(0), Place(1), Place(2)];
        float Angle(int i) => MathF.Atan2(-w.Turned26C[i].M13, w.Turned26C[i].M11);
        for (int chosen = -1; chosen < 3; chosen++)
        {
            if (chosen >= 0) s.Do(W.ActionMetal + chosen);
            else w.Metal35C = -1;
            float[] from = [Angle(0), Angle(1), Angle(2)];
            s.Frame(100);
            for (int i = 0; i < 3; i++)
            {
                Assert.Equal(i == chosen ? 0.2f : 0.03f, MathF.Abs(Angle(i) - from[i]), 4);
                Assert.True((places[i] - Place(i)).Length() < 1e-3f);
                Assert.Equal((w.Turned26C[i].M11, w.Turned26C[i].M13, w.Turned26C[i].M31), (metals[i].Transform.M11, metals[i].Transform.M13, metals[i].Transform.M31));
            }
        }
        // A puller that is moved puts every part back where the model has it: the metals stay as they are turned.
        s.Pull(in w.ColourField31C, 0.4f, 0.4f);
        s.Model.UpdateSubObjectTransforms();
        for (int i = 0; i < 3; i++)
        {
            Place(i);
            Assert.Equal(w.Turned26C[i].M11, metals[i].Transform.M11, 4);
        }
        // What shines on one turns with it.
        var lit = Button(w, "metal01");
        lit.StartFlash(false, null);
        s.Frame(100);
        Place(1);
        Assert.Equal((metals[1].Transform.M11, metals[1].Transform.M13), (lit.Flash20.Object4!.Transform.M11, lit.Flash20.Object4.Transform.M13));
        var shine = lit.Flash20.Object4.Transform;
        Assert.True((places[1] - new Vector3(shine.M14, shine.M24, shine.M34)).Length() < 1e-3f, $"{places[1]} {shine.M14} {shine.M24} {shine.M34}");
        lit.StopFlash();
        // On the page of the head they stand still.
        s.Do(W.ActionHead, ClickSound);
        float still = Angle(1);
        s.Frame(100);
        Assert.Equal(still, Angle(1));
        Assert.Empty(s.Told);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_sound_when_the_mouse_comes_onto_a_button() => With(s =>
    {
        var w = s.Window;
        s.Begin();
        var all = All(w);
        for (int i = 0; i < all.Length; i++)
        {
            s.Sounds.Clear();
            all[i].StopFlash();
            all[i].StartFlash(false, null);
            Assert.Empty(s.Sounds); // the mouse is not on it
            all[i].StopFlash();
            all[i].Flags2C |= 4;
            all[i].StartFlash(false, null);
            Assert.Equal(Parts[i] is "head_tab" or "body_tab" or "review_change" or "cancel" ? ["Login_Mouse_Over_Buttons 2"] : [], s.Sounds);
            all[i].StopFlash();
            all[i].Flags2C &= ~4u;
        }
        var e = new EnbFlashingGadgetEvent();
        EnbSignalMap.Interface.Emit(0, null, ref e);
        Assert.Equal([$"{0x8A6}"], s.Told);
    });

    private static long Of(Action a)
    {
        long before = GC.GetAllocatedBytesForCurrentThread();
        a();
        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void A_frame_makes_nothing_and_what_a_change_makes() => With(s =>
    {
        s.Begin();
        ulong money = 1000;
        for (int page = 2; page >= 1; page--)
        {
            s.Do(page, ClickSound);
            for (int i = 0; i < 60; i++) s.Frame();
            HashSet<Vector3> head = [];
            int zero = 0;
            long others = 0;
            for (int i = 0; i < 300; i++)
            {
                if (i % 50 == 0) s.SetMoney(money += 1234); // it changes during play too
                long made = Of(() => s.Frame());
                if (made == 0) zero++;
                others += made;
                var at = s.Person.F2BC!.GetBoneTransform("K_HEAD");
                head.Add(new Vector3(at.M14, at.M24, at.M34));
            }
            _output.WriteLine($"page {page}: {zero} of 300 frames make nothing, the others {others} bytes; the head was at {head.Count} places");
            Assert.True(head.Count > 30, head.Count + " places");
            Assert.True(zero >= 270, zero + " frames without a byte"); // the others begin a movement of the person's own
        }
        long Again(int action)
        {
            s.Window.OnAction(action);
            s.Window.OnAction(action);
            return Of(() => s.Window.OnAction(action));
        }
        string text = $"hair {Again(W.ActionHair)}, goggles {Again(W.ActionGoggles)}, a tattoo {Again(W.ActionTattoo)}, a colour ";
        s.Pull(in s.Window.ColourField31C, 0.2f, 0.2f);
        s.Pull(in s.Window.ColourField31C, 0.3f, 0.2f, false);
        text += $"{Of(() => s.Pull(in s.Window.ColourField31C, 0.4f, 0.3f, false))}, a page {Of(() => s.Window.OnAction(W.ActionBody))}, a shirt {Again(W.ActionShirt)}, a metal {Again(W.ActionMetal)}";
        for (int i = 0; i < 3; i++)
        {
            s.Leave();
            text += $", opened {Of(s.Come)}";
            s.Begin();
        }
        _output.WriteLine(text);
    }, 2, 0);

    [InstalledRetailFact(windowsOnly: true)]
    public void Opened_and_closed_a_hundred_times_it_leaves_nothing_behind() => With(s =>
    {
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        void Round(int i)
        {
            s.Leave();
            s.Come();
            if (i % 5 == 4) return; // one goes before the server has said anything
            s.Begin();
            if (i % 10 != 0) return;
            foreach (int action in (int[])[W.ActionHead, W.ActionHair, W.ActionBeard, W.ActionTattoo, W.ActionGoggles, W.ActionEars, W.ActionSkinColour, W.ActionBody, W.ActionShirt, W.ActionTrousers, W.ActionBodyColour + 1, W.ActionMetal, W.ActionBuy])
                Assert.True(s.Window.OnAction(action));
            s.Frame();
            s.Question.Answer = 2;
            s.Frame();
        }
        // What the loader's thread is still at is let through first.
        void Settle()
        {
            var (last, same) = ((heap->GetUsedBlocks(), EnbManagedHandles.Live), 0);
            for (int i = 0; i < 400 && same < 12; i++)
            {
                Thread.Sleep(5);
                s.Frame();
                var now = (heap->GetUsedBlocks(), EnbManagedHandles.Live);
                same = now == last ? same + 1 : 0;
                last = now;
            }
        }
        // A movement that is met for the first time stays, and which one comes is chance. What a round leaves behind it leaves in every hundred: one of them has to leave nothing.
        List<(long Blocks, int Handles)> left = [];
        for (int i = 0; i < 30; i++) Round(i);
        for (int hundred = 0; hundred < 6 && !left.Contains((0, 0)); hundred++)
        {
            Settle();
            uint blocks = heap->GetUsedBlocks();
            int handles = EnbManagedHandles.Live;
            for (int i = 0; i < 100; i++) Round(i);
            Settle();
            left.Add(((long)heap->GetUsedBlocks() - blocks, EnbManagedHandles.Live - handles));
        }
        _output.WriteLine("a hundred left " + string.Join(", ", left));
        Assert.Contains((0L, 0), left);
        Assert.Empty(s.Told);
    });

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(W.ActionHead)]
    [InlineData(W.ActionBody)]
    public void Closed_it_lets_everything_go(int page) => With(s =>
    {
        s.Begin();
        s.Do(page, ClickSound);
        s.Do(page == W.ActionHead ? W.ActionHair : W.ActionMetal);
        s.Frame();
        var w = s.Window;
        var (model, person, pip) = (s.Model, s.Person, s.Pip);
        EnbRenderObjClass[] parts = [.. All(w).Select(g => g.Object30!), .. new[] { w.HeadField308, w.ColourField31C }.SelectMany(f => new[] { ((EnbMovingButtonGadget)f.Gadget00!).Object30!, f.Puller04! })];
        foreach (var part in parts) part.AddRef();
        model.AddRef();
        person.AddRef();
        int texts = EnbAttachedTexts.Instance!.Count, slots = EnbSignalMap.Interface.SlotCount(0);
        int Uses() => EnbInterfaceLayoutMap.Instance!.Files.Find("fa_buy_avatar00.ini") is { } entry ? entry.UseCount : 0;
        int uses = Uses();
        Assert.True(uses > 0);
        s.Leave();
        Assert.True(EnbW3DAssetManager.Instance!.Dx8!.InGame);
        Assert.Equal((texts - 1, uses - 1, slots - 1), (EnbAttachedTexts.Instance.Count, Uses(), EnbSignalMap.Interface.SlotCount(0)));
        Assert.Equal(1, model.RefCount);
        model.ReleaseRef();
        Assert.All(parts, part => Assert.Equal(1, part.RefCount));
        foreach (var part in parts) part.ReleaseRef();
        Assert.Equal((1, null), (person.RefCount, person.GetContainer()));
        person.ReleaseRef();
        Assert.True(pip.Object54 is null && pip.Scene3C is null && pip.Camera38 is null && pip.ParentD4 is null);
        Assert.True(w.PipB8 is null && w.PersonBC is null && w.BeforeC0 is null && w.HeadField308.Gadget00 is null && w.HeadField308.Puller04 is null && w.ColourField31C.Puller04 is null);
        foreach (var c in new[] { w.Hair368, w.Beards36C, w.Tattoos370, w.Goggles374, w.Ears378 }) Assert.True(c.Picture08 is null && c.Model0C == null && c.Texture10 == null && c.Text14 == null);
        Assert.Empty(s.Told);
    });
}
