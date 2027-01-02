using System.Reflection;
using System.Text;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using EnbNext.Rendering;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rect = EnbNext.Presentation.EnbUiRect;
using static EnbNext.Net7.Tests.EnbStationTestWorld;

namespace EnbNext.Net7.Tests;

/// <summary>Refining, analysing and making in the Modern UI on the ported client, which opens its own windows in a whole station, beside the earlier client's (EnbInventoryUi.ModernRefinery, .ModernAnalysis, .ModernManufacturing). Both
/// hear the same packets about the laboratory (0x1B) and know the same things (0x25), and the same clicks ask the server the same.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe class NextModernLaboratoryTests : IDisposable
{
    private readonly EnbSClientSequenceTests _around = new();
    private readonly NextModernChatTests _globals = new(); // the font, the faults
    private readonly EnbMouseHandler? _mouse = EnbInputHandlers.Mouse;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "enbnext-own-laboratory-" + Guid.NewGuid().ToString("N"));

    public NextModernLaboratoryTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        EnbInputHandlers.Mouse = _mouse;
        _globals.Dispose();
        _around.Dispose();
        EnbOwnWords.Forget();
        EnbItemsTestWorld.ForgetBasset();
        Directory.Delete(_folder, true);
    }

    internal const int Refining = 0, Analysing = 1, Making = 2;
    private const int LabId = 55, ShipId = 9;

    /// <summary>The client in a station: what it asks the server of the laboratory, and what it writes into the chat of itself.</summary>
    internal sealed class Smith : Guest, IEnbInterfaceClient
    {
        public readonly List<string> Sent = [], Told = [];
        void IEnbInterfaceClient.SendManufacturingMode(int mode) => Sent.Add("mode " + mode);
        void IEnbInterfaceClient.SendManufactureAction(int action) => Sent.Add("action " + action);
        void IEnbInterfaceClient.SendRefineryItem(int item) => Sent.Add("refine " + item);
        void IEnbInterfaceClient.SendManufactureItem(int item) => Sent.Add("make " + item);
        void IEnbInterfaceClient.SendManufacturingCategory(int category) => Sent.Add("category " + category);
        void IEnbInterfaceClient.SendTechLevelFilter(bool shown, uint levels) => Sent.Add($"levels {shown} {levels:X}");
        void IEnbInterfaceClient.SendInventoryTransaction(int from, int fromSlot, int to, int toSlot, int count) => Sent.Add($"move {from}/{fromSlot} to {to}/{toSlot} x{count}");
        void IEnbInterfaceClient.AddChatMessage(int kind, byte* text, bool plain) => Told.Add($"{kind} {Encoding.Latin1.GetString(EnbGadget.TextOf(text))}");
    }

    private readonly record struct Shown(string Kind, Rect Bounds, float Brightness, EnbInterfaceTextElement? Text)
    {
        public bool IsModel => Text is null && !Kind.StartsWith("icon", StringComparison.Ordinal) && !Kind.StartsWith("im_", StringComparison.Ordinal);
        public override string ToString() => FormattableString.Invariant($"{Kind} {Bounds.X:F3},{Bounds.Y:F3} {Bounds.Width:F3}x{Bounds.Height:F3} light {Brightness} {Text?.Texture.Width}x{Text?.Texture.Height} {Text?.Fill} {Text?.Opacity}");
    }

    internal static byte[] I(int value) => BitConverter.GetBytes(value);
    internal static byte[] F(float value) => BitConverter.GetBytes(value);
    internal static byte[] U(ulong value) => BitConverter.GetBytes(value);
    internal static byte[] S(string value) => [.. BitConverter.GetBytes((short)value.Length), .. Encoding.Latin1.GetBytes(value)];

    /// <summary>Both clients at the same terminal.</summary>
    internal sealed class Pair : IDisposable
    {
        public readonly EnbInstalledInterfaceRig Rig;
        public readonly Smith Client;
        public readonly EnbOwnDesk Desk;
        public readonly EnbOwnChat Chat;
        public readonly EnbOwnInventory Hold;
        public readonly EnbModernChatStore Store = new();
        public readonly NextModernChatTests.Mouse Mouse = new();
        public uint Now = 1000;
        public int Terminal;
        /// <summary>Nobody else is asked.</summary>
        public bool Alone;
        private readonly int _icon;
        private readonly EnbClientGameObject _ship;

        public Pair(EnbInstalledInterfaceRig rig, string folder, double scale)
        {
            Rig = rig;
            Client = (Smith)Arrive(rig, new Smith());
            _icon = FindIcon();
            _ship = EnbClientGameObject.Create(Client, 1, ShipId);
            Client.AddGameObject(_ship);
            Client.ShipObjectId = ShipId;
            for (int i = 0; i < 40; i++) EnbItemsTestWorld.Set(&Cargo(i)->ItemTemplateID, i < 8 ? -1 : -2);
            Client.AddGameObject(EnbClientGameObject.Create(Client, 0x27, LabId));
            Packet(Client, 0x7F, new EnbPacketTestFrame().Net(LabId));
            EnbInputHandlers.Mouse = Mouse;
            EnbInputHandlers.Host = new EnbInputGadgetTests.Window();
            Desk = new(rig.Assets.Dx8!) { Scale = scale, Clock = () => Now };
            Store.SetCharacter(555, "Me");
            Store.StartSession();
            Chat = new(Desk, Store, Client) { Character = () => 555, TabsPath = _ => Path.Combine(folder, "tabs.json") };
            Chat.Open();
            ((EnbPlayerWindows)Client.Player1284!).Apart = true;
            Hold = new(Desk, () => ((EnbPlayerWindows)Client.Player1284!).Cargo9C);
            Desk.Followers.Add(Hold);
            
            Point(new(1, 1));
            foreach (var (id, type, level, name) in s_kinds) Add(id, type, level, name);
            Rich(1000);
        }

        public void Dispose()
        {
            Chat.Dispose();
            Desk.Dispose();
            Store.Dispose();
            if (Client.HasParts) EnbSClientSequenceTests.End(Client);
        }

        // One of the installed basset.ini that has a picture.
        private static int FindIcon()
        {
            using var ini = new EnbIniClass();
            ini.LoadFile(EnbClientGameObject.Files!, "basset.ini");
            for (int i = 1; ; i++) if (ini.FindEntry(Encoding.ASCII.GetBytes("BASE-" + i), "Icon"u8) is not null) return i;
        }

        public View Station => Client.Station!;
        public EnbOwnTerminal Here => Terminal switch { Refining => Chat.Terminals.Refining, Analysing => Chat.Terminals.Analysing, _ => Chat.Terminals.Making };
        public EnbItemAuxData* Cargo(int slot) => (EnbItemAuxData*)EnbItemsTestWorld.InventoryOf(_ship)->Cargo.Begin[slot];

        // ---- the server

        /// <summary>A kind of thing, to both as the packet 0x25.</summary>
        private void Add(int id, int type, int level, string name)
        {
            var body = new EnbPacketTestFrame().Net(id).Int(80, 2, type).Append(id == NobodyMay ? new EnbPacketTestFrame().Byte(1).Int(3, 7) : new EnbPacketTestFrame().Byte(0)).Net(0, 0).NetShort(0, (short)_icon, (short)level).Net(5, 100, 0).Int(0).Shared(name).Shared("What it is.").Shared("");
            Packet(Client, 0x25, body);
        }

        public void Rich(ulong credits)
        {
            var player = (EnbLocalPlayerAuxData*)((IEnbInterfaceClient)Client).PlayerTree12C0;
            player->Money.Value = credits;
            player->Money.Property.Vt->FinalizeIncomingUpdate(&player->Money.Property, &player->Money.Property);
        }

        /// <summary>What is new about the laboratory, in one packet 0x1B, to both.</summary>
        public void Say(params (string Path, byte[] Value)[] values)
        {
            using var data = new MemoryStream();
            data.WriteByte(0);
            data.Write(I(values.Length));
            foreach (var (path, value) in values)
            {
                data.Write(I(NumberOf(path)));
                data.Write(value);
            }
            data.Write(I(0));
            data.Write(I(0));
            byte[] body = [.. I(LabId), .. BitConverter.GetBytes((short)data.Length), .. data.ToArray()];
            EnbStationTestWorld.Packet(Client, 0x1B, new EnbPacketTestFrame().Byte(body));
        }

        /// <summary>The number of a part in the data of a laboratory (0x27): as they are registered, each before its own parts.</summary>
        private static int NumberOf(string path)
        {
            string[] parts = path.Split('.');
            int At(int i) => int.Parse(parts[i], System.Globalization.CultureInfo.InvariantCulture);
            int Item(int first) => first + 1 + Array.IndexOf(["ItemTemplateID", "StackCount", "Price", "AveCost", "Structure", "Quality"], parts[2]);
            int Formula(int first) => first + 4 * At(1) + (parts[2] == "ItemName" ? 1 : 2);
            switch (parts[0])
            {
                case "ManufactureTarget": return Item(7);
                case "ManufactureComponents": return Item(30 + 11 * At(1));
                case "ManufactureOverride": return Item(97);
                case "KnownFormula": return Formula(358);
                case "PreviousAttempts": return Formula(2359);
                case "PrimaryCategories":
                    int number = 111 + 123 * At(1);
                    if (parts.Length == 3) return number + 1;
                    number += 3 + 24 * At(3);
                    return parts.Length == 5 ? number + 1 : number + 4 + 4 * At(5) + Array.IndexOf(["Name", "ID", "Visible"], parts[6]);
                default: return parts[0] switch { "Mode" => 2, "Validity" => 3, "FailureMessage" => 4, "NegotiatedCost" => 108, _ => 2419 + Array.IndexOf(["CurrentItemCategory", "SuccessProbability", "CriticalSuccessProbability", "ExpectedQuality", "MinimumQuality", "MaximumQuality", "AdditionalIterations", "TechLevelFilterBitfield"], parts[0]) };
            }
        }

        public static (string, byte[])[] Formulas(string list, params (int Id, string Name)[] all)
            => [.. all.SelectMany((f, i) => new[] { ($"{list}.{i}.ItemID", I(f.Id)), ($"{list}.{i}.ItemName", S(f.Name)) }), ($"{list}.{all.Length}.ItemName", S(""))];

        public static (string, byte[])[] Item(string list, int slot, int id, int count, float quality = -1) =>
            [($"{list}.{slot}.ItemTemplateID", I(id)), ($"{list}.{slot}.StackCount", I(count)), ($"{list}.{slot}.Structure", F(quality < 0 ? -1 : 1)), ($"{list}.{slot}.Quality", F(quality))];

        // ---- the earlier client's session (Net7Session, EnbClient.StationTerminal), without a line

        /// <summary>The way in three steps. Other than in the earlier client: while the last formulas are shown retail has forgotten it, and the first click on "Browse" shows the kinds at once, where the earlier client's wants two.</summary>
        public void ToStep(int step)
        {
            Click(EnbOwnMaking.Step, step);
        }

        private static void Put(object of, string name, object value) => of.GetType().GetField(name, Own)!.SetValue(of, value);

        // ---- both

        /// <summary>Whole frames of the client; of the earlier client's as much time.</summary>
        public void Run(int frames = 1)
        {
            for (int i = 0; i < frames; i++)
            {
                Desk.Step();
                EnbSClientSequenceTests.Run(Client, Rig, 1);
                // What came with a packet is known at the end of the frame (006F5120).
                Client.FindClientObjectByObjectId(LabId)!.NormalizeAuxData();
                _ship.NormalizeAuxData();
                var player = ((IEnbInterfaceClient)Client).PlayerTree12C0;
                player->Property.Vt->NormalizeUpdatedState(&player->Property);
                Now += 16;
            }
            NextModernChatTests.NoFault();
        }

        public void Open(int terminal)
        {
            Terminal = terminal;
            Client.Sent.Clear();
            Station.OpenWindow(EnbStationView.Refinery + terminal, 0);
            Run(2);
            Same("opened");
        }

        private string? IdOf(int part, int index) => (Terminal, part) switch
        {
            (_, EnbOwnWindow.Nothing) => null,
            (_, EnbOwnWindow.Body) => "mterm/frame",
            (_, EnbOwnWindow.CloseButton) => "terminal/exit",
            (_, EnbOwnWindow.ScrollTrack) => "terminal/mlist/scrollTrack",
            (_, EnbOwnWindow.ScrollThumb) => "terminal/mlist/scrollThumb",
            (_, EnbOwnItemWindow.ItemSlot) => "terminalSlot/" + (index >> 16) switch { 0 => "RESULT", 1 => "E0" + (index & 0xFFFF), _ => "OVER" },
            (_, EnbOwnLaboratory.Row) => $"terminal/desc{index:00}",
            (Refining, EnbOwnLaboratory.Press) => index == EnbOwnRefining.Once ? "terminal/go" : "terminal/r_stack",
            (Analysing, EnbOwnLaboratory.Press) => index == EnbOwnAnalysing.Go ? "terminal/go" : "terminal/INV",
            (Making, EnbOwnLaboratory.Press) => "terminal/go",
            (Making, EnbOwnMaking.Step) => index switch { EnbOwnMaking.Recent => "terminalRecent", 0 => "terminal/ITEM00", 1 => "terminal/CAT00", _ => "terminal/SUB00" },
            (Making, EnbOwnMaking.TechLevel) => $"terminal/T_LEV_OFF_{index:00}",
            _ => "?" + part,
        };

        private static readonly string[] s_ids = ["mterm/", "terminal/", "terminalSlot/", "terminalRecent"];

        private const BindingFlags Own = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
        private static readonly string[] s_names = [.. new[] { "icon_grey", "icon_red", "icon_blue", "icon_yellow", "icon_green", "icon_brown" }, .. Enumerable.Range(0, 5).SelectMany(a => new[] { $"IM_{a}" }.Concat(Enumerable.Range(0, 5).SelectMany(b => new[] { $"IM_{a}{b}" }.Concat(Enumerable.Range(0, 5).Select(c => $"IM_{a}{b}{c}")))))];

        private readonly Dictionary<object, string> _known = new(ReferenceEqualityComparer.Instance);

        private List<Shown> LookHere() => [.. Here.Elements.Select(one => one switch
        {
            EnbOwnFrame frame => new Shown(frame.Kind.ToString(), frame.Bounds, 1, null),
            EnbOwnModel model => new(ReferenceEquals(model.Art, Desk.Models["tsi04a", "FRAME00"]) ? "FRAME00" : "?", model.Bounds, model.Colour is { } dark ? dark.X : model.Lit ? 2 : 1, null),
            EnbOwnIcon icon => new(Path.GetFileNameWithoutExtension(icon.Texture!.Name.ToLowerInvariant()) is var name && (name.StartsWith("icon_", StringComparison.Ordinal) || name.StartsWith("im_", StringComparison.Ordinal)) ? name : "icon", icon.Bounds, icon.Brightness, null),
            EnbInterfaceTextElement text => new("text", text.Bounds, text.Brightness, text),
            _ => new("??", default, 0, null),
        })];

        /// <summary>Other than in the earlier client, see AButtonThatDoesNothingIsDim: nothing is chosen, so the client's buttons would do nothing, and here they are dim.</summary>
        public bool NothingIsChosen => Terminal switch { Refining => Station.Refinery184!.ChosenAF8 < 0, Making => Station.Manufacturing18C!.ChosenB8C < 0, _ => false };
        private IEnumerable<EnbOwnWindow.Hit> Dead => Here.Hits.Where(h => Terminal switch
        {
            Refining => h.Part == EnbOwnLaboratory.Press && NothingIsChosen,
            Analysing => h.Part == EnbOwnLaboratory.Press && h.Index == EnbOwnAnalysing.Back && Station.Analyze188!.Works110, // the client takes nothing while it works
            _ => h.Part == EnbOwnLaboratory.Press && NothingIsChosen || h.Part == EnbOwnMaking.Step && Station.Manufacturing18C!.TimeBA8 != 0f,
        });

        public void Same(string what)
        {
            for (int i = 0; i < 2; i++) EnbOwnInterface.Draw(null!);
            NextModernChatTests.NoFault();
            string? over = IdOf(Here.Hover.Part, Here.Hover.Index);
            var here = LookHere();
            NextFixed.Window(what, Here);
            foreach (var hit in Here.Hits)
            {
                string name = IdOf(hit.Part, hit.Index)!;
                NextFixed.Is(name);
                NextFixed.Is(hit.Bounds);
                if (hit.Tip is { } tip) NextFixed.Is(tip);
            }
            if (over is not null)
            {
                NextFixed.Is((Here.Tip ?? ""));
                NextFixed.Is(Here.CardNow?.Title, Here.CardNow?.Subtitle, Here.CardNow?.Sections.Length);
            }
            NextFixed.Is((object)Client.Sent);
            NextFixed.Is((object)Client.Told);
        }

        public void Point(EnbUiPoint at) => (Mouse.X, Mouse.Y) = ((float)(at.X / Desk.Size.Width), (float)(at.Y / Desk.Size.Height));

        public bool Put(ushort key, ushort flags = 0)
        {
            bool taken = EnbOwnInterface.Take(new EnbInputEvent { Key = key, Flags = flags, X = Mouse.X, Y = Mouse.Y });
            NextModernChatTests.NoFault();
            return taken;
        }

        public void Draw()
        {
            for (int i = 0; i < 2; i++) EnbOwnInterface.Draw(null!);
            NextModernChatTests.NoFault();
        }

        public Rect Place(int part, int index = 0) => Here.Hits.Last(h => h.Part == part && h.Index == index).Bounds;

        /// <summary>The mouse on that place; both find it.</summary>
        public string Over(int part, int index = 0)
        {
            Point(new(1, 1));
            Draw();
            Point(Place(part, index).Center);
            Draw();
            Assert.Equal((part, index), Here.Hover);
            if (Alone) return "";
            string id = IdOf(part, index)!;
            return id;
        }

        public void Click(int part, int index = 0, bool right = false)
        {
            string id = Over(part, index);
            Assert.True(Put((ushort)(right ? 2 : 1)));
            Put((ushort)(right ? 2 : 1), 0x1000);
            Desk.Details.Close();
        }

        public void Wheel(int part, int index, int by)
        {
            string id = Over(part, index);
            Put((ushort)(by > 0 ? 0x101 : 0x102));
        }
    }

    /// <summary>A thing no player can use (its profession, field 3, is 7).</summary>
    private const int NobodyMay = 73;

    private static readonly (int Id, int Type, int Level, string Name)[] s_kinds =
    [
        (70, 0xD, 2, "Raw Ore"), (71, 0xD, 0, "Nameless Dust of a Very Long Name that does not Fit into Two Lines of any Window of any Terminal there is in this Station or in the next one"), (72, 0xD, 7, "Beam Lens"), (73, 0xE, 9, "Red Beam"), (74, 0x12, 1, "Focus"), (75, 2, 4, "Shield"),
    ];

    private static void With(string folder, double scale, Action<Pair> body, int width = 1280, int height = 960) => EnbSClientSequenceTests.With(rig =>
    {
        using var both = new Pair(rig, folder, scale);
        body(both);
    }, width, height);

    private static (int, string)[] Alloys(int from, int count) => [.. Enumerable.Range(from, count).Select(i => (300 + i, i % 7 == 3 ? $"Alloy {i:00} of the Longest Name There Is in the Whole of the Galaxy and Beyond" : $"Alloy {i:00}"))];

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1, 1, 200, 1280, 960)]
    [InlineData(1.25, 2, 200, 1280, 960)]
    [InlineData(1, 3, 100, 640, 480)]
    public void RefiningIsAsToday(double scale, int seed, int steps, int width, int height) => With(_folder, scale, both =>
    {
        var random = new Random(seed);
        both.Open(Refining);
        var did = new Dictionary<string, int>();
        int count = 0;
        for (int step = 0; step < steps; step++)
        {
            string what;
            switch (random.Next(12))
            {
                case 0:
                    what = "another list";
                    count = random.Next(4) == 0 ? random.Next(4) : random.Next(5, 40);
                    both.Say(Pair.Formulas("KnownFormula", Alloys(random.Next(3), count)));
                    break;
                case 1 or 2 when both.Here.Hits.Any(h => h.Part == EnbOwnLaboratory.Row):
                    what = "row";
                    var rows = both.Here.Hits.Where(h => h.Part == EnbOwnLaboratory.Row).ToArray();
                    both.Click(EnbOwnLaboratory.Row, rows[random.Next(rows.Length)].Index);
                    break;
                case 3:
                    what = "wheel";
                    var places = both.Here.Hits.Where(h => h.Part is EnbOwnLaboratory.Row or EnbOwnLaboratory.Press or EnbOwnItemWindow.ItemSlot).ToArray();
                    var place = places[random.Next(places.Length)];
                    for (int n = random.Next(1, 5); n > 0; n--) both.Wheel(place.Part, place.Index, random.Next(3) == 0 ? 1 : -1);
                    break;
                case 4 or 5:
                    what = "components";
                    both.Say([.. Enumerable.Range(0, 6).SelectMany(i => Pair.Item("ManufactureComponents", i, random.Next(3) == 0 ? -1 : 70 + random.Next(3), random.Next(4), random.Next(2) == 0 ? -1 : random.Next(200) / 100f)),
                        .. Pair.Item("ManufactureTarget", 0, random.Next(4) == 0 ? -1 : 70 + random.Next(6), random.Next(3), random.Next(200) / 100f), ("Validity", I(random.Next(3) > 0 ? 13 : random.Next(13))), ("AdditionalIterations", I(random.Next(3)))]);
                    break;
                case 6 or 7 when !both.NothingIsChosen:
                    what = "press";
                    both.Click(EnbOwnLaboratory.Press, random.Next(2) == 0 ? EnbOwnRefining.Once : EnbOwnRefining.AllOfIt);
                    break;
                case 8:
                    what = "answer";
                    both.Say(("Validity", I(random.Next(4) == 0 ? random.Next(13) : 0xE + random.Next(4))));
                    break;
                case 9:
                    what = "money";
                    both.Say(("NegotiatedCost", U((ulong)random.Next(2000000))));
                    both.Rich((ulong)random.Next(2000000));
                    break;
                case 10:
                    what = "failure";
                    both.Say(("FailureMessage", S(new[] { "", " ", "It is closed.", "Something went wrong here, and it takes more than one line to say what it was, for there is a lot of it." }[random.Next(4)])));
                    break;
                default:
                    what = "slot";
                    both.Over(EnbOwnItemWindow.ItemSlot, random.Next(3) == 0 ? 0 : 1 << 16 | random.Next(6));
                    break;
            }
            did[what] = did.GetValueOrDefault(what) + 1;
            both.Run(1);
            both.Same($"step {step}: {what}");
        }
        if (steps == 200) Assert.True(both.Client.Sent.Contains("action 2") && both.Client.Sent.Contains("action 3") && both.Client.Told.Count > 3);
    }, width, height);

    /// <summary>The client opens its window at the terminal; Next's stands for it, the hold beside it, the room behind it. Closing one closes all, and without the Modern UI the client's own is there with its picture.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(Refining)]
    [InlineData(Analysing)]
    [InlineData(Making)]
    public void TheClientOpensItAndTheRoomStays(int terminal) => With(_folder, 1, both =>
    {
        EnbInterfaceWindow? Theirs() => terminal switch { Refining => both.Station.Refinery184, Analysing => both.Station.Analyze188, _ => both.Station.Manufacturing18C };
        foreach (bool cross in new[] { true, false })
        {
            both.Open(terminal);
            Assert.True(both.Here.IsOpen && Theirs()!.Open7C && EnbOwnInterface.Replaces(Theirs()!.Key) && both.Station.Behind is null);
            both.Run(2);
            Assert.True(both.Hold.IsOpen);
            both.Client.Sent.Clear();
            if (cross) both.Click(EnbOwnWindow.CloseButton);
            else
            {
                both.Point(both.Place(EnbOwnWindow.Body).Center);
                Assert.True(both.Put(0x1B));
            }
            Assert.False(both.Here.IsOpen);
            both.Run(2);
            Assert.True(Theirs() is null && !both.Here.IsOpen && !both.Hold.IsOpen);
            Assert.Equal(["action 0", "mode 0"], both.Client.Sent);
        }
        // The hold that was open before stays.
        ((EnbPlayerWindows)both.Client.Player1284!).OnAction(8);
        both.Run(2);
        both.Open(terminal);
        both.Run(2);
        both.Click(EnbOwnWindow.CloseButton);
        both.Run(2);
        Assert.True(both.Hold.IsOpen);
        // Switched off while it is open, and on again.
        both.Open(terminal);
        both.Chat.Close();
        Assert.True(!both.Here.IsOpen && Theirs()!.Open7C && both.Station.Behind is not null);
        both.Chat.Open();
        both.Run(2);
        Assert.True(both.Here.IsOpen && both.Station.Behind is null);
        both.Chat.Close();
        both.Station.OpenWindow(EnbStationView.Refinery + terminal, 0);
        both.Run(2);
        Assert.True(!both.Here.IsOpen && both.Station.Behind is not null);
    });

    /// <summary>Things go from the hold onto the terminal and back, by the client's own moves: into the slots of the thing and of the control interface, not into those of the components, and none while it works.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ThingsGoThereAndBack() => With(_folder, 1, both =>
    {
        foreach (var (slot, id, count) in new[] { (0, 73, 1), (1, 70, 5), (2, 74, 1) })
        {
            EnbItemsTestWorld.Set(&both.Cargo(slot)->ItemTemplateID, id);
            EnbItemsTestWorld.Set(&both.Cargo(slot)->StackCount, count);
        }
        both.Open(Analysing);
        both.Run(2);
        var page = both.Station.Analyze188!;
        var here = both.Chat.Terminals.Analysing;
        both.Client.Sent.Clear();
        void Drag(EnbUiPoint from, EnbUiPoint to, ushort flags = 0)
        {
            both.Point(new(1, 1));
            both.Draw();
            both.Point(from);
            both.Draw();
            both.Put(1, flags);
            both.Point(new(from.X + 9, from.Y));
            both.Draw();
            both.Point(to);
            both.Draw();
            both.Put(1, (ushort)(0x1000 | flags));
            both.Run();
        }

        string Moved(EnbUiPoint from, EnbUiPoint to, ushort flags = 0)
        {
            both.Client.Sent.Clear();
            Drag(from, to, flags);
            return string.Join(" ; ", both.Client.Sent);
        }

        EnbUiPoint InHold(int slot) => both.Hold.Hits.Last(h => h.Part == EnbOwnItemWindow.ItemSlot && h.Index == slot).Bounds.Center;
        EnbUiPoint On(int which, int slot = 0) => both.Place(EnbOwnItemWindow.ItemSlot, which << 16 | slot).Center;
        Assert.False(both.Hold.Bounds.Contains(On(0)) || here.Bounds.Contains(InHold(0)));
        Assert.Equal("move 1/0 to 12/0 x1", Moved(InHold(0), On(0)));
        Assert.Equal("move 1/2 to 14/0 x1", Moved(InHold(2), On(2)));
        Assert.Equal("move 1/1 to 12/0 x5", Moved(InHold(1), On(0), 0x100));
        Assert.Equal("move 1/1 to 12/0 x1", Moved(InHold(1), On(0), 0x200));
        Assert.Equal("", Moved(InHold(0), On(1, 2)));
        Assert.Equal("", Moved(InHold(0), new(here.Bounds.X + 5, here.Bounds.Y + 5)));
        // Of several it is asked how many.
        Assert.Equal("", Moved(InHold(1), On(0)));
        Assert.Equal(1, ((EnbPlayerWindows)both.Client.Player1284!).Cargo9C!.TransactionC4!.State00);
        ((EnbPlayerWindows)both.Client.Player1284!).Cargo9C!.TransactionC4!.Cancel();

        both.Say([.. Pair.Item("ManufactureTarget", 0, 73, 1), .. Pair.Item("ManufactureOverride", 0, 74, 1), .. Pair.Item("ManufactureComponents", 0, 70, 2), ("Mode", I(2)), ("Validity", I(13))]);
        both.Run();
        Assert.Equal("move 12/0 to 1/3 x1", Moved(On(0), InHold(3)));
        Assert.Equal("move 14/0 to 1/4 x1", Moved(On(2), InHold(4)));
        Assert.Equal("move 14/0 to 12/0 x1", Moved(On(2), On(0)));
        Assert.Equal("", Moved(On(1), InHold(3)));
        // A press on one takes its own item and no other: the first slot of each of the three has the same number.
        bool Lifts(int which)
        {
            both.Point(On(which));
            both.Draw();
            both.Put(1);
            both.Point(new(On(which).X + 9, On(which).Y));
            both.Draw();
            return both.Desk.Dragged.IsOpen;
        }

        Assert.True(Lifts(2));
        var icons = here.Elements.OfType<EnbOwnIcon>().ToList();
        Assert.Equal(1, icons.Count(i => i.Brightness == .35f));
        Assert.True(icons.Single(i => i.Brightness == .35f).Bounds.Contains(On(2)));
        both.Put(1, 0x1000);
        // The right button says what it is, of a component too; the server hears of it as of the client's own.
        foreach (var (which, name) in new[] { (0, "Red Beam"), (1, "Raw Ore"), (2, "Focus") })
        {
            both.Point(On(which));
            both.Put(2);
            both.Put(2, 0x1000);
            both.Run();
            var shown = both.Desk.Details.Shown;
            Assert.Equal((true, name), (both.Desk.Details.IsOpen, Encoding.Latin1.GetString(shown.Data!.Items54.FindItem(shown.Slot, false)!.Name14.Span)));
            both.Desk.Details.Close();
            both.Draw();
        }
        // While it works nothing comes and nothing goes, and nothing closes it.
        both.Click(EnbOwnLaboratory.Press, EnbOwnAnalysing.Go);
        Assert.True(page.Works110);
        Assert.Equal(("", "", ""), (Moved(InHold(0), On(0)), Moved(On(0), InHold(3)), Moved(On(2), InHold(3))));
        Assert.False(Lifts(0));
        both.Put(1, 0x1000);
        both.Put(0x1B);
        both.Client.Sent.Clear();
        both.Click(EnbOwnWindow.CloseButton);
        both.Click(EnbOwnLaboratory.Press, EnbOwnAnalysing.Back);
        both.Run();
        Assert.True(here.IsOpen && both.Client.Sent.Count == 0);
        // An item that was taken before it began to work, and is let go after.
        both.Say(("Validity", I(0x10)));
        both.Run(260);
        both.Say(("Validity", I(13)));
        both.Run();
        both.Point(On(0));
        both.Draw();
        both.Put(1);
        both.Point(new(On(0).X + 9, On(0).Y));
        both.Draw();
        Assert.True(both.Desk.Dragged.IsOpen);
        page.OnAction(EnbOwnAnalysing.Go);
        both.Client.Sent.Clear();
        both.Point(InHold(3));
        both.Draw();
        both.Put(1, 0x1000);
        both.Run();
        Assert.True(!both.Desk.Dragged.IsOpen && both.Client.Sent.Count == 0);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WithoutAChosenOneNothingIsMade() => With(_folder, 1, both =>
    {
        both.Open(Making);
        both.Say(("Validity", I(13)));
        both.Run();
        both.Draw();
        var page = both.Station.Manufacturing18C!;
        Assert.True(page.ChosenB8C < 0 && page.GetButton(5)!.IsEnabled());
        Assert.Equal(.55f, both.Here.Elements.OfType<EnbInterfaceTextElement>().Single(e => e.Bounds == both.Place(EnbOwnLaboratory.Press, 6)).Opacity);
        both.Client.Sent.Clear();
        both.Click(EnbOwnLaboratory.Press, 6);
        Assert.Empty(both.Client.Sent);
    });

    /// <summary>Other than in the earlier client: with nothing chosen (another list without it, a try that failed) the client's buttons begin nothing, so here they are dim. The earlier client's could be pressed.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AButtonThatDoesNothingIsDim() => With(_folder, 1, both =>
    {
        both.Open(Refining);
        both.Say(Pair.Formulas("KnownFormula", (300, "Alloy"), (301, "Bronze")));
        both.Run();
        both.Click(EnbOwnLaboratory.Row, 0);
        both.Say([.. Pair.Item("ManufactureComponents", 0, 70, 1), ("Validity", I(13)), ("AdditionalIterations", I(3))]);
        both.Run();
        both.Same("can begin");
        float Light() => both.Here.Elements.OfType<EnbInterfaceTextElement>().Single(e => e.Bounds == both.Place(EnbOwnLaboratory.Press, EnbOwnRefining.Once)).Opacity;
        Assert.Equal(1, Light());
        both.Say(Pair.Formulas("KnownFormula", (301, "Bronze")));
        both.Run();
        both.Draw();
        Assert.True(both.Station.Refinery184!.GetButton(1)!.IsEnabled());
        Assert.Equal(.55f, Light());
        both.Client.Sent.Clear();
        both.Click(EnbOwnLaboratory.Press, EnbOwnRefining.Once);
        both.Click(EnbOwnLaboratory.Press, EnbOwnRefining.AllOfIt);
        Assert.Empty(both.Client.Sent);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WithNothingChosenAnotherListBeginsAtItsFirstRow() => With(_folder, 1, both =>
    {
        both.Open(Refining);
        both.Say(Pair.Formulas("KnownFormula", Alloys(0, 40)));
        both.Run();
        for (int i = 0; i < 6; i++) both.Wheel(EnbOwnLaboratory.Row, 2, -1);
        both.Same("moved");
        Assert.Equal(6, both.Chat.Terminals.Refining.FirstSeen);
        both.Say(Pair.Formulas("KnownFormula", Alloys(10, 30)));
        both.Run();
        both.Same("another list");
        Assert.Equal(0, both.Chat.Terminals.Refining.FirstSeen);
    });

    /// <summary>When the list is read again the chosen row comes into sight, from above and from below. After a try that failed none is chosen any more, but its row is lit until the list is moved.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheChosenRowComesIntoSight() => With(_folder, 1, both =>
    {
        both.Open(Refining);
        var here = both.Chat.Terminals.Refining;
        both.Say(Pair.Formulas("KnownFormula", Alloys(0, 60)));
        both.Run();
        both.Click(EnbOwnLaboratory.Row, 9);
        void Move(int by)
        {
            for (int i = 0; i < Math.Abs(by); i++) both.Wheel(EnbOwnLaboratory.Row, 2, Math.Sign(by));
        }

        void Again(string what)
        {
            both.Say(Pair.Formulas("KnownFormula", Alloys(0, 60)));
            both.Run();
            both.Same(what);
        }

        Move(-20);
        both.Same("out of sight above");
        Assert.Equal(20, here.FirstSeen);
        Again("from above");
        Assert.Equal(9, here.FirstSeen);
        Move(-15);
        both.Click(EnbOwnLaboratory.Row, 9);
        Move(24);
        both.Same("out of sight below");
        Assert.Equal(0, here.FirstSeen);
        Again("from below");
        Assert.InRange(here.FirstSeen, 15, 32);

        both.Say([.. Pair.Item("ManufactureComponents", 0, 70, 1), ("Validity", I(13)), ("AdditionalIterations", I(3))]);
        both.Run();
        both.Click(EnbOwnLaboratory.Press, EnbOwnRefining.Once);
        both.Run();
        both.Say(("Validity", I(5))); // a component is missing
        both.Run(3);
        Assert.Equal(-1, both.Station.Refinery184!.ChosenAF8);
        both.Same("failed");
        Assert.Contains(both.Here.Elements.OfType<EnbInterfaceTextElement>(), IsLit);
        Move(-1); // it was the last one in sight, and stays there
        both.Same("moved");
        Assert.DoesNotContain(both.Here.Elements.OfType<EnbInterfaceTextElement>(), IsLit);

        static bool IsLit(EnbInterfaceTextElement element) => ReferenceEquals(element.Texture, EnbModernIcons.Fill(new(.45f, .65f, 1), 60));
    });

    /// <summary>While it works both buttons of analysing are dim; how it went is said of what was tried, whatever lies there by then, and goes with the next try.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void HowItWentIsSaidOfWhatWasTried() => With(_folder, 1, both =>
    {
        both.Open(Analysing);
        both.Say([.. Pair.Item("ManufactureTarget", 0, 72, 1), ("Mode", I(3)), ("Validity", I(13))]);
        both.Run();
        float Light(int button) => both.Here.Elements.OfType<EnbInterfaceTextElement>().Single(e => e.Bounds == both.Place(EnbOwnLaboratory.Press, button)).Opacity;
        both.Draw();
        Assert.Equal((1, 1), (Light(EnbOwnAnalysing.Go), Light(EnbOwnAnalysing.Back)));
        both.Click(EnbOwnLaboratory.Press, EnbOwnAnalysing.Go);
        both.Run();
        both.Point(new(1, 1));
        both.Same("works");
        Assert.Equal((.55f, .55f), (Light(EnbOwnAnalysing.Go), Light(EnbOwnAnalysing.Back)));
        both.Say(("Validity", I(0x10)));
        both.Run(130);
        both.Same("dismantled");
        Assert.Equal((0x10, 3), both.Station.Analyze188!.Outcome);
        both.Say(("Mode", I(2)));
        both.Run();
        both.Same("something else lies there");
        both.Say(("Validity", I(13)));
        both.Run();
        both.Same("can begin again");
        both.Click(EnbOwnLaboratory.Press, EnbOwnAnalysing.Go);
        both.Run();
        both.Same("and does");
        Assert.Equal((0, 0), both.Station.Analyze188!.Outcome);
    });

    /// <summary>While a try at refining is on its way, and for the second its result is told, no other line is taken.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void NoLineIsTakenWhileItRefines() => With(_folder, 1, both =>
    {
        both.Open(Refining);
        both.Say(Pair.Formulas("KnownFormula", Alloys(0, 12)));
        both.Run();
        both.Click(EnbOwnLaboratory.Row, 1);
        both.Say([.. Pair.Item("ManufactureComponents", 0, 70, 1), ("Validity", I(13)), ("AdditionalIterations", I(3))]);
        both.Run();
        foreach (int validity in new[] { 0x10, 0xE })
        {
            both.Click(EnbOwnLaboratory.Press, EnbOwnRefining.Once);
            both.Run();
            both.Click(EnbOwnLaboratory.Row, 2);
            both.Run();
            both.Same("on its way");
            both.Say(("Validity", I(validity)));
            both.Run();
            both.Click(EnbOwnLaboratory.Row, 3);
            both.Run();
            both.Same("told");
            both.Run(80);
            both.Same("over");
            both.Click(EnbOwnLaboratory.Row, 4);
            both.Say(("Validity", I(13)));
            both.Run();
            both.Same("another one");
        }
    });

    /// <summary>A line that was pressed while the list was another one is not taken, nor one that the wheel brought there without its being seen.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AnotherLineUnderAPressIsNotTaken() => With(_folder, 1, both =>
    {
        both.Open(Refining);
        both.Say(Pair.Formulas("KnownFormula", Alloys(0, 30)));
        both.Run();
        both.Client.Sent.Clear();
        both.Over(EnbOwnLaboratory.Row, 2);
        both.Put(1);
        both.Say(Pair.Formulas("KnownFormula", Alloys(10, 30)));
        both.Run();
        both.Put(1, 0x1000);
        Assert.Empty(both.Client.Sent);
        both.Over(EnbOwnLaboratory.Row, 2);
        both.Put(0x102);
        both.Put(1);
        both.Put(1, 0x1000);
        Assert.Equal(["refine 312"], both.Client.Sent);
    });

    /// <summary>Retail's: where there is one choice only it is made at once, and the formulas are asked for; Next's: all tech levels are shown the first time. After "Recent" the way is forgotten, and a success there takes all out before the same is asked for again.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheOnlyChoiceIsMadeAndTheLastOnesAreListed() => With(_folder, 1, both =>
    {
        both.Say([("PrimaryCategories.0.Name", S("Weapons")), ("PrimaryCategories.0.Categories.0.Name", S("Beams")), ("PrimaryCategories.0.Categories.0.Subcategories.2.Name", S("Red")), ("PrimaryCategories.0.Categories.0.Subcategories.2.ID", I(120)),
            ("PrimaryCategories.0.Categories.0.Subcategories.2.Visible", [1]), ("TechLevelFilterBitfield", I(5)), .. Pair.Formulas("KnownFormula", Alloys(0, 5)), .. Pair.Formulas("PreviousAttempts", Alloys(3, 4))]);
        both.Open(Making);
        Assert.Equal(["mode 1", "category 120", "levels True 1FF"], both.Client.Sent);
        both.Click(EnbOwnLaboratory.Row, 1);
        both.Run();
        both.Same("chosen");
        both.Client.Sent.Clear();
        both.Click(EnbOwnMaking.Step, EnbOwnMaking.Recent);
        both.Run();
        Assert.Equal(["action 0"], both.Client.Sent);
        Assert.Equal([EnbOwnMaking.Recent, 0], both.Here.Hits.Where(h => h.Part == EnbOwnMaking.Step).Select(h => h.Index));
        Assert.DoesNotContain(both.Here.Hits, h => h.Part == EnbOwnMaking.TechLevel);
        Assert.Equal("Alloy 03 of", both.Here.Hits.First(h => h.Part == EnbOwnLaboratory.Row).Tip![..11]);
        both.Click(EnbOwnLaboratory.Row, 0);
        both.Say([.. Pair.Item("ManufactureComponents", 0, 70, 1), ("CurrentItemCategory", I(120)), ("Validity", I(13))]);
        both.Run();
        both.Draw();
        // What the laboratory says of the thing is the way to it.
        Assert.Equal([EnbOwnMaking.Recent, 0, 1, 2], both.Here.Hits.Where(h => h.Part == EnbOwnMaking.Step).Select(h => h.Index));
        both.Client.Sent.Clear();
        both.Click(EnbOwnLaboratory.Press, 6);
        both.Click(EnbOwnWindow.CloseButton);
        Assert.True(both.Here.IsOpen); // a second long nothing is taken
        both.Say(("Validity", I(0x10)));
        both.Run(70);
        Assert.Equal(["action 2", "action 0", "make 303"], both.Client.Sent);
        // Too often in a short time: the boxes are away in retail, here they are dim until one more is taken.
        both.Click(EnbOwnMaking.Step, 2);
        both.Click(EnbOwnMaking.Step, 2);
        both.Run();
        for (int i = 0; i < 12; i++) both.Click(EnbOwnMaking.TechLevel, 1 + i % 3);
        Assert.Equal(10, both.Client.Sent.Count(s => s.StartsWith("levels", StringComparison.Ordinal)));
        float Light() => both.Here.Elements.OfType<EnbInterfaceTextElement>().Single(e => e.Bounds == both.Place(EnbOwnMaking.TechLevel, 4)).Opacity;
        both.Draw();
        Assert.Equal(.55f, Light());
        both.Run(330);
        both.Draw();
        Assert.Equal(1, Light());

        // The wheel moves the list from the steps and the tech levels, too.
        both.Say(Pair.Formulas("KnownFormula", Alloys(0, 60)));
        both.Run();
        int first = both.Chat.Terminals.Making.FirstSeen;
        both.Wheel(EnbOwnMaking.Step, 0, -1);
        both.Wheel(EnbOwnMaking.TechLevel, 2, -1);
        both.Run();
        Assert.Equal(first + 2, both.Chat.Terminals.Making.FirstSeen);
    });

    /// <summary>A kind without a name is not offered.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AKindWithoutANameIsNotOffered() => With(_folder, 1, both =>
    {
        both.Say([.. Kinds().Where(k => k.Item1 != "PrimaryCategories.1.Name"), ("PrimaryCategories.1.Name", S(" "))]);
        both.Open(Making);
        both.ToStep(0);
        both.Run();
        both.Same("one has no name");
        Assert.StartsWith("Weapons", Assert.Single(both.Here.Hits, h => h.Part == EnbOwnLaboratory.Row).Tip);
    });

    /// <summary>Before the laboratory is known it says that it waits.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(Refining)]
    [InlineData(Analysing)]
    [InlineData(Making)]
    public void ItWaitsForItsData(int terminal) => With(_folder, 1, both =>
    {
        both.Client.ManufacturingLabObjectId = 0;
        both.Open(terminal);
        Assert.Equal([EnbOwnWindow.Body, EnbOwnWindow.Gear, EnbOwnWindow.CloseButton], both.Here.Hits.Select(static h => h.Part));
        both.Click(EnbOwnWindow.CloseButton);
        both.Run(2);
        Assert.False(both.Here.IsOpen);
    });

    /// <summary>300 quiet frames of the whole client make nothing; a dozen times opened and closed leave nothing.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(Refining)]
    [InlineData(Analysing)]
    [InlineData(Making)]
    public void AQuietTerminalMakesNothingAndLeavesNothing(int terminal) => With(_folder, 1, both =>
    {
        both.Say([.. Kinds(), .. Pair.Formulas("KnownFormula", Alloys(0, 30)), .. Pair.Formulas("PreviousAttempts", Alloys(3, 4))]);
        both.Alone = true;
        void Fill()
        {
            both.Station.OpenWindow(EnbStationView.Refinery + terminal, 0);
            both.Terminal = terminal;
            both.Run(2);
            both.Say([.. Pair.Formulas("KnownFormula", Alloys(0, 30)), .. Pair.Item("ManufactureTarget", 0, 73, 1), .. Pair.Item("ManufactureOverride", 0, 74, 1), .. Enumerable.Range(0, 6).SelectMany(i => Pair.Item("ManufactureComponents", i, 70 + i % 3, i % 2)), ("Mode", I(2)), ("Validity", I(13)), ("AdditionalIterations", I(2)), ("NegotiatedCost", U(1234))]);
            both.Run();
            both.Draw();
            if (terminal == Refining) both.Click(EnbOwnLaboratory.Row, 3);
            if (terminal == Making) both.Click(EnbOwnMaking.Step, 0);
            both.Point(both.Place(EnbOwnItemWindow.ItemSlot, 0).Center);
            both.Run(2);
            Assert.True(both.Here.Elements.OfType<EnbOwnIcon>().Count() >= (terminal == Making ? 12 : 8) && both.Here.CardNow is not null);
        }

        Fill();
        both.Run(40);
        void Quiet()
        {
            both.Desk.Step();
            both.Now += 16;
            EnbSClientSequenceTests.Run(both.Client, both.Rig, 1);
            EnbOwnInterface.Draw(null!);
        }

        for (int i = 0; i < 1100; i++) Quiet();
        EnbAllocations.None(300, Quiet);
        NextModernChatTests.NoFault();
        // A picture of a kind is the client's own again, too.
        var picture = EnbW3DAssetManager.Instance!.GetTexture("IM_0.tga", 0, 0, true)!;
        (uint, int, int, int) Left() => (EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks(), EnbManagedHandles.Live, EnbSurfaceClass.LiveOfThread, picture.RefCount);
        (uint, int, int, int) before = default;
        for (int i = 0; i < 12; i++)
        {
            both.Put(0x1B);
            both.Run(2);
            Assert.False(both.Station.HasTerminal || both.Hold.IsOpen);
            if (i == 3) before = Left();
            if (i == 11) Assert.Equal(before, Left());
            if (i < 11) Fill();
        }
        picture.ReleaseRef();
    });

    // Two kinds, with three and two categories of up to four types, each with one at least that he has formulas of.
    private static (string, byte[])[] Kinds()
    {
        var all = new List<(string, byte[])>();
        for (int a = 0; a < 2; a++)
        {
            all.Add(($"PrimaryCategories.{a}.Name", S(a == 0 ? "Weapons of all Sorts and Sizes" : "Devices")));
            for (int b = 0; b < 3 - a; b++)
            {
                all.Add(($"PrimaryCategories.{a}.Categories.{b}.Name", S($"Category {a}{b}")));
                for (int c = 0; c < 4 - b; c++)
                {
                    string type = $"PrimaryCategories.{a}.Categories.{b}.Subcategories.{c}.";
                    all.AddRange([(type + "Name", S($"Type {a}{b}{c}")), (type + "ID", I(100 + a * 25 + b * 5 + c)), (type + "Visible", [(byte)(c == 1 ? 0 : 1)])]);
                }
            }
        }
        return [.. all];
    }

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1, 1, 200, 1280, 960)]
    [InlineData(1.25, 2, 200, 1280, 960)]
    [InlineData(1, 3, 80, 640, 480)]
    public void MakingIsAsToday(double scale, int seed, int steps, int width, int height) => With(_folder, scale, both =>
    {
        var random = new Random(seed);
        both.Say([.. Kinds(), .. Pair.Formulas("PreviousAttempts", Alloys(3, 9)), ("TechLevelFilterBitfield", I(5))]);
        both.Open(Making);
        var page = both.Station.Manufacturing18C!;
        var did = new Dictionary<string, int>();
        (string, byte[])[] List() => Pair.Formulas("KnownFormula", Alloys(random.Next(3), random.Next(4) == 0 ? random.Next(4) : random.Next(5, 40)));
        for (int step = 0; step < steps; step++)
        {
            string what;
            int frames = 1;
            bool stands = page.TimeBA8 != 0f;
            switch (random.Next(14))
            {
                case 0 or 1 or 2 when !stands && both.Here.Hits.Where(h => h.Part == EnbOwnLaboratory.Row).ToArray() is { Length: > 0 } rows:
                    what = page.StepB98 < 3 ? "choice" : "row";
                    both.Click(EnbOwnLaboratory.Row, rows[random.Next(rows.Length)].Index);
                    // Other than in the earlier client: the list of before is away until the new one comes.
                    if (what == "choice" && page.StepB98 == 3) both.Say(List());
                    break;
                // Other than in the earlier client: the formulas of a kind without a type (a click on the step he is in) come without the steps he has not chosen.
                case 3 when !stands && random.Next(3) == 0 && both.Here.Hits.Where(h => h.Part == EnbOwnMaking.Step && h.Index < 3 && (h.Index != page.StepB98 || page.GetChosen(h.Index) >= 0)).ToArray() is { Length: > 0 } ways:
                    what = "way";
                    both.ToStep(ways[random.Next(ways.Length)].Index);
                    break;
                case 4 when !stands && random.Next(3) == 0:
                    what = "recent";
                    both.Click(EnbOwnMaking.Step, EnbOwnMaking.Recent);
                    break;
                case 5 when !page.RecentBAD && page.StepB98 == 3 && page.RequestsBC0 < 8:
                    what = "level";
                    both.Click(EnbOwnMaking.TechLevel, random.Next(1, 11));
                    break;
                case 6 or 7:
                    what = "components";
                    both.Say([.. Enumerable.Range(0, 6).SelectMany(i => Pair.Item("ManufactureComponents", i, random.Next(3) == 0 ? -1 : 70 + random.Next(3), random.Next(4))), .. Pair.Item("ManufactureTarget", 0, random.Next(4) == 0 ? -1 : 70 + random.Next(6), 1, random.Next(200) / 100f),
                        .. Pair.Item("ManufactureOverride", 0, random.Next(3) == 0 ? -1 : 74, 1), ("Validity", I(random.Next(4) > 0 ? 13 : random.Next(13))), ("MinimumQuality", F(random.Next(5) == 0 ? -1 : random.Next(150) / 100f)), ("MaximumQuality", F(random.Next(5) == 0 ? -1 : random.Next(310) / 100f)),
                        ("ExpectedQuality", F(random.Next(5) == 0 ? -1 : random.Next(310) / 100f))]);
                    break;
                case 8 or 9 when !stands && !both.NothingIsChosen:
                    what = "make";
                    both.Click(EnbOwnLaboratory.Press, 6);
                    break;
                case 10 when page.WaitsForResult && !page.RecentBAD:
                    what = "answer";
                    both.Say(("Validity", I(0xE + random.Next(4))));
                    frames = 70; // the second of the attempt is over
                    break;
                case 11:
                    what = "money or failure";
                    both.Say(("NegotiatedCost", U((ulong)random.Next(2000000))), ("FailureMessage", S(random.Next(3) == 0 ? "The furnace is cold." : "")));
                    both.Rich((ulong)random.Next(2000000));
                    break;
                case 12 when both.Here.Hits.Where(h => h.Part is EnbOwnLaboratory.Row or EnbOwnItemWindow.ItemSlot).ToArray() is { Length: > 0 } places:
                    what = "wheel";
                    var place = places[random.Next(places.Length)];
                    for (int n = random.Next(1, 5); n > 0; n--) both.Wheel(place.Part, place.Index, random.Next(3) == 0 ? 1 : -1);
                    break;
                case 13 when stands:
                    what = "time";
                    frames = 70;
                    break;
                default:
                    what = "slot";
                    both.Over(EnbOwnItemWindow.ItemSlot, random.Next(4) switch { 0 => 0, 1 => 2 << 16, _ => 1 << 16 | random.Next(6) });
                    break;
            }
            did[what] = did.GetValueOrDefault(what) + 1;
            both.Run(frames);
            both.Same($"step {step}: {what}");
        }
        if (steps == 200) Assert.True(both.Client.Sent.Contains("action 2") && both.Client.Sent.Contains("levels True 1FF") && both.Client.Sent.Any(s => s.StartsWith("levels False", StringComparison.Ordinal)) && both.Client.Told.Count > 3);
    }, width, height);

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1, 1, 160, 1280, 960)]
    [InlineData(1.25, 2, 160, 1280, 960)]
    [InlineData(1, 3, 60, 640, 480)]
    public void AnalysingIsAsToday(double scale, int seed, int steps, int width, int height) => With(_folder, scale, both =>
    {
        var random = new Random(seed);
        both.Open(Analysing);
        var did = new Dictionary<string, int>();
        for (int step = 0; step < steps; step++)
        {
            string what;
            int frames = 1;
            var page = both.Station.Analyze188!;
            bool works = page.Works110;
            switch (random.Next(11))
            {
                case 0 or 1 or 2 when !works && page.Outcome.Validity == 0:
                    what = "a thing";
                    both.Say([.. Pair.Item("ManufactureTarget", 0, random.Next(4) == 0 ? -1 : 70 + random.Next(6), random.Next(3), random.Next(200) / 100f), .. Pair.Item("ManufactureOverride", 0, random.Next(3) == 0 ? -1 : 74, random.Next(3)),
                        .. Enumerable.Range(0, 6).SelectMany(i => Pair.Item("ManufactureComponents", i, random.Next(2) == 0 ? -1 : 70 + random.Next(3), random.Next(3))), ("Mode", I(2 + random.Next(2))), ("Validity", I(random.Next(4) > 0 ? 13 : random.Next(13)))]);
                    break;
                case 3:
                    what = "chances";
                    both.Say(("SuccessProbability", F(random.Next(1001) / 1000f)), ("CriticalSuccessProbability", F(random.Next(1001) / 1000f)), ("NegotiatedCost", U((ulong)random.Next(90000))));
                    break;
                case 4 or 5 when !works:
                    what = "go";
                    both.Click(EnbOwnLaboratory.Press, EnbOwnAnalysing.Go);
                    break;
                case 6 when !works:
                    what = "back";
                    both.Click(EnbOwnLaboratory.Press, EnbOwnAnalysing.Back);
                    break;
                case 7 or 8 when works:
                    what = "answer";
                    both.Say(("Validity", I(0xE + random.Next(4))));
                    frames = 130; // the two seconds of the attempt are over
                    break;
                case 9 when page.Outcome.Validity != 0 || works:
                    what = "time";
                    frames = 140;
                    break;
                case 10 when !works && page.Outcome.Validity == 0:
                    what = "failure";
                    both.Say(("FailureMessage", S(new[] { "", " ", "It is closed.", "Something went wrong here, and it takes more than one line to say what it was, for there is a lot of it to be told." }[random.Next(4)])));
                    break;
                default:
                    what = "slot";
                    both.Over(EnbOwnItemWindow.ItemSlot, random.Next(4) switch { 0 => 0, 1 => 2 << 16, _ => 1 << 16 | random.Next(6) });
                    break;
            }
            did[what] = did.GetValueOrDefault(what) + 1;
            both.Run(frames);
            both.Same($"step {step}: {what}");
        }
        Assert.True(both.Client.Sent.Contains("action 2") && both.Client.Sent.Contains("action 0"));
        // What was damaged is tried once more by itself.
        if (both.Station.Analyze188!.Works110) both.Say(("Validity", I(0x10)));
        both.Run(280);
        both.Say([.. Pair.Item("ManufactureTarget", 0, 73, 1), ("Mode", I(3)), ("Validity", I(13)), ("FailureMessage", S(""))]);
        both.Run();
        both.Client.Sent.Clear();
        both.Click(EnbOwnLaboratory.Press, EnbOwnAnalysing.Go);
        both.Say(("Validity", I(0xF)));
        both.Run(130);
        both.Same("damaged");
        both.Run(130);
        both.Same("once more");
        Assert.Equal(["action 2", "action 1", "action 1"], both.Client.Sent);
    }, width, height);
}
