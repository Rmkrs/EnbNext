using System.Numerics;
using System.Text;
using EnbNext.Engine;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Placed = EnbNext.Net7.Tests.EnbTargetReticleTests.Placed;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;
using Seen = EnbNext.Net7.Tests.EnbGutterRadarTests.Seen;

namespace EnbNext.Net7.Tests;

/// <summary>The scene of the star map (starmap_pip.cpp), filled by the radar system, with the installed icons and text styles.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbStarMapPipTests
{
    internal sealed class Client : EnbSClient
    {
        public readonly List<string> Lines = [];
        public override void AddChatMessage(int kind, byte* text, bool plain) => Lines.Add($"{kind} {plain} {System.Runtime.InteropServices.Marshal.PtrToStringAnsi((nint)text)}");
    }

    /// <summary>The player at 0, 0; the map in a window, 200 wide and 100 high round (-60, 70).</summary>
    internal sealed class Map : IDisposable
    {
        public readonly Client Client = new();
        public readonly Seen Seen;
        public readonly EnbRadarSystem Radar;
        public readonly EnbGalaxyMapPipTests.View View = new();
        public readonly EnbGalaxyMapPipTests.Window Window;
        public readonly EnbGalaxyMapPipTests.Model Model = new();
        public readonly EnbGalaxyMapPipTests.Place Place;
        public readonly List<string> Sounds = [];
        public EnbStarMapPip Pip;
        public readonly Rig Rig;
        private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _savedSound = EnbRslSoundSystem.LoadAudioResource;

        public Map(Rig rig, EnbOptionsManager? options = null)
        {
            Rig = rig;
            rig.Pass(10);
            Client.Options = options;
            Seen = new Seen(rig, Client);
            Radar = new EnbRadarSystem(Client) { Options = options };
            Client.MainView1354!.Radar80 = Radar;
            Client.Targeting12A4 = new EnbTargeting(Client);
            Client.Connection1124 = EnbPacketCacheConnection.Create(EnbConnection.CreateNothing());
            View.InitializeClientViewRenderResources();
            Window = new EnbGalaxyMapPipTests.Window(View);
            View.Attach(Window);
            Place = new EnbGalaxyMapPipTests.Place(Model);
            EnbRslSoundSystem.LoadAudioResource = (name, mode) => { Sounds.Add(Encoding.Latin1.GetString(name) + " " + mode); return null; };
            Pip = Shown();
            rig.Said.Clear();
        }

        public EnbStarMapPip Shown()
        {
            var pip = new EnbStarMapPip(Client);
            Assert.True(pip.Attach(Window, Place, 5));
            Window.Open();
            var sort = new EnbLocalInterfaceSort(Window);
            try { Assert.True(pip.SetActive(true)); }
            finally { sort.Close(); }
            return pip;
        }

        public void Hide(EnbStarMapPip pip)
        {
            if (pip.Active40) Assert.True(pip.SetActive(false));
            Window.Close();
            Assert.True(pip.Detach());
            pip.Destroy();
        }

        public EnbClientGameObject Player => Seen.World.Player;

        /// <summary>An object; <paramref name="isNavigation"/>: with navigation data that says it is known.</summary>
        public Placed Add(uint id, float x, float y, byte type = 0x19, bool isNavigation = true, float radius = 5f, bool isKnown = true)
        {
            var obj = new Placed(Client, type, id, new Vector3(x, y, 30f * id), radius);
            Client.AddGameObject(obj);
            if (isNavigation) EnbNavigationData.ApplyPacket(EnbNavigationData.FindOrCreate(obj.Address, true), 1e6f, isKnown ? (byte)1 : (byte)0, 1, 0);
            Rig.Said.Clear();
            return obj;
        }

        public void Pass()
        {
            var sort = new EnbLocalInterfaceSort(Window);
            Radar.Refresh(null, Pip, Seen.World.Scene);
            sort.Close();
        }

        /// <summary>The mouse at a point of the picture, 0..1 from the left and from the top.</summary>
        public void PutMouse(float x, float y) => Pip.Gadget38!.HitTest((-160f + 200f * x + 320f) / 640f, (240f - 120f + 100f * y) / 480f);

        public void Dispose()
        {
            if (Pip.Window3C is not null) Hide(Pip);
            Window.SetView(null, false);
            Window.Release();
            View.ReleaseClientViewRenderResources();
            View.Destroy();
            Place.ReleaseRef();
            Model.ReleaseRef();
            Client.MainView1354!.Radar80 = null;
            Radar.Destroy();
            EnbRslSoundSystem.LoadAudioResource = _savedSound;
            EnbConnection.Delete(&Client.Connection1124->Base.Base);
            Client.Connection1124 = null;
            Seen.Dispose();
        }
    }

    private static EnbStarMapObjectPresentation Data(EnbClientGameObject obj) => EnbStarMapObjectPresentation.FindOrCreate(obj, false)!;
    private static Vector3 Eye(EnbStarMapPip pip) => EnbGalaxyLineRenderObj.PlaceOf(pip.Camera0C!);
    private static Vector2 PointOf(EnbClientGameObject obj) => new(Data(obj).MapPositionX, Data(obj).MapPositionY);

    private static void Near(Vector2 expected, Vector2 actual, float by = 0.02f) => Assert.True((expected - actual).Length() < by, expected + " " + actual);

    private static EnbOptionsManager EmptyLabels()
    {
        var options = Options();
        options.FindInteger("Starmap_Label"u8)->Value = 3;
        return options;
    }

    private static void Set(EnbAuxDataString* to, string text)
    {
        EnbRuntimeHeap.Free(to->Value);
        fixed (byte* bytes = Encoding.Latin1.GetBytes(text + "\0")) to->Value = EnbRuntimeHeap.StrDup(bytes);
        to->Property.State = 1;
    }

    internal static void Name(EnbClientGameObject obj, string name)
    {
        var tree = (EnbShipAuxData*)obj.AuxDataTree;
        Set(&tree->Name, name);
        Set(&tree->Owner, name);
    }

    /// <summary>Retail's defaults in a player's options, without a file.</summary>
    internal static EnbOptionsManager Options() => EnbOptionsManager.Load(1, default, new EnbIniTestDocs.TextFiles(""));

    [InstalledRetailFact(windowsOnly: true)]
    public void All_of_the_sector_fits_into_the_picture() => Rig.With(rig =>
    {
        using var map = new Map(rig);
        var pip = map.Pip;
        Assert.False(pip.HasBounds50);
        Assert.Same(map.Player, map.Client.ClientRemoveGameObject(9));
        map.Radar.Refresh(null, pip, map.Seen.World.Scene); // no player: told, and nothing is done
        rig.Said.Clear();
        pip.Begin(null, null); // nothing in the sector: no bounds
        Assert.False(pip.HasBounds50);
        Assert.True(pip.Gadget38 is { } gadget && !gadget.IsEnabled());
        map.Client.AddGameObject(map.Player);
        var (east, west) = (map.Add(4, 1000f, 500f), map.Add(5, -1000f, -500f));
        var ship = map.Add(6, 5000f, 0f, 1, false);
        map.Pass();
        Assert.True(pip.HasBounds50 && pip.Gadget38.IsEnabled());
        Assert.Equal((new Vector2(-1005f, -505f), new Vector2(1005f, 505f), new Vector2(2010f, 1010f)), (pip.Least74, pip.Most7C, pip.Range84)); // a ship that has no navigation data is no part of it
        float fit = MathF.Min(200f / 2010f, 100f / 1010f);
        Assert.Equal((fit, 1f, fit), (pip.Fit54, pip.Zoom58, pip.Scale5C));
        Assert.Equal((9u, new Vector3(0f, 0f, 200f)), (pip.Followed60, pip.Eye68));
        Near(new Vector2(0.5f + 1000f * fit / 200f, 0.5f - 500f * fit / 100f), PointOf(east));
        Near(new Vector2(0.5f - 1000f * fit / 200f, 0.5f + 500f * fit / 100f), PointOf(west));
        Near(new Vector2(0.5f), PointOf(map.Player));
        Assert.Null(EnbStarMapObjectPresentation.FindOrCreate(ship, false)); // only with "Starmap_Label"
        // The icon stands on a pixel of the display, 1.6 to a unit, rounded down.
        var icon = Data(east).GetIconPlace();
        Near(new Vector2(MathF.Floor(1.6f * (1000f * fit)) / 1.6f, MathF.Floor(1.6f * (500f * fit)) / 1.6f), new Vector2(icon.X, icon.Y), 1e-4f);
        Assert.Equal(0f, icon.Z);
        icon = Data(west).GetIconPlace();
        Near(new Vector2(MathF.Floor(1.6f * (-1000f * fit)) / 1.6f, MathF.Floor(1.6f * (-500f * fit)) / 1.6f), new Vector2(icon.X, icon.Y), 1e-4f);
        Assert.Equal(new Vector3(0f, 0f, 200f), Eye(pip));

        // It flies on: the bounds grow, the picture stays as large as it is, down to half of what fits.
        east.At = new Vector3(1500f, 500f, 0f);
        map.Pass();
        Assert.True(pip.HasGrown51);
        Assert.Equal(new Vector2(1505f, 505f), pip.Most7C);
        map.Pass();
        Assert.False(pip.HasGrown51);
        float fit2 = 200f / 2510f;
        Assert.Equal((fit2, fit / fit2, fit), (pip.Fit54, pip.Zoom58, pip.Scale5C), new Few());
        east.At = new Vector3(20000f, 505f, 0f);
        map.Pass();
        map.Pass();
        Assert.Equal((200f / 21010f, fit / (200f / 21010f)), (pip.Fit54, pip.Zoom58), new Few2());
        pip.GoHome(true);
        Assert.Equal((0.5f, 0.5f * pip.Fit54), (pip.Zoom58, pip.Scale5C));
        east.At = new Vector3(40000f, 505f, 0f);
        map.Pass();
        map.Pass();
        Assert.Equal((200f / 41010f, 0.5f * 41010f / 21010f), (pip.Fit54, pip.Zoom58), new Few2());
        pip.GoHome(false);
        Assert.NotEqual(0.5f, pip.Zoom58);

        // Each of the four edges by itself.
        var (least, most) = (pip.Least74, pip.Most7C);
        void Grows(Placed obj, Vector3 to, Vector2 leastNow, Vector2 mostNow)
        {
            obj.At = to;
            map.Pass();
            Assert.Equal((true, leastNow, mostNow, mostNow - leastNow), (pip.HasGrown51, pip.Least74, pip.Most7C, pip.Range84));
            map.Pass();
            Assert.False(pip.HasGrown51);
        }
        Grows(east, new Vector3(40000f, 905f, 0f), least, new Vector2(most.X, 910f));
        Grows(east, new Vector3(40010f, 905f, 0f), least, new Vector2(40015f, 910f));
        Grows(west, new Vector3(-1000f, -600f, 0f), new Vector2(least.X, -605f), new Vector2(40015f, 910f));
        Grows(west, new Vector3(-1100f, -600f, 0f), new Vector2(-1105f, -605f), new Vector2(40015f, 910f));

        // Another sector: as at the start.
        Assert.Empty(rig.Said);
        string[] Told()
        {
            string[] told = [.. rig.Said.Where(x => x != $"{0x102}")]; // an icon that large wants the picture of the object, which has no model here
            rig.Said.Clear();
            return told;
        }
        pip.Reset();
        Assert.False(pip.HasBounds50 || pip.HasGrown51 || pip.Gadget38.IsEnabled());
        east.At = new Vector3(100f, 0f, 0f);
        map.Client.ClientRemoveGameObject(5)!.Destroy();
        rig.Said.Clear(); // of the object, which has no bones
        map.Pass();
        Assert.Equal((new Vector2(-1f, -5f), new Vector2(105f, 5f)), (pip.Least74, pip.Most7C));
        Assert.Empty(Told());
        // Nothing wide or high enough: told, each frame.
        pip.Reset();
        east.Wide = map.Player.Radius = 0f;
        east.At = new Vector3(100f, 0f, 0f);
        map.Pass();
        Assert.Equal([$"{0x39A}", $"{0x39A}", $"{0xA2}"], Told()); // the bounds, that they have grown, and the bar
        map.Pass();
        Assert.Equal([$"{0x39A}", $"{0xA2}"], Told());
        east.At = new Vector3(0f, 100f, 0f);
        pip.Reset();
        map.Pass();
        Assert.Equal([$"{0x399}", $"{0x399}", $"{0xA2}"], Told()); // the bounds, that they have grown, and the bar
    });

    private sealed class Few : IEqualityComparer<(float A, float B, float C)>
    {
        public bool Equals((float A, float B, float C) a, (float A, float B, float C) b) => MathF.Abs(a.A / b.A - 1f) < 1e-5f && MathF.Abs(a.B / b.B - 1f) < 1e-5f && MathF.Abs(a.C / b.C - 1f) < 1e-5f;
        public int GetHashCode((float A, float B, float C) a) => 0;
    }

    private sealed class Few2 : IEqualityComparer<(float A, float B)>
    {
        public bool Equals((float A, float B) a, (float A, float B) b) => MathF.Abs(a.A / b.A - 1f) < 1e-5f && MathF.Abs(a.B / b.B - 1f) < 1e-5f;
        public int GetHashCode((float A, float B) a) => 0;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void The_mouse_moves_it_and_finds_what_is_there() => Rig.With(rig =>
    {
        using var map = new Map(rig);
        var pip = map.Pip;
        var (east, west) = (map.Add(4, 1000f, 500f), map.Add(5, -1000f, -500f));
        // Before there are bounds the mouse does nothing.
        Assert.False(pip.HasThingUnderMouse() || pip.SelectThingUnderMouse());
        pip.Zoom(1f);
        pip.MoveTo(new Vector2(50f, 50f));
        Assert.Equal((1f, new Vector2(0f, 0f)), (pip.Zoom58, new Vector2(pip.Eye68.X, pip.Eye68.Y)));
        map.Pass();

        var at = PointOf(east);
        map.PutMouse(at.X, at.Y);
        map.Pass();
        Assert.True(map.Radar.IsMouseInStarMap4C);
        Assert.Same(east, map.Radar.UnderMouse);
        Assert.Equal(EnbRadarChoice.UnderMouse, EnbRadarData.FindOrCreate(east, false)!.Choice);
        map.PutMouse(0.5f, 0.2f);
        map.Pass();
        Assert.Null(map.Radar.UnderMouse);
        Assert.False(pip.HasThingUnderMouse() || pip.SelectThingUnderMouse() || pip.FollowThingUnderMouse());
        map.PutMouse(at.X, at.Y);
        pip.Gadget38!.Drags48 = true; // while it is dragged nothing is under the mouse
        map.Pass();
        Assert.Null(map.Radar.UnderMouse);
        pip.Gadget38.Drags48 = false;
        map.Pass();
        Assert.True(pip.HasThingUnderMouse());
        map.Sounds.Clear();
        Assert.True(pip.SelectThingUnderMouse());
        Assert.Equal("TextClick01.wav 2", Assert.Single(map.Sounds));
        Assert.True(map.Client.Targeting12A4!.IsPending10);
        map.Client.Targeting12A4 = null;
        Assert.False(pip.SelectThingUnderMouse());
        Assert.Equal([$"{0x2AF}"], rig.Said);
        rig.Said.Clear();

        // It stays on that; on nothing; on the player.
        Assert.True(pip.FollowThingUnderMouse());
        Assert.Equal(4u, pip.Followed60);
        map.Pass();
        Near(new Vector2(0.5f), PointOf(east));
        pip.FollowShip(false);
        Assert.Equal(0u, pip.Followed60);
        pip.MoveTo(new Vector2(-300f, 100f));
        map.Pass();
        Assert.Equal((-300f * pip.Scale5C, 100f * pip.Scale5C), (pip.Eye68.X, pip.Eye68.Y));
        pip.FollowShip(true);
        Assert.Equal(9u, pip.Followed60);
        map.Pass();
        Near(new Vector2(0.5f), PointOf(map.Player));
        // The thing that is followed has gone: it stays where it is.
        pip.FollowShip(false);
        pip.MoveTo(new Vector2(200f, 100f));

        // No farther than the bounds; the point under the mouse and back.
        foreach (var (to, expected) in new[] { (new Vector2(3000f, 2000f), new Vector2(1005f, 505f)), (new Vector2(-3000f, -2000f), new Vector2(-1005f, -505f)), (new Vector2(float.NaN), new Vector2(-1005f, -505f)) })
        {
            pip.MoveTo(to);
            Assert.Equal((expected.X * pip.Scale5C, expected.Y * pip.Scale5C), (pip.Eye68.X, pip.Eye68.Y));
        }
        pip.MoveTo(new Vector2(200f, 100f));
        Near(new Vector2(200f, 100f), pip.PlaceAt(new Vector2(0.5f)), 0.01f);
        Near(new Vector2(200f - 100f / pip.Scale5C, 100f + 50f / pip.Scale5C), pip.PlaceAt(Vector2.Zero), 0.1f);
        var there = pip.PlaceAt(PointOf(east));
        pip.MoveTo(Vector2.Zero);
        map.Pass();

        // Twice the way: larger round its middle; never below half.
        pip.MoveTo(new Vector2(200f, 100f));
        pip.Zoom(0.5f);
        Assert.Equal((2f, 2f * pip.Fit54), (pip.Zoom58, pip.Scale5C));
        Near(new Vector2(200f, 100f), new Vector2(pip.Eye68.X, pip.Eye68.Y) / pip.Scale5C, 0.01f);
        pip.Zoom(0f);
        pip.Zoom(float.NaN);
        Assert.Equal(0.5f, pip.Zoom58);
        pip.Zoom(-5f);
        Assert.Equal(0.5f, pip.Zoom58);
        pip.Zoom(0.5f);
        Assert.Equal(1f, pip.Zoom58);
        pip.Zoom(-0.125f);
        Assert.Equal(0.75f, pip.Zoom58);
        _ = there;
        Assert.Empty(rig.Said);

        // The main view without a radar: told by each.
        map.Client.MainView1354!.Radar80 = null;
        Assert.False(pip.SelectThingUnderMouse() || pip.HasThingUnderMouse() || pip.FollowThingUnderMouse());
        Assert.Equal([$"{0x2A6}", $"{0x2CA}", $"{0x2DF}"], rig.Said);
        rig.Said.Clear();
        map.Client.MainView1354.Radar80 = map.Radar;
        // A search that was begun and never ended.
        pip.Begin(null, new EnbStarMapHoverResolver());
        pip.Begin(null, null);
        Assert.Equal([$"{0x11B}"], rig.Said);
        rig.Said.Clear();
        pip.Show(new EnbRadarSystemDataCache());
        Assert.Equal([$"{0x6B}", $"{0x169}"], rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_bars_show_which_part_is_seen() => Rig.With(rig =>
    {
        using var map = new Map(rig);
        var pip = map.Pip;
        var bars = map.Pip.Bars;
        map.Add(4, 1000f, 500f);
        map.Add(5, -1000f, -500f);
        Assert.Equal((-160f, 20f, 200f), (bars.Across.Corner10C.X, bars.Across.Corner10C.Y, bars.Across.Size114));
        map.Pass();
        Assert.False(bars.Across.IsHidden() || bars.Down.IsHidden());
        pip.FollowShip(false);

        // Three times the bounds is all there is; with a zoom of 1 a third of it is in the picture, from none to two thirds before it.
        void Bars(Vector2 to, float along, float down, float size)
        {
            pip.MoveTo(to);
            Assert.Equal((200f * size, 100f * size, -160f + 200f * along, 120f - 100f * down), (bars.Across.Length, bars.Down.Length, bars.Across.Transform.M14, bars.Down.Transform.M24), new Four());
        }
        Bars(new Vector2(-1005f, 505f), 0f, 0f, 1f / 3f);
        Bars(Vector2.Zero, 1f / 3f, 1f / 3f, 1f / 3f);
        Bars(new Vector2(1005f, -505f), 2f / 3f, 2f / 3f, 1f / 3f);
        Bars(new Vector2(502.5f, 505f), 0.5f, 0f, 1f / 3f);
        pip.Zoom(0.5f);
        Bars(new Vector2(1005f, -505f), 5f / 6f, 5f / 6f, 1f / 6f);
        pip.Reset();
        Assert.True(bars.Across.IsHidden() && bars.Down.IsHidden());
        Assert.Empty(rig.Said);
    });

    private sealed class Four : IEqualityComparer<(float, float, float, float)>
    {
        public bool Equals((float, float, float, float) a, (float, float, float, float) b)
            => MathF.Abs(a.Item1 - b.Item1) < 1e-2f && MathF.Abs(a.Item2 - b.Item2) < 1e-2f && MathF.Abs(a.Item3 - b.Item3) < 1e-2f && MathF.Abs(a.Item4 - b.Item4) < 1e-2f;
        public int GetHashCode((float, float, float, float) a) => 0;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void Names_stand_at_their_icons() => Rig.With(rig =>
    {
        var options = Options();
        options.FindInteger("Starmap_Label"u8)->Value = 0;
        using var map = new Map(rig, options);
        var pip = map.Pip;
        pip.ToggleShowsAll(); // no bounds yet: nothing
        Assert.Equal(0, pip.ShowsNamesC0);
        Name(map.Player, "Me");
        var mate = map.Add(3, 100f, 50f, 1, false);
        Name(mate, "Mate");
        var other = map.Add(6, 200f, 50f, 1, false);
        Name(other, "Other");
        var help = map.Add(7, 300f, 50f, 1, false);
        Name(help, "Help");
        ((EnbShipAuxData*)help.AuxDataTree)->IsRescueBeaconActive.Value = 1;
        var npc = map.Add(8, 400f, 50f, 0);
        Name(npc, "Npc");
        var far = map.Add(10, 1000f, 500f, 0, isKnown: false);
        Name(far, "Far");
        var none = map.Add(11, -1000f, -500f, 0);
        Name(none, "");
        var group = &((EnbLocalPlayerAuxData*)map.Client.LocalPlayer.Player)->GroupInfo;
        for (int i = 0; i < 5; i++) ((EnbGroupMemberAuxData*)group->Members.Begin[i])->GameID.Value = i == 4 ? 3 : -1;
        foreach (var ship in new[] { mate, other, help })
        {
            var e = new EnbClientGroupEvent();
            EnbSignalMap.Game.Emit(ship.Address, ship, ref e);
        }
        string[] Shown()
        {
            map.Pass();
            return [.. pip.LabelsC4.AsSpan().ToArray().Select(x => Rig.TextOf(x.Text04) + " " + x.Text04.GetStaticSortLevel()).Order()];
        }
        map.Pass();
        rig.Said.Clear();
        Assert.Empty(Shown());

        string[][] expected = [["Mate 4", "Me 5"], ["Help 3", "Mate 4", "Me 5", "Other 5"], ["Help 3", "Mate 4", "Me 5", "Npc 6", "Other 5"], []];
        string[] says =
        [
            "Starmap PIP will now display labels of your own ship and other group member ships only.", "Starmap PIP will now display labels of all visible ships.",
            "Starmap PIP will now display all visible labels in the sector.", "Starmap PIP will now not display any labels.",
        ];
        for (int i = 0; i < 4; i++)
        {
            map.Client.Lines.Clear();
            pip.ToggleShowsAll();
            Assert.Equal($"0 False {says[i]}", Assert.Single(map.Client.Lines));
            Assert.Equal((i + 1) % 4, options.GetInteger("Starmap_Label"u8));
            map.Pass(); // the icons of those that are shown now
            map.Client.MarkObjectsChanged();
            Assert.Equal(expected[i], Shown());
        }
        Assert.Equal(4u + 4 + 2, 10u);

        // Each at its icon, frame after frame; another name when it has one.
        for (int i = 0; i < 3; i++) pip.ToggleShowsAll();
        map.Client.MarkObjectsChanged();
        map.Pass();
        var label = pip.LabelsC4.AsSpan().ToArray().Single(x => x.ObjectId00 == 6);
        Assert.Equal([1, 0, 0, 0, 0], pip.LabelsC4.AsSpan().ToArray().OrderBy(x => x.Text04.GetStaticSortLevel()).Select(x => (int)x.Text04.Byte4E6)); // who calls for help blinks
        Assert.Equal((pip.Scene08, Data(other).GetIconPlace()), (label.Text04.PeekScene(), EnbGalaxyLineRenderObj.PlaceOf(label.Text04)));
        other.At = new Vector3(-200f, 100f, 0f);
        map.Pass();
        Assert.Same(label, pip.LabelsC4.AsSpan().ToArray().Single(x => x.ObjectId00 == 6)); // nothing came or went
        Assert.Equal(Data(other).GetIconPlace(), EnbGalaxyLineRenderObj.PlaceOf(label.Text04));
        Assert.True(EnbGalaxyLineRenderObj.PlaceOf(label.Text04).X < 0f);
        Name(other, "Another");
        map.Pass();
        Assert.Equal("Another", Rig.TextOf(label.Text04));
        // One that says "Unknown" has the name it had when the label was made.
        Name(other, "Unknown");
        map.Pass();
        Assert.Equal("Other", Rig.TextOf(label.Text04));
        // They stay within the picture round the camera.
        var text = label.Text04;
        Assert.Equal(((int)(Eye(pip).X - 100f), (int)(Eye(pip).X + 100f), (int)(Eye(pip).Y + 50f), (int)(Eye(pip).Y - 50f)), (text.Field430, text.Field434, text.Field438, text.Field43C));
        pip.Zoom(1f);
        pip.FollowShip(false);
        pip.MoveTo(new Vector2(300f, 200f));
        Assert.Equal(((int)(Eye(pip).X - 100f), (int)(Eye(pip).X + 100f), (int)(Eye(pip).Y + 50f), (int)(Eye(pip).Y - 50f)), (text.Field430, text.Field434, text.Field438, text.Field43C));
        Assert.Equal((text.Field430, text.Field43C), (pip.TargetA0.Text04.Field430, pip.MouseA4.Text04.Field43C));
        // An object comes: all are made anew, within the picture at once.
        var late = map.Add(12, 50f, -50f, 0);
        Name(late, "Late");
        map.Pass();
        var made = pip.LabelsC4.AsSpan().ToArray().Single(x => x.ObjectId00 == 12).Text04;
        Assert.Equal((text.Field430, text.Field434, text.Field438, text.Field43C), (made.Field430, made.Field434, made.Field438, made.Field43C));
        Assert.True(text.Freed);
        // One the player knows from afar gets its name when it is known.
        EnbNavigationData.ApplyPacket(EnbNavigationData.FindOrCreate(far.Address, false), 1e6f, 1, 1, 0);
        map.Pass();
        Assert.Contains("Far 6", Shown());

        // The target and what is under the mouse have names of their own, whatever is chosen.
        pip.ToggleShowsAll();
        Assert.Equal(0, pip.LabelsC4.Count);
        map.Radar.SetTarget(npc);
        pip.Zoom(-1f);
        pip.MoveTo(Vector2.Zero);
        map.Pass();
        var at = PointOf(far);
        map.PutMouse(at.X, at.Y);
        map.Pass();
        map.Pass();
        Assert.Equal(("Npc", 8u, "Far", 10u), (Rig.TextOf(pip.TargetA0.Text04), pip.TargetA0.ObjectId00, Rig.TextOf(pip.MouseA4.Text04), pip.MouseA4.ObjectId00));
        Assert.Equal((2, 1, 1, 0), (pip.TargetA0.Text04.GetStaticSortLevel(), pip.TargetA0.Text04.Field44C, pip.MouseA4.Text04.GetStaticSortLevel(), pip.MouseA4.Text04.Field44C));
        Assert.Equal(Data(npc).GetIconPlace(), EnbGalaxyLineRenderObj.PlaceOf(pip.TargetA0.Text04));
        Assert.Same(pip.Scene08, pip.MouseA4.Text04.PeekScene());
        map.PutMouse(0.5f, 0.02f);
        map.Radar.SetTarget(null);
        map.Pass();
        Assert.Equal((0u, 0u, null, null), (pip.TargetA0.ObjectId00, pip.MouseA4.ObjectId00, pip.TargetA0.Text04.PeekScene(), pip.MouseA4.Text04.PeekScene()));
        // An object that is not on the star map has no name there.
        pip.TargetA0.SetObject(new Placed(map.Client, 0, 77, Vector3.Zero, 1f));
        Assert.Equal((0u, null), (pip.TargetA0.ObjectId00, pip.TargetA0.Text04.PeekScene()));
        pip.ToggleShowsAll();
        Assert.NotEqual(0, pip.LabelsC4.Count);
        Assert.True(pip.SetActive(false));
        Assert.Equal(0, pip.LabelsC4.Count);
        rig.Said.Clear();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_place_that_is_looked_at_is_written_at_the_corner() => Rig.With(rig =>
    {
        var options = Options();
        options.FindInteger("Starmap_ShowCoords"u8)->Value = 0;
        using var map = new Map(rig, options);
        var pip = map.Pip;
        var window = map.Window;
        EnbInterfaceTextElementRenderObj[] texts = [pip.XA8, pip.YAC, pip.ZB0];
        string Says() => string.Join(" ", texts.Select(Rig.TextOf));
        Vector3 Colour()
        {
            foreach (var text in texts) Assert.Equal((texts[0].Colour494, texts[0].Colour494), (text.Colour494, text.Colour4A4));
            return new Vector3(texts[0].Colour494.X, texts[0].Colour494.Y, texts[0].Colour494.Z);
        }
        Assert.All(texts, x => Assert.Null(x.PeekScene()));
        Assert.All(texts, x => Assert.Equal((new Vector3(-160f, 120f, 0f), pip.Bars.Across.GetStaticSortLevel()), (EnbGalaxyLineRenderObj.PlaceOf(x), x.GetStaticSortLevel())));
        var (east, west) = (map.Add(4, 9000f, 500f), map.Add(5, -8760f, -3000f));
        map.Pass();
        var before = Says();
        pip.ToggleGrid();
        Assert.Equal(1, pip.ShowsPlaceB4);
        Assert.All(texts, x => Assert.Same(window.Scene44, x.PeekScene()));
        map.Pass();
        Assert.NotEqual(before, Says());
        Assert.Equal(("X:  0.00 Y:  0.00 Z:  0.00", new Vector3(0f, 0.5f, 1f)), (Says(), Colour()));
        // Under the mouse; the target only while the mouse is on it.
        var at = PointOf(west);
        map.PutMouse(at.X, at.Y);
        map.Pass();
        Assert.Equal(("X: -8.76 Y: -3.00 Z:  0.15", new Vector3(1f, 1f, 0f)), (Says(), Colour()));
        map.Radar.SetTarget(west);
        map.Pass();
        map.Pass();
        Assert.Null(map.Radar.UnderMouse); // it is the target already
        Assert.Equal(("X: -8.76 Y: -3.00 Z:  0.15", new Vector3(1f, 0.1f, 0.1f)), (Says(), Colour()));
        map.PutMouse(0.5f, 0.02f);
        map.Pass();
        Assert.Equal(("X:  0.00 Y:  0.00 Z:  0.00", new Vector3(0f, 0.5f, 1f)), (Says(), Colour()));
        // On nothing: none.
        pip.FollowShip(false);
        map.Pass();
        Assert.Equal("     ", Says()); // a text without letters is a space
        // Of the mouse too, and of the middle when it is outside.
        pip.ToggleGrid();
        Assert.Equal(2, pip.ShowsPlaceB4);
        map.PutMouse(0.25f, 0.75f);
        map.Pass();
        var place = pip.PlaceAt(new Vector2(0.25f, 0.75f)) * 0.001f;
        Assert.Equal((FormattableString.Invariant($"X: {place.X,5:F2} Y: {place.Y,5:F2} Z:  0.00"), new Vector3(0.1f, 1f, 0.1f)), (Says(), Colour()));
        pip.Gadget38!.Inside49 = false;
        pip.MoveTo(new Vector2(-2000f, -1500f));
        map.Pass();
        Assert.Equal(("X: -2.00 Y: -1.50 Z:  0.00", new Vector3(0f, 0.5f, 1f)), (Says(), Colour()));
        pip.ToggleGrid();
        Assert.Equal(0, pip.ShowsPlaceB4);
        Assert.All(texts, x => Assert.Null(x.PeekScene()));
        before = Says();
        pip.FollowShip(true);
        map.Pass();
        Assert.Equal(before, Says());
        Assert.Empty(rig.Said);

        // It is written into the player's options at the end; out of its window it is no part of the picture, and is again in the next one.
        pip.ToggleGrid();
        pip.ToggleGrid();
        Assert.True(pip.SetActive(false));
        window.Close();
        Assert.True(pip.Detach());
        Assert.False(pip.Detach());
        Assert.Equal(2, pip.ShowsPlaceB4);
        Assert.All(texts, x => Assert.Null(x.PeekScene()));
        Assert.True(pip.Attach(window, map.Place, 5));
        Assert.All(texts, x => Assert.Same(window.Scene44, x.PeekScene()));
        Assert.True(pip.Detach());
        pip.Destroy();
        Assert.Equal(2, options.GetInteger("Starmap_ShowCoords"u8));
        map.Pip = map.Shown();
        Assert.Equal(2, map.Pip.ShowsPlaceB4);
        _ = east;
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void Both_ways_are_shown() => Rig.With(rig =>
    {
        using var map = new Map(rig);
        var pip = map.Pip;
        var (east, west) = (map.Add(4, 1000f, 500f), map.Add(5, -1000f, -500f));
        map.Pass();
        Assert.Equal(0u, pip.GetDestination());
        map.Radar.SetTarget(east);
        map.Pass();
        map.Pass();
        Assert.Equal((map.Radar.Shown3C.List.Ids.Count, 0), (pip.Way8C.Lines0C.Count, pip.Warp90.Lines0C.Count));
        Assert.Equal((0, 4u), (pip.Way8C.Growing1C, pip.GetDestination())); // it grows
        var line = pip.Way8C.Lines0C[0];
        Assert.Equal((new Vector4(0f, 0.8f, 0f, 0.5f), 0.75f, 1), (line.Color, line.Width, line.SortLevel));
        map.Pass();
        Assert.Same(line, pip.Way8C.Lines0C[0]); // the same way
        Assert.True(map.Radar.PrepareWarp());
        map.Radar.SetTarget(west);
        map.Pass();
        map.Pass();
        line = pip.Warp90.Lines0C[0];
        Assert.Equal((new Vector4(0.8f, 0f, 0f, 0.5f), 0.75f, 2), (line.Color, line.Width, line.SortLevel));
        Assert.Equal((map.Radar.Warp40.List.Ids.Count, 4u), (pip.Warp90.Growing1C, pip.GetDestination())); // there at once, and it goes before the other
        Assert.Same(map.Player, pip.Warp90.From04);
        Assert.Same(pip.Scene08, line.PeekScene());
        // The one to the target grows, with a sound for each part.
        map.Sounds.Clear();
        for (int i = 0; i < 4; i++)
        {
            rig.Pass(600);
            map.Pass();
        }
        Assert.Equal(pip.Way8C.Lines0C.Count, pip.Way8C.Growing1C);
        Assert.Contains("starmap_build_destination_1.wav 2", map.Sounds);
        var other = new EnbStarMapRouteLine(map.Client, 1f, 1, Vector3.One, 1f);
        Assert.Equal(0u, other.LastId);
        EnbObjectIdList ids = default;
        ids.Construct();
        ids.Ids.Append(5);
        ids.Ids.Append(4);
        other.Set(map.Player, ref ids, pip.Scene08!, true);
        Assert.Equal(4u, other.LastId);
        other.Destroy();
        ids.Destruct();
        pip.ClearWays();
        Assert.Equal((0, 0), (pip.Way8C.Lines0C.Count, pip.Warp90.Lines0C.Count));
        map.Pass();
        Assert.Equal((0, 0), (pip.Way8C.Lines0C.Count, pip.Warp90.Lines0C.Count)); // until there is another
        // The warp is over: behind its last point.
        map.Radar.PassWarpPoint(100);
        map.Radar.SetTarget(null);
        map.Radar.SetTarget(west);
        map.Pass();
        Assert.Equal((5u, 0), (pip.GetDestination(), pip.Warp90.Lines0C.Count));
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void It_begins_in_the_middle_or_on_the_player() => Rig.With(rig =>
    {
        using var map = new Map(rig);
        var pip = map.Pip;
        var (east, west) = (map.Add(4, 3000f, 900f), map.Add(5, -1000f, -500f));
        // On nothing: the middle of all there is; with a zoom the player.
        pip.FollowShip(false);
        map.Pass();
        Near(new Vector2(1000f, 200f), new Vector2(pip.Eye68.X, pip.Eye68.Y) / pip.Scale5C, 0.5f);
        pip.Zoom(0.5f);
        pip.MoveTo(new Vector2(500f, 500f));
        pip.Reset();
        map.Pass();
        Near(Vector2.Zero, new Vector2(pip.Eye68.X, pip.Eye68.Y) / pip.Scale5C, 0.5f);
        pip.Zoom(-0.25f);
        Assert.Equal(1f, pip.Zoom58);

        // The icon of a ship turns with it (it looks along x: up on the map), any other stands; a ship's picture does not turn.
        var (ship, point) = (Data(map.Player).IconRenderObject!.Transform, Data(east).IconRenderObject!.Transform);
        Assert.True(MathF.Abs(ship.M11) < 1e-6f && MathF.Abs(ship.M12 - 1f) < 1e-6f && MathF.Abs(ship.M21 + 1f) < 1e-6f, $"{ship.M11} {ship.M12} {ship.M21}");
        Assert.Equal((1f, 0f, 0f, 1f), (point.M11, point.M12, point.M21, point.M22));

        // The player himself is never chosen, and nothing while there are no bounds.
        map.Radar.SetUnderMouse(map.Player);
        Assert.False(pip.SelectThingUnderMouse());
        Assert.Empty(map.Sounds);
        map.Radar.SetUnderMouse(west);
        Assert.True(pip.HasThingUnderMouse());
        pip.Reset();
        Assert.False(pip.HasThingUnderMouse());
        map.Radar.SetUnderMouse(null);
        map.Pass();

        // What is above the picture is not under a mouse at its edge, though that is as near as an icon is large.
        void Above(float by)
        {
            pip.FollowShip(false);
            pip.MoveTo(new Vector2(3000f, (900f * pip.Scale5C - 100f * (0.5f + by)) / pip.Scale5C));
            map.PutMouse(0.5f, 0.001f);
            map.Pass();
            map.Pass();
        }
        Above(-0.02f);
        Assert.Same(east, map.Radar.UnderMouse);
        Above(0.02f);
        Assert.True(PointOf(east).Y < 0f && EnbStarMapObjectPresentation.PcGlyphDiameter() / 200f > 0.03f, $"{PointOf(east)} {EnbStarMapObjectPresentation.PcGlyphDiameter()}");
        Assert.Null(map.Radar.UnderMouse);
        Assert.Empty(rig.Said);

        // In a high picture an icon is caught as far above as it is wide.
        Assert.True(pip.SetActive(false));
        map.Window.Close();
        Assert.True(pip.Detach());
        (map.Model.TopLeft, map.Model.BottomRight) = (new Vector2(-100f, 150f), new Vector2(0f, -150f));
        pip.Destroy();
        pip = map.Pip = map.Shown();
        map.Pass();
        pip.FollowShip(false);
        pip.MoveTo(new Vector2(3000f, 900f));
        map.Pass();
        var at = PointOf(east);
        float high = EnbStarMapObjectPresentation.PcGlyphDiameter() / 300f * 0.5f, wide = EnbStarMapObjectPresentation.PcGlyphDiameter() / 100f * 0.5f;
        void Put(float down) => pip.Gadget38!.HitTest((-100f + 100f * at.X + 320f) / 640f, (240f - 150f + 300f * (at.Y + down)) / 480f);
        Put((high + wide) * 0.5f);
        map.Pass();
        map.Pass();
        Assert.Same(east, map.Radar.UnderMouse);
        Put(wide * 1.5f);
        map.Pass();
        map.Pass();
        Assert.Null(map.Radar.UnderMouse);

        // Let go while it lies in its window: its texts go too.
        pip.ToggleGrid();
        var (x, window) = (pip.XA8, map.Window);
        Assert.NotNull(x.PeekScene());
        window.Close();
        var gadget = pip.Gadget38;
        pip.Destroy();
        Assert.True(x.Freed);
        window.Gadgets64.Remove(gadget);
        map.Pip = map.Shown();
        Assert.Empty(rig.Said);
    });

    /// <summary>A name that is not in a file is no error: its text would have the style of nothing.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void Its_text_styles_are_in_the_installed_file() => Rig.With(rig =>
    {
        using (var map = new Map(rig, EmptyLabels()))
        {
            map.Add(4, 100f, 100f);
            map.Pass();
            Assert.NotEqual(0, map.Pip.LabelsC4.Count);
            Assert.NotNull(EnbTextStyleManager.Instance!.FindStyle("RADAR_GROUP\0"u8));
        }
        Assert.Null(EnbTextStyleManager.Instance!.FindStyle("RADAR_GROUP\0"u8)); // each lets the file go
        EnbInterfaceLayoutMap.Instance!.Load(EnbGameFiles.Factory, "fc_radar.ini\0"u8);
        Assert.Null(EnbTextStyleManager.Instance!.FindStyle("RADAR_NOBODY\0"u8));
        foreach (string name in new[] { "RADAR_GROUP", "RADAR_PLAYER", "RADAR_OBJECT", "RADAR_JUMPSTART", "RADAR_NAME", "STARMAP_X_POS", "STARMAP_Y_POS", "STARMAP_Z_POS" })
            Assert.NotNull(EnbTextStyleManager.Instance.FindStyle(Encoding.Latin1.GetBytes(name + "\0")));
        EnbInterfaceLayoutMap.Instance.Release(EnbGameFiles.Factory, "fc_radar.ini\0"u8);
        // And in the options with their defaults.
        var options = Options();
        Assert.True(options.FindInteger("Starmap_ShowCoords"u8) != null && options.FindInteger("Starmap_Label"u8) != null);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_hundred_leave_nothing_behind_and_a_frame_makes_nothing() => Rig.With(rig =>
    {
        var options = Options();
        options.FindInteger("Starmap_Label"u8)->Value = 3;
        options.FindInteger("Starmap_ShowCoords"u8)->Value = 2;
        using var map = new Map(rig, options);
        for (uint i = 0; i < 40; i++) map.Add(100 + i, 90f * i - 1500f, 50f * (i % 7), i % 2 == 0 ? (byte)0x19 : (byte)0);
        for (uint i = 0; i < 10; i++) Name(map.Add(200 + i, 50f * i, -80f, 1, false), "Pilot " + i);
        map.Pass();
        map.Hide(map.Pip);
        (uint, int, int) before = default;
        for (int round = 0; round < 102; round++)
        {
            map.Pip = map.Shown();
            map.Radar.SetTarget(map.Client.FindClientObjectByObjectId(100));
            map.Radar.PrepareWarp();
            for (int i = 0; i < 3; i++)
            {
                rig.Pass(20);
                map.PutMouse(0.5f, 0.5f);
                map.Pass();
            }
            var (label, x, line) = (map.Pip.LabelsC4[3].Text04, map.Pip.XA8, map.Pip.Warp90.Lines0C[0]);
            Assert.True(map.Pip.LabelsC4.Count > 20);
            map.Radar.Refresh();
            map.Radar.SetTarget(null);
            map.Hide(map.Pip);
            Assert.True(label.Freed && x.Freed && line.Freed);
            (uint, int, int) now = (EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks(), EnbManagedHandles.Live, EnbMaterialBlocks.LiveOfThread);
            if (round == 2) before = now;
            else if (round > 2) Assert.Equal(before, now);
        }
        map.Pip = map.Shown();
        map.Radar.SetTarget(map.Client.FindClientObjectByObjectId(101));
        for (int i = 0; i < 300; i++)
        {
            rig.Pass(16);
            map.Pass();
        }
        int at = 0;
        void Frame()
        {
            rig.Pass(16);
            at = (at + 3) % 100;
            map.PutMouse(at / 100f, 0.5f);
            map.Pip.Zoom(at < 50 ? 0.01f : -0.0098f);
            map.Pass();
            map.View.Render(true);
        }
        for (int i = 0; i < 400; i++) Frame();
        EnbAllocations.None(300, Frame);
        // One object that comes: every name is made anew.
        var late = map.Add(300, 10f, 10f);
        long bytes = GC.GetAllocatedBytesForCurrentThread();
        map.Pass();
        bytes = GC.GetAllocatedBytesForCurrentThread() - bytes;
        int names = map.Pip.LabelsC4.Count;
        Assert.True(bytes > 0 && bytes < names * 16_000L, $"{bytes} for {names}");
        _ = late;
        Assert.Empty(rig.Said);
    });
}
