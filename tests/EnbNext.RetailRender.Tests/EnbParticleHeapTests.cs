using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using Xunit;

namespace EnbNext.RetailRender.Tests;

/// <summary>The arrays of a particle buffer and of its point or line group are blocks of the retail heap that go with the buffer.</summary>
[Collection("RetailRenderStatics")]
public sealed unsafe class EnbParticleHeapTests
{
    private static uint Used => EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();

    private static EnbParticleProperty<float> F(float start, float rand = 0f, float[]? times = null, float[]? values = null) =>
        new() { Start = start, Rand = rand, NumKeyFrames = (uint)(times?.Length ?? 0), KeyTimes = times, Values = values };

    private static readonly EnbParticleProperty<Vector3> Plain = new() { Start = Vector3.One };
    private static readonly EnbParticleProperty<Vector3> Keyed = new() { Start = Vector3.One, Rand = new Vector3(0.5f), NumKeyFrames = 1, KeyTimes = [0.5f], Values = [Vector3.Zero] };
    private static readonly EnbParticleLineProperties Line = new() { MergeAbortFactor = 1.5f, TextureTileFactor = 1f };

    private static EnbParticleBufferClass Make(int mode, bool keyed = true, int count = 20, EnbParticleProperty<float>? blur = null)
    {
        var f = keyed ? F(1f, 0.5f, [0.25f], [4f]) : F(1f);
        return new(null, count, keyed ? Keyed : Plain, f, f, keyed ? f : F(0f), keyed ? 0.5f : 0f, f, blur ?? f, new Vector3(0, 0, -2), 1f, null, 0, keyed, mode, 2, Line);
    }

