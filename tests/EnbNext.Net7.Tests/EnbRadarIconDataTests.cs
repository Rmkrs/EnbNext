using EnbNext.Engine;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The icon an object has on the radar and the star map (radar_icon_data.cpp, starmap 007BE640..007BE940) and how its data is bound to it (0079EC90, 0079FF00).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbRadarIconDataTests
{
    private static readonly byte[] Types = [0, 1, 2, 3, 4, 9, 0xA, 0xB, 0xC, 0x18, 0x19, 0x1B, 0x22, 0x23, 0x25, 0x26];

    private static EnbClientGameObject Object(byte type, EnbClientBase? client = null) => new() { ObjectType = type, Client = client };

    // How often the material of such an icon is counted when nothing else has it.
    private static int CountsOfTheIconAlone(Rig rig, EnbRenderObjClass icon)
    {
        var fresh = rig.Assets.CreateRenderObj(icon.GetName()!)!;
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(fresh, false);
        var info = fresh.GetMaterialInfo();
        var material = info.VertexMaterials[0]!;
        info.ReleaseRef();
        int counts = material.RefCount;
        fresh.ReleaseRef();
        return counts;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void Each_type_has_its_icon() => Rig.With(rig =>
    {
        string[] names = ["m_npc", "m_pc", "m_cap", "m_planet", "m_item", "m_misile", "m_nebula", "m_gate", "m_sbase", "m_build", "m_dead", "m_mine", "m_resrce", "m_drone", "m_deco", "m_resrce"];
        Assert.Equal(names, Types.Select(type => EnbStarMapObjectPresentation.IconName(Object(type))));
        Assert.Empty(rig.Said);
        foreach (byte type in Types)
        {
            var data = new EnbStarMapObjectPresentation(Object(type));
            if (type is 9 or 0x1B)
            {
                // A missile and a mine: the installed client has no such model.
                Assert.Null(data.IconRenderObject);
                Assert.Contains($"{0x71}", rig.Said);
                data.Destroy();
                rig.Said.Clear();
                continue;
            }
            var icon = data.IconRenderObject!;
            Assert.Equal((names[Array.IndexOf(Types, type)], 1), (icon.GetName()!.ToLowerInvariant(), icon.RefCount));
            Assert.Equal(icon.GetStaticSortLevel(), data.IconSortLevel);
            var info = icon.GetMaterialInfo();
            Assert.Same(info.VertexMaterials[0], data.IconMaterial);
            info.ReleaseRef();
            // The material is the icon's own, so that each has its colour.
            var other = new EnbStarMapObjectPresentation(Object(type));
            Assert.NotSame(data.IconMaterial, other.IconMaterial);
            Assert.Equal((-1f, 0f, 0), (data.Field34, data.Scale30, data.Field38));
            var material = data.IconMaterial!;
            // The data counts the material itself: an icon that somebody still has keeps it as it was.
            icon.AddRef();
            int counts = material.RefCount;
            Assert.Equal(CountsOfTheIconAlone(rig, icon) + 1, counts);
            data.Destroy();
            other.Destroy();
            Assert.Equal((counts - 1, false), (material.RefCount, material.Freed));
            icon.ReleaseRef();
            Assert.True(icon.Freed && material.Freed);
            Assert.Null(data.IconRenderObject);
            Assert.Null(data.IconMaterial);
        }
        Assert.Empty(rig.Said);

        Assert.Equal("m_dead", EnbStarMapObjectPresentation.IconName(Object(0x1D)));
        Assert.Equal("m_dead", EnbStarMapObjectPresentation.IconName(null));
        Assert.Equal([$"{0x156}", $"{0x13D}"], rig.Said);
        rig.Said.Clear();
        var none = new EnbStarMapObjectPresentation(null);
        Assert.Null(none.GetGameObject());
        Assert.Equal([$"{0x2A}", $"{0x13D}"], rig.Said);
        none.Destroy();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void Another_icon_comes_into_the_scene_of_the_one_before() => Rig.With(rig =>
    {
        var obj = Object(1);
        var data = new EnbStarMapObjectPresentation(obj);
        Assert.Same(obj, data.GetGameObject());
        var scene = new EnbSimpleSceneClass();
        Assert.Null(data.IconScene());
        Assert.False(data.RemoveFromScene());
        Assert.True(data.AddToScene(scene));
        Assert.False(data.AddToScene(scene));
        Assert.Same(scene, data.IconScene());
        Assert.Null(data.GetElement());

        var first = data.IconRenderObject!;
        var material = data.IconMaterial!;
        var element = new EnbStarMapIconElementRenderObj(2, 4);
        element.SetStaticSortLevel(4);
        data.Element = element;
        element.AddToScene(scene);
        data.SetIcon("m_gate");
        Assert.True(first.Freed && material.Freed);
        Assert.Equal(("m_gate", 3), (data.IconRenderObject!.GetName()!.ToLowerInvariant(), element.GetStaticSortLevel()));
        Assert.Same(scene, data.IconScene());
        Assert.Null(element.PeekScene()); // it comes back when it is next placed
        Assert.Same(element, data.GetElement());
        Assert.Equal(2, element.RefCount);
        element.ReleaseRef();

        // Out of the scene, both; and an icon that is in none leaves the next in none.
        element.AddToScene(scene);
        Assert.True(data.RemoveFromScene());
        Assert.True(element.PeekScene() is null && data.IconScene() is null);
        data.SetIcon("m_pc");
        Assert.Null(data.IconScene());
        Assert.Empty(rig.Said);

        // A name without a model, and no name.
        Assert.True(data.AddToScene(scene));
        data.SetIcon("m_there_is_none");
        Assert.Null(data.IconRenderObject);
        Assert.Null(data.IconMaterial);
        Assert.Contains($"{0x71}", rig.Said);
        rig.Said.Clear();
        data.SetIcon("");
        data.SetIcon(null);
        Assert.Empty(rig.Said);
        Assert.False(data.AddToScene(scene));
        Assert.False(data.RemoveFromScene());
        Assert.Null(data.IconScene());
        Assert.Equal([$"{0x40}", $"{0x4B}", $"{0x5C}"], rig.Said);
        data.SetIcon("m_pc");
        element.AddToScene(scene);
        Assert.True(data.AddToScene(scene));
        first = data.IconRenderObject!;
        data.Destroy();
        Assert.True(first.Freed && element.Freed);
        Assert.Equal(1, scene.RefCount);
        scene.ReleaseRef();
    });

    /// <summary>What the radar and the map have below their own.</summary>
    private sealed class Bare(EnbClientGameObject obj) : EnbObjectIconData(obj);

    [InstalledRetailFact(windowsOnly: true)]
    public void The_icon_alone_leaves_its_scene_at_its_end() => Rig.With(rig =>
    {
        var obj = Object(1);
        var data = new Bare(obj);
        Assert.Same(obj, data.GetGameObject());
        Assert.Null(data.IconRenderObject);
        data.SetIcon("m_pc");
        Assert.Null(data.GetElement());
        var scene = new EnbSimpleSceneClass();
        Assert.True(data.AddToScene(scene));
        var icon = data.IconRenderObject!;
        data.Destroy();
        Assert.True(icon.Freed);
        Assert.Equal(1, scene.RefCount);
        Assert.Empty(rig.Said);
        data.Destroy();
        Assert.Equal([$"{0x4B}"], rig.Said);
        scene.ReleaseRef();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void It_is_bound_to_its_object_and_goes_with_it() => Rig.With(rig =>
    {
        int bound = EnbStarMapObjectPresentation.BoundCount;
        var client = new EnbClientBase();
        client.TakeObjectsChanged();
        var (one, two) = (Object(1, client), Object(0xB, client));
        Assert.Null(EnbStarMapObjectPresentation.FindOrCreate(one, false));
        Assert.False(client.TakeObjectsChanged());
        var data = EnbStarMapObjectPresentation.FindOrCreate(one, true)!;
        Assert.True(client.TakeObjectsChanged());
        Assert.Same(data, EnbStarMapObjectPresentation.FindOrCreate(one, true));
        Assert.Same(data, EnbStarMapObjectPresentation.FindOrCreate(one, false));
        Assert.False(client.TakeObjectsChanged());
        var other = EnbStarMapObjectPresentation.FindOrCreate(two, true)!;
        Assert.Same(two, other.GetGameObject());
        Assert.Equal(bound + 2, EnbStarMapObjectPresentation.BoundCount);
        var (icon, second) = (data.IconRenderObject!, other.IconRenderObject!);
        one.Destroy();
        Assert.True(icon.Freed && !second.Freed);
        Assert.Null(EnbStarMapObjectPresentation.FindOrCreate(one, false));
        Assert.Same(other, EnbStarMapObjectPresentation.FindOrCreate(two, false));
        two.Destroy();
        Assert.True(second.Freed);
        Assert.False(EnbStarMapObjectPresentation.Delete(two.Address));
        Assert.Equal(bound, EnbStarMapObjectPresentation.BoundCount);
        Assert.Empty(rig.Said);

        // A look-up costs nothing.
        data = EnbStarMapObjectPresentation.FindOrCreate(one, true)!;
        EnbAllocations.None(100, () => EnbStarMapObjectPresentation.FindOrCreate(one, true));
        EnbStarMapObjectPresentation.Delete(one.Address);
    });

    [Fact]
    public void The_map_of_a_type_grows_and_goes_with_its_last()
    {
        var map = new EnbObjectDataMap<object>();
        Assert.Equal((0, null, null), (map.BucketCount, map.Find(3), map.Take(3)));
        var made = new Dictionary<uint, object>();
        // 5, 198 and 391 share a bucket of 193; the last two of them one of 389 with others.
        for (uint i = 0; i < 193; i++) map.Bind(5 + i * 193, made[5 + i * 193] = new object());
        Assert.Equal((193, 193), (map.Count, map.BucketCount));
        map.Bind(6, made[6] = new object());
        Assert.Equal((194, 389), (map.Count, map.BucketCount));
        map.Bind(6, made[6] = new object()); // instead of the one there
        Assert.Equal(194, map.Count);
        foreach (var (key, data) in made) Assert.Same(data, map.Find(key));
        Assert.Null(map.Find(7));
        Assert.Null(map.Take(5 + 193 * 193));
        uint[] order = [5 + 193 * 100, 6, 5, .. made.Keys.Where(key => key != 6 && key != 5 && key != 5 + 193 * 100)];
        int left = 194;
        foreach (uint key in order)
        {
            Assert.Same(made[key], map.Take(key));
            Assert.Null(map.Find(key));
            Assert.Equal(--left, map.Count);
            if (left == 150) foreach (uint other in order.Skip(44)) Assert.Same(made[other], map.Find(other));
        }
        Assert.Equal(0, map.BucketCount);
    }
}
