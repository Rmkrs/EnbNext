using System.Numerics;
using EnbNext.Engine;
using EnbNext.Engine.Packets;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>What the packet with the colours of a ship does.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbColorizationPacketTests : EnbEffectPacketTestBase
{
    private static EnbMeshClass Mesh(string material = "~S1")
    {
        var model = new EnbMeshModelClass();
        model.MaterialInfo.VertexMaterials.Add(new EnbVertexMaterialClass { Name = material });
        return new EnbMeshClass { Model = model };
    }

    private static Vector3 Colour(EnbMeshClass mesh)
    {
        var info = mesh.GetMaterialInfo();
        var colour = info.VertexMaterials[0]!.GetDiffuse();
        info.ReleaseRef();
        return colour;
    }

    private static float Red(EnbMeshClass mesh) => Colour(mesh).X;

    /// <summary>A model whose bones have names, each with its objects; without bones they are its sub-objects.</summary>
    private sealed class Tree(string[]? bones, params EnbRenderObjClass[] parts) : EnbRenderObjClass
    {
        public override int GetClassId() => 0x18;
        public override EnbRenderObjClass Clone() => new Tree(bones, parts);
        public override int GetNumBones() => bones?.Length ?? 0;
        public override string? GetBoneName(int bone) => bones![bone];
        public override int GetNumSubObjects() => parts.Length;
        public override EnbRenderObjClass? GetSubObject(int index) => Counted(parts[index]);
        public override int GetNumSubObjectsOnBone(int bone) => 1;
        public override EnbRenderObjClass? GetSubObjectOnBone(int index, int bone) => Counted(parts[bone]);

        private static EnbRenderObjClass Counted(EnbRenderObjClass part)
        {
            part.AddRef();
            return part;
        }
    }

    private static EnbPacketTestFrame Regions(int id, params float[] reds)
    {
        var body = new EnbPacketTestFrame().Int(id).Short((short)reds.Length);
        foreach (float red in reds) body.Int(-1).Float(red, 0.5f, 0.25f).Int(-2).Float(red + 100, 0.75f, 1f);
        return body;
    }

    [Fact]
    public void TheModelGetsTheColoursAndTheObjectKeepsThem()
    {
        Client.EnvironmentMap1338 = new EnbEnvironmentMap { Axis = 2 };
        EnbMeshClass first = Mesh(), second = Mesh("~S2");
        var obj = Add(5, new Tree(null, first, second));
        Run(0x11, Regions(5, 0.125f));
        Assert.Equal((new Vector3(0.125f, 0.5f, 0.25f), new Vector3(100.125f, 0.75f, 1f)), (Colour(first), Colour(second)));
        var info = first.GetMaterialInfo();
        Assert.Equal(2, Assert.IsType<EnbAxisGridMapperClass>(info.VertexMaterials[0]!.Mappers[1]).Axis);
        info.ReleaseRef();
        ref readonly var kept = ref obj.RegionMaterialDefs.Entries[0];
        Assert.Equal((1, -1, 0.125f, 0.5f, 0.25f, -2), (obj.RegionMaterialDefs.Count, kept.Metal, kept.R, kept.G, kept.B, kept.Word10));
        Assert.Equal((100.125f, 0.75f, 1f), (BitConverter.Int32BitsToSingle(kept.Word14), BitConverter.Int32BitsToSingle(kept.Word18), BitConverter.Int32BitsToSingle(kept.Word1C)));
        Assert.Equal((1, 1), (first.RefCount, second.RefCount));
        Assert.Empty(Lines);
    }

    /// <summary>A bone "~dd" names the region of what hangs on it, and of all below; any other bone keeps the one of its model.</summary>
    [Fact]
    public void ABoneNamesTheRegion()
    {
        Client.EnvironmentMap1338 = new EnbEnvironmentMap();
        var m = Enumerable.Range(0, 9).Select(_ => Mesh()).ToArray();
        var below = new Tree(["x", "~03"], m[0], m[1]);
        Add(5, new Tree(["root", "~02", "~1", "~1a", "2~01", "~01/~WEAP", "~03", "x02"], m[2], below, m[3], m[4], m[5], m[6], new Tree(null, m[7]), m[8]));
        Run(0x11, Regions(5, 10, 11, 12, 13));
        Assert.Equal([12f, 13f, 10f, 10f, 10f, 10f, 11f, 13f, 10f], m.Select(Red));
        Assert.Empty(Lines);
    }

    [Fact]
    public void ARegionThereIsNotIsReported()
    {
        Client.EnvironmentMap1338 = new EnbEnvironmentMap();
        var mesh = Mesh();
        Add(5, new Tree(["~09"], mesh));
        Run(0x11, Regions(5, 3, 2));
        Assert.Equal([0x3AA], Lines);
        Assert.Equal(1f, Red(mesh));
    }

    [Fact]
    public void ASecondPacketTakesThePlaceOfTheFirst()
    {
        Client.EnvironmentMap1338 = new EnbEnvironmentMap();
        var obj = Add(5, Mesh());
        Run(0x11, Regions(5, 1, 2, 3));
        var block = (nint)obj.RegionMaterialDefs.First;
        Run(0x11, Regions(5, 4, 5));
        Assert.Equal((2, 4f, 5f, block), (obj.RegionMaterialDefs.Count, obj.RegionMaterialDefs[0].R, obj.RegionMaterialDefs[1].R, (nint)obj.RegionMaterialDefs.First));
        Run(0x11, Regions(5, 6, 7, 8, 9));
        Assert.Equal((4, 4, 9f), (obj.RegionMaterialDefs.Count, obj.RegionMaterialDefs.Room, obj.RegionMaterialDefs[3].R));
        Run(0x11, Regions(5));
        Assert.Equal(0, obj.RegionMaterialDefs.Count);
    }

    [Fact]
    public void WithoutAnObjectAModelOrTheMapNothingIsDrawnOtherwise()
    {
        Client.EnvironmentMap1338 = new EnbEnvironmentMap();
        Run(0x11, Regions(9, 1));
        Assert.Empty(Lines);
        var bare = Add(6);
        Run(0x11, Regions(6, 1));
        Assert.Equal([0], Lines);
        Assert.Equal(1, bare.RegionMaterialDefs.Count);
        Lines.Clear();
        var mesh = Mesh();
        var obj = Add(5, mesh);
        Client.EnvironmentMap1338 = null;
        Run(0x11, Regions(5, 7));
        Assert.Equal([0], Lines);
        Assert.Equal(1, obj.RegionMaterialDefs.Count);
        Assert.NotEqual(7f, Red(mesh));
    }

    [Fact]
    public void OperatorEqualsOfAVectorTakesABlockOnlyForMoreThanItHasRoomFor()
    {
        EnbHeapVector<int> a = default, b = default;
        a.Construct();
        b.Construct();
        b.Assign(&a);
        Assert.Equal((0, 0), (b.Count, b.Room));
        for (int i = 1; i <= 3; i++) a.Append(i);
        b.Assign(&a);
        Assert.Equal((3, 3), (b.Count, b.Room));
        b.Assign(&b);
        Assert.Equal([1, 2, 3], b.Entries.ToArray());
        a.Clear();
        a.Append(9);
        nint block = (nint)b.First;
        b.Assign(&a);
        Assert.Equal((1, 3, 9, block), (b.Count, b.Room, b[0], (nint)b.First));
        a.Destruct();
        b.Destruct();
    }
}
