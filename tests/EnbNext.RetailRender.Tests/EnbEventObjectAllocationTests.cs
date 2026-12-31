using System.Numerics;
using System.Reflection;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender.Tests;

/// <summary>The pivot maps and the light environments lie on the retail heap and go where retail frees them, and a link or a node on a
/// free list keeps no scene alive. The tests run alone, so the heap's counts are theirs.</summary>
[Collection("RetailRenderStatics")]
public sealed unsafe class EnbEventObjectAllocationTests
{
    private static (uint Used, uint Blocks, int Live) Held()
    {
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        return (heap->UsedTotal, heap->GetUsedBlocks(), EnbMaterialBlocks.LiveOfThread);
    }

    // The free blocks of every class up to 0x200 are full of 0xEE after it, but for the last byte.
    private static void Dirty()
    {
        byte** p = stackalloc byte*[128];
        for (int i = 0; i < 128; i++)
        {
            uint bytes = (uint)(i % 32) * 16 + 11;
            p[i] = (byte*)EnbRetailHeap.AllocateMemory(bytes);
            new Span<byte>(p[i], (int)bytes).Fill(0xEE);
        }
        for (int i = 0; i < 128; i++) EnbRetailHeap.FreeMemory(p[i]);
    }

    /// <summary>A pivot map with these weights.</summary>
    internal static EnbPivotWeightMap Map(params ReadOnlySpan<float> weights)
    {
        var map = new EnbPivotWeightMap();
        foreach (float weight in weights) map.Add(weight);
        return map;
    }

    // Every second pivot moves.
    private static unsafe EnbHRawAnimClass Clip(int pivots)
    {
        var clip = new EnbHRawAnimClass { NumFrames = 2, NumPivots = pivots, FrameRate = 30f };
        clip.MakeSets(pivots);
        for (int i = 1; i < pivots; i += 2) clip.PivotChannels[i].Q = EnbMotionChannelClass.Make();
        return clip;
    }

    [Fact]
    public void A_default_pivot_map_goes_with_its_last_entry()
    {
        var clip = Clip(25);
        var before = Held();
        Dirty();
        var entry = new EnbHAnimComboEntry(false) { Anim = clip };
        clip.AddRef();
        entry.BuildDefaultPivotMap();
        var map = entry.PivotMap;
        Assert.Equal((1, 25, 25), (map.RefCount, map.Count, map.Weights.Length));
        for (int i = 0; i < 25; i++) Assert.Equal((i & 1) != 0 ? 1f : 0f, map.Weights[i]);
        Assert.True(map.AsNamed().IsNull);
        var other = new EnbHAnimComboEntry(false);
        other.Copy(entry);
        Assert.True(other.PivotMap == map);
        Assert.Equal(2, map.RefCount);
        entry.Release();
        Assert.Equal((1, 1f), (map.RefCount, map.Weights[23]));
        // 009314F0 again: the old map goes, the new one is another object with the same weights.
        other.BuildDefaultPivotMap();
        Assert.Equal((1, 25), (other.PivotMap.RefCount, other.PivotMap.Count));
        clip.AddRef();
        other.SetAnim(null);
        other.BuildDefaultPivotMap();
        Assert.True(other.PivotMap.IsNull);
        Assert.Equal(before, Held());
    }

    /// <summary>0045CEA0 and 0045CF20: the vector grows by ten, keeps what it has, and is cut and emptied.</summary>
    [Fact]
    public void A_pivot_map_grows_by_its_step_and_keeps_its_weights()
    {
        var before = Held();
        var map = new EnbPivotWeightMap();
        Assert.Equal((0, 0), (map.Count, map.Weights.Length));
        for (int i = 0; i < 11; i++) Assert.True(map.Add(i));
        Assert.Equal((11, 20), (map.Count, map.Weights.Length));
        Assert.True(map.Resize(4));
        Assert.Equal((4, 4), (map.Count, map.Weights.Length));
        Assert.Equal([0f, 1f, 2f, 3f], map.Weights.ToArray());
        Assert.True(map.Resize(0));
        Assert.Equal((0, 0), (map.Count, map.Weights.Length));
        Assert.True(map.Add(5f));
        Assert.Equal((1, 10, 5f), (map.Count, map.Weights.Length, map.Weights[0]));
        map.ReleaseRef();
        Assert.Equal(before, Held());
    }

    /// <summary>00931200, 00931270 and 00931110: twelve names, so the vector of names grows once with them in it.</summary>
    [Fact]
    public void A_named_map_keeps_its_names_and_frees_them()
    {
        var before = Held();
        Dirty();
        var named = new EnbNamedPivotMap();
        for (int i = 0; i < 12; i++) named.AddName("bone" + i, i + 0.5f);
        Assert.Equal((12, 20), (named.NameCount, named.NameMax));
        for (int i = 0; i < 12; i++)
            Assert.Equal(("bone" + i, i + 0.5f), (System.Text.Encoding.ASCII.GetString(named.NameAt(i)), named.WeightAt(i)));
        var tree = new EnbHTreeClass().SetPivots([new EnbTestPivot { Name = "ROOT" }, new EnbTestPivot { Name = "BONE7" }, new EnbTestPivot { Name = "arm" }]);
        named.UpdateFromTree(tree);
        // A name that no pivot has gives 0, so pivot 0 gets the first of those, written last.
        Assert.Equal([0.5f, 7.5f, 1f], named.Map.Weights.ToArray());
        Assert.False(named.Map.AsNamed().IsNull);
        named.Map.ReleaseRef();
        tree.Destroy();
        Assert.Equal(before, Held());
    }

