using System.Numerics;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender.Tests;

/// <summary>The numbers of a render object, a particle emitter, its buffer and its groups, and of a vertex material are blocks of the retail heap. They come with the constructor, whatever the memory
/// held, and go with the destructor; of the object itself little is left for the GC.</summary>
[Collection("RetailRenderStatics")]
public sealed unsafe class EnbRenderBlockTests
{
    private static uint Used => EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();

    private static EnbParticleProperty<float> F(float start) => new() { Start = start };

    private static EnbParticleEmitterClass Emitter(int mode) => new(10f, 1, null, Vector3.Zero, new EnbSolidBoxRandomizer(Vector3.Zero), 0f, 0f, new EnbParticleProperty<Vector3> { Start = Vector3.One },
        F(1f), F(1f), F(0f), 0f, F(0f), F(0f), Vector3.Zero, 1f, 0f, null, 0, 0, 0, false, mode, 0, EnbParticleLineProperties.Default, false);

    // Blocks of the small sizes go back to the heap filled with 0xCD.
    private static void Dirty()
    {
        void** blocks = stackalloc void*[4];
        for (uint size = 11; size < 0x400; size += 16)
        {
            for (int i = 0; i < 4; i++) blocks[i] = EnbRetailHeap.AllocateMemory(size);
            for (int i = 0; i < 4; i++)
            {
                new Span<byte>(blocks[i], (int)size).Fill(0xCD);
                EnbRetailHeap.FreeMemory(blocks[i]);
            }
        }
    }

    [Theory]
    [InlineData(0)]     // points
    [InlineData(2)]     // a line in segments
    [InlineData(3)]     // a group of lines
    public void AnEmitterAndItsCopyLeaveNoBlock(int mode)
    {
        uint before = Used;
        for (int i = 0; i < 20; i++)
        {
            var emitter = Emitter(mode);
            var copy = emitter.Clone();
            emitter.ReleaseRef();
            copy.ReleaseRef();
        }
        Assert.Equal(before, Used);
    }

    [Fact]
    public void AMaterialAndANullObjectLeaveNoBlock()
    {
        uint before = Used;
        for (int i = 0; i < 20; i++)
        {
            var material = new EnbVertexMaterialClass();
            EnbVertexMaterialClass.CopyFrom(material).ReleaseRef();
            material.ReleaseRef();
            var obj = new EnbNullRenderObjClass("a");
            obj.Clone().ReleaseRef();
            obj.ReleaseRef();
        }
        Assert.Equal(before, Used);
    }

    [Fact]
    public void WhatTheMemoryHeldIsNotSeen()
    {
        Dirty();
        var material = new EnbVertexMaterialClass();
        Assert.Equal((0u, 0u, 0f, Vector4.Zero, Vector4.Zero), (material.Checksum, material.Reserved64, material.Material.Power, material.Material.Specular, material.Material.Emissive));
        Assert.Equal([0, 1, 2, 3, 4, 5, 6, 7], material.UVSources.ToArray());
        material.ReleaseRef();
        for (int mode = 0; mode < 4; mode += mode == 0 ? 2 : 1)
        {
            Dirty();
            var emitter = Emitter(mode);
            var buffer = emitter.Buffer!;
            Assert.Equal((false, false, Vector3.Zero, new Quaternion(0f, 0f, 0f, 1f), true), (emitter.Active, emitter.OneTimeBurst, emitter.PrevOrig, emitter.PrevQ, emitter.FirstTime));
            Assert.Equal((0, 0, 0, 0, 0, false, true, 1f, (byte)0), (buffer.Start, buffer.End, buffer.NewEnd, buffer.NewNum, buffer.NonNewNum, buffer.IsEmitterDead, buffer.BoundingBoxDirty, buffer.LodBias, buffer.Byte2B4));
            Assert.True(buffer.Buffer1DC.IsNull && buffer.Position1.IsNull && buffer.ColorKeyFrameTimes.IsNull && buffer.RandomSizeEntries.IsNull);
            if (buffer.PointGroup is { } points) Assert.Equal((0, 0, 1f, Vector3.One, true), (points.Count, points.Field58, points.PointSize, points.Color, points.Points.IsNull));
            if (buffer.LineGroup is { } lines) Assert.Equal((0, 0f, 0, true), (lines.Field20, lines.DefaultSize, lines.Field48[3], lines.Us.IsNull));
            emitter.ReleaseRef();
        }
    }

