using System.Numerics;
using EnbNext.Engine;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;
using GutterWorld = EnbNext.Net7.Tests.EnbGutterDataTests.World;

namespace EnbNext.Net7.Tests;

/// <summary>The corners round the target (target_reticle.cpp), with the installed model and text style.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbTargetReticleTests
{
    internal sealed class Placed(EnbClientBase client, byte type, uint id, Vector3 at, float radius) : EnbClientGameObject(client, type, id)
    {
        public Vector3 At = at;
        public float Wide = radius;
        public override Vector3 GetPosition() => At;
        public override float GetDistanceRadius() => Wide;
    }

    /// <summary>A place in the picture whose point of 640 x 480 round the middle is this one.</summary>
    private static Vector2 Point(float x, float y) => new((x + 320f) / 640f, (240f - y) / 480f);

    private static Vector3 Corner(EnbTargetReticle reticle, string name)
    {
        var part = reticle.Model08!.GetSubObjectByName(name)!;
        var place = EnbGalaxyLineRenderObj.PlaceOf(part);
        part.ReleaseRef();
        return place;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void Its_corners_stand_round_the_place() => Rig.With(rig =>
    {
        using var world = new GutterWorld(rig);
        var ship = world.Add(3, 0);
        var radar = EnbRadarData.FindOrCreate(ship, true)!;
        var reticle = new EnbTargetReticle(world.Client, world.Scene, 0x1C, false);
        Assert.Null(reticle.Text3C);
        rig.Said.Clear();
        reticle.Place(Vector2.Zero, 0.1f);
        Assert.Equal([$"{0x89}"], rig.Said);
        rig.Said.Clear();
        Assert.Null(reticle.Model08!.PeekScene());
        reticle.SetObject(ship);
        Assert.Same(world.Scene, reticle.Model08.PeekScene());

        void Round(float x, float y, float size, float wide, float high)
        {
            reticle.Place(Point(x, y), size);
            foreach (var (name, right, up) in new[] { ("UL", -1f, 1f), ("UR", 1f, 1f), ("BR", 1f, -1f), ("BL", -1f, -1f) })
            {
                var place = Corner(reticle, name);
                Assert.True((place - new Vector3(x + right * wide, y + up * high, 0f)).Length() < 1e-2f, $"{name} {place} at {x} {y}");
            }
        }

        Round(0f, 0f, 0.1f, 49f, 37f); // 45.25 and 33.9, cut, and 4 more
        Round(10f, -20f, 0f, 6f, 6f);
        Round(0f, 0f, 3f, 71f, 54f); // as with 0.15
        Round(290f, 0f, 0.1f, 18f, 6f); // up to 308, both by the same
        Round(-290f, 0f, 0.1f, 18f, 6f);
        Round(0f, 210f, 0.1f, 30f, 18f);
        Round(0f, -210f, 0.1f, 30f, 18f);
        Round(290f, 220f, 0.1f, 18f, 6f); // first the side, then there is room above
        Round(290f, 224f, 0.1f, 16f, 4f);
        Round(0f, 226f, 0.1f, 4f, 4f); // there is no room above, so it goes on until both are at their least
        Round(306f, 0f, 0.1f, 4f, 4f); // no nearer
        Round(400f, 400f, 0.1f, 4f, 4f);

        rig.Pass(300);
        radar.Choose(EnbRadarChoice.Target);
        radar.Refresh();
        reticle.Place(Point(0f, 0f), 0.1f);
        foreach (string name in new[] { "UL", "UR", "BR", "BL" })
        {
            var part = reticle.Model08.GetSubObjectByName(name)!;
            Assert.Equal(0x1C, part.GetStaticSortLevel());
            var info = part.GetMaterialInfo();
            Assert.Equal(radar.Colour, info.VertexMaterials[0]!.GetEmissive());
            info.ReleaseRef();
            part.ReleaseRef();
        }
        EnbAllocations.None(100, () =>
        {
            reticle.Place(Point(0f, 0f), 0.1f);
            reticle.Place(Point(290f, 210f), 0.1f);
        });
        reticle.Model08.RemoveFromScene();
        reticle.Place(Point(0f, 0f), 0.1f);
        Assert.Same(world.Scene, reticle.Model08.PeekScene());
        reticle.SetObject(null);
        Assert.Null(reticle.Model08.PeekScene());
        reticle.SetObject(world.Add(4, 0));
        rig.Said.Clear();
        reticle.Place(Vector2.Zero, 0.1f);
        Assert.Equal([$"{0x8B}"], rig.Said);
        reticle.Destroy();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void It_says_how_far_and_what_is_left() => Rig.With(rig =>
    {
        using var world = new GutterWorld(rig);
        world.Client.RemoveGameObject(9)!.Destroy();
        var player = new Placed(world.Client, 1, 9, Vector3.Zero, 10f);
        var ship = new Placed(world.Client, 0, 3, new Vector3(1270f, 0f, 0f), 15f);
        world.Client.AddGameObject(player);
        world.Client.AddGameObject(ship);
        var radar = EnbRadarData.FindOrCreate(ship, true)!;
        radar.Choose(EnbRadarChoice.UnderMouse);
        var reticle = new EnbTargetReticle(world.Client, world.Scene, 0x1A, true);
        var text = reticle.Text3C!;
        reticle.SetObject(ship);
        rig.Said.Clear();
        reticle.Place(Point(0f, 0f), 0.1f);
        Assert.Equal([$"{0x109}"], rig.Said);
        rig.Said.Clear();
        var gutter = EnbGutterData.FindOrCreate(ship, true)!;
        gutter.Place(Point(0f, 0f), 0.1f, true, world.Scene, 1f);

        string Says()
        {
            reticle.Place(Point(0f, 0f), 0.1f);
            return text.PeekScene() is null ? "" : Rig.TextOf(text);
        }

        void Under(EnbInterfaceTextElementRenderObj above)
        {
            text.ClipSize(out _, out float high);
            above.GetTextPlace(out var place);
            Assert.Equal(place - new Vector3(0f, high, 0f), EnbGalaxyLineRenderObj.PlaceOf(text));
            Assert.Equal((above.Style.Dword2C, above.Style.Dword30, above.GetStaticSortLevel()), (text.Style.Dword2C, text.Style.Dword30, text.GetStaticSortLevel()));
        }

        Assert.Equal("1.25k", Says()); // from surface to surface
        gutter.Guild20!.Byte300 = 0;
        gutter.Name1C!.SetStaticSortLevel(11);
        gutter.Guild20.SetStaticSortLevel(12);
        Says();
        Under(gutter.Name1C);
        gutter.Guild20.Byte300 = 1;
        Says();
        Under(gutter.Guild20);
        gutter.Guild20.Byte300 = 0;
        var shield = &((EnbShipAuxData*)ship.AuxDataTree)->ShieldPercent;
        shield->Object.Property.State = 1;
        shield->Ended = true;
        shield->LastValue = 0.809f;
        Assert.Equal("1.25k (80%)", Says());
        ship.At.X = 26f;
        Assert.Equal("0.00k (80%)", Says());
        ship.At.X = 25.9f;
        Assert.Equal("(80%)", Says());
        shield->LastValue = 0f;
        Assert.Equal("(0%)", Says());
        shield->LastValue = -0.1f;
        Assert.Equal("", Says());
        shield->Object.Property.State = 0;
        shield->LastValue = 0.5f;
        Assert.Equal("", Says());
        ship.At.X = 5000f;
        Assert.Equal("4.98k", Says()); // 4.975
        Assert.Empty(rig.Said);
        EnbAllocations.None(50, () => Says2());
        reticle.SetObject(null);
        Assert.Null(text.PeekScene());
        reticle.SetObject(ship);
        world.Client.PlayerObjectId = 77;
        reticle.Place(Point(0f, 0f), 0.1f);
        Assert.Equal([$"{0x119}"], rig.Said);
        world.Client.PlayerObjectId = 9;
        reticle.Destroy();

        void Says2()
        {
            ship.At.X = ship.At.X == 5000f ? 7000f : 5000f;
            reticle.Place(Point(0f, 0f), 0.1f);
        }
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_hundred_leave_nothing_behind() => Rig.With(rig =>
    {
        using var world = new GutterWorld(rig);
        var ship = world.Add(3, 0);
        EnbRadarData.FindOrCreate(ship, true);
        EnbGutterData.FindOrCreate(ship, true)!.Place(Point(0f, 0f), 0.1f, true, world.Scene, 1f);
        uint before = 0;
        int handles = 0, scene = world.Scene.RefCount, files = EnbInterfaceLayoutMap.Instance!.Files.Count;
        for (int round = 0; round < 102; round++)
        {
            var reticle = new EnbTargetReticle(world.Client, world.Scene, 0x1A, true);
            var (model, text) = (reticle.Model08!, reticle.Text3C!);
            var part = model.GetSubObjectByName("BR")!;
            var info = part.GetMaterialInfo();
            var material = info.VertexMaterials[0]!;
            info.ReleaseRef();
            part.ReleaseRef();
            reticle.SetObject(ship);
            reticle.Place(Point(0f, 0f), 0.1f);
            Assert.Equal(files + 1, EnbInterfaceLayoutMap.Instance!.Files.Count);
            reticle.Destroy();
            Assert.True(model.Freed && text.Freed && material.Freed);
            Assert.Equal(files, EnbInterfaceLayoutMap.Instance.Files.Count);
            Assert.Equal(scene, world.Scene.RefCount);
            uint used = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
            if (round == 1) (before, handles) = (used, EnbManagedHandles.Live);
            else if (round > 1) Assert.Equal((before, handles), (used, EnbManagedHandles.Live));
        }
    });
}