    /// <summary>0045AD90 fills a named map and gives it to nobody.</summary>
    [Fact]
    public void An_animation_state_with_a_pivot_map_leaves_nothing()
    {
        var ini = EnbNext.Assets.EnbRetailIniDocument.Parse("[7\\STATE0]\nTYPE=anim\nANIM=a\n[7\\STATE0\\PIVOTMAP0]\nBONE=arm\nWEIGHT=0.5\n[7\\STATE0\\PIVOTMAP1]\nBONE=leg\nWEIGHT=1\n");
        var before = Held();
        for (int i = 0; i < 2; i++)
        {
            var definition = new EnbRenderStateListClass(ini, "7", new EnbRenderStateFactory());
            Assert.IsType<EnbRenderStateAnim>(definition.StateHead);
            definition.Destroy();
            if (i == 0) before = Held(); // the names of the process are made once
            else Assert.Equal(before, Held());
        }
    }

    [Fact]
    public void A_light_environment_is_made_over_what_the_memory_held()
    {
        var before = Held();
        Dirty();
        var e = new EnbLightEnvironmentClass();
        Assert.Equal((0, Vector3.Zero, Vector3.Zero, 0f), (e.Count, e.ObjectPosition, e.Ambient, e.FillIntensity));
        e.Count = 3;
        e.Entries[2].Diffuse = Vector3.One;
        e.FillIntensity = 0.5f;
        var copy = new EnbLightEnvironmentClass();
        copy.CopyFrom(e);
        Assert.Equal((3, Vector3.One, 0.5f), (copy.Count, copy.Entries[2].Diffuse, copy.FillIntensity));
        Assert.True(copy != e);
        copy.Free();
        e.Free();
        default(EnbLightEnvironmentClass).Free();
        Assert.Equal(before, Held());
    }

    /// <summary>007621A0, 00762410, 00762800 and 00761F70.</summary>
    [Fact]
    public void The_lit_scene_frees_the_environments_of_what_leaves_and_of_what_stays()
    {
        var before = Held();
        var scene = new EnbLitScene();
        Assert.Equal(before.Live + 1, Held().Live);
        var objects = new EnbRenderObjClass[250]; // past 193 buckets: the map is resized with them in it
        for (int i = 0; i < 250; i++)
        {
            objects[i] = new EnbNullRenderObjClass("a");
            scene.AddRenderObject(objects[i]);
            scene.CreateEnvironment(objects[i]);
        }
        Assert.Equal(before.Live + 251, Held().Live);
        scene.CreateEnvironment(objects[4]); // a second one for the same object: the first goes
        Assert.Equal((before.Live + 251, 250), (Held().Live, scene.Environments.Count));
        scene.RemoveRenderObject(objects[0]);
        scene.EraseEnvironment(objects[1]);
        scene.EraseEnvironment(objects[1]);
        Assert.Equal((before.Live + 249, 248), (Held().Live, scene.Environments.Count));
        scene.ReleaseRef();
        foreach (var obj in objects) obj.ReleaseRef();
        Assert.Equal(before, Held());
    }

    /// <summary>An avatar that comes and goes and an animation that starts and stops, 1000 times: nothing of either on the GC heap. The
    /// environment's node (0xC) is managed: 40 bytes each time an avatar comes in.</summary>
    [Fact]
    public void What_an_event_makes_is_not_garbage()
    {
        var clip = Clip(30);
        clip.AddRef();
        var entry = new EnbHAnimComboEntry(false) { Anim = clip };
        void Animation() => entry.BuildDefaultPivotMap();
        Animation();
        var before = Held();
        EnbAllocations.None(1000, Animation);
        EnbAllocations.None(1000, () =>
        {
            var e = new EnbLightEnvironmentClass();
            e.Reset(Vector3.One, Vector3.One);
            e.Free();
        });
        Assert.Equal(before, Held());
        entry.Release();
    }

    /// <summary>008D93E0, 008D6F20, 008D92F0: what goes back to a free list points at nothing.</summary>
    [Fact]
    public void A_link_and_a_node_on_the_free_list_keep_nothing_alive()
    {
        foreach (var type in new[] { typeof(EnbAABTreeLinkClass), typeof(EnbGridLinkClass), typeof(EnbAABTreeCullNodeClass) })
        {
            object taken = type.GetMethod("Allocate")!.Invoke(null, null)!;
            var fields = new List<FieldInfo>();
            for (var t = type; t != typeof(object); t = t!.BaseType)
                fields.AddRange(t!.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly).Where(f => !f.FieldType.IsValueType));
            foreach (var f in fields.Where(f => f.Name != "_nextFree"))
                f.SetValue(taken, f.FieldType.IsAbstract ? new EnbGridCullSystem()
                    : System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(f.FieldType));
            type.GetMethod("Free", [type])!.Invoke(null, [taken]);
            Assert.True(fields.Count >= 3);
            Assert.All(fields.Where(f => f.Name != "_nextFree"), f => Assert.Null(f.GetValue(taken)));
        }
    }
}
