using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using Xunit.Abstractions;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>What a mesh, a model and an HLOD that are made again from a loaded prototype leave for the GC. What holds no reference lies in a block of the retail heap that goes with its owner; a
/// clone shares the model, and a model is copied only where retail copies it (00940300).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbModelAgainBytesTests(ITestOutputHelper output)
{
    // A ship of the players: hull, wings, the part of a profession, four engines (00621530).
    private static readonly string[] s_ship = ["STH11", "STW11", "STP11", "STE01", "STE01", "STE01", "STE01"];

    private static (uint Blocks, uint Bytes, int Handles) Held()
    {
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        return (heap->GetUsedBlocks(), heap->UsedTotal, EnbManagedHandles.Live);
    }

    private static long Bytes(Action what)
    {
        long before = GC.GetAllocatedBytesForCurrentThread();
        what();
        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    // Blocks of the small sizes go back to the heap filled with 0xCD.
    private static void Dirty()
    {
        void** blocks = stackalloc void*[8];
        for (uint size = 11; size < 0x400; size += 16)
        {
            for (int i = 0; i < 8; i++) blocks[i] = EnbRetailHeap.AllocateMemory(size);
            for (int i = 0; i < 8; i++)
            {
                new Span<byte>(blocks[i], (int)size).Fill(0xCD);
                EnbRetailHeap.FreeMemory(blocks[i]);
            }
        }
    }

    private static EnbMeshModelClass Model()
    {
        var model = new EnbMeshModelClass { Name = "m", VertexCount = 3, PolygonCount = 1, PolygonIndices = [0, 1, 2], Positions = [Vector3.Zero, Vector3.UnitX, Vector3.UnitY], Normals = [Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ] };
        model.MaterialInfo.VertexMaterials.Add(new EnbVertexMaterialClass());
        return model;
    }

    private static EnbMeshClass Mesh() => new() { Model = Model() };

    [Fact]
    public void AMeshMadeAgainIsItsObjectAlone()
    {
        var mesh = Mesh();
        void Again() => mesh.Clone().ReleaseRef();
        Again();
        var held = Held();
        long bytes = Bytes(() => { for (int i = 0; i < 1000; i++) Again(); }) / 1000;
        output.WriteLine($"a mesh again: {bytes} bytes");
        Assert.InRange(bytes, 1, 100); // measured 96; 120 with its numbers in the object
        Assert.Equal(held, Held());
        Assert.Equal(1, mesh.Model!.RefCount);
        mesh.ReleaseRef();
    }

    [Fact]
    public void TheNumbersOfAMeshBeginAsRetailWritesThem()
    {
        var mesh = Mesh();
        mesh.BaseVertex = 77;
        mesh.SkipWhenFlagged = true;
        int next = EnbMeshClass.NextUniqueId;
        Dirty();
        var copy = (EnbMeshClass)mesh.Clone();
        Dirty();
        var made = new EnbMeshClass();
        Assert.Equal((77, false, next, true), (copy.BaseVertex, copy.SkipWhenFlagged, copy.UniqueId, copy.LightEnvironment == default));
        Assert.Equal((0, false, next + 1, true), (made.BaseVertex, made.SkipWhenFlagged, made.UniqueId, made.LightEnvironment == default));
        // Each has its own, beside the numbers of the render object.
        copy.UniqueId = 5;
        copy.NativeScreenSize = 3f;
        copy.TransformIsIdentity = true;
        Assert.Equal((5, 77, 3f, true, true), (copy.UniqueId, copy.BaseVertex, copy.NativeScreenSize, copy.TransformIsIdentity, mesh.SkipWhenFlagged));
        made.ReleaseRef();
        copy.ReleaseRef();
        mesh.ReleaseRef();
    }

    [Fact]
    public void AnHlodKeepsItsCostsAndValuesInOneBlock()
    {
        EnbRenderObjClass a = Mesh(), b = Mesh(), c = Mesh();
        var hlod = new EnbHLodClass("h", [a, b, c], 3);
        a.ReleaseRef();
        b.ReleaseRef();
        c.ReleaseRef();
        hlod.Clone().ReleaseRef();
        var held = Held();
        for (int i = 0; i < 100; i++)
        {
            Dirty();
            var copy = (EnbHLodClass)hlod.Clone();
            // One triangle each: 0098EA70 and 0098EE30.
            Assert.Equal([1f, 1f, 1f], copy.CostArray.ToArray());
            Assert.Equal([float.MaxValue, 0.5f, 0.5f, -1f], copy.ValueArray.ToArray());
            copy.ReleaseRef();
        }
        Assert.Equal(held, Held());
        long bytes = Bytes(() => hlod.Clone().ReleaseRef());
        output.WriteLine($"an HLOD of three levels with a mesh each: {bytes} bytes");
        Assert.InRange(bytes, 1, 1100);
        // Without a level there is still the last value.
        var none = new EnbHLodClass(new EnbHLodDefinition { Name = "E", HTreeName = "", LodCount = 0 }, new EnbW3DAssetManager());
        Assert.Equal((0, 1), (none.CostArray.Length, none.ValueArray.Length));
        none.ReleaseRef();
        hlod.ReleaseRef();
    }

    [Fact]
    public void ACopiedModelHasItsNumbersOnTheHeapAndNoListUntilItIsRegistered()
    {
        var model = Model();
        void Again() => EnbMeshModelClass.ConstructFromCopy(model).ReleaseRef();
        Again();
        // The pool of the records takes its first block once for the process and keeps it; without this the test is red when no other one has made a record before it.
        EnbRangeRecord.Delete(EnbRangeRecord.Create(0, model, null, 0, 0, false), null!);
        var held = Held();
        long bytes = Bytes(() => { for (int i = 0; i < 1000; i++) Again(); }) / 1000;
        output.WriteLine($"a model again, with one material: {bytes} bytes");
        Assert.InRange(bytes, 1, 280);
        Assert.Equal(held, Held());
        Dirty();
        var copy = EnbMeshModelClass.ConstructFromCopy(model);
        Assert.Equal((3, 1, model.Bits, (byte)0, 0u, true, true), (copy.VertexCount, copy.PolygonCount, copy.Bits, copy.SortLevel, copy.Attributes, copy.ShadeIndices.IsNull, copy.VertexInfluences.IsNull));
        Assert.Null(copy.AABTree);
        Assert.False(copy.HasRangeRecords);
        var record = EnbRangeRecord.Create(0, copy, null, 0, 0, false);
        Assert.True(copy.HasRangeRecords);
        EnbRangeRecord.Delete(record, null!);
        Assert.False(copy.HasRangeRecords);
        copy.ReleaseRef();
        Assert.Equal(held, Held()); // the list went with the model
        model.ReleaseRef();
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void AThousandColouredShipsLeaveNothingAndColourNoOther() => Rig.With(rig =>
    {
        var regions = new EnbShipColorizationEntry[32];
        EnbRenderObjClass Part(int i) => rig.Assets.CreateRenderObj(s_ship[i])!;
        void Paint(EnbRenderObjClass part, float red)
        {
            for (int i = 0; i < regions.Length; i++) regions[i] = new EnbShipColorizationEntry { Index0 = -1, R0 = red, G0 = 0.25f, B0 = 0.75f, Index1 = -2, R1 = red, G1 = 0.2f, B1 = 0.3f };
            EnbShipUtils.ColorizeShip(part, regions, 0, 0);
        }
        List<(EnbMeshModelClass, float)> Colours(EnbRenderObjClass part)
        {
            List<(EnbMeshModelClass, float)> all = [];
            Walk(part);
            return all;
            void Walk(EnbRenderObjClass it)
            {
                if (it is EnbMeshClass { Model: { } model })
                    for (int i = 0; i < model.MaterialInfo.VertexMaterials.Count; i++) all.Add((model, model.MaterialInfo.VertexMaterials[i].GetDiffuse().X));
                for (int i = 0; i < it.GetNumSubObjects(); i++)
                {
                    var sub = it.GetSubObject(i)!;
                    Walk(sub);
                    sub.ReleaseRef();
                }
            }
        }
        void Ship(bool painted)
        {
            for (int i = 0; i < s_ship.Length; i++)
            {
                var part = Part(i);
                if (painted) Paint(part, 0.5f);
                part.ReleaseRef();
            }
        }

        for (int i = 0; i < 5; i++) Ship(true);
        long plain = Bytes(() => Ship(false)), coloured = Bytes(() => Ship(true));
        output.WriteLine($"a player's ship again: {plain:N0} bytes, in its colours {coloured:N0}");
        Assert.InRange(plain, 1, 27_000);        // with its parts named NULL, which came back as nothing before (00BFAEA8)
        Assert.InRange(coloured, 1, 66_000);

        var other = Part(2);
        Paint(other, 0.125f);
        var before = Colours(other);
        Assert.Contains(before, x => x.Item2 == 0.125f);
        var held = Held();
        for (int i = 0; i < 1000; i++) Ship(true);
        Assert.Equal(held, Held());
        Assert.Equal(before, Colours(other));
        var fresh = Part(2); // the prototype's own colours
        Assert.DoesNotContain(Colours(fresh), x => x.Item2 is 0.5f or 0.125f);
        // 00940300 copies a second time only when the model was registered by a draw.
        var own = Colours(other).ConvertAll(x => x.Item1);
        Paint(other, 0.25f);
        Assert.Equal(own, Colours(other).ConvertAll(x => x.Item1));
        fresh.ReleaseRef();
        other.ReleaseRef();
    });
}
