using System.Numerics;
using System.Text;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using Xunit.Abstractions;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;
using W = EnbNext.Engine.EnbShipPurchaseInterface;

namespace EnbNext.Net7.Tests;

/// <summary>The station's window for the looks of the ship (ui_ship_cust.cpp 006181B0), with the installed models, texts, ships, palettes and insignia.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbShipPurchaseInterfaceTests : IDisposable
{
    private readonly ITestOutputHelper _output;
    private readonly IEnbInputHost? _host = EnbInputHandlers.Host;
    private readonly EnbMouseHandler? _mouse = EnbInputHandlers.Mouse;
    private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _sounds = EnbRslSoundSystem.LoadAudioResource;

    public EnbShipPurchaseInterfaceTests(ITestOutputHelper output)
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
            Text = text.IsEmpty ? "" : Encoding.Latin1.GetString(text[..^1]) + "|" + width;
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
        public W Window = null!;
        public EnbEnvironmentMap Map = new();
        public EnbClientAvatarData Looks;
        public EnbRenderObjClass Model => Window.Mesh84.Model1C!;
        public EnbShipModel Ship => Window.ShipAC;
        public EnbShipData* Data => Ship.Data;
        public EnbRenderObjClass Hull => Ship.Hull160!;
        public EnbShipPip Pip => Window.Pip2E0!;

        public EnbEnvironmentMap? Mirror1338 => Map;
        public EnbClientAvatarData? PlayerLooks => Looks;
        public void ShowBackground(bool on) => Calls.Add(on ? "background" : "no background");
        public void TakeLooks(EnbClientAvatarData looks) => Assert.Fail("looks of a person");
        public void CloseInterface()
        {
            Calls.Add("closed");
            Leave();
        }

        // As the station's view does it (0069F8F0, case 0xD): made, attached, loaded, shown; it keeps the reference until its window closes (0069F440).
        public void Come()
        {
            var layer = new EnbRenderLayer();
            layer.SetScene(View.GetScene());
            layer.SetCamera(View.GetUiCamera());
            Window = new W(View, in layer, this);
            layer.Release();
            View.Attach(Window);
            Window.Load();
            Window.SetView(View, true);
        }

        public void Leave()
        {
            Window.SetView(null, false);
            Window.Release();
            Window = null!;
        }

        public Stage(Rig rig, EnbItemsTestWorld world, EnbUiView view, int race, int profession)
        {
            (Rig, World, View) = (rig, world, view);
            view.Object34 = Question;
            Looks = EnbClientAvatarData.CreateDefault(race, profession, 0);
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
        }

        public void SetMoney(ulong value)
        {
            var money = &((EnbLocalPlayerAuxData*)World.Tree)->Money;
            money->Value = value;
            money->Property.Vt->FinalizeIncomingUpdate(&money->Property, &money->Property);
        }

        /// <summary>The packet 0x81: a Jenquai's ship, unless told otherwise.</summary>
        public void Begin(Action<nint>? change = null, int hull = 0, int wing = 0, int profession = 0, int engine = 0)
        {
            var ship = EnbRetailHeap.AllocateMemory<EnbShipData>();
            EnbShipData.Construct(ship);
            ship->SetRace(Looks.ReadInt32(0x10));
            ship->ResetPaints();
            ship->SetProfession(Looks.ReadInt32(0x14));
            for (int i = 0; i < 8; i++)
            {
                ship->Parts[i].Field1C = -1;
                ship->Parts[i].Colour[0] = 0.1f * i;
            }
            "Old Hand"u8.CopyTo(new Span<byte>(ship->Name, 0x1A));
            ship->Name[8] = 0;
            ship->Field44 = 11;
            change?.Invoke((nint)ship);
            // As the packet's own code gives it to the station's window (0073F4B0).
            var packet = EnbRetailHeap.AllocateMemory<EnbRecustomizeShipStartPacket>();
            *packet = default;
            packet->Ship = *ship;
            for (int i = 0; i < EnbShipCustomizeData.Count; i++) packet->Customize.Values[i] = Costs[i];
            (packet->Field1A4, packet->Field1A8, packet->Field1AC, packet->Field1B0) = ((uint)hull, (uint)wing, (uint)profession, (uint)engine);
            ((IEnbServerShipLooks)Window).Start(packet);
            EnbRetailHeap.FreeMemory(packet);
            EnbRetailHeap.FreeMemory(ship);
        }

        public int[] Costs = [1, 20, 300, 4000, 50000, 600000, 7000000, 80000000, 100, 200, 5, 6];

        public void Frame(uint time = 50)
        {
            Rig.Pass(time);
            View.UpdateView();
        }

        public void Do(int action, string? sound = BeepSound)
        {
            Sounds.Clear();
            bool used = Window.OnAction(action);
            Assert.Equal(action is W.ActionBuy or W.ActionCancel or W.ActionEscape, used);
            Assert.Equal(sound is null ? [] : [sound], Sounds);
        }

        public void Page(int tab)
        {
            Do(tab);
            Frame();
        }

        public EnbUiButtonGadget Button(int action) => Window.Buttons2EC[action].Gadget00!;

        public void Pull(float x, float y, bool press = true)
        {
            var gadget = (EnbMovingButtonGadget)Window.Palette300.Gadget00!;
            gadget.GetBox(out var box);
            float sx = box.Center.X + (x * 2 - 1) * box.Extent.X, sy = box.Center.Y + (y * 2 - 1) * box.Extent.Y;
            EnbInputHandlers.Mouse!.SetPosition((sx + 320f) / 640f, (240f - sy) / 480f);
            if (press)
            {
                gadget.Pressed64 = true;
                Window.OnAction(W.ActionPalette); // the gadget says so when it is pressed
            }
            else gadget.Held65 = true;
            Frame();
            Assert.False(gadget.Pressed64 || gadget.Held65);
        }

        public Vector2 Puller()
        {
            var field = Window.Palette300;
            field.Gadget00!.GetBox(out var box);
            Model.ValidateTransform();
            Model.UpdateSubObjectTransforms();
            field.Puller04!.ValidateTransform();
            var at = field.Puller04.Transform;
            return new Vector2((at.M14 - box.Center.X + box.Extent.X) / (box.Extent.X * 2), (at.M24 - box.Center.Y + box.Extent.Y) / (box.Extent.Y * 2));
        }

        public Vector3 Picture(Vector2 at) => EnbLooksPicture.GetColour(((EnbMovingButtonGadget)Window.Palette300.Gadget00!).Object30!, at.X, 1f - at.Y);
        public EnbInterfaceTextElementRenderObj Text(string name) => EnbAttachedTexts.Instance!.Get(Encoding.ASCII.GetBytes(name + "\0"), Model);
        public string Words(string name) => Rig.TextOf(Text(name)).TrimEnd();
        public ref EnbShipPaint Paint(int part, int colour) => ref Data->Parts[part * 2 + colour];
        public string Lit()
        {
            Assert.All(Window.Buttons2EC.Where(b => b.Gadget00 is not null), b => Assert.Equal((b.Gadget00!.Flash20.Present, b.Gadget00.Flash20.Present), ((b.Gadget00.Flags2C & 0x800) != 0, b.Chosen14)));
            return string.Join(",", Enumerable.Range(0, Window.Buttons2EC.Length).Where(i => Window.Buttons2EC[i].Gadget00?.Flash20.Present ?? false).Select(i => i.ToString("X")));
        }
        public string Name() => Encoding.Latin1.GetString(new ReadOnlySpan<byte>(Data->Name, 0x1A)).Split('\0')[0];
        public IEnumerable<string> Told => Rig.Said;
    }

    private static void With(Action<Stage> body, int race = 1, int profession = 1) => EnbSlotWindowTests.With((rig, world, view) =>
    {
        using var stage = new Stage(rig, world, view, race, profession);
        body(stage);
    });

    private static void Near(Vector2 expected, Vector2 actual, float within = 2e-3f) => Assert.True((expected - actual).Length() <= within, $"{expected} expected, {actual}");
    private static Vector3 Rgb(in EnbShipPaint p) => new(p.Colour[0], p.Colour[1], p.Colour[2]);

    // As client.exe has them (0061BD80): what a button does, its part, its text.
    private const string Turns = " B:TURN_UP C:TURN_DOWN D:TURN_LEFT E:TURN_RIGHT 2A:PAN_LEFT 2B:PAN_RIGHT 2C:PAN_UP 2D:PAN_DOWN 2E:ZOOM_IN 2F:ZOOM_OUT 30:PAN 31:TURN",
        Tabs = "1:HULL_TAB:hull_tab_buy_ship 2:INSIGNIA_TAB:insignia_tab_buy_ship 3:NAME_TAB:name_tab_buy_ship 4:PAINT_TAB:paint_tab_buy_ship ";
    private static readonly string[] Pages =
    [
        Tabs + "5:REVIEW:review_buy_ship01 6:CANCEL:cancel_buy_ship01 7:HULL_LEFT 8:HULL_RIGHT 9:WING_LEFT A:WING_RIGHT" + Turns,
        Tabs + "5:REVIEW_CHANGE:review_buy_ship02 6:CANCEL:cancel_buy_ship02 10:GLOSSY:glossy_buy_ship02 F:FLAT:flat_buy_ship02 11:METAL00 12:METAL01 13:METAL02 14:PRIMARY:primary_buy_ship02 "
            + "15:SECONDARY:secondary_buy_ship02 16:HULL:hull_buy_ship02 17:WING:wing_buy_ship02 18:PROFESSION:profession_buy_ship02 19:ENGINE:engine_buy_ship02" + Turns,
        Tabs + "5:REVIEW_CHANGE:review_buy_ship03 6:CANCEL:cancel_buy_ship03 28:LEFT 29:RIGHT 1C:D00:NONE_buy_ship03 1D:D01 1E:D02 1F:D03 20:D04 21:D05 22:D06 23:D07 24:D08" + Turns,
        Tabs + "5:CONFIRM:review_buy_ship04 6:CANCEL:cancel_buy_ship04 1A:ENTER_NAME:NAME_buy_ship04" + Turns,
    ];
    private static readonly int[] TabOf = [W.ActionHullTab, W.ActionPaintTab, W.ActionInsigniaTab, W.ActionNameTab];
    private static readonly string[] NameOf = ["HULL_buy_ship01", "Paint_buy_ship02", "insignia_buy_ship03", "Ship_buy_ship04"];

    [InstalledRetailFact(windowsOnly: true)]
    public void Every_part_and_every_text_is_in_the_four_installed_models() => With(s =>
    {
        var w = s.Window;
        s.Begin();
        s.Frame();
        string[] flash = ["1", "4,10,14,16", "2,1C", "3"]; // the insignia of the ship is the first that is shown
        List<string> missing = [];
        foreach (int page in (int[])[0, 1, 2, 3, 1, 0, 3, 2, 0])
        {
            if (page != w.Page2E8) s.Page(TabOf[page]);
            Assert.Equal((page, "BUY_SHIP0" + (page + 1)), (w.Page2E8, s.Model.GetName()!.ToUpperInvariant()));
            var all = Pages[page].Split(' ').Select(x => x.Split(':')).ToDictionary(x => Convert.ToInt32(x[0], 16));
            void Look(string text)
            {
                if (EnbAttachedTexts.Instance!.Peek(s.Model)!.Find(Encoding.ASCII.GetBytes(text + "\0")) is null) missing.Add(text);
            }
            for (int i = 0; i < w.Buttons2EC.Length; i++)
            {
                var button = w.Buttons2EC[i];
                if (all.ContainsKey(i) != button.Gadget00 is not null) missing.Add($"{page} {i:X} {(all.TryGetValue(i, out var a) ? a[1] : "too many")}");
                if (button.Gadget00 is not { } gadget) continue;
                var part = s.Model.GetSubObjectByName(all[i][1])!;
                Assert.Same(part, gadget.Object30);
                part.ReleaseRef();
                Assert.Equal((0x55u, 3u, true), (gadget.EventMask10, gadget.Looks60, gadget.IsEnabled()));
                Assert.Equal(all[i].Length > 2 ? all[i][2] + "\0" : null, button.Text0C is null ? null : Encoding.ASCII.GetString(button.Text0C));
                if (button.Text0C is not null) Look(all[i][2]);
            }
            Assert.Equal(flash[page], s.Lit());
            // What flashes is marked as the chosen one, and nothing of the page before is in the list still.
            Assert.All(w.Buttons2EC.Where(b => b.Gadget00 is not null), b => Assert.Equal((b.Gadget00!.Flash20.Present, b.Gadget00.Flash20.Present), ((b.Gadget00.Flags2C & 0x800) != 0, b.Chosen14)));
            Assert.Equal(w.Buttons2EC.Count(b => b.Gadget00 is not null) + 1 + (page is 1 or 3 ? 1 : 0) + (page == 3 ? 1 : 0), w.Gadgets64.Count);
            Assert.Equal(page is 1 or 3, w.Palette300.Gadget00 is not null);
            Assert.Equal((page == 3, page == 2), (w.Name308 is not null, w.Black240 is not null));
            Assert.Equal(page == 1 ? 3 : 0, w.Metals2D4.Count(m => m is not null));
            if (page == 0)
                foreach (string text in "HULL00 HULL01 HULL02 WING00 WING01 WING02".Split(' ')) Look(text + "_buy_ship01");
            Look($"credits_buy_ship0{page + 1}");
            Look($"cost_buy_ship0{page + 1}");
            Look(NameOf[page]);
            Assert.Equal(("Credits: 1,000,000", "Cost: 0", "Old Hand"), (s.Words($"credits_buy_ship0{page + 1}"), s.Words($"cost_buy_ship0{page + 1}"), s.Words(NameOf[page])));
            if (page is 1 or 3)
            {
                Assert.Equal(page == 1 ? "fa_ship_color.tga" : "fa_name_color.tga", w.Picture304!.Name.ToLowerInvariant());
                Assert.Equal((0x400u, 0u), (w.Palette300.Gadget00!.Flags2C & 0x400, ((EnbMovingButtonGadget)w.Palette300.Gadget00).Looks60));
            }
        }
        _output.WriteLine("not in the installed files: " + string.Join(", ", missing));
        Assert.Empty(missing);
        Assert.Empty(s.Told);
        bool Key(int key)
        {
            var e = new EnbInputEvent { Key = (ushort)key };
            return s.View.Dispatcher04.Dispatch(in e);
        }
        Key((int)s.Button(W.ActionPaintTab).GetNumber());
        Assert.True(w.Turns237);
        s.Frame();
        Key((int)s.Button(W.ActionSecondary).GetNumber());
        Assert.Equal(1, w.Colour310);
        Assert.True(Key(0xD));
        Assert.Equal("NO_CHANGES", s.Question.Name);
        s.Question.Answer = 1;
        s.Frame();
        s.Frame();
        Assert.True(Key(0x1B));
        Assert.True(w.Leaves239);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void Before_the_server_has_sent_the_ship_nothing_can_be_done() => With(s =>
    {
        var w = s.Window;
        Assert.Equal(["background"], s.Calls);
        Assert.Equal([(0xB, 0)], s.World.StationActions);
        Assert.False(EnbW3DAssetManager.Instance!.Dx8!.InGame);
        Assert.Equal((1, 1, 0, 0, false), (s.Data->Race, s.Data->Profession, s.Data->Hull, s.Data->Wing, w.Known334));
        Assert.Null(s.Pip.Object54);
        var paints = EnbRetailHeap.AllocateMemory<EnbShipData>();
        EnbShipData.Construct(paints);
        paints->SetRace(1);
        paints->ResetPaints();
        for (int i = 0; i < 8; i++) Assert.Equal((Rgb(in paints->Parts[i]), paints->Parts[i].Field1C), (Rgb(in s.Data->Parts[i]), s.Data->Parts[i].Field1C)); // those of the race
        EnbRetailHeap.FreeMemory(paints);
        s.Sounds.Clear();
        for (int i = 1; i < 0x33; i++) Assert.True(w.OnAction(i));
        Assert.Empty(s.Sounds);
        s.Frame();
        Assert.Equal((0, false, false), (w.Page2E8, w.Leaves239, w.Turns237));
        Assert.Equal((new Vector2(640f, 480f), 0x1Cu, 0x2000u), (s.Pip.Size40, s.Pip.Level48, s.Pip.Flags2C & 0x3000));

        s.Begin(p => ((EnbShipData*)p)->Wing = 2, 1, 2, 1, 0);
        Assert.Equal(["SJH12", "SJW33", "SJP12", "SJE01"], new[] { s.Hull, s.Ship.Wing168, s.Ship.Profession16C, s.Ship.Engine164 }.Select(m => m!.GetName()!.ToUpperInvariant()));
        Assert.Same(s.Hull, s.Pip.Object54);
        Assert.Equal((12, 0L, true), (w.Insignia318, w.Cost328, w.Known334));
        for (int i = 0; i < 3; i++) Assert.Equal((i != 0, i != 2), (s.Text($"HULL0{i}_buy_ship01").IsHidden(), s.Text($"WING0{i}_buy_ship01").IsHidden()));
        Assert.Contains("0.2 0.10", string.Join(";", EnbShipProbe.Paint(s.Hull)));
        Assert.All(EnbShipProbe.Decals(s.Hull).Where(d => d[..7] is "decal01" or "decal02"), d => Assert.False(d.EndsWith("none")));
        Assert.Equal("Old Hand", s.Name());
        // One without an insignia, and one below none.
        s.Begin(p => ((EnbShipData*)p)->Field44 = -2);
        Assert.Equal(-2, w.Insignia318);
        Assert.All(s.Told, t => Assert.Equal($"{0x9D}", t)); // the installed files have no such one
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void Each_change_costs_what_the_server_says() => With(s =>
    {
        var w = s.Window;
        s.Begin();
        void Costs(long expected)
        {
            s.Frame();
            Assert.Equal(expected, w.Cost328);
            Assert.Equal("Cost: " + expected.ToString("N0", System.Globalization.CultureInfo.InvariantCulture), s.Words($"cost_buy_ship0{w.Page2E8 + 1}"));
        }
        s.Do(W.ActionHullRight);
        Assert.Equal(("SJH21", s.Hull), (s.Hull.GetName()!.ToUpperInvariant(), (EnbRenderObjClass)s.Pip.Object54!));
        Costs(1);
        s.Do(W.ActionWingLeft);
        Assert.Equal("SJW31", s.Ship.Wing168!.GetName()!.ToUpperInvariant());
        Costs(21);
        s.Do(W.ActionHullLeft);
        Costs(20);
        s.Do(W.ActionWingRight);
        Costs(0);
        s.Page(W.ActionPaintTab);
        (int Action, int Part, int First, int Second)[] parts = [(W.ActionPaintHull, 0, 300, 4000), (W.ActionPaintWing, 2, 50000, 600000), (W.ActionPaintProfession, 1, 7000000, 80000000), (W.ActionPaintEngine, 3, 100, 200)];
        foreach (var (action, part, first, second) in parts)
        {
            s.Do(action);
            foreach (int colour in (int[])[0, 1])
            {
                s.Do(W.ActionPrimary + colour);
                Assert.Equal((part, colour), (w.Part30C, w.Colour310));
                int cost = colour == 0 ? first : second;
                s.Do(W.ActionFlat);
                Assert.Equal(1, s.Paint(part, colour).Field18);
                Costs(cost);
                s.Do(W.ActionGlossy);
                Costs(0);
                s.Do(W.ActionMetal + 1);
                Assert.Equal(1, s.Paint(part, colour).Field1C);
                Assert.True(w.Palette300.Puller04!.IsHidden() && !s.Button(W.ActionFlat).IsEnabled());
                Costs(cost);
                s.Do(W.ActionPalette, null);
                Costs(0);
                var before = s.Paint(part, colour);
                s.Pull(0.3f, 0.6f);
                Near(new Vector2(0.3f, 0.6f), s.Puller());
                Assert.Equal(s.Picture(new Vector2(s.Paint(part, colour).U, s.Paint(part, colour).V)), Rgb(in s.Paint(part, colour)));
                Costs(cost);
                s.Paint(part, colour) = before;
                s.Do(W.ActionGlossy);
                Costs(0);
            }
        }
        Assert.Equal(8, EnbShipProbe.Paint(s.Hull).Select(p => p.Split(' ')[0]).Distinct().Count() + 1); // an engine has one colour
        s.Page(W.ActionNameTab);
        s.Pull(0.7f, 0.4f);
        Near(new Vector2(0.7f, 0.4f), new Vector2(s.Data->NameU, s.Data->NameV));
        Assert.Equal(s.Picture(new Vector2(s.Data->NameU, s.Data->NameV)), EnbShipProbe.NameColours(s.Hull)[0]);
        Costs(5);
        s.Page(W.ActionPaintTab);
        s.Page(W.ActionNameTab);
        Near(new Vector2(0.7f, 0.4f), s.Puller()); // where the colour is, as soon as the page is there
        (s.Data->NameColour[0], s.Data->NameColour[1], s.Data->NameColour[2]) = (1f, 1f, 1f);
        s.Do(W.ActionPalette, null);
        Costs(0);
        for (int i = 0; i < 3; i++)
        {
            s.Data->NameColour[i] = 0.5f;
            s.Do(W.ActionPalette, null);
            Costs(5);
            s.Data->NameColour[i] = 1f;
            s.Do(W.ActionPalette, null);
            Costs(0);
        }
        s.Data->Name[3] = (byte)'_';
        s.Do(W.ActionPalette, null);
        Costs(5);
        s.Data->Name[3] = (byte)' ';
        s.Data->Name[12] = (byte)'x'; // behind the end
        s.Do(W.ActionPalette, null);
        Costs(0);
        s.Page(W.ActionInsigniaTab);
        s.Do(W.ActionInsignia + 1);
        Costs(6);
        // The same metal as before is no change, whatever colour lies under it.
        s.Begin(p => ((EnbShipData*)p)->Parts[0].Field1C = 2);
        s.Paint(0, 0).Colour[1] = 0.77f;
        s.Page(W.ActionPaintTab);
        s.Do(W.ActionPaintHull);
        s.Do(W.ActionPrimary);
        s.Do(W.ActionMetal + 2);
        Costs(0);
        Assert.Empty(s.Told);
        // What costs nothing is told.
        s.Costs[0] = 0;
        s.Begin();
        s.Data->Hull = 2;
        s.Do(W.ActionMetal);
        Assert.Equal([$"{0xFC}"], s.Told.Distinct());
        Assert.Equal(300, w.Cost328);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void It_is_bought_after_a_question() => With(s =>
    {
        var w = s.Window;
        s.Begin();
        s.Do(W.ActionBuy, ClickSound);
        Assert.Equal(("NO_CHANGES", ""), (s.Question.Name, s.Question.Text));
        s.Frame();
        // While somebody is asked, nothing.
        Assert.True(w.Asked235);
        Assert.False(w.OnAction(W.ActionHullLeft) || s.Button(W.ActionBuy).IsEnabled() || s.Pip.IsEnabled());
        Assert.Equal((0.33f, 0.33f), (s.Text("review_buy_ship01").Field2FC, s.Text("hull_tab_buy_ship").Field2FC));
        s.Question.Answer = 1;
        s.Frame();
        Assert.Equal((1, false), (s.Question.Closed, w.Leaves239));
        s.Frame();
        Assert.True(!w.Asked235 && s.Button(W.ActionBuy).IsEnabled() && s.Pip.IsEnabled());
        Assert.Equal(1f, s.Text("review_buy_ship01").Field2FC);

        s.SetMoney(20);
        s.Do(W.ActionHullRight);
        s.Do(W.ActionWingRight);
        s.Frame();
        Assert.Equal("Credits: 20", s.Words("credits_buy_ship01"));
        // A number that was seen is written on a page that opens, and not again on one that is there.
        var money = &((EnbLocalPlayerAuxData*)s.World.Tree)->Money;
        money->Property.State = 1;
        s.Page(W.ActionPaintTab);
        Assert.Equal("Credits: 20", s.Words("credits_buy_ship02"));
        money->Value = 77;
        s.Frame();
        Assert.Equal("Credits: 20", s.Words("credits_buy_ship02"));
        money->Value = 20;
        s.Page(W.ActionHullTab);
        s.Do(W.ActionBuy, ClickSound);
        Assert.Equal("NEED_FUNDS", s.Question.Name);
        s.Question.Answer = 1;
        s.Frame();
        s.Frame();
        Assert.False(w.Leaves239);
        s.SetMoney(21);
        s.Page(W.ActionInsigniaTab);
        s.Do(W.ActionBuy, ClickSound);
        Assert.Equal(("SHIP_CONFIRMATION", "Total changes cost 21 credits. Proceed with update?|320"), (s.Question.Name, s.Question.Text));
        s.Question.Answer = 2; // no
        s.Frame();
        s.Frame();
        Assert.False(w.Leaves239);
        s.Do(W.ActionInsignia);
        s.SetMoney(1000);
        s.Frame();
        s.Do(W.ActionBuy, ClickSound);
        s.Question.Answer = 1;
        s.Frame();
        Assert.True(w.Leaves239);
        Assert.Empty(s.World.SentShips);
        s.Frame();
        var sent = Assert.Single(s.World.SentShips);
        Assert.Equal((1, 1, 11), (sent.Hull, sent.Wing, sent.Field44));
        Assert.Equal(["background", "closed", "no background"], s.Calls);
        Assert.Null(s.Window);
        Assert.True(EnbW3DAssetManager.Instance!.Dx8!.InGame);
        // Again, and without buying.
        s.Come();
        s.Begin(p => ((EnbShipData*)p)->Field44 = EnbShipModel.NoDecal);
        Assert.Equal(0, s.Window!.Insignia318);
        s.Do(W.ActionHullRight);
        s.Do(W.ActionCancel, ClickSound);
        s.Frame();
        Assert.Single(s.World.SentShips);
        Assert.Null(s.Window);
        Assert.Empty(s.Told);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void An_insignia_is_chosen_from_nine() => With(s =>
    {
        var w = s.Window;
        s.Begin(p => ((EnbShipData*)p)->Field44 = EnbShipModel.NoDecal);
        int count = w.Decals330!.TextureCount;
        var none = EnbShipProbe.Decals(s.Hull);
        Assert.All(none, d => Assert.EndsWith(" none", d));
        s.Page(W.ActionInsigniaTab);
        string NameOf(int number)
        {
            var texture = w.Decals330!.GetTexture(number)!;
            texture.ReleaseRef();
            return texture.Name.ToLowerInvariant();
        }
        void Is(int first, int chosen)
        {
            Assert.Equal((first, chosen, chosen == 0 ? EnbShipModel.NoDecal : chosen - 1), (w.First314, w.Insignia318, s.Data->Field44));
            for (int i = 0; i < 9; i++)
            {
                var part = (EnbMeshClass)s.Model.GetSubObjectByName($"D{i:00}")!;
                part.ReleaseRef();
                Assert.Equal(first + i == 0 ? "black.tga" : NameOf(first + i - 1), part.Model!.CurrentMaterial.Textures[0]!.Name.ToLowerInvariant());
            }
            Assert.Equal(first != 0, s.Text("NONE_buy_ship03").IsHidden());
            Assert.Equal((first != 0, first < count - 8), (s.Button(W.ActionInsigniaBack).IsEnabled(), s.Button(W.ActionInsigniaOn).IsEnabled()));
            Assert.Equal(chosen > 0 && chosen >= first && chosen < first + 9 ? "2," + (W.ActionInsignia + chosen - first).ToString("X") : "2", s.Lit());
            Assert.Equal(chosen == 0 ? none : none.Select(d => d[..7] is "decal01" or "decal02" ? d[..8] + NameOf(chosen - 1) : d), EnbShipProbe.Decals(s.Hull));
        }
        Is(0, 0);
        var later = w.Decals330!.GetTexture(12)!; // not shown yet
        later.ReleaseRef();
        int refs = later.RefCount;
        s.Do(W.ActionInsigniaBack, null);
        s.Do(W.ActionInsignia + 3);
        Is(0, 3);
        for (int i = 1; i <= 5; i++)
        {
            s.Do(W.ActionInsigniaOn, null);
            Is(i, 3);
        }
        s.Do(W.ActionInsignia + 8);
        Is(5, 13);
        s.Page(W.ActionHullTab);
        s.Page(W.ActionInsigniaTab);
        Is(13, 13);
        for (int i = 0; i < count; i++) s.Do(W.ActionInsigniaOn, null);
        Is(count - 8, 13);
        s.Do(W.ActionInsignia + 8);
        Is(count - 8, count);
        s.Page(W.ActionHullTab);
        s.Page(W.ActionInsigniaTab);
        Is(count - 8, count);
        while (w.First314 > 0) s.Do(W.ActionInsigniaBack, null);
        s.Do(W.ActionInsignia);
        Is(0, 0);
        s.Page(W.ActionHullTab); // the model of the page keeps what was on it
        Assert.Equal(refs, later.RefCount);
        Assert.Empty(s.Told);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_metal_is_neither_flat_nor_glossy() => With(s =>
    {
        s.Begin();
        s.Page(W.ActionPaintTab);
        (bool, bool, bool) Now() => (s.Button(W.ActionGlossy).IsEnabled(), s.Button(W.ActionFlat).IsEnabled(), s.Window.Palette300.Puller04!.IsHidden());
        Assert.Equal((true, true, false), Now());
        Assert.True(s.Paint(0, 0).U > 0f);
        Near(new Vector2(s.Paint(0, 0).U, s.Paint(0, 0).V), s.Puller()); // where the colour of the ship lies
        s.Do(W.ActionMetal + 1);
        Assert.Equal((false, false, true), Now());
        s.Do(W.ActionSecondary); // the other colour is none
        Assert.Equal((true, true, false), Now());
        s.Do(W.ActionPrimary);
        Assert.Equal((false, false, true), Now());
        s.Pull(0.4f, 0.4f);
        Assert.Equal((true, true, false), Now());
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void What_is_chosen_is_shown() => With(s =>
    {
        s.Begin();
        string Styles() => string.Join(" ", new[] { "HULL00", "HULL01", "HULL02", "WING00", "WING01", "WING02" }.Where(t => !s.Text(t + "_buy_ship01").IsHidden()));
        for (int i = 1; i <= 4; i++)
        {
            s.Do(W.ActionHullRight);
            if (i % 2 == 0) s.Do(W.ActionWingLeft);
            Assert.Equal($"HULL0{s.Data->Hull} WING0{s.Data->Wing}", Styles()); // at once
        }
        Assert.NotEqual((0, 0), (s.Data->Hull, s.Data->Wing));
        s.Page(W.ActionPaintTab);
        s.Page(W.ActionHullTab);
        Assert.Equal($"HULL0{s.Data->Hull} WING0{s.Data->Wing}", Styles()); // and when one comes back
        // Each part has its colour in the palette, and its button flashes.
        s.Page(W.ActionPaintTab);
        s.Pull(0.2f, 0.3f);
        s.Do(W.ActionPaintWing);
        Assert.Equal("4,10,14,17", s.Lit());
        s.Pull(0.7f, 0.6f);
        s.Do(W.ActionPaintHull);
        Near(new Vector2(0.2f, 0.3f), s.Puller());
        s.Do(W.ActionMetal);
        s.Do(W.ActionPaintWing);
        Near(new Vector2(0.7f, 0.6f), s.Puller());
        Assert.False(s.Window.Palette300.Puller04!.IsHidden() || !s.Button(W.ActionFlat).IsEnabled());
        s.Do(W.ActionPaintHull);
        Assert.True(s.Window.Palette300.Puller04!.IsHidden() && !s.Button(W.ActionFlat).IsEnabled());
        // After a question the buttons are as they were: a metal is still neither flat nor glossy.
        s.Do(W.ActionBuy, ClickSound);
        s.Frame();
        s.Question.Close();
        s.Frame();
        s.Frame();
        Assert.True(s.Button(W.ActionHullTab).IsEnabled());
        Assert.False(s.Button(W.ActionFlat).IsEnabled() || s.Button(W.ActionGlossy).IsEnabled());
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_ship_without_a_name_says_where_to_type_it() => With(s =>
    {
        s.Begin(p => ((EnbShipData*)p)->Name[0] = 0);
        s.Page(W.ActionNameTab);
        Assert.False(s.Text("NAME_buy_ship04").IsHidden());
        s.Do(W.ActionName, ClickSound);
        Assert.True(s.Text("NAME_buy_ship04").IsHidden());
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_name_is_typed() => With(s =>
    {
        var w = s.Window;
        s.Begin();
        s.Page(W.ActionNameTab);
        s.Frame();
        var box = w.Name308!;
        Assert.Equal((10f, 0x6C0u, "Old Hand", true), (box.Left78, box.Flags7C, Rig.TextOf(box.Text44!).TrimEnd(), s.Text("NAME_buy_ship04").IsHidden()));
        Assert.Equal(0, w.Cost328);
        s.Do(W.ActionName, ClickSound);
        Assert.True(box.Active3C);
        foreach (char c in "Rusty Nail")
        {
            var e = new EnbInputEvent { Key = char.ToUpperInvariant(c), Flags = (ushort)(char.IsUpper(c) ? 0x100 : 0) };
            box.OnEvent(ref e, 0f, 0f, 0x100);
        }
        var before = EnbShipProbe.NameTextures(s.Hull)[0];
        s.Frame();
        Assert.NotNull(box.Caret4C!.PeekScene());
        Assert.Equal(("Rusty Nail", "Rusty Nail", 5L), (s.Name(), s.Words("Ship_buy_ship04"), w.Cost328));
        Assert.NotSame(before, EnbShipProbe.NameTextures(s.Hull)[0]);
        for (int i = 0; i < 20; i++)
        {
            var e = new EnbInputEvent { Key = (ushort)('A' + i) };
            box.OnEvent(ref e, 0f, 0f, 0x100);
        }
        s.Frame();
        Assert.Equal("Rusty Nailabcdefghijklmno", s.Name()); // as long as it can be
        s.Do(W.ActionBuy, ClickSound);
        Assert.False(box.Active3C);
        s.Text("hull_tab_buy_ship").Byte4C5 = 1; // it was drawn
        w.Step();
        Assert.Equal((0, false), (s.Text("hull_tab_buy_ship").Byte4C5, w.Palette300.Gadget00!.IsEnabled()));
        s.Question.Close();
        s.Frame();
        s.Frame();
        Assert.True(w.Palette300.Gadget00!.IsEnabled());
        s.Do(W.ActionName, ClickSound);
        s.Do(W.ActionEscape, ClickSound);
        Assert.False(box.Active3C);
        Assert.Empty(s.Told);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_buttons_turn_the_eye_and_the_metals_turn_themselves() => With(s =>
    {
        var w = s.Window;
        s.Begin();
        (int Button, Func<EnbShipPip, float> Of, float Value)[] all =
        [
            (W.ActionTurnRight, p => p.TurnB8.X, 1f), (W.ActionTurnLeft, p => p.TurnB8.X, -1f), (W.ActionTurnUp, p => p.TurnB8.Y, 1f), (W.ActionTurnDown, p => p.TurnB8.Y, -1f),
            (W.ActionPanRight, p => p.MoveC0.X, -1f), (W.ActionPanLeft, p => p.MoveC0.X, 1f), (W.ActionPanUp, p => p.MoveC0.Y, -1f), (W.ActionPanDown, p => p.MoveC0.Y, 1f),
            (W.ActionZoomIn, p => p.ZoomC8, -1f), (W.ActionZoomOut, p => p.ZoomC8, 1f),
        ];
        foreach (var (button, of, value) in all)
        {
            var eye = s.Pip.Camera38!.Transform;
            if (button % 2 == 0) EnbGadget.StickyRight = s.Button(button);
            else EnbGadget.StickyLeft = s.Button(button);
            s.Frame();
            Assert.Equal(value, of(s.Pip));
            Assert.NotEqual(eye, s.Pip.Camera38.Transform);
            EnbGadget.StickyLeft = EnbGadget.StickyRight = null;
            s.Frame();
            Assert.Equal((Vector2.Zero, Vector2.Zero, 0f), (s.Pip.TurnB8, s.Pip.MoveC0, s.Pip.ZoomC8));
        }
        s.Pip.OffsetCC = new Vector2(9f, 9f);
        s.Pip.Zoom(-3f);
        s.Do(W.ActionPan);
        Assert.Equal(new Vector2(0f, -3f), s.Pip.OffsetCC);
        s.Do(W.ActionTurn);
        Assert.Equal(s.Pip.FarthestAC, s.Pip.DistanceB4);

        s.Page(W.ActionPaintTab);
        Vector3[] places = [.. w.Metals2D4.Select(m => { m!.ValidateTransform(); return new Vector3(m.Transform.M14, m.Transform.M24, m.Transform.M34); })];
        float Angle(int i) => MathF.Atan2(w.Turned244[i].M13 * -1f, w.Turned244[i].M11);
        for (int chosen = -1; chosen < 3; chosen++)
        {
            if (chosen >= 0) s.Do(W.ActionMetal + chosen);
            float[] from = [Angle(0), Angle(1), Angle(2)];
            s.Frame(100);
            for (int i = 0; i < 3; i++)
            {
                Assert.Equal(i == chosen ? 0.2f : 0.03f, MathF.Abs(Angle(i) - from[i]), 4);
                var metal = w.Metals2D4[i]!;
                metal.ValidateTransform();
                Assert.Equal((w.Turned244[i].M11, w.Turned244[i].M13, w.Turned244[i].M31), (metal.Transform.M11, metal.Transform.M13, metal.Transform.M31));
                Assert.True((places[i] - new Vector3(metal.Transform.M14, metal.Transform.M24, metal.Transform.M34)).Length() < 1e-3f);
            }
        }
        // A puller that is moved puts every part back where the model has it: the metals stay as they are turned.
        s.Do(W.ActionPalette, null);
        s.Pull(0.4f, 0.4f);
        s.Model.UpdateSubObjectTransforms();
        for (int i = 0; i < 3; i++)
        {
            var metal = w.Metals2D4[i]!;
            metal.ValidateTransform();
            Assert.Equal(w.Turned244[i].M11, metal.Transform.M11, 4);
        }
        var lit = s.Button(W.ActionMetal + 1);
        lit.StartFlash(false, null);
        s.Frame(100);
        lit.Object30!.ValidateTransform();
        Assert.Equal((lit.Object30.Transform.M11, lit.Object30.Transform.M13), (lit.Flash20.Object4!.Transform.M11, lit.Flash20.Object4.Transform.M13));
        var shine = lit.Flash20.Object4.Transform;
        Assert.True((places[1] - new Vector3(shine.M14, shine.M24, shine.M34)).Length() < 1e-3f, $"{places[1]} {shine.M14} {shine.M24} {shine.M34}");
        lit.StopFlash();
        Assert.Empty(s.Told);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_sound_when_the_mouse_comes_onto_a_button() => With(s =>
    {
        var w = s.Window;
        s.Begin();
        for (int page = 0; page < 4; page++)
        {
            if (page != 0) s.Page(TabOf[page]);
            for (int i = 0; i < w.Buttons2EC.Length; i++)
            {
                if (w.Buttons2EC[i].Gadget00 is not { } gadget) continue;
                s.Sounds.Clear();
                gadget.StopFlash();
                gadget.StartFlash(false, null);
                Assert.Empty(s.Sounds); // the mouse is not on it
                gadget.StopFlash();
                gadget.Flags2C |= 4;
                gadget.StartFlash(false, null);
                Assert.Equal(i is 5 or 6 or 0x1A or 0x28 or 0x29 ? ["Login_Mouse_Over_Buttons 2"] : [], s.Sounds);
                gadget.StopFlash();
                gadget.Flags2C &= ~4u;
            }
        }
        var e = new EnbFlashingGadgetEvent();
        EnbSignalMap.Interface.Emit(0, null, ref e);
        Assert.Equal([$"{0x7E4}"], s.Told);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_frame_makes_nothing_and_what_a_change_makes() => With(s =>
    {
        static long Of(Action a)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            a();
            return GC.GetAllocatedBytesForCurrentThread() - before;
        }
        s.Begin();
        ulong money = 1000;
        for (int page = 0; page < 4; page++)
        {
            if (page != 0) s.Page(TabOf[page]);
            for (int i = 0; i < 60; i++) s.Frame();
            for (int i = 0; i < 300; i++)
            {
                if (i % 50 == 0) s.SetMoney(money += 1234); // it changes during play too
                long blocks = EnbNativeBlock.MadeByThread;
                long made = Of(() => s.Frame());
                Assert.True(made <= 600 * (EnbNativeBlock.MadeByThread - blocks), $"page {page}, frame {i}: {made} bytes"); // a texture may come late
            }
        }
        long Again(int action)
        {
            s.Window.OnAction(action);
            s.Window.OnAction(action);
            return Of(() => s.Window.OnAction(action));
        }
        string text = $"a hull {Again(W.ActionHullLeft)}, ";
        s.Page(W.ActionPaintTab);
        text += $"a metal {Again(W.ActionMetal)}, a drag ";
        s.Pull(0.2f, 0.2f);
        s.Pull(0.3f, 0.2f, false);
        text += Of(() => s.Pull(0.4f, 0.3f, false));
        for (int i = 0; i < 3; i++)
        {
            s.Leave();
            text += $", opened {Of(s.Come)} and {Of(() => s.Begin())}";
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
            Assert.True(s.Pip.Object54 == s.Hull && s.Hull.GetName() is not null);
            if (i % 10 != 0) return;
            foreach (int page in (int[])[1, 2, 3, 0])
            {
                s.Page(TabOf[page]);
                Assert.Equal(page, s.Window.Page2E8);
                foreach (int action in (int[])[W.ActionHullLeft, W.ActionInsignia + 4, W.ActionMetal, W.ActionFlat, W.ActionName, W.ActionPalette])
                    if (action is W.ActionHullLeft or W.ActionPalette || s.Window.Buttons2EC[action].Gadget00 is not null) s.Window.OnAction(action);
                s.Frame();
            }
            s.Window.OnAction(W.ActionBuy);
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
        List<(long Blocks, int Handles)> left = [];
        for (int i = 0; i < 30; i++) Round(i); // what is loaded once stays
        for (int hundred = 0; hundred < 4 && !left.Contains((0, 0)); hundred++)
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
    }, 2, 0);

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Closed_it_lets_everything_go(int page) => With(s =>
    {
        s.Begin();
        if (page != 0) s.Page(TabOf[page]);
        var w = s.Window;
        var (model, pip) = (s.Model, s.Pip);
        EnbRenderObjClass[] ship = [s.Hull, s.Ship.Wing168!, s.Ship.Profession16C!, s.Ship.Engine164!, s.Ship.Weapon170!];
        List<EnbRenderObjClass> parts = [.. w.Buttons2EC.Where(b => b.Gadget00 is not null).Select(b => b.Gadget00!.Object30!)];
        if (page is 1 or 3) parts.Add(w.Palette300.Puller04!);
        foreach (var part in parts.Concat(ship)) part.AddRef();
        model.AddRef();
        var (picture, black) = (w.Picture304, w.Black240);
        picture?.AddRef();
        black?.AddRef();
        int pictures = picture?.RefCount ?? 0, blacks = black?.RefCount ?? 0;
        int texts = EnbAttachedTexts.Instance!.Count;
        string file = $"fa_buy_ship0{page + 1}.ini";
        int Uses() => EnbInterfaceLayoutMap.Instance!.Files.Find(file) is { } entry ? entry.UseCount : 0;
        int uses = Uses();
        Assert.True(uses > 0);
        int slots = EnbSignalMap.Interface.SlotCount(0);
        s.Leave();
        Assert.Equal(slots - 1, EnbSignalMap.Interface.SlotCount(0));
        Assert.Equal((texts - 1, uses - 1), (EnbAttachedTexts.Instance.Count, Uses()));
        Assert.Equal(1, model.RefCount);
        model.ReleaseRef();
        Assert.All(parts, part => Assert.Equal(1, part.RefCount));
        foreach (var part in parts) part.ReleaseRef();
        Assert.Equal(1, ship[0].RefCount);
        foreach (var part in ship.Reverse()) part.ReleaseRef();
        if (picture is not null) Assert.True(picture.RefCount < pictures);
        if (black is not null) Assert.True(black.RefCount < blacks);
        picture?.ReleaseRef();
        black?.ReleaseRef();
        Assert.True(pip.Object54 is null && pip.Scene3C is null && pip.Camera38 is null && pip.ParentD4 is null);
        Assert.True(w.Picture304 is null && w.Black240 is null);
        Assert.True(w.Pip2E0 is null && w.Palette300.Puller04 is null && w.Name308 is null && w.Decals330 is null && w.ShipAC.Data == null && w.Before36C == null);
        Assert.Empty(s.Told);
    }, 2, 0);
}
