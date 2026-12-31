using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>An object on the star map (starmap_data.cpp 007BE970, 007BEF20), with the installed icons.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbStarMapDataTests
{
    private static Vector3 Sent(EnbStarMapObjectPresentation data) => data.IconMaterial!.GetEmissive();

    [InstalledRetailFact(windowsOnly: true)]
    public void It_comes_onto_the_map_in_the_radars_colour() => Rig.With(rig =>
    {
        var client = new EnbClientBase();
        var obj = new EnbClientGameObject { ObjectType = 0x19, Radius = 12f, Client = client };
        var player = new EnbClientGameObject { ObjectId = client.PlayerObjectId, ObjectType = 1, Client = client };
        client.AddGameObject(player);
        var radar = EnbRadarData.FindOrCreate(obj, true)!;
        rig.Said.Clear(); // the colours are not in the table
        var cache = new EnbRadarSystemDataCache { Player = player };
        cache.SetObject(obj);
        var data = cache.GetStarMapData(true)!;
        client.TakeObjectsChanged();
        var scene = new EnbSimpleSceneClass();

        Assert.True(data.Show(cache, Vector3.Zero, scene)); // new in the scene, though at the place it began with
        Assert.Equal((scene, 12f), (data.IconScene(), data.Scale30));
        Assert.Equal(radar.Colour, Sent(data));
        Assert.False(data.Show(cache, Vector3.Zero, scene));
        foreach (var place in new Vector3[] { new(1f, 0f, 0f), new(1f, 2f, 0f), new(1f, 2f, 3f) })
        {
            Assert.True(data.Show(cache, place, scene));
            Assert.False(data.Show(cache, place, scene));
        }
        Assert.False(data.Show(cache, new Vector3(float.NaN, 2f, 3f), scene));
        obj.Radius = 5f;
        Assert.True(data.Show(cache, new Vector3(1f, 2f, 4f), scene));
        Assert.Equal(12f, data.Scale30); // asked when it comes into the scene only
        data.RemoveFromScene();
        Assert.True(data.Show(cache, new Vector3(1f, 2f, 4f), scene));
        Assert.Equal(5f, data.Scale30);

        // The colour is the radar's of now.
        rig.Pass(1);
        radar.Choose(EnbRadarChoice.Target);
        rig.Pass(333);
        radar.Refresh();
        data.Show(cache, Vector3.Zero, scene);
        Assert.Equal(radar.Colour, Sent(data));
        Assert.False(client.TakeObjectsChanged());
        Assert.Equal(Vector3.Zero, data.GetIconPlace());
        data.IconRenderObject!.SetPosition(new Vector3(4f, 5f, 6f));
        Assert.Equal(new Vector3(4f, 5f, 6f), data.GetIconPlace());
        EnbAllocations.None(100, () =>
        {
            data.Show(cache, new Vector3(1f, 0f, 0f), scene);
            data.Show(cache, new Vector3(2f, 0f, 0f), scene);
        });
        Assert.Empty(rig.Said);
        obj.Destroy();
        client.Destroy();
        scene.ReleaseRef();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void What_is_not_known_has_no_icon_of_its_own() => Rig.With(rig =>
    {
        var client = new EnbClientBase();
        var obj = new EnbClientGameObject { ObjectType = 0xB, Client = client };
        EnbRadarData.FindOrCreate(obj, true);
        rig.Said.Clear();
        var cache = new EnbRadarSystemDataCache();
        cache.SetObject(obj);
        var data = cache.GetStarMapData(true)!;
        client.TakeObjectsChanged();
        var scene = new EnbSimpleSceneClass();
        string Icon() => data.IconRenderObject!.GetName()!.ToLowerInvariant();

        data.Show(cache, Vector3.Zero, scene);
        Assert.Equal(("m_gate", 0, false), (Icon(), data.Field38, client.TakeObjectsChanged()));
        var navigation = EnbNavigationData.FindOrCreate(obj.Address, true); // its +0xC is 0
        Assert.False(data.Show(cache, Vector3.Zero, scene));
        Assert.Equal(("m_unknown", 1, true), (Icon(), data.Field38, client.TakeObjectsChanged()));
        Assert.Same(scene, data.IconScene());
        Assert.Equal(EnbRadarData.FindOrCreate(obj, false)!.Colour, Sent(data));
        var icon = data.IconRenderObject;
        data.Show(cache, Vector3.Zero, scene);
        Assert.Same(icon, data.IconRenderObject);
        navigation->ByteC = 1;
        Assert.False(data.Show(cache, Vector3.Zero, scene));
        Assert.Equal(("m_gate", 0, true), (Icon(), data.Field38, client.TakeObjectsChanged()));
        icon = data.IconRenderObject;
        data.Show(cache, Vector3.Zero, scene);
        Assert.Same(icon, data.IconRenderObject);
        Assert.False(client.TakeObjectsChanged());
        // Once unknown it stays so without navigation data.
        navigation->ByteC = 0;
        data.Show(cache, Vector3.Zero, scene);
        EnbNavigationData.Delete(obj.Address);
        data.Show(cache, Vector3.Zero, scene);
        Assert.Equal(("m_unknown", 1), (Icon(), data.Field38));
        Assert.Empty(rig.Said);

        // The radar has nothing of it: told, and black.
        EnbRadarData.Delete(obj.Address);
        data.Show(cache, Vector3.Zero, scene);
        Assert.Equal([$"{0x8A}"], rig.Said);
        obj.Destroy();
        rig.Said.Clear();

        var none = new EnbStarMapObjectPresentation(null);
        rig.Said.Clear();
        cache.SetObject(null);
        none.Scale30 = 3f;
        Assert.True(none.Show(cache, Vector3.Zero, scene));
        Assert.Equal(0f, none.Scale30);
        Assert.Equal([$"{0x93}", $"{0x74}", $"{0x8A}"], rig.Said);
        none.SetIcon(null);
        Assert.Equal(Vector3.Zero, none.GetIconPlace());
        none.Destroy();
        client.Destroy();
        scene.ReleaseRef();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_hundred_objects_leave_nothing_behind() => Rig.With(rig =>
    {
        var client = new EnbClientBase();
        var scene = new EnbSimpleSceneClass();
        uint before = 0;
        for (int round = 0; round < 101; round++)
        {
            var obj = new EnbClientGameObject { ObjectType = 0x18, Client = client };
            EnbRadarData.FindOrCreate(obj, true);
            var cache = new EnbRadarSystemDataCache();
            cache.SetObject(obj);
            var data = cache.GetStarMapData(true)!;
            data.Show(cache, Vector3.One, scene);
            data.InitializeGraphics(); // no model: told
            EnbNavigationData.FindOrCreate(obj.Address, true);
            data.Show(cache, Vector3.One, scene);
            var icon = data.IconRenderObject!;
            obj.Destroy();
            Assert.True(icon.Freed);
            uint used = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
            if (round == 1) before = used;
            else if (round > 1) Assert.Equal(before, used);
        }
        Assert.Equal(1, scene.RefCount);
        scene.ReleaseRef();
        client.Destroy();
    });
}
