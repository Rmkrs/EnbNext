using System.Numerics;
using System.Reflection;
using System.Text;
using EnbNext.Assets;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using EnbNext.Rendering;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The frames of the player and of his target in the Modern UI on the ported client beside the earlier client's (EnbModernHud): the same ship gives the same bars, texts, buttons and places, the same clicks do the same.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe partial class NextModernFramesTests : IDisposable
{
    private readonly NextModernInventoryTests _globals = new(); // the font, the keys, the faults, the sounds
    public void Dispose() => _globals.Dispose();

    private const BindingFlags Own = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    private sealed class Sky : EnbClientView;

    private sealed class World : EnbSClient, IEnbInterfaceClient
    {
        public readonly List<string> Sent = [];
        public EnbView? Shown;
        public int? Radar;
        EnbView? IEnbInterfaceClient.View1350 => Shown;
        int? IEnbInterfaceClient.RadarCount1354 => Radar;
        void IEnbInterfaceClient.SendMove(int move) => Sent.Add("moves " + move);
        bool IEnbInterfaceClient.SelectTarget12A4(bool next, bool ofKind)
        {
            Sent.Add($"{(next ? "next" : "last")} {(ofKind ? "of the kind" : "of all")}");
            return true;
        }
        public bool IsOut;
        bool IEnbInterfaceClient.IsPlayerIncapacitated() => IsOut;
        bool IEnbInterfaceClient.IsCameraAway => false;
        int IEnbInterfaceClient.Mode136C => 0;
        bool? IEnbInterfaceClient.PrepareWarp1354() => true;
        IEnbRescueDialog? IEnbInterfaceClient.MakeRescueDialog() => null;
        void IEnbInterfaceClient.SetThrust(int direction) => Sent.Add("thrust " + direction);
        void IEnbInterfaceClient.SendTurn(float part) => Sent.Add("turn " + part);
        void IEnbInterfaceClient.SendTilt(float part) => Sent.Add("tilt " + part);
        void IEnbInterfaceClient.SteerSideways(float part) => Sent.Add("sideways " + part);
        void IEnbInterfaceClient.SteerUpwards(float part) => Sent.Add("upwards " + part);
        void IEnbInterfaceClient.SendWarp() => Sent.Add("warp");
        void IEnbInterfaceClient.SendRescueDetailsRequest() => Sent.Add("details");
        public EnbVerbManager? Manager;
        IEnbInterfaceClient? IEnbInterfaceClient.GetSClient() => this;
        EnbVerbManager? IEnbInterfaceClient.Verbs1294 => Manager;
        bool IEnbInterfaceClient.ClearTarget12A4()
        {
            Sent.Add("no target");
            return true;
        }
        void IEnbInterfaceClient.AddChatMessage(int kind, byte* text, bool own) => Sent.Add("says " + kind);
        void IEnbInterfaceClient.SendVerbRequest(uint target, int kind) { }
        void IEnbInterfaceClient.SendPlayerAction(int action, uint target, int value) => Sent.Add($"does {action} {target}");
    }

    /// <summary>What a frame is laid out of, as both have it.</summary>
    private readonly record struct Shown(string Kind, EnbUiRect Bounds, EnbTextureImage? Image)
    {
        public override string ToString() => FormattableString.Invariant($"{Kind} {Bounds.X:F2},{Bounds.Y:F2} {Bounds.Width:F2}x{Bounds.Height:F2} {Image?.Width}x{Image?.Height}");
    }

    private sealed class Both : IDisposable
    {
        public readonly Rig Rig;
        public readonly World Client = new() { FrameTime = 1000, PlayerObjectId = 7 };
        public readonly Sky View;
        public readonly EnbClientGameObject Player;
        public readonly EnbScannerWindow Scanner;
        public readonly EnbOwnDesk Desk;
        public readonly EnbOwnPlayer Self;
        public readonly EnbOwnTarget Target;
        public readonly NextModernChatTests.Mouse Mouse = new();
        private readonly EnbMouseHandler? _mouse = EnbInputHandlers.Mouse;
        private readonly double _scale;
        public uint Time = 5000;

        /// <summary>What is compared: these windows with those groups of the earlier client's.</summary>
        public EnbOwnWindow[] Windows = [];
        public string Distance = "";

        public Both(Rig rig, double scale)
        {
            (Rig, _scale) = (rig, scale);
            EnbFactionNames.Forget();
            EnbPlayerRelationship.Forget();
            Client.LocalPlayer.Initialize(7);
            Client.Manager = new EnbVerbManager(Client);
            View = new Sky { Client4C = Client };
            View.InitializeClientViewRenderResources();
            Player = Object(7, 0);
            Client.AddGameObject(Player);
            var layer = new EnbRenderLayer();
            layer.SetScene(View.GetScene());
            layer.SetCamera(View.GetUiCamera());
            Scanner = new EnbScannerWindow(View, in layer);
            layer.Release();
            Scanner.Load();
            View.Attach(Scanner);
            Scanner.Open();
            EnbInputHandlers.Mouse = Mouse;
            Desk = new(rig.Assets.Dx8!) { Scale = scale, Clock = () => Time };
            Self = new(Desk, () => Client);
            Target = new(Desk, () => Client, () => Scanner);
            Assert.True(Self.Open() && Target.Open());
            // Its trails go by the same time as those of the client.
            Windows = [Self, Target];
        }

        public EnbClientGameObject Object(uint id, byte type) => EnbClientGameObject.Create(Client, type, id);

        public EnbClientGameObject Seen(uint id, byte type)
        {
            var obj = Object(id, type);
            using (EnbTestJets.Make()) obj.SetRenderObj(EnbW3DAssetManager.Instance!.CreateRenderObj("vb_scan")!, 0, 1f);
            Rig.Said.Clear();
            return obj;
        }

        public void Dispose()
        {
            Desk.Dispose();
            Scanner.SetView(null, false);
            Scanner.Release();
            Client.Destroy();
            Client.LocalPlayer.Destroy();
            View.ReleaseClientViewRenderResources();
            View.Destroy();
            Client.Manager!.Destroy();
            EnbFactionNames.Forget();
            EnbPlayerRelationship.Forget();
            EnbInputHandlers.Mouse = _mouse;
        }

        public void Answer(uint id, params uint[] verbs)
        {
            EnbHeapIntSet set = default;
            set.Construct();
            foreach (uint verb in verbs) set.Insert((int)verb);
            Client.Manager!.OnVerbs(id, &set);
            set.Destruct();
        }

        public void Step(uint passed = 20)
        {
            Rig.Pass(passed);
            Client.FrameTime += passed;
            Time += passed;
            var sort = new EnbLocalInterfaceSort(Scanner);
            try { Scanner.Step(); }
            finally { sort.Close(); }
            Desk.Step();
            EnbOwnInterface.Draw(null!);
            NextModernChatTests.NoFault();
        }

        private static string Model(float? filled, bool lit, bool dim) => FormattableString.Invariant($"model {(filled is { } v ? MathF.Round(v, 5) : -1)} {(lit ? "lit" : "")} {(dim ? "dim" : "")}");

        public static IEnumerable<Shown> LookHere(EnbOwnWindow window) => window.Elements.Select(e => e switch
        {
            EnbInterfaceTextElement text => new Shown("picture", text.Bounds, text.Texture),
            EnbOwnFrame frame => new("frame", frame.Bounds, null),
            EnbOwnModel model => new(Model(model.Filled is { } value ? Math.Clamp(value, 0, 1) * .46f : null, model.Lit, model.Colour is not null), model.Bounds, null),
            EnbOwnView view => new Shown("scene", view.Bounds, null),
            _ => throw new InvalidOperationException(e.ToString()),
        });

        public static bool Near(EnbUiRect a, EnbUiRect b) => Math.Abs(a.X - b.X) < 1e-3 && Math.Abs(a.Y - b.Y) < 1e-3 && Math.Abs(a.Width - b.Width) < 1e-3 && Math.Abs(a.Height - b.Height) < 1e-3;

        private static readonly Dictionary<string, int> s_parts = new()
        {
            ["player"] = EnbOwnUnit.Whole, ["target"] = EnbOwnUnit.Whole, ["target/portrait"] = EnbOwnUnit.Portrait, ["player/hull"] = EnbOwnUnit.Hull, ["target/hull"] = EnbOwnUnit.Hull, ["player/shield"] = EnbOwnUnit.Shield,
            ["target/shield"] = EnbOwnUnit.Shield, ["player/energy"] = EnbOwnUnit.Energy, ["cast/skill"] = EnbOwnUnit.Skill, ["cast/interrupt"] = EnbOwnUnit.Interrupt,
        };

        /// <summary>A frame of both, and all they show and answer to.</summary>
        public void Compare(string what, uint passed = 20, int more = 0)
        {
            Step(passed);
            Before?.Invoke();
            Shown[] here = [.. Windows.SelectMany(LookHere).SkipLast(more)];
            NextFixed.Window(what, Windows);
            NextFixed.Is(here.Length);
            // What a scene may have is what the scanner's own window gives it.
            foreach (var view in Self.Elements.Concat(Target.Elements).OfType<EnbOwnView>())
            {
                Assert.Equal(Polygons, view.Polygons);
                Scenes++;
            }
            Compared += here.Length;
        }

        public int Compared, Scenes;

        /// <summary>A tenth of those of space (007E4520, 005C25C0).</summary>
        public float Polygons => (int)(((IEnbInterfaceClient)Client).SpacePolygons * .1f);

        /// <summary>What the earlier client's scanner reads anew in each frame.</summary>
        public Action? Before;

        /// <summary>The mouse on both.</summary>
        public void Point(EnbUiPoint at)
        {
            (Mouse.X, Mouse.Y) = ((float)(at.X / Desk.Size.Width), (float)(at.Y / Desk.Size.Height));
            Step(0);
            Step(0);
        }

        public void PointAt(EnbOwnWindow window, int part, int index = 0) => Point(window.Hits.Last(h => (h.Part, h.Index) == (part, index)).Bounds.Center);

        public void Press(ushort button, bool up = false)
        {
            EnbOwnInterface.Take(new EnbInputEvent { Key = button, Flags = up ? (ushort)0x1000 : (ushort)0, X = Mouse.X, Y = Mouse.Y });
            NextModernChatTests.NoFault();
            var at = Desk.Pointer;
            Step(0);
        }

        /// <summary>What is said about each place of the window.</summary>
        public void Tips(string what, EnbOwnWindow window)
        {
            foreach (var hit in window.Hits.ToArray())
            {
                if (hit.Part is EnbOwnUnit.Whole or EnbOwnUnit.Verb) continue;
                PointAt(window, hit.Part, hit.Index);
                if (window.Hover.Part != hit.Part) continue; // another place lies over its middle
                NextFixed.Is((what, hit.Part, window.Tip ?? ""));
                Told++;
            }
        }

        public int Told;

    }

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

    private static EnbShipAuxData* Ship(EnbClientGameObject obj) => (EnbShipAuxData*)obj.AuxDataTree;

    private static void Vitals(EnbClientGameObject obj, float hull, float hullMost, float shield, float shieldMost, float energy = 0, float energyMost = 0)
    {
        var ship = Ship(obj);
        Set(&ship->HullPoints, hull);
        Set(&ship->MaxHullPoints, hullMost);
        Set(&ship->MaxShieldPower, shieldMost);
        Set(&ship->MaxEnergyPower, energyMost);
        (ship->ShieldPercent.Object.Property.State, ship->ShieldPercent.Ended, ship->ShieldPercent.LastValue) = (1, true, shield);
        (ship->EnergyPercent.Object.Property.State, ship->EnergyPercent.Ended, ship->EnergyPercent.LastValue) = (1, true, energy);
    }

    private static void With(Action<Both> body, double scale = 1, int width = 1024, int height = 768) => Rig.With(rig =>
    {
        using var both = new Both(rig, scale);
        rig.Said.Clear();
        body(both);
    }, width, height);

    private static void Pilot(Both b, string name, string rank, int combat, int explore, int trade)
    {
        var player = (EnbLocalPlayerAuxData*)b.Client.LocalPlayer.Player;
        Set(&Ship(b.Player)->Owner, name);
        Set(&player->RPGInfo.CombatLevel, combat);
        Set(&player->RPGInfo.ExploreLevel, explore);
        Set(&player->RPGInfo.TradeLevel, trade);
        Set(&Ship(b.Player)->Rank, rank);
    }

    private static readonly EnbRgb s_self = new(1, .82f, .35f);

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1)]
    [InlineData(1.25)]
    public void ThePlayerHasHisBarsHisNameAndHisLevel(double scale) => With(b =>
    {
        int n = 0;
        foreach (var (name, rank, level, hull, hullMost, shield, shieldMost, energy, energyMost) in new[]
        {
            ("Glenn", "Captain", 50, 80f, 100f, .5f, 200f, .25f, 400f), ("Glenn", "", 0, 100f, 100f, 1f, 200f, 1f, 400f), ("A name that is much too long for the frame it has", "Grand Admiral", 150, 0f, 100f, 0f, 200f, 0f, 400f),
            ("Glenn", "Captain", 7, .5f, .9f, .333f, 0f, .999f, 0f),
        })
        {
            foreach (bool percent in new[] { false, true })
            {
                Pilot(b, name, rank, level, 0, 0);
                Vitals(b.Player, hull, hullMost, shield, shieldMost, energy, energyMost);
                b.Self.ShowsPercent = b.Target.ShowsPercent = percent;
                // What was lost runs behind the bars, and comes to rest.
                foreach (uint passed in new uint[] { 20, 20, 500, 1000, 1000, 1000 }) b.Compare($"player {n} {percent} {passed}", passed);
            }
            b.Tips("player " + n, b.Self);
            n++;
        }
        Assert.True(b.Compared > 500 && b.Told == 12, $"{b.Compared} {b.Told}");
    }, scale);

    private static void Someone(Both b)
    {
        Pilot(b, "Glenn", "", 5, 1, 1);
        Vitals(b.Player, 90f, 100f, 1f, 50f, .5f, 80f);
    }

    /// <summary>A target of the scanner's; the earlier client's gets what its own scanner would say of it.</summary>
    private static EnbClientGameObject Aim(Both b, uint id, byte type, string danger, bool isLevel, EnbRgb colour)
    {
        var obj = b.Seen(id, type);
        b.Client.AddGameObject(obj);
        EnbHeapString a = default, s = default;
        fixed (byte* p = Encoding.Latin1.GetBytes(danger + "\0")) a.Construct(p);
        s.Construct();
        b.Scanner.SetTarget(obj, in a, in s, isLevel ? 12 : -1);
        a.Destruct();
        s.Destruct();
        return obj;
    }

    private static void Place(EnbClientGameObject obj, Vector3 at, Vector3 velocity = default, float turn = 0f)
    {
        var update = new EnbSimplePositionalData { Time = 1000, Position = at, Orientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, turn), Velocity = velocity };
        EnbPositionState.Delete(obj.PositionState);
        obj.PositionState = EnbSimplePositionState.New(&update);
    }

    private static EnbRgb ColourOf(Both b, EnbClientGameObject obj)
    {
        var colour = EnbPlayerRelationship.GetGutterColours(b.Client, obj).NotTarget.First;
        return new(colour.X, colour.Y, colour.Z);
    }

    private static string NameOf(EnbClientGameObject obj)
    {
        EnbHeapString name = default;
        name.Construct();
        obj.GetDisplayName(ref name);
        string text = Encoding.Latin1.GetString(name.Span);
        name.Destruct();
        return text;
    }

    private static void Lines(Both b)
    {
        Span<byte> room = stackalloc byte[0x40];
        b.Distance = Encoding.Latin1.GetString(b.Scanner.Write(EnbTargetReadout.Distance, room));
    }

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1)]
    [InlineData(1.25)]
    public void TheTargetHasItsBarsItsWordsAndItsButtons(double scale) => With(b =>
    {
        Someone(b);
        uint id = 40;
        foreach (var (type, name, level, danger, hull, hullMost, shield, shieldMost, verbs) in new (byte, string, int, string, float, float, float, float, uint[])[]
        {
            (0, "Drone", 12, "Easy", 40f, 100f, .5f, 200f, [EnbVerbs.Scan, EnbVerbs.Follow, EnbVerbs.Tractor | 5]), (1, "Somebody", 0, "Impossible", 100f, 100f, 1f, 50f, [EnbVerbs.Group, EnbVerbs.Trade, EnbVerbs.Message, EnbVerbs.Follow]),
            (0, "Organic", 3, "", 0f, 0f, .7f, 200f, []), (0, "A thing with no bars and a name that is too long for it", 0, "", 0f, 0f, 0f, 0f, [EnbVerbs.Dock]),
        })
        {
            var obj = Aim(b, ++id, type, danger, false, default);
            Set(&Ship(obj)->Name, name);
            Set(&Ship(obj)->CombatLevel, level);
            Vitals(obj, hull, hullMost, shield, shieldMost);
            Place(obj, new Vector3(0, 1000f + 3000 * (id - 40), 0));
            Place(b.Player, default, id == 41 ? new Vector3(0, .3f, 0) : default);
            b.Answer(id, verbs);
            b.Before = () => Lines(b);
            Lines(b);
            Assert.StartsWith("Dist: ", b.Distance, StringComparison.Ordinal);
            foreach (uint passed in new uint[] { 20, 20, 1000 }) b.Compare(name, passed);
            foreach (var hit in b.Target.Hits.ToArray())
            {
                b.PointAt(b.Target, hit.Part, hit.Index);
                b.Compare(name + " on " + hit.Part + "/" + hit.Index);
            }
            b.Tips(name, b.Target);
            b.Point(new(1, 1));
            Assert.Equal(type == 1, ((EnbOwnFace)typeof(EnbOwnUnit).GetField("_face", Own)!.GetValue(b.Target)!).IsUsed); // no player is kept behind another target
        }
        // No target: no frame.
        b.Scanner.SetTarget(null);
        b.Before = null;
        b.Compare("none");
        Assert.Empty(b.Target.Elements);
        Assert.True(b.Told > 6, b.Told.ToString());
        Assert.True(b.Scenes > 12 && b.Polygons >= 800, $"{b.Scenes} {b.Polygons}");
    }, scale);

    /// <summary>The player's own face, with the polygons a picture of the client's gives one.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void HisFaceHasItsShareOfThePolygons() => With(b =>
    {
        Someone(b);
        b.Step();
        Assert.Empty(b.Self.Elements.OfType<EnbOwnView>());
        using var files = new EnbReadFiles();
        EnbReadFiles.Looks = null;
        var personalities = EnbPersonalityManager.Current;
        EnbPersonalityManager.SetCurrent(new EnbPersonalityManager(b.Rig.Files));
        try
        {
            b.Client.Avatars.Set(7, new EnbClientAvatarObject(EnbClientAvatarData.CreateDefault(0, 0, 0), 1, 1, null) { F221 = 1 });
            for (int i = 0; i < 3; i++) b.Step();
            var view = Assert.Single(b.Self.Elements.OfType<EnbOwnView>());
            Assert.True(view.Scene is not null && b.Polygons >= 800);
            Assert.Equal(b.Polygons, view.Polygons);

            // Without it the frame is narrower at its left; the bars, the name's height and the right edge stay, and the face is not kept.
            (EnbUiRect Bounds, EnbUiRect[] Bars) Frame() => (b.Self.Bounds, [.. b.Self.Hits.Where(static h => h.Part is EnbOwnUnit.Hull or EnbOwnUnit.Shield or EnbOwnUnit.Energy).Select(static h => h.Bounds)]);
            bool IsKept() => ((EnbOwnFace)typeof(EnbOwnUnit).GetField("_face", Own)!.GetValue(b.Self)!).IsUsed;
            var with = Frame();
            Assert.True(IsKept());
            b.Self.ShowsPortrait = false;
            b.Step();
            var without = Frame();
            Assert.Empty(b.Self.Elements.OfType<EnbOwnView>());
            Assert.Single(b.Self.Elements.OfType<EnbOwnFrame>());
            Assert.False(IsKept());
            Assert.Equal((3, with.Bounds.Y, with.Bounds.Height), (without.Bars.Length, without.Bounds.Y, without.Bounds.Height));
            Assert.Equal(with.Bounds.Right, without.Bounds.Right, 6);
            Assert.Equal(with.Bars, without.Bars);
            Assert.InRange(without.Bounds.X, with.Bounds.X + 50, without.Bars[0].X - 1);
            // A press where the face was is beside it; one on the frame chooses the ship itself, as before.
            b.Client.Targeting12A4 = new EnbTargeting(b.Client);
            Assert.Null(b.Desk.WindowAt(new(with.Bounds.X + 30, with.Bars[0].Center.Y)));
            Assert.Same(b.Self, b.Desk.WindowAt(new(without.Bounds.X + 3, with.Bars[0].Center.Y)));
            b.Self.ShowsPortrait = true;
            b.Step();
            b.Step();
            Assert.Equal((with.Bounds, true), (b.Self.Bounds, IsKept()));
            Assert.Equal(with.Bars, Frame().Bars);
            Assert.Single(b.Self.Elements.OfType<EnbOwnView>());
        }
        finally { EnbPersonalityManager.SetCurrent(personalities); }
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ASkillThatCanBeInterruptedStandsUnderIt() => With(b =>
    {
        Someone(b);
        var obj = Aim(b, 60, 0, "Hard", false, default);
        var ship = Ship(obj);
        Set(&ship->Name, "Hacker");
        Vitals(obj, 40f, 100f, .5f, 200f);
        Set(&ship->InterruptibleAbilityName, "Hacking, a skill whose name is much too long for the bar that it stands on");
        (ship->InterruptibleActivationTime.Value, ship->InterruptibleActivationTime.Property.State) = (b.Client.FrameTime + 2000, 2);
        Set(&ship->InterruptState, (EnbInterruptState)1);
        Set(&ship->InterruptProgress, .35f);
        b.Before = () =>
        {
            Lines(b);
        };
        for (int i = 0; i < 6; i++) b.Compare("skill " + i, 100);
        b.Tips("skill", b.Target);
        Assert.True(b.Told >= 5, b.Told.ToString());
        // It is over: two seconds later the bars are gone.
        Set(&ship->InterruptState, (EnbInterruptState)4);
        b.Point(new(1, 1));
        for (int i = 0; i < 25; i++) b.Compare("over " + i, 100);
        // Then the server says that nothing is prepared: no empty bars, not under him and not under the next one.
        Set(&ship->InterruptState, (EnbInterruptState)0);
        for (int i = 0; i < 5; i++) b.Compare("nothing " + i, 100);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AClickDoesWhatItDoesToday() => With(b =>
    {
        Someone(b);
        b.Client.Targeting12A4 = new EnbTargeting(b.Client);
        var obj = Aim(b, 60, 0, "", false, default);
        Set(&Ship(obj)->Name, "Drone");
        Vitals(obj, 40f, 100f, .5f, 200f);
        b.Answer(60, EnbVerbs.Scan, EnbVerbs.Tractor | 5, EnbVerbs.Follow);
        b.Before = () => Lines(b);
        b.Compare("at first");
        int scan = 0, off = 1;
        // A verb runs when the button goes up over it, and is dark as long as it is held there.
        b.PointAt(b.Target, EnbOwnUnit.Verb, scan);
        b.Press(1);
        b.Compare("held", 0);
        Assert.Empty(b.Client.Sent);
        b.Press(1, true);
        Assert.Equal(["does 30 7"], b.Client.Sent);
        b.Client.Sent.Clear();
        // (The light comes back when the mouse moves.)
        b.Point(new(b.Desk.Pointer.X + 2, b.Desk.Pointer.Y));
        b.Compare("let go", 0);
        b.Press(1);
        b.Point(new(1, 1));
        var place = b.Target.Hits.Single(h => (h.Part, h.Index) == (EnbOwnUnit.Verb, scan)).Bounds;
        Assert.Null(b.Target.Elements.OfType<EnbOwnModel>().Single(m => m.Bounds == place).Colour);
        b.Press(1, true);
        Assert.Empty(b.Client.Sent);
        b.Client.Sent.Clear();
        // One that cannot be done does nothing.
        b.PointAt(b.Target, EnbOwnUnit.Verb, off);
        b.Press(1);
        b.Press(1, true);
        Assert.Empty(b.Client.Sent);
        b.Client.Sent.Clear();
        // The right button: a menu, or no target any more.
        b.PointAt(b.Target, EnbOwnUnit.Portrait);
        b.Press(2);
        b.Client.Sent.Clear();
        Assert.Equal(["Clear target"], b.Desk.Menu.Entries.Select(e => e.Label));
        b.Press(2, true);
        b.Desk.Menu.Close();
        b.Target.RightLetsGo = true;
        b.Press(2);
        Assert.Equal(["no target"], b.Client.Sent);
        b.Client.Sent.Clear();
        b.Press(2, true);
        Assert.False(b.Desk.Menu.IsOpen);
        b.Press(1);
        b.Press(1, true);
        b.Client.Sent.Clear();
        // The player himself.
        foreach (int part in new[] { EnbOwnUnit.Hull, EnbOwnUnit.Energy })
        {
            b.PointAt(b.Self, part);
            b.Press(2);
            b.Press(2, true);
            Assert.False(b.Client.Targeting12A4.IsPending10);
            b.Client.Sent.Clear();
            b.Press(1);
            Assert.True(b.Client.Targeting12A4.IsPending10);
            b.Press(1, true);
            b.Client.Sent.Clear();
            b.Client.Targeting12A4 = new EnbTargeting(b.Client);
        }
        b.Client.Targeting12A4 = null;
    });

    private static void Know(Both b, uint id, string name)
    {
        EnbHeapString a = default, none = default;
        fixed (byte* p = Encoding.Latin1.GetBytes(name + "\0")) a.Construct(p);
        none.Construct();
        b.Client.Items.Insert(new EnbItemDefinition(id, 1, 2, null, 3, -1, 4, 4, 5, 6, 7, 8, in a, in none, in none), id);
        a.Destruct();
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatCanBeMinedStandsUnderIt() => With(b =>
    {
        Someone(b);
        EnbSkillNames.Forget();
        var skills = &((EnbLocalPlayerAuxData*)b.Client.LocalPlayer.Player)->RPGInfo.Skills;
        fixed (byte* name = "Prospect\0"u8) Set(&((EnbSkillAuxData*)skills->Begin[EnbSkillNames.Find(name)])->Level, 1);
        skills->Property.State = 1;
        for (uint i = 0; i < 20; i++) Know(b, 300 + i, "Ore of the kind " + i);
        var rock = b.Seen(70, 0x26);
        b.Client.AddGameObject(rock);
        var tree = (EnbHarvestableAuxData*)rock.AuxDataTree;
        Set(&tree->TechLevel, 4);
        tree->HarvestableResources.Property.State = 0;
        b.Scanner.SetTarget(rock);
        b.Before = () => Lines(b);
        b.Compare("not looked at");
        tree->HarvestableResources.Property.State = 2;
        b.Compare("empty");
        foreach (int many in new[] { 1, 4, 7, 12 })
        {
            for (int slot = 0; slot < many; slot++)
            {
                var item = (EnbItemAuxData*)tree->HarvestableResources.Begin[slot];
                Set(&item->ItemTemplateID, 300 + slot);
                Set(&item->StackCount, slot + 1);
                item->Object.Property.State = 2;
            }
            tree->HarvestableResources.Property.State = 2;
            b.Compare("with " + many);
            b.Tips("with " + many, b.Target);
            b.Point(new(1, 1));
        }
        Assert.Equal(4, b.Told);
    });

    /// <summary>The player's other clients, for the frames.</summary>
    private sealed class Far : IEnbOwnFarHarvests
    {
        public EnbOwnFarPilot[] Pilots = [];
        public int? Reactor;
        public readonly List<string> Asked = [];
        public EnbOwnFarHarvest? Open => null;
        public void Take(EnbOwnFarHarvest harvest, int slot) => throw new InvalidOperationException();
        public void Close(EnbOwnFarHarvest harvest) => throw new InvalidOperationException();
        public EnbOwnFarPilot[] At(uint target) => target == 70 ? Pilots : throw new InvalidOperationException();
        public void Prospect(EnbOwnFarPilot pilot, uint target) => Asked.Add($"{pilot.Name} {target}");
        public int? ReactorOf(uint avatar) => avatar == 20 ? Reactor : null;
    }

    /// <summary>Shared harvesting: another client of the player's lends the level of the asteroid, what is in it, and his button.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AnotherClientOfHisHarvestsTheAsteroid() => With(b =>
    {
        Someone(b);
        var rock = b.Seen(70, 0x26);
        b.Client.AddGameObject(rock);
        b.Scanner.SetTarget(rock);
        b.Answer(70, EnbVerbs.Scan);
        b.Before = () => Lines(b);
        b.Compare("alone");
        int alone = b.Target.Elements.Count();
        Assert.Single(b.Target.Hits, static h => h.Part == EnbOwnUnit.Verb);

        var far = new Far { Pilots = [new(Guid.NewGuid(), "Ann", EnbVerbs.Prospect, 0, []), new(Guid.NewGuid(), "Bo", EnbVerbs.Prospect | 3, 4, ["Iron Ore (5)", "Ice (2)"]), new(Guid.NewGuid(), "Cid", 0, 6, ["Gas (1)"])] };
        b.Target.Others = far;
        b.Compare("with others");
        Assert.True(b.Target.Elements.Count() > alone + 2);
        Assert.Equal([0, 1, 2], b.Target.Hits.Where(static h => h.Part == EnbOwnUnit.Verb).Select(static h => h.Index).Order()); // Cid has no button
        b.PointAt(b.Target, EnbOwnUnit.Portrait);
        Assert.Equal("Iron Ore (5)\nIce (2)", b.Target.Tip);
        foreach (var (button, tip) in new[] { (1, "Harvest (Ann)"), (2, "Harvest (Bo)\nOut of range") })
        {
            b.PointAt(b.Target, EnbOwnUnit.Verb, button);
            Assert.Equal(tip, b.Target.Tip);
            b.Press(1);
            b.Press(1, true);
        }

        Assert.Equal(["Ann 70"], far.Asked);
        Assert.Empty(b.Client.Sent);
        void Quiet()
        {
            b.Desk.Step();
            EnbOwnInterface.Draw(null!);
        }
        for (int i = 0; i < 300; i++) Quiet();
        EnbAllocations.None(300, Quiet);

        // Another one stands at that place by the time the button goes up.
        b.PointAt(b.Target, EnbOwnUnit.Verb, 1);
        b.Press(1);
        far.Pilots = [far.Pilots[0] with { Client = Guid.NewGuid(), Name = "Eva" }];
        b.Step();
        b.Press(1, true);
        Assert.Equal(["Ann 70"], far.Asked);

        // He can do it himself: his own button only.
        b.Scanner.SetTarget(null);
        b.Step();
        b.Scanner.SetTarget(rock);
        b.Answer(70, EnbVerbs.Scan, EnbVerbs.Prospect);
        b.Step();
        Assert.Equal([0, 1], b.Target.Hits.Where(static h => h.Part == EnbOwnUnit.Verb).Select(static h => h.Index).Order());

        // His hold is full, and that of one of the others: both stand there dark, and the full one can be asked all the same.
        b.Client.ShipObjectId = b.Client.PlayerObjectId;
        var cargo = &((EnbShipAuxData*)b.Client.GetShipObject()!.AuxDataTree)->Inventory.Cargo;
        cargo->Property.State = 1;
        for (int i = 0; i < cargo->End - cargo->Begin; i++) Set(&((EnbItemAuxData*)cargo->Begin[i])->ItemTemplateID, i == 0 ? 900 : -2);
        far.Asked.Clear();
        far.Pilots = [new(Guid.NewGuid(), "Ann", EnbVerbs.Prospect, 0, [], true), new(Guid.NewGuid(), "Bo", EnbVerbs.Prospect, 4, [], false)];
        b.Client.FrameTime += 250;
        b.Step();
        Assert.Equal([0, 1, 2, 3], b.Target.Hits.Where(static h => h.Part == EnbOwnUnit.Verb).Select(static h => h.Index).Order());
        b.Point(new(1, 1));
        b.Step();
        Assert.Equal(2, b.Target.Elements.OfType<EnbOwnModel>().Count(static m => m.Colour == EnbOwnModel.Dim));
        foreach (int button in new[] { 2, 3 })
        {
            b.PointAt(b.Target, EnbOwnUnit.Verb, button);
            b.Press(1);
            b.Press(1, true);
        }

        Assert.Equal(["Ann 70", "Bo 70"], far.Asked);

        // However many they are, they stand in two rows, for the slots of the bar begin under these, and what can be mined stands beside them.
        foreach (int many in new[] { 1, 2, 3, 4, 5 })
        {
            far.Pilots = [.. Enumerable.Range(0, many).Select(i => new EnbOwnFarPilot(Guid.NewGuid(), "Pilot " + i, EnbVerbs.Prospect, 4, ["Iron Ore (5)"], true))];
            b.Step();
            var verbs = b.Target.Hits.Where(static h => h.Part == EnbOwnUnit.Verb).Select(static h => h.Bounds).ToArray();
            Assert.Equal(many + 2, verbs.Length);
            Assert.True(verbs.Select(static v => Math.Round(v.Y)).Distinct().Count() <= 2, $"{many} others: rows at {string.Join(" ", verbs.Select(static v => Math.Round(v.Y)).Distinct())}");
            for (int i = 0; i < verbs.Length; i++) for (int j = i + 1; j < verbs.Length; j++) Assert.True(verbs[i].Right <= verbs[j].X || verbs[j].Right <= verbs[i].X || verbs[i].Bottom <= verbs[j].Y || verbs[j].Bottom <= verbs[i].Y, $"{many} others: {verbs[i]} and {verbs[j]}");
        }

        b.Target.Others = null;
        b.Step();
        Assert.Equal(2, b.Target.Hits.Count(static h => h.Part == EnbOwnUnit.Verb));
    });

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1024, 768)]
    [InlineData(1600, 900)] // the action bar has one row there
    public void TheyStandWhereThePlayerPutsThem(int width, int height) => With(b =>
    {
        Someone(b);
        var obj = Aim(b, 60, 0, "", false, default);
        Vitals(obj, 40f, 100f, .5f, 200f);
        b.Answer(60, EnbVerbs.Scan, EnbVerbs.Tractor, EnbVerbs.Trade, EnbVerbs.Follow);
        b.Before = () => Lines(b);
        string folder = Path.Combine(Path.GetTempPath(), "enbnext-frames-" + Guid.NewGuid().ToString("N"));
        var layout = new EnbUiLayoutProfiles(Path.Combine(folder, "layouts.json"));
        layout.SetContext(false, b.Desk.Size);
        layout.Begin();
        layout.Create("Mine", false);
        Assert.True(layout.Save(), layout.Error);
        void Choose(string option, bool on)
        {
            layout.Begin();
            layout.SetOption(option, on);
            Assert.True(layout.Save(), layout.Error);
        }
        b.Desk.Layout = layout;
        b.Compare("as it is made");
        foreach (string option in new[] { "TargetFrame/Verbs=125", "TargetFrame/Verbs=150", "TargetFrame/Verbs=175", "TargetFrame/Verbs=200", EnbOwnHud.OneRow, EnbOwnHud.TwoRows })
        {
            Choose(option, true);
            b.Compare(option);
            Choose(option, false);
        }
        b.Compare("as before");
        Directory.Delete(folder, true);
    }, 1, width, height);

    [InstalledRetailFact(windowsOnly: true)]
    public void AQuietFrameMakesNothingAndNothingIsLeft() => With(b =>
    {
        Someone(b);
        var obj = Aim(b, 60, 0, "Hard", false, default);
        Set(&Ship(obj)->Name, "Drone");
        Vitals(obj, 40f, 100f, .5f, 200f);
        b.Answer(60, EnbVerbs.Scan, EnbVerbs.Follow);
        for (int i = 0; i < 20; i++) b.Step(200);
        b.PointAt(b.Target, EnbOwnUnit.Hull);
        void Quiet()
        {
            b.Desk.Step();
            EnbOwnInterface.Draw(null!);
        }
        for (int i = 0; i < 300; i++) Quiet();
        int laid = b.Target.Layouts + b.Self.Layouts;
        EnbAllocations.None(300, Quiet);
        NextModernChatTests.NoFault();
        Assert.Equal(laid, b.Target.Layouts + b.Self.Layouts);
        // Nor does one in which the bars move.
        float shield = .5f;
        void Moves()
        {
            Ship(obj)->ShieldPercent.LastValue = shield = shield > .9f ? .1f : shield + .001f;
            b.Time += 20;
            Quiet();
        }
        for (int i = 0; i < 900; i++) Moves();
        EnbAllocations.None(300, Moves);
        Assert.True(b.Target.Layouts > 1000);
        uint heap = 0;
        for (int i = 0; i < 100; i++)
        {
            b.Self.Close();
            b.Target.Close();
            Assert.True(b.Self.Open() && b.Target.Open());
            b.Step(0);
            Assert.NotEmpty(b.Target.Elements);
            if (i == 5) heap = EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;
        }
        Assert.Equal(heap, EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheMenuNamesTheFactionAndTheWiki() => With(b =>
    {
        Someone(b);
        var obj = Aim(b, 60, 0, "", false, default);
        Set(&Ship(obj)->Name, "Drone");
        Set(&Ship(obj)->FactionIdentifier, "red_dragon");
        var done = new List<string>();
        (b.Target.FactionName, b.Target.ShowFaction, b.Target.Wiki) = (f => f == "red_dragon" ? "Red Dragon" : null, f => done.Add("faction " + f), n => done.Add("wiki " + n));
        b.Step();
        string[] Open()
        {
            b.PointAt(b.Target, EnbOwnUnit.Portrait);
            b.Press(2);
            b.Press(2, true);
            return [.. b.Desk.Menu.Entries.Select(e => e.Label)];
        }
        Assert.Equal(["Show faction: Red Dragon", "Look up on wiki", "Clear target"], Open());
        foreach (int entry in new[] { 0, 1, 2 })
        {
            if (!b.Desk.Menu.IsOpen) Open();
            b.Point(b.Desk.Menu.Entries.ElementAt(entry).Bounds.Center);
            b.Press(1);
            b.Press(1, true);
        }
        Assert.Equal(["faction red_dragon", "wiki " + NameOf(obj)], done);
        Assert.Equal(["no target"], b.Client.Sent);
        // A player has no page.
        var other = Aim(b, 61, 1, "", false, default);
        b.Step();
        Assert.Equal(["Clear target"], Open());
    });
}
