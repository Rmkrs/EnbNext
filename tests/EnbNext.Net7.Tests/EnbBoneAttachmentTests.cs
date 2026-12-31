using EnbNext.Engine;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The AttachEffect's bone attachment 006E4D00: copies of its model on the filtered bones of a render object
/// and, recursively, of its sub-objects.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbBoneAttachmentTests
{
    /// <summary>The 0xF4 effect 006E4750 with no client and the +0x7C bits the factory sets (9 / 10).</summary>
    private static EnbAttachEffectObject Attach(EnbRenderObjClass model, string? filter, uint flags, EnbClientGameObject? source = null)
    {
        var effect = new EnbAttachEffectObject(null, 0, 0, 0, 0, model, filter) { Source = source };
        effect.Flags |= flags;
        return effect;
    }

    private static EnbMeshClass Mesh(string name)
    {
        var model = new EnbMeshModelClass
        {
            Name = name,
            VertexCount = 3,
            PolygonCount = 1,
            PolygonIndices = [0, 1, 2],
            Positions = [new(-1f, -1f, 0f), new(1f, 0f, 0f), new(0f, 1f, 1f)],
        };
        model.CurrentMaterial.UVSetIndex[0] = -1;
        return new EnbMeshClass { Model = model };
    }

    private static EnbHLodClass Hlod(string name, params string[] bones)
    {
        var mesh = Mesh(name + ".HULL");
        var hlod = new EnbHLodClass(name, [mesh], 1);
        mesh.ReleaseRef();
        var root = EnbTestPivot.Of(hlod.HTree, 0);
        hlod.HTree!.SetPivots([root, .. bones.Select((b, i) => new EnbTestPivot { Name = b, Index = i + 1, Parent = root })]);
        return hlod;
    }

    private static int[] BonesHolding(EnbHLodClass hlod, IEnumerable<EnbRenderObjClass> objects)
        => [.. objects.Select(o => hlod.AdditionalModels.SubObjects.Items().ToList().FindIndex(s => ReferenceEquals(s.RenderObj, o)) is var k && k >= 0 ? hlod.AdditionalModels.SubObjects[k].Pivot : -1)];

    [Fact]
    public void EachBoneMatchingTheFilterGetsACopy()
    {
        var hlod = Hlod("SHIP", "MOUNT01", "ENGINE", "mount02");
        var fx = Mesh("FX");
        var effect = Attach(fx, "MOUNT", 0);
        Assert.Equal(2, fx.RefCount);
        effect.AttachToRenderObj(hlod);
        Assert.Equal(2, effect.Attached.Count);
        Assert.Equal([1, 3], BonesHolding(hlod, effect.Attached.AsSpan().ToArray()));
        Assert.All(effect.Attached.AsSpan().ToArray(), c => Assert.NotSame(fx, c));
        // Held by the HLOD (0098E4B0) and by the vector (004740E0); the creator's reference released.
        Assert.All(effect.Attached.AsSpan().ToArray(), c => Assert.Equal(2, c.RefCount));
    }

    [Fact]
    public void NoFilterPutsACopyOnEveryBone()
    {
        var hlod = Hlod("SHIP", "A", "B");
        var effect = Attach(Mesh("FX"), null, 0);
        effect.AttachToRenderObj(hlod);
        Assert.Equal([0, 1, 2], BonesHolding(hlod, effect.Attached.AsSpan().ToArray()));
    }

    [Fact]
    public void WithBit9ACopyOnABoneWhoseFirstObjectIsHiddenIsHidden()
    {
        var hlod = Hlod("SHIP", "MOUNT01", "MOUNT02");
        var hidden = Mesh("GUN");
        hidden.SetHidden(true);
        hlod.AddSubObjectToBone(hidden, 1);
        var shown = Mesh("GUN2");
        hlod.AddSubObjectToBone(shown, 2);
        var effect = Attach(Mesh("FX"), "MOUNT", 0x200);
        effect.AttachToRenderObj(hlod);
        Assert.True(effect.Attached[0].IsHidden());
        Assert.False(effect.Attached[1].IsHidden());

        var plain = Hlod("SHIP", "MOUNT01");
        var gun = Mesh("GUN");
        gun.SetHidden(true);
        plain.AddSubObjectToBone(gun, 1);
        var noFlag = Attach(Mesh("FX"), "MOUNT", 0);
        noFlag.AttachToRenderObj(plain);
        Assert.False(noFlag.Attached[0].IsHidden());
    }

    [Fact]
    public void SubObjectsAreWalkedTheSameWay()
    {
        var ship = Hlod("SHIP", "MOUNT01");
        var turret = Hlod("TURRET", "ENGINE", "MOUNT09");
        ship.AddSubObjectToBone(turret, 0);
        var effect = Attach(Mesh("FX"), "mount", 0);
        effect.AttachToRenderObj(ship);
        Assert.Equal(2, effect.Attached.Count);
        Assert.Equal(1, BonesHolding(ship, effect.Attached.AsSpan().ToArray())[0]);
        Assert.Equal(2, BonesHolding(turret, effect.Attached.AsSpan().ToArray())[1]);
    }

    [Fact]
    public void TheFilterComparesOnlyItsLengthIgnoringCase()
    {
        Assert.Equal(0, EnbAttachEffectObject.StrNICmp("MOUNT", "mount07", 5));
        Assert.NotEqual(0, EnbAttachEffectObject.StrNICmp("MOUNT", "MOUN", 5));
        Assert.Equal(0, EnbAttachEffectObject.StrNICmp("X", "Y", 0));
    }

    [Fact]
    public void NoRenderObjectDoesNothing()
    {
        var effect = Attach(Mesh("FX"), null, 0);
        effect.AttachToRenderObj(null);
        Assert.Empty(effect.Attached.AsSpan().ToArray());
    }
}