    private sealed class Broken : EnbRenderObjClass
    {
        public override EnbRenderObjClass Clone() => throw new InvalidOperationException();
        public override int GetClassId() => 0;
    }

    /// <summary>Not in retail: a constructor that ends in a fault leaves no block, neither its own nor those of the parts it had by then.</summary>
    [Fact]
    public void AnObjectWhoseConstructorFailsLeavesNoBlock()
    {
        var assets = new EnbW3DAssetManager();
        uint before = Used;
        for (int i = 0; i < 10; i++)
        {
            // A copy of a tree whose second part cannot be copied; the first is there by then.
            EnbRenderObjClass good = new EnbNullRenderObjClass("a"), bad = new Broken();
            var hlod = new EnbHLodClass("h", [good, bad], 2);
            Assert.Throws<InvalidOperationException>(hlod.Clone);
            hlod.ReleaseRef();
            var collection = new EnbCollectionClass();
            collection.AddSubObject(good);
            collection.AddSubObject(bad);
            Assert.Throws<InvalidOperationException>(collection.Clone);
            collection.ReleaseRef();
            good.ReleaseRef();
            bad.ReleaseRef();
            Assert.ThrowsAny<Exception>(() => new EnbHLodClass((EnbHLodDefinition)null!, assets));
            Assert.ThrowsAny<Exception>(() => new EnbHLodClass("h", [], 1));
            Assert.ThrowsAny<Exception>(() => new EnbHLodClass("h", [], -1));
            Assert.ThrowsAny<Exception>(() => new EnbCollectionClass(null!, assets));
            Assert.ThrowsAny<Exception>(() => new EnbRslRenderObjClass((EnbRenderStateListClass)null!));
            Assert.ThrowsAny<Exception>(() => new EnbRslRenderObjClass(null!, 1f, [0f, 0f, 0f]));
        }
        Assert.Equal(before, Used);
    }

    // A state that looks at its object when it is switched off, as the states of the game do; a faulty one cannot be copied.
    private sealed class LookingState(IEnbRenderStateOwner? owner, int id, bool faulty) : EnbRenderStateClass(owner, id, -1, RsStartsEnabled)
    {
        public static int Off;
        public override EnbRenderStateClass Clone(IEnbRenderStateOwner owner) => faulty ? throw new InvalidOperationException() : new LookingState(owner, Id, false);
        public override void Activate(EnbRslRenderObjClass host) { }
        public override void Deactivate(EnbRslRenderObjClass host)
        {
            if ((host.Bits & EnbRenderObjBits.BoundsValid) == 0) Off++;
        }
        public override void Slot1C(EnbRslRenderObjClass host) { }
        public override EnbRenderObjClass? GetRenderObj() => null;
    }

    /// <summary>Not in retail: the states an RSL object had when its constructor failed are switched off while it still has its numbers, and the fault that comes out is the first one.</summary>
    [Fact]
    public void AnObjectWithAStateThatCannotBeCopiedSwitchesTheOthersOff()
    {
        var definition = new EnbRenderStateListClass((byte)0);
        new LookingState(definition, 1, true).PushInto(definition);
        new LookingState(definition, 2, false).PushInto(definition);
        Assert.Equal(2, definition.StateHead!.Id);
        LookingState.Off = 0;
        uint before = Used;
        Assert.Throws<InvalidOperationException>(() => new EnbRslRenderObjClass(definition));
        Assert.Equal((1, before), (LookingState.Off, Used));
        Assert.Throws<InvalidOperationException>(() => new EnbRslRenderObjClass(definition, 1f, [0f, 0f, 0f]));
        Assert.Equal((2, before), (LookingState.Off, Used));
    }

    /// <summary>Bytes on the GC heap, exact: they may become less, never more.</summary>
    [Fact]
    public void LittleOfThemIsLeftForTheGc()
    {
        static long Bytes(Action make)
        {
            make();
            long before = GC.GetAllocatedBytesForCurrentThread();
            make();
            return GC.GetAllocatedBytesForCurrentThread() - before;
        }
        long emitter = Bytes(() => Emitter(0).ReleaseRef());
        long material = Bytes(static () => new EnbVertexMaterialClass().ReleaseRef());
        long obj = Bytes(static () => new EnbNullRenderObjClass("a").ReleaseRef());
        Assert.True(emitter <= 608 && material <= 104 && obj <= 80, $"emitter {emitter}, material {material}, null object {obj}");
    }
}
