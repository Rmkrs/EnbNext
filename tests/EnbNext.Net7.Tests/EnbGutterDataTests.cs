using System.Numerics;
using System.Text;
using EnbNext.Engine;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>An object in the gutter (gutter_data.cpp), with the installed icon, pictures, text style and colours.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbGutterDataTests
{
    private const float Least = 0.0176776684820652f;

    /// <summary>A client with the player, 9, and one ship that is shown.</summary>
    internal sealed class World : IDisposable
    {
        public readonly Rig Rig;
        public readonly EnbSClient Client;
        public readonly EnbSimpleSceneClass Scene = new();
        public readonly EnbClientGameObject Player;

        public World(Rig rig, EnbSClient? client = null)
        {
            Rig = rig;
            Client = client ?? new();
            Client.PlayerObjectId = Client.ShipObjectId = 9;
            EnbPlayerRelationship.Forget();
            EnbPlayerRelationship.LoadGutterColours(rig.Files, "gutter_color.ini");
            Client.LocalPlayer.Initialize(9);
            var group = &((EnbLocalPlayerAuxData*)Client.LocalPlayer.Player)->GroupInfo;
            group->Object.Property.State = 1;
            Player = Add(9, 1);
        }

        public EnbClientGameObject Add(uint id, byte type)
        {
            var obj = EnbClientGameObject.Create(Client, type, id);
            Client.AddGameObject(obj);
            Rig.Said.Clear();
            return obj;
        }

        public (EnbRadarData Radar, EnbGutterData Gutter) Show(EnbClientGameObject obj)
        {
            var radar = EnbRadarData.FindOrCreate(obj, true)!;
            return (radar, EnbGutterData.FindOrCreate(obj, true)!);
        }

        public void Dispose()
        {
            Client.Destroy();
            Client.LocalPlayer.Destroy();
            Scene.ReleaseRef();
            EnbPlayerRelationship.Forget();
        }
    }

    private static void Set(EnbAuxDataString* to, string text, uint state = 1)
    {
        EnbRuntimeHeap.Free(to->Value);
        fixed (byte* bytes = Encoding.Latin1.GetBytes(text + "\0")) to->Value = EnbRuntimeHeap.StrDup(bytes);
        to->Property.State = state;
    }

    private static EnbShipAuxData* Ship(EnbClientGameObject obj) => (EnbShipAuxData*)obj.AuxDataTree;

    private static void Name(EnbClientGameObject obj, string name, uint state = 1)
    {
        Set(&Ship(obj)->Name, name, state);
        Set(&Ship(obj)->Owner, name, state);
    }

    private static void Guild(EnbClientGameObject obj, string name, uint state = 1)
    {
        Set(&Ship(obj)->GuildName, name, state);
        Ship(obj)->GuildRank.Value = name.Length == 0 ? (EnbGuildRank)(-1) : 0;
        Ship(obj)->OtherGuildTagColor.Value = new() { X = 0.1f, Y = 0.2f, Z = 0.3f };
        Ship(obj)->SameGuildTagColor.Value = new() { X = 0.4f, Y = 0.5f, Z = 0.6f };
    }

    private static Vector3 PlaceOf(EnbRenderObjClass obj) => EnbGalaxyLineRenderObj.PlaceOf(obj);
    private static void Near(Vector3 expected, Vector3 actual) => Assert.True((expected - actual).Length() < 1e-3f, expected + " " + actual);
    private static Vector3 OnScreen(float x, float y) => new(x * 640f - 320f, y * -480f + 240f, 0f);

    [Fact]
    public void Each_kind_has_its_picture()
    {
        var saved = EnbRetailReport.DiagnosticManager;
        var lines = new List<int>();
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => lines.Add(line);
        try
        {
            string[] names = ["npc", "pc", "cap", "planet", "item", "", "", "", "", "misile", "nebula", "gate", "sbase"];
            for (int type = 0; type < 256; type++)
            {
                string? name = type < names.Length ? names[type] : type switch
                {
                    0x18 => "build", 0x19 => "dead", 0x1B => "mine", 0x22 or 0x26 => "resrce", 0x23 => "drone", 0x25 => "deco", _ => "",
                };
                lines.Clear();
                Assert.Equal($"g_{(name.Length == 0 ? "dead" : name)}.tga", EnbGutterData.IconName(new EnbClientGameObject { ObjectType = (byte)type }));
                Assert.Equal(name.Length == 0 ? [0x267] : [], lines);
            }
            lines.Clear();
            Assert.Equal("g_dead.tga", EnbGutterData.IconName(null));
            Assert.Equal([0x24D], lines);
        }
        finally { EnbRetailReport.DiagnosticManager = saved; }
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void It_lies_beside_the_object_away_from_the_middle() => Rig.With(rig =>
    {
        using var world = new World(rig);
        var (_, gutter) = world.Show(world.Add(3, 0x19));
        rig.Said.Clear();
        var icon = gutter.IconRenderObject!;
        Assert.Equal("gutter_icon", icon.GetName()!.ToLowerInvariant());
        var info = icon.GetMaterialInfo();
        var picture = rig.Assets.GetTexture("g_dead.tga", 1, 0, true)!;
        Assert.Same(picture, info.Textures[0]);
        picture.ReleaseRef();
        info.ReleaseRef();

        float Place(float x, float y, float size, bool inPicture = true, float scale = 1f) => gutter.Place(new Vector2(x, y), size, inPicture, world.Scene, scale);
        void At(float x, float y)
        {
            Assert.Equal((x, y), (MathF.Round(gutter.MapPositionX, 5), MathF.Round(gutter.MapPositionY, 5)));
            Near(OnScreen(gutter.MapPositionX, gutter.MapPositionY), PlaceOf(icon));
        }

        Assert.Equal(Least, Place(0.0125f, 0.5f, 3f, false)); // at the edge: where it is told
        At(0.0125f, 0.5f);
        Assert.Same(world.Scene, icon.PeekScene());
        Assert.Equal(0.1f - Least, Place(0.7f, 0.5f, 0.1f));
        At(MathF.Round(0.8f - Least, 5), 0.5f);
        Place(0.5f, 0.3f, 0.1f);
        At(0.5f, MathF.Round(0.2f + Least, 5));
        Assert.Equal(Least, Place(0.8f, 0.9f, Least * 2f)); // 3 to 4
        At(MathF.Round(0.8f + Least * 0.6f, 5), MathF.Round(0.9f + Least * 0.8f, 5));
        Assert.Equal(Least, Place(0.5f, 0.5f, 0f)); // in the very middle
        At(0.5f, 0.5f);
        Assert.Equal(0.15f, Place(0.6f, 0.5f, 2f));
        At(0.75f, 0.5f);
        // Not over the edge, and a short way in every direction then.
        Assert.Equal(0.9875f - 0.9f, Place(0.9f, 0.5f, 2f));
        At(0.9875f, 0.5f);
        Assert.Equal(0.1f - 0.0125f, Place(0.1f, 0.5f, 2f));
        At(0.0125f, 0.5f);
        Assert.Equal(0.9875f - 0.95f, Place(0.5f, 0.95f, 2f));
        At(0.5f, 0.9875f);
        Assert.Equal(0.05f - 0.0125f, Place(0.5f, 0.05f, 2f));
        At(0.5f, 0.0125f);

        // Its scale: 0 to 1, 0.1 at least; else what it was.
        float Scale() => icon.Transform.M22;
        Place(0.7f, 0.5f, 0.1f, scale: 0.5f);
        Assert.Equal((0.5f, 0.5f, 0.5f, 0f), (icon.Transform.M11, Scale(), icon.Transform.M33, icon.Transform.M12));
        Near(OnScreen(gutter.MapPositionX, 0.5f), PlaceOf(icon));
        foreach (float wrong in new[] { -0.1f, 1.01f, float.NaN })
        {
            Place(0.7f, 0.5f, 0.1f, scale: wrong);
            Assert.Equal(0.5f, Scale());
        }
        Place(0.7f, 0.5f, 0.1f, scale: 0f);
        Assert.Equal(0.1f, Scale());
        Place(0.7f, 0.5f, 0.1f, scale: 1f);
        Assert.Equal(1f, Scale());
        Assert.All(rig.Said, line => Assert.Equal("87", line)); // a wreck has no AuxData: 0x57
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void Its_name_and_guild_are_beside_it() => Rig.With(rig =>
    {
        using var world = new World(rig);
        var ship = world.Add(3, 0);
        Name(ship, "Borg");
        Ship(ship)->CombatLevel.Value = 12;
        Ship(ship)->CombatLevel.Property.State = 1;
        var (radar, gutter) = world.Show(ship);
        void Frame(float x, float y, bool inPicture = true) => gutter.Place(new Vector2(x, y), 0f, inPicture, world.Scene, 1f);
        Frame(0.3f, 0.3f);
        EnbInterfaceTextElementRenderObj name = gutter.Name1C!, guild = gutter.Guild20!;
        Assert.Equal(("Borg (12)", true), (Rig.TextOf(name), guild.IsHidden()));
        Assert.True(name.PeekScene() is null && guild.PeekScene() is null); // no target

        radar.Choose(EnbRadarChoice.Target);
        radar.Refresh();
        Frame(0.3f, 0.3f);
        Assert.True(name.PeekScene() == world.Scene && guild.PeekScene() == world.Scene);
        Assert.Equal((radar.Colour, radar.Colour), (name.Colour494.AsVector3(), name.Colour4A4.AsVector3()));
        Assert.Equal(radar.Colour, guild.Colour494.AsVector3());

        // The side changes at 0.4 and 0.6 only.
        void Beside(int down, int across)
        {
            foreach (var text in new[] { name, guild })
            {
                Assert.Equal((down, across), (text.Style.Dword2C, text.Style.Dword30));
                Assert.Equal((across == 4 ? -0.011f * 640f : 0.011f * 640f, down == 1 ? -0.011f * 480f : 0.011f * 480f), (text.Position47C.X, text.Position47C.Y));
            }
            Near(PlaceOf(gutter.IconRenderObject!), PlaceOf(name));
            guild.ClipSize(out _, out float high);
            Assert.True(high > 0f);
            Near(PlaceOf(name) - new Vector3(0f, high, 0f), PlaceOf(guild));
        }

        Frame(0.3f, 0.3f, false);
        Assert.NotNull(name.PeekScene());
        Beside(1, 3);
        Frame(0.55f, 0.55f, false);
        Beside(1, 3);
        Frame(0.61f, 0.55f, false);
        Beside(1, 4);
        Frame(0.41f, 0.61f, false);
        Beside(2, 4);
        Frame(0.39f, 0.41f, false);
        Beside(2, 3);
        Frame(0.41f, 0.39f, false);
        Beside(1, 3);

        // Another name, only when the update says so; the level goes with it.
        Name(ship, "Queen");
        Frame(0.3f, 0.3f);
        Assert.Equal("Borg (12)", Rig.TextOf(name));
        Name(ship, "Queen", 2);
        Frame(0.3f, 0.3f);
        Assert.Equal("Queen (12)", Rig.TextOf(name));
        Name(ship, "Queen");

        // The guild has its own colour.
        Guild(ship, "Tron");
        Frame(0.3f, 0.3f);
        Assert.True(guild.IsHidden());
        Guild(ship, "Tron", 2);
        Frame(0.3f, 0.3f);
        Assert.Equal(("[Tron]", false), (Rig.TextOf(guild), guild.IsHidden()));
        Assert.Equal((new Vector3(0.1f, 0.2f, 0.3f), new Vector3(0.1f, 0.2f, 0.3f)), (guild.Colour494.AsVector3(), guild.Colour4A4.AsVector3()));
        Guild(ship, "Tron");
        // The player comes into it: another colour, though nothing of the ship has changed.
        Guild(world.Player, "Tron", 2);
        Frame(0.3f, 0.3f);
        Assert.StartsWith("[Tron ", Rig.TextOf(guild));
        Assert.Equal(new Vector3(0.4f, 0.5f, 0.6f), guild.Colour494.AsVector3());
        Guild(world.Player, "Tron");

        // Something to tell: dots in its colour; then the name again.
        ship.StartTime174(new Vector3(0.7f, 0.8f, 0.9f));
        Frame(0.3f, 0.3f);
        Assert.Equal(("\"....................\"", new Vector3(0.7f, 0.8f, 0.9f)), (Rig.TextOf(name), name.Colour494.AsVector3()));
        rig.Pass(5000);
        ship.Process();
        rig.Said.Clear();
        Frame(0.3f, 0.3f);
        Assert.Equal(("Queen (12)", radar.Colour, 0), (Rig.TextOf(name), name.Colour494.AsVector3(), (int)name.Byte4E6));
        Ship(ship)->IsRescueBeaconActive.Value = 1;
        Frame(0.3f, 0.3f);
        Assert.Equal(1, (int)name.Byte4E6);
        Ship(ship)->IsRescueBeaconActive.Value = 0;
        Frame(0.3f, 0.3f);
        Assert.Empty(rig.Said);
        EnbAllocations.None(100, () =>
        {
            Frame(0.3f, 0.3f);
            Frame(0.9f, 0.9f);
        });

        radar.Choose(EnbRadarChoice.None);
        Frame(0.3f, 0.3f);
        Assert.True(name.PeekScene() is null && guild.PeekScene() is null);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_player_in_the_picture_has_his_name() => Rig.With(rig =>
    {
        using var world = new World(rig);
        var other = world.Add(5, 1);
        Name(other, "Ann");
        Ship(other)->CombatLevel.Value = 12;
        Ship(other)->CombatLevel.Property.State = 1;
        var (_, gutter) = world.Show(other);
        gutter.Place(new Vector2(0.3f, 0.3f), 0f, false, world.Scene, 1f);
        Assert.Null(gutter.Name1C!.PeekScene());
        gutter.Place(new Vector2(0.3f, 0.3f), 0f, true, world.Scene, 1f);
        Assert.Same(world.Scene, gutter.Name1C.PeekScene());
        Assert.Equal("Ann", Rig.TextOf(gutter.Name1C)); // no level
        Assert.True(gutter.RemoveFromScene());
        Assert.True(gutter.Name1C.PeekScene() is null && gutter.Guild20!.PeekScene() is null && gutter.IconScene() is null);
        Assert.False(gutter.RemoveFromScene());
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void Under_the_mouse_the_name_is_beside_the_mouse() => Rig.With(rig =>
    {
        using var world = new World(rig);
        var ship = world.Add(3, 0);
        Name(ship, "Borg");
        var (radar, gutter) = world.Show(ship);
        var mouse = new EnbInterfaceMouse(world.Client);
        world.Client.Mouse = mouse;
        radar.Choose(EnbRadarChoice.UnderMouse);
        void Mouse(float x, float y)
        {
            EnbInputHandlers.Mouse = new EnbInterfaceTextTestSetup.Pointer(x, y);
            gutter.Place(new Vector2(0.3f, 0.3f), 0f, true, world.Scene, 1f);
        }

        Mouse(0.7f, 0.5f);
        EnbInterfaceTextElementRenderObj name = gutter.Name1C!, guild = gutter.Guild20!;
        Near(PlaceOf(gutter.IconRenderObject!), PlaceOf(name)); // the mouse has no picture yet
        EnbMousePictures.Acquire();
        mouse.SetPicture00515120(EnbMousePictures.Talk);
        var size = mouse.Size1C;
        Assert.True(size.X < 0f && size.Y < 0f);
        float wide = mouse.Sprite04!.GetBoundingBox().Extent.X;
        Mouse(0.3f, 0.5f);
        Near(OnScreen(0.3f - size.X * 0.5f, 0.5f + size.Y * 0.5f), PlaceOf(name));
        Assert.Equal((1, 3, wide * 640f, 0f), (name.Style.Dword2C, name.Style.Dword30, name.Position47C.X, name.Position47C.Y));
        guild.ClipSize(out _, out float high);
        Near(PlaceOf(name) - new Vector3(0f, high, 0f), PlaceOf(guild));
        Mouse(0.55f, 0.5f);
        Assert.Equal(3, name.Style.Dword30);
        Mouse(0.7f, 0.9f);
        Assert.Equal((1, 4, -0.001f * 640f), (name.Style.Dword2C, name.Style.Dword30, name.Position47C.X));
        Mouse(0.5f, 0.5f);
        Assert.Equal(4, name.Style.Dword30);

        // At the lower edge both lines stay in the picture.
        Mouse(0.5f, 1f);
        name.ClipSize(out _, out high);
        Assert.Equal((guild.Byte300 != 0 ? 3f : 2f) * high - 240f, PlaceOf(name).Y);
        guild.Byte300 = guild.Byte300 != 0 ? (byte)0 : (byte)1;
        Mouse(0.5f, 1f);
        Assert.Equal((guild.Byte300 != 0 ? 3f : 2f) * high - 240f, PlaceOf(name).Y);
        world.Client.Mouse = null;
        mouse.Destroy();
        EnbMousePictures.Release();
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void What_is_chosen_lies_over_the_others() => Rig.With(rig =>
    {
        using var world = new World(rig);
        var ship = world.Add(3, 0);
        var radar = EnbRadarData.FindOrCreate(ship, true)!;
        radar.Choose(EnbRadarChoice.Target); // nothing in the gutter yet
        Assert.Null(EnbGutterData.FindOrCreate(ship, false));
        var gutter = EnbGutterData.FindOrCreate(ship, true)!;
        Assert.Same(gutter, EnbGutterData.FindOrCreate(ship, true));
        var icon = gutter.IconRenderObject!;
        int level = gutter.IconSortLevel;
        Assert.Equal(level, icon.GetStaticSortLevel());
        radar.Choose(EnbRadarChoice.Target); // no change
        Assert.Equal(level, icon.GetStaticSortLevel());
        radar.Choose(EnbRadarChoice.UnderMouse); // before it has texts
        Assert.Equal(level - 4, icon.GetStaticSortLevel());
        gutter.Place(new Vector2(0.3f, 0.3f), 0f, true, world.Scene, 1f);
        radar.Choose(EnbRadarChoice.Target);
        Assert.Equal((level - 2, level - 3, level - 3), (icon.GetStaticSortLevel(), gutter.Name1C!.GetStaticSortLevel(), gutter.Guild20!.GetStaticSortLevel()));
        radar.Choose(EnbRadarChoice.None);
        Assert.Equal((level, level - 1), (icon.GetStaticSortLevel(), gutter.Guild20.GetStaticSortLevel()));
        Assert.Empty(rig.Said);

        // The model in the world, counted.
        Assert.Null(gutter.GetElement());
        var cache = new EnbRadarSystemDataCache();
        cache.SetObject(ship);
        Assert.Same(gutter, cache.GetGutterData(false));
        cache.SetObject(null);
        Assert.Null(cache.GetGutterData(true));
        Assert.Equal([$"{0x64}"], rig.Said);
        rig.Said.Clear();
        gutter.SetIcon(null);
        radar.Choose(EnbRadarChoice.Target);
        Assert.Equal([$"{0xFC}"], rig.Said);
        gutter.Place(new Vector2(0.3f, 0.3f), 0f, true, world.Scene, 1f); // told, and no crash
    });

    private sealed class View(IEnbSceneClass? scene) : IEnbGadgetView
    {
        public Vector2 Size40 => new(640f, 480f);
        public IEnbSceneClass? GetScene() => scene;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public unsafe void The_packet_of_the_server_shows_the_arrows() => Rig.With(rig =>
    {
        using var world = new World(rig);
        var obj = world.Add(3, 0);
        void Run(byte on, int id)
        {
            var packet = new EnbPacketTestFrame().Byte(on).Int(id).Make(0x69);
            Assert.True(packet->Vt->ProcessPacket(packet, world.Client));
            Retail.EnbPacket.Delete(packet);
        }
        Run(1, 4);
        Assert.Equal([$"{0x76F}"], rig.Said);
        rig.Said.Clear();
        Run(1, 3);                              // no main view
        Assert.Equal([$"{0x16B}"], rig.Said);
        Assert.NotNull(EnbGutterData.FindOrCreate(obj, false));
        rig.Said.Clear();
        Run(0, 3);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_arrows_show_where_to_click() => Rig.With(rig =>
    {
        using var world = new World(rig);
        var (_, gutter) = world.Show(world.Add(3, 0));
        rig.Said.Clear();
        var scene = new EnbClientUiView(new EnbClientUiList());
        Assert.False(gutter.ShowArrows(true, null));
        Assert.Equal([$"{0x16B}"], rig.Said);
        rig.Said.Clear();
        Assert.False(gutter.ShowArrows(true, new View(null))); // no scene
        Assert.Equal([$"{0x7D}"], rig.Said);
        Assert.Null(gutter.Arrows28);
        rig.Said.Clear();

        var sort = new EnbLocalInterfaceSort(scene, true);
        Assert.True(gutter.ShowArrows(true, new View(scene)));
        var model = gutter.Arrows28!.Model00!;
        gutter.Show(scene);
        Assert.Same(scene, model.PeekScene());
        rig.Pass(16);
        gutter.StepArrows(new Vector2(0.75f, 0.25f), 0.05f);
        Near(OnScreen(0.75f, 0.25f), PlaceOf(model));
        for (int i = 0; i < 200; i++)
        {
            rig.Pass(16);
            gutter.StepArrows(new Vector2(0.75f, 0.25f), 0.05f);
        }
        Assert.Equal((0.05f * 640f * 0.8f, false), (gutter.Arrows28.Distance34, gutter.Arrows28.Moving38));
        gutter.RemoveFromScene();
        Assert.Null(model.PeekScene());
        Assert.True(gutter.Show(scene)); // and they come again with it
        Assert.Same(scene, model.PeekScene());
        Assert.False(gutter.Show(scene));
        Assert.True(gutter.ShowArrows(true, new View(scene))); // new ones
        Assert.True(model.Freed);
        model = gutter.Arrows28.Model00!;
        Assert.True(gutter.ShowArrows(false, null));
        Assert.True(model.Freed && gutter.Arrows28 is null);
        gutter.StepArrows(Vector2.Zero, 1f);
        gutter.RemoveFromScene();
        sort.Close();
        Assert.Empty(rig.Said);
        scene.ReleaseRef();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_hundred_objects_leave_nothing_behind() => Rig.With(rig =>
    {
        using var world = new World(rig);
        var ui = new EnbClientUiView(new EnbClientUiList());
        uint before = 0;
        int handles = 0, bound = EnbGutterData.BoundCount;
        for (int round = 0; round < 102; round++)
        {
            var ship = EnbClientGameObject.Create(world.Client, 0, 3);
            Name(ship, "Borg");
            Guild(ship, "Tron");
            var (radar, gutter) = world.Show(ship);
            radar.Choose(EnbRadarChoice.Target);
            gutter.Place(new Vector2(0.3f, 0.3f), 0f, true, world.Scene, 1f);
            var sort = new EnbLocalInterfaceSort(ui, true);
            gutter.ShowArrows(true, new View(ui));
            sort.Close();
            EnbRenderObjClass[] parts = [gutter.IconRenderObject!, gutter.Name1C!, gutter.Guild20!, gutter.Arrows28!.Model00!];
            ship.Destroy();
            Assert.All(parts, part => Assert.True(part.Freed));
            Assert.Equal(bound, EnbGutterData.BoundCount);
            uint used = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
            if (round == 1) (before, handles) = (used, EnbManagedHandles.Live);
            else if (round > 1) Assert.Equal((before, handles), (used, EnbManagedHandles.Live));
        }
        ui.ReleaseRef();
    });
}