    private static void Emit(EnbParticleBufferClass buffer, int count)
    {
        for (int i = 0; i < count; i++)
        {
            int slot = buffer.NewParticleSlot();
            BitConverter.TryWriteBytes(buffer.NewParticleQueue.AsSpan(slot + 0xC), 1f + i);
            BitConverter.TryWriteBytes(buffer.NewParticleQueue.AsSpan(slot + 0x18), EnbTextureMapperClass.ConstructionTime());
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void ABufferItsCloneAndWhatTheyDrawWithLeaveNoBlock(int mode)
    {
        uint before = Used;
        foreach (bool keyed in new[] { true, false })
        {
            var buffer = Make(mode, keyed);
            Emit(buffer, 25);
            buffer.AddNewParticles();
            buffer.UpdateVisualState();
            buffer.UpdateColorBuffer();
            int count = 0;
            var table = buffer.FillActivePointTable(ref count);
            buffer.PointGroup?.SetArrays(buffer.Position0, buffer.Buffer1DC, table, buffer.Size, buffer.Orientation, buffer.Frame, count, 0, 0, 0, 0);
            buffer.LineGroup?.SetArrays(buffer.Position0, buffer.TailPosition, buffer.Buffer1DC, default, table, buffer.Size, buffer.UCoord, count);
            var clone = (EnbParticleBufferClass)buffer.Clone();
            Assert.True(Used > before + 10);
            Assert.Equal(buffer.Position0.Length, clone.Position0.Length);
            Assert.NotEqual(buffer.Position0, clone.Position0);
            buffer.ReleaseRef();
            clone.Position0[19] = Vector3.One;          // its own
            clone.ReleaseRef();
            Assert.Equal(before, Used);
        }
    }

    [Fact]
    public void ABufferSomebodyElseStillHoldsKeepsItsArrays()
    {
        uint before = Used;
        var buffer = Make(1);
        uint made = Used;
        buffer.AddRef();
        buffer.ReleaseRef();
        Assert.Equal(made, Used);
        Assert.Equal((20, 20, 640), (buffer.Position0.Length, buffer.Velocity.Length, buffer.NewParticleQueue.Length));
        buffer.ReleaseRef();
        Assert.Equal(before, Used);
        Assert.Throws<NullReferenceException>(() => { _ = buffer.Velocity; });
        Assert.Throws<NullReferenceException>(() => { _ = buffer.PointGroup!.Points; });
    }

    [Fact]
    public void ALineGroupTakesItsLinesByTheTable()
    {
        EnbShareBuffer<Vector3> points = [new(1, 0, 0), new(2, 0, 0)], tails = [new(3, 0, 0), new(4, 0, 0)];
        EnbShareBuffer<int> table = [1, 0];
        EnbShareBuffer<float> us = [0.25f, 0.75f];
        var group = new EnbLineGroupClass();
        group.SetArrays(points, tails, default, default, table, default, us, 2);
        var bytes = new byte[2 * 4 * 0x2C];
        group.FillVertices(bytes, [Vector3.Zero, Vector3.Zero, Vector3.Zero]);
        float At(int vertex, int at) => BitConverter.ToSingle(bytes, vertex * 0x2C + at);
        Assert.Equal((4f, 2f, 0.75f, 3f, 1f, 0.25f), (At(0, 0), At(1, 0), At(0, 0x1C), At(4, 0), At(5, 0), At(4, 0x1C)));
        group.ScalarDeletingDestructor(1);
        points.ReleaseRef();
        tails.ReleaseRef();
        table.ReleaseRef();
        us.ReleaseRef();
    }

    [Fact]
    public void AConstructorThatThrowsLeavesNothing()
    {
        uint before = Used;
        int live = EnbParticleBufferClass.LiveCount;
        // the last property's keys are not there: everything before it is made by then
        Assert.ThrowsAny<Exception>(() => Make(0, blur: new EnbParticleProperty<float> { Start = 1f, NumKeyFrames = 2, KeyTimes = [0.1f, 0.2f] }));
        Assert.ThrowsAny<Exception>(() => new EnbParticleBufferClass(null, 20, Keyed, F(1f), F(1f), F(0f), 0f, F(0f), F(0f), Vector3.Zero, 1f, null, 0, true, 2, 0, null));
        Assert.Throws<OverflowException>(() => Make(3, count: int.MinValue / 32));
        Assert.Throws<OverflowException>(() => Make(3, keyed: false, count: -1));
        Assert.Equal((before, live), (Used, EnbParticleBufferClass.LiveCount));
    }

    [Fact]
    public void ACloneThatThrowsLeavesNothingAndTheSourceAsItWas()
    {
        uint before = Used;
        var buffer = Make(4);
        buffer.BlurTimeKeyFrameDeltas.Free();
        uint made = Used;
        Assert.ThrowsAny<Exception>(buffer.Clone);
        Assert.Equal(made, Used);
        Assert.Equal(20, buffer.TailPosition.Length);
        buffer.ReleaseRef();
        Assert.Equal(before, Used);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void KeysSetAnewTakeTheBlocksOfTheOldOnes(int mode)
    {
        uint before = Used;
        var buffer = Make(mode);
        uint made = Used;
        for (int i = 0; i < 5; i++)
        {
            buffer.SetColorKeyFrames(Plain);
            buffer.SetSizeKeyFrames(F(3f));
            buffer.SetRotationKeyFrames(F(0f), 0f);
            buffer.SetFrameKeyFrames(F(2f));
            buffer.SetBlurTimeKeyFrames(F(2f));
            buffer.SetOpacityKeyFrames(F(0.5f));
            Assert.True(buffer.Color.IsNull && buffer.SizeKeyFrameTimes.IsNull && buffer.OrientationKeyFrameValues.IsNull && buffer.Frame.IsNull && buffer.UCoord.IsNull);
            Assert.Equal((3f, 0.5f), (buffer.SizeKeyFrameValues[0], buffer.AlphaKeyFrameValues[0]));
            var f = F(1f, 0.5f, [0.25f, 0.5f], [4f, 5f]);
            buffer.SetColorKeyFrames(Keyed);
            buffer.SetSizeKeyFrames(f);
            buffer.SetRotationKeyFrames(f, 0.5f);
            buffer.SetFrameKeyFrames(f);
            buffer.SetBlurTimeKeyFrames(f);
            buffer.SetOpacityKeyFrames(f);
            Assert.Equal([1f, 4f, 5f], buffer.SizeKeyFrameValues.ToArray());
            Assert.Equal(made, Used);
            buffer.SetColorKeyFrames(Keyed);                // and with keys over keys
            buffer.SetFrameKeyFrames(f);
            buffer.SetSizeKeyFrames(f);
            Assert.Equal(made, Used);
        }
        buffer.ReleaseRef();
        Assert.Equal(before, Used);
    }

    [Fact]
    public void AnArrayIsClearedAndKeepsItsBounds()
    {
        uint before = Used;
        for (int i = 0; i < 20; i++)
        {
            var array = new EnbHeapArray<int>();
            Assert.True(array.IsNull && array.Length == 0);
            array.Make(9);
            Assert.All(array.ToArray(), static value => Assert.Equal(0, value));
            array.Span.Fill(7);
            Assert.Throws<IndexOutOfRangeException>(() => array[9]);
            Assert.Throws<IndexOutOfRangeException>(() => array[-1]);
            Assert.Throws<OverflowException>(() => array.Make(-1));
            Assert.Equal(7, array[8]);                  // a length that cannot be leaves the old one
            var other = new EnbHeapArray<int>();
            Assert.Throws<ArgumentOutOfRangeException>(() => other.CopyFrom(array, 10));
            other.CopyFrom(array, 2);
            Assert.Equal([7, 7], other.ToArray());
            array.Make(0);
            Assert.False(array.IsNull);
            array.Free();
            array.Free();
            other.Free();
        }
        Assert.Equal(before, Used);
    }

    [Fact]
    public void OfThePlainNumbersOfABufferNothingIsManaged()
    {
        void Life()
        {
            var buffer = Make(1);
            buffer.ReleaseRef();
        }
        long Of(int count)
        {
            var f = F(1f, 0.5f, [0.25f], [4f]);
            var zero = F(0f);
            long most = long.MaxValue;
            for (int i = 0; i < 20; i++)
            {
                long at = GC.GetAllocatedBytesForCurrentThread();
                new EnbParticleBufferClass(null, count, Keyed, f, f, f, 0.5f, f, f, Vector3.Zero, 1f, null, 0, true, 1, 2, null).ReleaseRef();
                most = Math.Min(most, GC.GetAllocatedBytesForCurrentThread() - at);
            }
            GC.KeepAlive(zero);
            return most;
        }
        Life();
        long small = Of(2), large = Of(2000);
        Assert.Equal(small, large);                     // whatever the number of particles
        Assert.InRange(small, 1, 1500);                 // the object, 0x2B8 in retail, and its point group
    }
}
