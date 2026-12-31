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

/// <summary>The window of the star map and the galaxy map (ui_starmap.cpp), with its installed model, texts, keys and helps.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbStarMapInterfaceTests
{
    internal sealed class Client : EnbSClient, IEnbInterfaceClient
    {
        public readonly List<string> Lines = [];
        public readonly List<int> Triggers = [];
        public override void AddChatMessage(int kind, byte* text, bool plain) => Lines.Add(System.Runtime.InteropServices.Marshal.PtrToStringAnsi((nint)text)!);
        void IEnbInterfaceClient.SendUiTrigger(int what) => Triggers.Add(what);
    }

    /// <summary>The player's windows as the star map's EXIT asks them.</summary>
    internal sealed class Windows(EnbSClient client, EnbStarMapWindow? map) : EnbInterfaceWindow(client, 0xC0), IEnbPlayerWindows
    {
        public readonly List<string> Said = [];
        public EnbStarMapWindow? StarMapA8 => map;
        public void Toggle(int window) => Said.Add($"toggle {window}");
        public bool Open(int window) => false;
        public void ChooseInHold(bool on) { }
        public EnbInventoryWindow? Hold => null;
        public bool IsAnyOpen => map is { Open7C: true };
        public void Close(int window, bool bridge) => Said.Add($"close {window} {bridge}");
    }

    /// <summary>A client with the player at 0, 0 in a sector, and the window in a view.</summary>
    internal sealed class World : IDisposable
    {
        public readonly Rig Rig;
        public readonly Client Client = new();
        public readonly Seen Seen;
        public readonly EnbRadarSystem Radar;
        public readonly EnbGalaxyMapPipTests.View View = new();
        public readonly List<string> Sounds = [];
        public EnbStarMapWindow Window;
        public Windows Windows;
        private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _savedSound = EnbRslSoundSystem.LoadAudioResource;
        private readonly IEnbControlKeys? _savedKeys = EnbChatGadget.Keys;
        private readonly (EnbInputEvent, uint) _savedEvent = (EnbGadget.LastEvent, EnbGadget.EventFlags);

        public World(Rig rig, EnbOptionsManager options, bool open = true)
        {
            Rig = rig;
            rig.Pass(10);
            Client.Options = options;
            Assert.True(EnbControlKeysManager.Add(Client, rig.Files));
            EnbChatGadget.Keys = EnbControlKeysManager.Instance;
            Seen = new Seen(rig, Client);
            Radar = new EnbRadarSystem(Client) { Options = options };
            Client.MainView1354!.Radar80 = Radar;
            Client.Galaxy12A0 = EnbRetailHeap.AllocateMemory<EnbGalaxyMapClient>();
            EnbGalaxyMapClient.Construct(Client.Galaxy12A0, false);
            byte* known = stackalloc byte[256];
            new Span<byte>(known, 256).Fill(0xFF);
            Client.Galaxy12A0->Known80 = EnbRetailHeap.AllocateMemory<EnbBitSet>();
            Client.Galaxy12A0->Known80->Construct(known, 256);
            Say(&Client.Galaxy12A0->System9C, "Sol");
            Say(&Client.Galaxy12A0->SectorAC, "Saturn");
            Say(&Client.Galaxy12A0->PlaceBC, "Friendship 7");
            View.InitializeClientViewRenderResources();
            EnbRslSoundSystem.LoadAudioResource = (name, mode) => { Sounds.Add(Encoding.Latin1.GetString(name) + " " + mode); return null; };
            EnbGadget.EventFlags = 0;
            Client.Connection1124 = EnbPacketCacheConnection.Create(EnbConnection.CreateNothing());
            rig.Said.Clear();
            Window = Made();
            if (open) Window.Open();
            Windows = new Windows(Client, Window);
            Client.Player1284 = Windows;
        }

        public EnbStarMapWindow Made()
        {
            var window = new EnbStarMapWindow(Client);
            window.Load();
            window.SetView(View, false);
            return window;
        }

        public static void Say(EnbHeapString* to, string text)
        {
            fixed (byte* bytes = Encoding.Latin1.GetBytes(text + "\0")) to->Assign(bytes);
        }

        public Placed Add(uint id, float x, float y)
        {
            var obj = new Placed(Client, 0, id, new Vector3(x, y, 0f), 5f);
            Client.AddGameObject(obj);
            EnbNavigationData.ApplyPacket(EnbNavigationData.FindOrCreate(obj.Address, true), 1e6f, 1, 1, 0);
            Rig.Said.Clear();
            return obj;
        }

        /// <summary>A frame: the radar goes through the objects, the view gives its windows their step.</summary>
        public void Pass(uint time = 16)
        {
            Rig.Pass(time);
            var sort = new EnbLocalInterfaceSort(Window);
            Radar.Refresh(null, Window.GetStarMap(true), Seen.World.Scene);
            Window.Step();
            sort.Close();
        }

        public bool Wheel(ushort key)
        {
            EnbGadget.LastEvent = new EnbInputEvent { Key = key };
            return Window.OnAction(EnbStarMapWindow.ActionBack);
        }

        public void End()
        {
            Window.SetView(null, false);
            Window.Release();
        }

        public void Dispose()
        {
            End();
            Client.Player1284 = null;
            Windows.Release();
            View.ReleaseClientViewRenderResources();
            View.Destroy();
            EnbGalaxyMapClient.Destruct(Client.Galaxy12A0);
            EnbRetailHeap.FreeMemory(Client.Galaxy12A0);
            Client.Galaxy12A0 = null;
            Client.MainView1354!.Radar80 = null;
            Radar.Destroy();
            (EnbGadget.LastEvent, EnbGadget.EventFlags) = _savedEvent;
            EnbRslSoundSystem.LoadAudioResource = _savedSound;
            EnbConnection.Delete(&Client.Connection1124->Base.Base);
            Client.Connection1124 = null;
            Seen.Dispose();
            EnbControlKeysManager.Remove(Client);
            EnbControlKeysManager.Forget();
            EnbChatGadget.Keys = _savedKeys;
        }
    }

    private static string Text(EnbInterfaceTextElementRenderObj? text) => text!.IsHidden() ? "-" : Rig.TextOf(text).TrimEnd();

    [InstalledRetailFact(windowsOnly: true)]
    public void Its_parts_are_in_the_installed_model() => Rig.With(rig =>
    {
        using var world = new World(rig, EnbStarMapPipTests.Options());
        var window = world.Window;
        Assert.Empty(rig.Said); // no text, no part and no key is missing
        Assert.All(window.ButtonsE0, Assert.NotNull);
        Assert.NotNull(window.ResizeUpD0);
        Assert.NotNull(window.ResizeDownD4);
        Assert.NotSame(EnbAttachedTexts.Instance!.None18, window.DestinationAC);
        Assert.All(window.StationB4, x => Assert.NotSame(EnbAttachedTexts.Instance.None18, x));
        var animation = EnbW3DAssetManager.Instance!.GetHAnim("tsi26a.tsi26a-1")!;
        Assert.True(animation.GetNumFrames() > 59);
        animation.ReleaseRef();
        Assert.True(window.Keys4C.Count >= 4); // both, down and up, for each key the player has for it
        Assert.True(window.StarMapA0.Active40 && !window.GalaxyA4.Active40);
        Assert.Equal((Vector2.Zero, true), (Vector2.Min(Vector2.Zero, new Vector2(window.StarMapA0.Place14.Width24, window.StarMapA0.Place14.Height28)), window.StarMapA0.Place14.Width24 > 50f));
        window.Close();
        Assert.Equal(0, window.Keys4C.Count);
        Assert.Null(window.StarMapA0.Window3C);
        Assert.Null(window.GetStarMap(true));
        Assert.Same(window.StarMapA0, window.GetStarMap(false));
        Assert.Empty(rig.Said);
        // A tooltip that is not in the file would be reported when it is asked for.
        foreach (var section in new[] { "UI_STARMAP", "UI_GALAXYMAP" })
            foreach (var key in new[] { "EXIT", "SECTOR_BTTN", "RESIZE_BTTN", "QUESTION_BTTN", "CENTER_BTTN", "XYZ_BTTN", "LABEL_BTTN" })
                window.ButtonsE0[0]!.SetLocalizedTooltip(Encoding.Latin1.GetBytes(section + "\0"), Encoding.Latin1.GetBytes(key + "\0"));
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void It_grows_and_shrinks_between_two_frames() => Rig.With(rig =>
    {
        var options = EnbStarMapPipTests.Options();
        (options.FindFloat("Starmap_MinFrame"u8)->Value, options.FindFloat("Starmap_MaxFrame"u8)->Value, options.FindBoolean("Starmap_Maximized"u8)->Value) = (40f, 10f, 0);
        using var world = new World(rig, options);
        var window = world.Window;
        Assert.Equal((10f, 40f, 10f, false), (window.Small98, window.Large94, window.Now90, window.IsLarge9C)); // the wrong way round in the file; it begins with the small one
        Assert.Equal((false, true), (window.ResizeUpD0!.IsHidden(), window.ResizeDownD4!.IsHidden()));
        float narrow = window.StarMapA0.Place14.Width24;
        world.Pass(30);
        Assert.Equal(10f, window.Now90);
        world.Sounds.Clear();
        Assert.True(window.OnAction(EnbStarMapWindow.ActionResize));
        Assert.Equal((true, "TextClick03.wav 2", 0x15), (window.IsLarge9C, Assert.Single(world.Sounds), Assert.Single(world.Client.Triggers)));
        Assert.Equal((true, false), (window.ResizeUpD0.IsHidden(), window.ResizeDownD4.IsHidden()));
        world.Pass(30);
        Assert.Equal(12f, window.Now90, 1e-4f);
        world.Pass(300);
        Assert.Equal(32f, window.Now90, 1e-4f);
        world.Pass(300);
        Assert.Equal(40f, window.Now90);
        Assert.True(window.StarMapA0.Place14.Width24 > narrow + 5f, $"{narrow} {window.StarMapA0.Place14.Width24}");
        float wide = window.StarMapA0.Place14.Width24;
        window.ShowOther(1); // it was hidden while the window grew
        Assert.Equal(wide, window.GalaxyA4.Place14.Width24);
        window.ShowOther(0);
        world.Client.Triggers.Clear();
        window.OnAction(EnbStarMapWindow.ActionResize);
        Assert.Equal(0x16, Assert.Single(world.Client.Triggers));
        world.Pass(150);
        Assert.Equal(30f, window.Now90, 1e-4f);
        world.Pass(3000);
        Assert.Equal(10f, window.Now90);
        Assert.Equal(narrow, window.StarMapA0.Place14.Width24, 1e-3f);
        window.OnAction(EnbStarMapWindow.ActionResize);
        // It is written into the options, and what is no frame of the animation is the usual one.
        world.End();
        Assert.Equal((10f, 40f, (byte)1), (options.FindFloat("Starmap_MinFrame"u8)->Value, options.FindFloat("Starmap_MaxFrame"u8)->Value, options.FindBoolean("Starmap_Maximized"u8)->Value));
        foreach (var (small, large, least, most) in new[] { (-1f, 60f, 29f, 59f), (60f, -1f, 29f, 59f), (float.NaN, 0f, 0f, 29f), (0f, 59f, 0f, 59f) })
        {
            (options.FindFloat("Starmap_MinFrame"u8)->Value, options.FindFloat("Starmap_MaxFrame"u8)->Value) = (small, large);
            world.Window = world.Made();
            Assert.Equal((least, most), (world.Window.Small98, world.Window.Large94));
            world.End();
        }
        world.Window = world.Made();
        _ = wide;
        Assert.DoesNotContain(rig.Said, x => x != $"{0x102}"); // the icon of the player alone is so large that it wants his picture
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void Its_buttons_do_what_they_say_on_each_map() => Rig.With(rig =>
    {
        var options = EnbStarMapPipTests.Options();
        options.FindInteger("Starmap_Label"u8)->Value = 0;
        options.FindInteger("Starmap_ShowCoords"u8)->Value = 0;
        using var world = new World(rig, options);
        var (window, client) = (world.Window, world.Client);
        var (star, galaxy) = (window.StarMapA0, window.GalaxyA4);
        world.Add(4, 1000f, 500f);
        world.Add(5, -1000f, -500f);
        world.Pass();
        Assert.True(star.HasBounds50);

        Assert.True(window.OnAction(EnbStarMapWindow.ActionExit));
        Assert.Equal(["close 4 True"], world.Windows.Said);
        window.OnAction(EnbStarMapWindow.ActionGrid);
        Assert.Equal(1, star.ShowsPlaceB4);
        window.OnAction(EnbStarMapWindow.ActionLabels);
        Assert.Equal((1, 1), (star.ShowsNamesC0, client.Lines.Count));
        star.FollowShip(false);
        window.OnAction(EnbStarMapWindow.ActionCentre);
        Assert.Equal((9u, 1f), (star.Followed60, star.Zoom58));
        EnbGadget.EventFlags = 0x10; // with the right button
        window.OnAction(EnbStarMapWindow.ActionCentre);
        Assert.Equal(0.5f, star.Zoom58);
        EnbGadget.EventFlags = 0;
        Assert.False(window.OnAction(8) || window.OnAction(0) || window.OnAction(15));
        Assert.True(window.OnAction(EnbStarMapWindow.ActionMap));

        // The wheel: a frame for each notch; a key until it is let go.
        for (int i = 0; i < 3; i++) Assert.True(world.Wheel(0x101));
        Assert.Equal(3, window.ZoomsFC);
        float zoom = star.Zoom58;
        world.Pass(20);
        Assert.Equal((2, zoom + 2f * zoom * 0.02f), (window.ZoomsFC, star.Zoom58));
        for (int i = 0; i < 5; i++) world.Wheel(0x102);
        Assert.Equal(-3, window.ZoomsFC);
        world.Wheel(0x103);
        zoom = star.Zoom58;
        world.Pass(10);
        Assert.Equal((-2, MathF.Max(0.5f, zoom - 2f * zoom * 0.01f)), (window.ZoomsFC, star.Zoom58));
        window.OnAction(EnbStarMapWindow.ActionZoomIn);
        Assert.Equal(0xFFFF, window.ZoomsFC);
        world.Pass(20);
        world.Pass(20);
        Assert.True(star.Zoom58 > zoom);
        window.OnAction(EnbStarMapWindow.ActionZoomInEnds);
        Assert.Equal(0, window.ZoomsFC);
        zoom = star.Zoom58;
        world.Pass(20);
        Assert.Equal(zoom, star.Zoom58);
        window.OnAction(EnbStarMapWindow.ActionZoomOut);
        Assert.Equal(-0xFFFF, window.ZoomsFC);
        world.Pass(20);
        Assert.True(star.Zoom58 < zoom);
        window.OnAction(EnbStarMapWindow.ActionZoomOutEnds);
        Assert.Equal(0, window.ZoomsFC);

        // The other map in its place, with a frame that lets nothing through.
        float Opacity()
        {
            var info = FirstMaterial(window.Frame88!);
            return info;
        }
        Assert.Equal(0.8f, Opacity());
        Assert.True(window.Shows(0) && !window.Shows(1));
        window.OnAction(EnbStarMapWindow.ActionOtherMap);
        Assert.True(window.Shows(1) && !window.Shows(0));
        Assert.True(galaxy.Active40 && !star.Active40);
        Assert.Null(window.GetStarMap(true));
        Assert.Equal(1f, Opacity());
        world.Pass(3000); // it steps: the map is made
        client.Lines.Clear();
        window.OnAction(EnbStarMapWindow.ActionLabels);
        Assert.StartsWith("Galaxymap PIP", Assert.Single(client.Lines));
        window.OnAction(EnbStarMapWindow.ActionGrid);
        Assert.NotNull(galaxy.Grid118!.PeekScene());
        world.Wheel(0x101);
        zoom = star.Zoom58;
        world.Pass(20);
        Assert.Equal(zoom, star.Zoom58); // that is the galaxy's now
        galaxy.GoToThing(true);
        Assert.Equal(0f, galaxy.Gone10C);
        world.Pass(100);
        Assert.True(galaxy.Gone10C > 0f); // the camera is on its way
        window.ShowOther(1);
        Assert.True(galaxy.Active40);
        window.OnAction(EnbStarMapWindow.ActionOtherMap);
        Assert.True(star.Active40 && !galaxy.Active40);
        galaxy.Gone10C = 0.25f;
        world.Pass(100);
        Assert.Equal(0.25f, galaxy.Gone10C); // a map that is not shown has no step
        galaxy.Gone10C = -1f;
        Assert.Empty(rig.Said);
        Assert.False(window.Shows(2));
        Assert.Equal([$"{0x245}"], rig.Said);
        rig.Said.Clear();

        // The help of the map that is shown, above its button; once more: it goes.
        window.OnAction(EnbStarMapWindow.ActionHelp);
        Assert.True(window.HelpD8!.Open7C && !window.HelpDC!.Open7C);
        var button = window.ButtonsE0[3]!.GetTransform();
        var help = window.HelpD8.Window88;
        Assert.True(help.GetMiddle().Y > button.M24 && MathF.Abs(help.GetMiddle().Y - help.GetSize().Y * 0.5f - button.M24 - 10f) < 6f, $"{help.GetMiddle()} {help.GetSize()} {button.M24}");
        for (int i = 0; i < 3; i++) window.HelpD8.Step(); // it stays though the mouse is not on it
        rig.Pass(5000);
        window.HelpD8.Step();
        Assert.True(window.HelpD8.Open7C);
        window.OnAction(EnbStarMapWindow.ActionHelp);
        Assert.False(window.HelpD8.Open7C);
        window.OnAction(EnbStarMapWindow.ActionHelp);
        window.OnAction(EnbStarMapWindow.ActionOtherMap); // it goes with its map
        Assert.False(window.HelpD8.Open7C);
        window.OnAction(EnbStarMapWindow.ActionHelp);
        Assert.True(window.HelpDC.Open7C && !window.HelpD8.Open7C);
        Assert.True(window.HelpDC.Window88.GetSize().Y > help.GetSize().Y); // a line more
        window.OnAction(EnbStarMapWindow.ActionResize);
        Assert.False(window.HelpDC.Open7C);
        window.OnAction(EnbStarMapWindow.ActionHelp);
        window.Close();
        Assert.False(window.HelpDC.Open7C || galaxy.Active40);
        // Closed it changes to the other map too, which is there when it opens.
        window.ShowOther(0);
        Assert.False(star.Active40);
        window.Open();
        Assert.True(star.Active40);
        Assert.Empty(rig.Said);
    });

    private static float FirstMaterial(EnbRenderObjClass obj)
    {
        var info = obj.GetMaterialInfo();
        if (!info.IsNull && info.VertexMaterials.Count > 0)
        {
            float opacity = info.VertexMaterials[0]!.GetOpacity();
            info.ReleaseRef();
            return opacity;
        }
        for (int i = 0; i < obj.GetNumSubObjects(); i++)
        {
            var sub = obj.GetSubObject(i)!;
            float found = FirstMaterial(sub);
            sub.ReleaseRef();
            if (found >= 0f) return found;
        }
        return -1f;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void It_says_where_the_player_is_and_where_the_way_goes() => Rig.With(rig =>
    {
        using var world = new World(rig, EnbStarMapPipTests.Options());
        var (window, client) = (world.Window, world.Client);
        string Station() => string.Join("|", new[] { 1, 3, 5 }.Select(i => Text(window.StationB4[i])));
        Assert.Equal(("Saturn", "-|-|-"), (Text(window.SectorB0), Station()));
        var gate = world.Add(4, 1000f, 500f);
        EnbStarMapPipTests.Name(gate, "Gate to Titan");
        world.Add(5, -1000f, -500f);
        world.Pass();
        Assert.Equal("", Text(window.DestinationAC));
        world.Radar.SetTarget(gate);
        world.Pass();
        world.Pass();
        Assert.Equal("Dest: Gate to Titan", Text(window.DestinationAC));
        // Only another object is told anew.
        EnbStarMapPipTests.Name(gate, "Other");
        world.Pass();
        Assert.Equal("Dest: Gate to Titan", Text(window.DestinationAC));
        var target = client.FindClientObjectByObjectId(5)!;
        ((EnbShipAuxData*)target.AuxDataTree)->Name.Property.State = 0;
        world.Radar.SetTarget(target);
        world.Pass();
        world.Pass();
        Assert.Equal("Dest: ?", Text(window.DestinationAC));
        // On the galaxy's map neither is told.
        window.ShowOther(1);
        world.Pass(3000);
        Assert.Equal(("-", "-|-|-", ""), (Text(window.SectorB0), Station(), Text(window.DestinationAC)));
        window.ShowOther(0);
        world.Pass();
        Assert.Equal("Saturn", Text(window.SectorB0));
        world.Pass();
        Assert.Equal("Dest: ?", Text(window.DestinationAC));

        // Another sector: the map begins anew.
        Assert.True(window.StarMapA0.HasBounds50);
        World.Say(&client.Galaxy12A0->SectorAC, "Titan");
        world.Pass();
        Assert.Equal(("Saturn", true), (Text(window.SectorB0), window.StarMapA0.HasBounds50));
        client.Galaxy12A0->Place7C++;
        rig.Pass(16);
        window.Step();
        Assert.Equal(("Titan", false), (Text(window.SectorB0), window.StarMapA0.HasBounds50));
        world.Pass();
        Assert.True(window.StarMapA0.HasBounds50);

        // In a station: three names, no ways, no destination.
        Assert.NotEqual(0, window.StarMapA0.Way8C.Lines0C.Count);
        client.CockpitView135C = new EnbPacketTestClient.Cockpit();
        client.ActiveView1350 = client.CockpitView135C;
        client.Galaxy12A0->Place7C++;
        window.Step();
        Assert.Equal(("-", "Sol|Titan|Friendship 7", "-"), (Text(window.SectorB0), Station(), Text(window.DestinationAC)));
        Assert.Equal(0, window.StarMapA0.Way8C.Lines0C.Count);
        window.ShowOther(1);
        Assert.Equal(("-", "-|-|-"), (Text(window.SectorB0), Station()));
        client.CockpitView135C = null;
        client.ActiveView1350 = null;
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_hundred_windows_leave_nothing_behind_and_a_frame_makes_nothing() => Rig.With(rig =>
    {
        var options = EnbStarMapPipTests.Options();
        options.FindInteger("Starmap_Label"u8)->Value = 3;
        options.FindInteger("Starmap_ShowCoords"u8)->Value = 2;
        using var world = new World(rig, options);
        for (uint i = 0; i < 20; i++) world.Add(100 + i, 90f * i - 900f, 50f * (i % 7));
        world.Radar.SetTarget(world.Client.FindClientObjectByObjectId(105));
        world.Pass();
        world.End();
        int Animation()
        {
            var animation = EnbW3DAssetManager.Instance!.GetHAnim("tsi26a.tsi26a-1")!;
            int count = animation.RefCount;
            animation.ReleaseRef();
            return count;
        }
        int animations = Animation();
        (uint, int, int) before = default;
        for (int round = 0; round < 102; round++)
        {
            var window = world.Window = world.Made();
            window.Open();
            world.Pass();
            window.OnAction(EnbStarMapWindow.ActionHelp);
            if (round % 2 == 0)
            {
                window.OnAction(EnbStarMapWindow.ActionOtherMap);
                world.Pass(3000);
            }
            if (round % 3 == 0) window.Close();
            var (model, frame, text) = (window.Model84!, window.Frame88!, window.SectorB0!);
            world.End();
            Assert.True(model.Freed && frame.Freed && text.Freed);
            Assert.Equal(animations, Animation());
            (uint, int, int) now = (EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks(), EnbManagedHandles.Live, EnbMaterialBlocks.LiveOfThread);
            if (round == 5) before = now;
            else if (round > 5) Assert.Equal(before, now);
        }
        long bytes = GC.GetAllocatedBytesForCurrentThread();
        world.Window = world.Made();
        world.Window.Open();
        bytes = GC.GetAllocatedBytesForCurrentThread() - bytes;
        Assert.True(bytes < 3_000_000, bytes.ToString());
        EnbRslSoundSystem.LoadAudioResource = (_, _) => null; // the list of the test makes texts
        world.Client.Triggers.Capacity = 1000;
        int at = 0;
        void Frame()
        {
            if (++at % 100 == 0) world.Window.OnAction(EnbStarMapWindow.ActionResize);
            if (at % 40 == 0) world.Wheel((ushort)(0x101 + at / 40 % 2));
            world.Pass();
            world.View.Render(true);
        }
        for (int i = 0; i < 600; i++) Frame();
        EnbAllocations.None(300, Frame);
        // The first open of the galaxy makes the whole map; after that a frame of it makes nothing either.
        world.Window.ShowOther(1);
        for (int i = 0; i < 600; i++) Frame();
        EnbAllocations.None(300, Frame);
        Assert.Empty(rig.Said);
    });
}
