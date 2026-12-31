using System.Numerics;
using System.Text;
using EnbNext.Assets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The player's ship in the equipment window (ship_equip_pip.cpp) and its numbers (ship_stats_display.cpp), with the installed window tsi07a.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbShipPipTests
{
    private static readonly string[] s_fields =
        ["HullStrength", "Defense", "MissileDefense", "Speed", "WarpSpeed", "TurnRate", "ScanRange", "Visibility", "ResistImpact", "ResistExplosive", "ResistPlasma", "ResistEnergy", "ResistEMP", "ResistChemical", "ResistPsionic"];

    private static readonly Vector4 s_blue = new(0.33f, 0.33f, 0.99f, 1f), s_red = new(0.66f, 0f, 0f, 1f), s_green = new(0f, 1f, 0f, 1f);

    private static uint Used => EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;

    // The client of the tests gives the window what the sclient makes.
    private static void With(Action<Rig, EnbItemsTestWorld, EnbSlotWindowTests.View> body) => EnbSlotWindowTests.With((rig, world, view) =>
    {
        EnbSlotWindowTests.Fill(world, 30);
        world.Gadgets1278 = view.Gadgets2C;
        world.MakeShip = () => new EnbShipEquipPip(world);
        world.MakeStats = model => new EnbShipStatsDisplay(world, model);
        var before = new EnbReadFiles();
        EnbReadFiles.Radii = EnbRetailIniDocument.Parse("");
        try
        {
            using (EnbTestJets.Make()) world.Ship!.SetRenderObj(rig.Assets.CreateRenderObj("TSI04A"), -1, 1f); // any model stands for the ship
            // Three mounts for weapons, three for devices.
            var mounts = &Tree(world)->Inventory.Mounts;
            EnbItemsTestWorld.Set(&Tree(world)->Inventory.FutureWeapons, 0);
            EnbItemsTestWorld.Set(&Tree(world)->Inventory.FutureDevices, 0);
            for (int i = 0; i < 20; i++) EnbItemsTestWorld.Set((EnbAuxDataValue<EnbShipMount>*)mounts->Begin[i], new EnbShipMount { Value0 = i < 3 ? 1 : i < 6 ? 2 : 0 });
            rig.Said.Clear();
            body(rig, world, view);
        }
        finally { before.Dispose(); }
    });

    private static EnbShipAuxData* Tree(EnbItemsTestWorld world) => (EnbShipAuxData*)world.Ship!.AuxDataTree;
    private static EnbAuxDataValue<int>* Number(EnbItemsTestWorld world, string field)
    {
        EnbAuxDataName name = default;
        name.Construct(EnbInternedText.Intern(Encoding.ASCII.GetBytes(field)));
        return (EnbAuxDataValue<int>*)EnbAuxDataLookup.Of(world.Ship!.AuxDataTree)->Find(&name);
    }
    private static void Set(EnbItemsTestWorld world, string field, int made, int current)
    {
        EnbItemsTestWorld.Set(Number(world, "BaseStats." + field), made);
        EnbItemsTestWorld.Set(Number(world, "CurrentStats." + field), current);
    }
    private static void SetHull(EnbItemsTestWorld world, float now, float most)
    {
        EnbItemsTestWorld.Set(&Tree(world)->HullPoints, now);
        EnbItemsTestWorld.Set(&Tree(world)->MaxHullPoints, most);
    }

    private static EnbEquipmentWindow Open(EnbItemsTestWorld world, EnbUiView view)
    {
        var window = new EnbEquipmentWindow(world);
        window.Load();
        window.SetView(view, true);
        return window;
    }

    private static void Close(EnbInterfaceWindow window)
    {
        window.SetView(null, false);
        window.Release();
    }

    private static void Frame(Rig rig, EnbUiView view, uint milliseconds = 20)
    {
        rig.Pass(milliseconds);
        view.UpdateView();
    }

    private static string Written(EnbShipStatsDisplay stats, int field) => Rig.TextOf(stats.GetText(field)!);
    private static string Mark(EnbShipStatsDisplay stats, int field)
    {
        var texture = EnbRenderObjFunctions.GetTexture(stats.GetMark(field), 0)!;
        string name = texture.Name.ToString().ToLowerInvariant();
        return name;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void TheNumbersHaveTheirPlacesInTheInstalledWindow() => With((rig, world, view) =>
    {
        SetHull(world, 250.9f, 1000f);
        for (int i = 1; i < 15; i++) Set(world, s_fields[i], 100 * i, 100 * i + (i % 3 - 1) * 7);
        var window = Open(world, view);
        var stats = Assert.IsType<EnbShipStatsDisplay>(window.Stats14C);
        Assert.Empty(rig.Said);
        for (int i = 0; i < 15; i++)
        {
            Assert.Same(EnbAttachedTexts.Instance!.Get(Encoding.ASCII.GetBytes(s_fields[i] + "\0"), window.ModelD0), stats.GetText(i));
            Assert.NotSame(EnbAttachedTexts.Instance.None18, stats.GetText(i));
            Assert.EndsWith($"ud{i:00}", stats.GetMark(i)!.GetName()!.ToLowerInvariant());
        }
        // The hull in whole points, red under its half; the others blue as they are made, green when better, red when worse.
        Assert.Equal(("250/1000", s_red), (Written(stats, 0), stats.GetText(0)!.Colour494));
        for (int i = 1; i < 15; i++)
        {
            int value = 100 * i + (i % 3 - 1) * 7;
            Assert.Equal(i is 6 or 7 ? (value / 1000f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "k" : value.ToString(), Written(stats, i));
            // Only of the visibility less is better.
            Assert.Equal((i, i % 3 == 1 ? s_blue : i % 3 == 2 == (i != 7) ? s_green : s_red), (i, stats.GetText(i)!.Colour494));
            Assert.Equal(stats.GetText(i)!.Colour494, stats.GetText(i)!.Colour4A4);
        }
        string none = Mark(stats, 0);
        for (int i = 0; i < 15; i++) Assert.Equal(none, Mark(stats, i));
        Assert.DoesNotContain("if_check", none);
        SetHull(world, 500f, 1000f);
        Frame(rig, view);
        Assert.Equal(("500/1000", s_blue), (Written(stats, 0), stats.GetText(0)!.Colour494));
        SetHull(world, 499.99f, 1000f);
        Frame(rig, view);
        Assert.Equal(("499/1000", s_red), (Written(stats, 0), stats.GetText(0)!.Colour494));
        Close(window);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AMarkSaysWhatChangedSinceTheWindowWasOpened() => With((rig, world, view) =>
    {
        SetHull(world, 1000f, 1000f);
        for (int i = 1; i < 15; i++) Set(world, s_fields[i], 100, 100);
        var window = Open(world, view);
        var stats = (EnbShipStatsDisplay)window.Stats14C!;
        world.Known();
        string none = Mark(stats, 1);

        // Known: not written again.
        stats.GetText(1)!.SetTextWidgetText("?\0"u8, 0);
        Frame(rig, view);
        Assert.Equal("?", Written(stats, 1));

        Set(world, "Defense", 100, 120);
        Set(world, "Speed", 100, 90);
        SetHull(world, 1000f, 1200f);
        Frame(rig, view);
        Assert.Equal(("120", s_green, "if_check_up.tga"), (Written(stats, 1), stats.GetText(1)!.Colour494, Mark(stats, 1)));
        Assert.Equal(("90", s_red, "if_check_dn.tga"), (Written(stats, 3), stats.GetText(3)!.Colour494, Mark(stats, 3)));
        Assert.Equal(("1000/1200", "if_check_up.tga"), (Written(stats, 0), Mark(stats, 0)));
        Assert.Equal(none, Mark(stats, 2));
        // One of both came: that is enough.
        world.Known();
        EnbItemsTestWorld.Set(Number(world, "BaseStats.Defense"), 120);
        Frame(rig, view);
        Assert.Equal((s_blue, "if_check_up.tga"), (stats.GetText(1)!.Colour494, Mark(stats, 1)));
        // As before.
        Set(world, "Speed", 100, 100);
        Frame(rig, view);
        Assert.Equal((s_blue, none), (stats.GetText(3)!.Colour494, Mark(stats, 3)));

        // A click: these are the numbers to compare with, all of them.
        world.Known();
        Assert.True(window.OnAction(0x10));
        Assert.Equal("if_check_up.tga", Mark(stats, 1));
        Frame(rig, view);
        Assert.Equal((none, none), (Mark(stats, 0), Mark(stats, 1)));
        Set(world, "Defense", 100, 110);
        Frame(rig, view);
        Assert.Equal("if_check_dn.tga", Mark(stats, 1));

        // Closed and opened: written anew, the marks stay.
        world.Known();
        stats.GetText(1)!.SetTextWidgetText("?\0"u8, 0);
        window.Close();
        window.Open();
        Assert.Equal(("110", "if_check_dn.tga"), (Written(stats, 1), Mark(stats, 1)));

        // A number that is not valid stays as it is written.
        Number(world, "BaseStats.Defense")->Property.State = 0;
        EnbItemsTestWorld.Set(Number(world, "CurrentStats.Defense"), 5);
        Tree(world)->HullPoints.Property.State = 0;
        EnbItemsTestWorld.Set(&Tree(world)->MaxHullPoints, 7f);
        Frame(rig, view);
        Assert.Equal(("110", "1000/1200"), (Written(stats, 1), Written(stats, 0)));
        Assert.Empty(rig.Said);

        // No ship.
        var ship = world.Ship;
        world.Ship = null;
        stats.Refresh(true);
        Assert.Equal([$"{0x9B}"], rig.Said);
        rig.Said.Clear();
        world.Ship = ship;
        Close(window);

        // No model, no client, a model without its marks.
        new EnbShipStatsDisplay(world, null).Refresh(true);
        Assert.Equal([$"{0x71}"], rig.Said);
        rig.Said.Clear();
        var other = rig.Assets.CreateRenderObj("TSI04A")!;
        var bare = new EnbShipStatsDisplay(null, other);
        Assert.Equal((16 + 15 * 1, $"{0x72}"), (rig.Said.Count, rig.Said[0])); // each name (line 0x20C) and each mark (0x80)
        Assert.Equal(15, rig.Said.Count(line => line == $"{0x80}"));
        bare.Refresh(true);
        bare.Destroy();
        Assert.Equal(1, other.RefCount);
        other.ReleaseRef();
        rig.Said.Clear();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheShipIsDrawnInAPartOfTheWindow() => With((rig, world, view) =>
    {
        var window = Open(world, view);
        var pip = Assert.IsType<EnbShipEquipPip>(window.ShipD4);
        Assert.Same(view, pip.View10);
        Assert.Equal((new Vector3(0.2f), false), (pip.Scene08!.Ambient, pip.Scene08.FogEnabled));
        var lamp = pip.Light34!;
        Assert.Equal((4f, Vector3.Zero, new Vector3(0.8f), Vector3.Zero, 1e6f, 1e6f, true), (lamp.Intensity, lamp.Ambient, lamp.Diffuse, lamp.Specular, lamp.AttenuationStart, lamp.AttenuationEnd, lamp.IsForceVisible()));
        Assert.Same(pip.Scene08, lamp.PeekScene());
        Assert.Same(pip.Scene08, pip.Proxy38!.PeekScene());
        Assert.Null(pip.Proxy38.Wrapped);

        // The first frame shows it, from a corner, its own object, which stays where it is in space.
        var ship = world.Ship!.RenderObject!;
        int count = ship.RefCount;
        var where = ship.Transform;
        Frame(rig, view);
        Assert.Same(ship, pip.Proxy38.Wrapped);
        Assert.Equal(where, ship.Transform);
        Assert.Equal(82.5f * MathF.Sqrt(3f), pip.Distance44, 3);
        var eye = pip.Camera0C!.Transform;
        Assert.Equal(new Vector3(82.5f), new Vector3(eye.M14, eye.M24, eye.M34));
        Assert.True(Vector3.Distance(Vector3.Normalize(new Vector3(eye.M13, eye.M23, eye.M33)), Vector3.Normalize(Vector3.One)) < 0.001f); // it looks at the middle
        // The lamp beside it: the eye turned by 30 degrees about the x and then the y of the world, as far away.
        var at = lamp.Transform;
        var turned = Vector3.Transform(new Vector3(82.5f), Matrix4x4.CreateRotationX(MathF.PI / 6f) * Matrix4x4.CreateRotationY(MathF.PI / 6f));
        Assert.True(Vector3.Distance(turned, new Vector3(at.M14, at.M24, at.M34)) < 0.01f, $"{turned} {at.M14} {at.M24} {at.M34}");

        // The same ship: nothing moves. Another one: from the first side again.
        pip.Zoom(0.1f);
        var moved = pip.Camera0C.Transform;
        Frame(rig, view);
        Assert.Equal(moved, pip.Camera0C.Transform);
        using (EnbTestJets.Make()) world.Ship.SetRenderObj(rig.Assets.CreateRenderObj("TSI02A"), -1, 1f);
        rig.Said.Clear();
        Frame(rig, view);
        Assert.Same(world.Ship.RenderObject, pip.Proxy38.Wrapped);
        Assert.Equal(eye, pip.Camera0C.Transform);
        pip.SetShip(null);
        Assert.Null(pip.Proxy38.Wrapped);
        Close(window);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheMouseCarriesTheEyeRoundTheShip() => With((rig, world, view) =>
    {
        var pip = new EnbShipEquipPip(world);
        pip.SetShip(world.Ship!.RenderObject);
        Vector3 Eye()
        {
            var m = pip.Camera0C!.Transform;
            return new Vector3(m.M14, m.M24, m.M34);
        }
        var first = Eye();
        // The first call of a drag only keeps the place.
        pip.Turn(new Vector2(0.5f, 0.5f), true);
        Assert.Equal((first, Vector2.Zero), (Eye(), pip.Mouse3C));
        pip.Turn(new Vector2(0.6f, 0.25f), false);
        Assert.True(Vector2.Distance(new Vector2(0.2f, 0.5f), pip.Mouse3C) < 1e-6f);
        var second = Eye();
        // From the middle of a ball of 0.8 to (0.2, 0.5) on it: 2 asin(0.5774 / 1.6), about an axis across the view.
        Assert.Equal(0.73951, Vector3.Dot(Vector3.Normalize(first), Vector3.Normalize(second)), 4);
        Assert.True(MathF.Abs(first.Length() - second.Length()) < 0.01f); // as far as before
        var m = pip.Camera0C!.Transform;
        Assert.True(Vector3.Distance(Vector3.Normalize(second), new Vector3(m.M13, m.M23, m.M33)) < 0.001f); // and looks at it still
        // Back again.
        pip.Turn(new Vector2(0.5f, 0.5f), false);
        Assert.True(Vector3.Distance(first, Eye()) < 0.05f, $"{first} {Eye()}");
        // The same place: nothing.
        var before = Eye();
        pip.Turn(new Vector2(0.5f, 0.5f), false);
        Assert.True(Vector3.Distance(before, Eye()) < 0.001f);

        // Nearer and further in parts of 75, between a half and twice.
        float far = pip.Distance44;
        pip.Zoom(-0.2f);
        Assert.Equal(far - 15f, pip.Distance44, 3);
        Assert.Equal(far - 15f, Eye().Length(), 2);
        pip.Zoom(-5f);
        Assert.Equal(37.5f, pip.Distance44);
        Assert.Equal(37.5f, Eye().Length(), 2);
        pip.Zoom(9f);
        Assert.Equal(150f, pip.Distance44);
        Assert.Equal(150f, Eye().Length(), 2);
        pip.Zoom(float.NaN);
        Assert.Equal(37.5f, pip.Distance44);
        Assert.Empty(rig.Said);

        // Without its camera: reported.
        pip.Camera0C.ReleaseRef();
        pip.Camera0C = null;
        pip.Turn(Vector2.Zero, true);
        pip.Turn(Vector2.One, false);
        pip.Zoom(1f);
        pip.SetShip(null);
        pip.SetShip(world.Ship.RenderObject);
        Assert.Equal(new[] { 0xEA, 0x11A, 0x154 }.Select(line => line.ToString()), rig.Said);
        rig.Said.Clear();
        pip.Destroy();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AHundredOfThemLeaveNothingAndTheirFramesCostNothing() => With((rig, world, view) =>
    {
        SetHull(world, 1f, 2f);
        for (int i = 1; i < 15; i++) Set(world, s_fields[i], 100, 100 + i);
        void Round()
        {
            var window = Open(world, view);
            Frame(rig, view);
            window.ShipD4!.Turn(new Vector2(0.3f), true);
            window.ShipD4.Turn(new Vector2(0.4f), false);
            window.Close();
            Close(window);
        }
        for (int i = 0; i < 3; i++) Round();
        var ship = world.Ship!.RenderObject!;
        var one = Open(world, view);
        var none = EnbRenderObjFunctions.GetTexture(((EnbShipStatsDisplay)one.Stats14C!).GetMark(0), 0)!;
        none.AddRef();
        Close(one);
        (uint, int, int, int) Left() => (Used, EnbManagedHandles.Live, ship.RefCount, none.RefCount);
        var before = Left();
        for (int i = 0; i < 100; i++) Round();
        Assert.Equal(before, Left());
        none.ReleaseRef();

        var window = Open(world, view);
        for (int i = 0; i < 100; i++) Frame(rig, view);
        world.Known();
        for (int i = 0; i < 20; i++) Frame(rig, view);
        EnbAllocations.None(300, () => Frame(rig, view));
        // Nor does the mouse.
        float x = 0f;
        window.ShipD4!.Turn(Vector2.Zero, true);
        EnbAllocations.None(300, () =>
        {
            x += 0.003f;
            window.ShipD4.Turn(new Vector2(x, 0.4f), false);
            window.ShipD4.Zoom(x < 0.5f ? 0.01f : -0.01f);
        });
        Close(window);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AnotherShipStandsInTheMiddleAgain() => With((rig, world, view) =>
    {
        var pip = new EnbShipEquipPip(world);
        var proxy = pip.Proxy38!;
        Assert.False(proxy.RenderSubObjects);
        var turned = EnbMatrix3D.Identity;
        (turned.M11, turned.M12, turned.M21, turned.M22) = (0f, -1f, 1f, 0f);
        proxy.SetTransform(in turned);
        proxy.SetPosition(new Vector3(1f, 2f, 3f));
        var ship = rig.Assets.CreateRenderObj("TSI04A")!;
        pip.SetShip(ship);
        Assert.Equal(EnbMatrix3D.Identity, proxy.Transform);
        // The same one stays as it stands; none too.
        proxy.SetTransform(in turned);
        pip.SetShip(ship);
        Assert.Equal(turned, proxy.Transform);
        pip.SetShip(null);
        Assert.Equal((null, EnbMatrix3D.Identity), (proxy.Wrapped, proxy.Transform));
        pip.Destroy();
        Assert.Equal(1, ship.RefCount);
        ship.ReleaseRef();
        rig.Said.Clear();
    });
}
