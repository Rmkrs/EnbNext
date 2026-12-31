using System.Numerics;
using EnbNext.RetailRender;
using Xunit;

namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbParticleBufferUpdateTests : IDisposable
{
    private readonly EnbW3DAssetManager? _saved = EnbW3DAssetManager.Instance;
    private readonly EnbDX8Wrapper _dx8 = new(new RecordingDX8Device()) { Caps = TestCaps.Make(), TextureClock = 1000 };

    public EnbParticleBufferUpdateTests() => EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = _dx8 };

    public void Dispose() => EnbW3DAssetManager.Instance = _saved;

    private static EnbParticleProperty<float> F(float start, float rand = 0f, float[]? times = null, float[]? values = null) =>
        new() { Start = start, Rand = rand, NumKeyFrames = (uint)(times?.Length ?? 0), KeyTimes = times, Values = values };

    private static EnbParticleBufferClass Make(int maxNum = 4, EnbParticleProperty<float>? size = null, Vector3 accel = default) =>
        new(null, maxNum, new EnbParticleProperty<Vector3> { Start = Vector3.One }, F(1f), size ?? F(1f), F(0f), 0f, F(0f),
            F(0f), accel, 1f, null, 0, false, 0, 2, null);

    private static void Queue(EnbParticleBufferClass b, Vector3 p, Vector3 v, uint stamp, byte group = 7)
    {
        int q = (b.NewParticleQueueEnd = b.NewParticleQueueStart + b.NewParticleQueueCount) << 5;
        var e = b.NewParticleQueue;
        BitConverter.TryWriteBytes(e.AsSpan(q), p.X);
        BitConverter.TryWriteBytes(e.AsSpan(q + 4), p.Y);
        BitConverter.TryWriteBytes(e.AsSpan(q + 8), p.Z);
        BitConverter.TryWriteBytes(e.AsSpan(q + 0xC), v.X);
        BitConverter.TryWriteBytes(e.AsSpan(q + 0x10), v.Y);
        BitConverter.TryWriteBytes(e.AsSpan(q + 0x14), v.Z);
        BitConverter.TryWriteBytes(e.AsSpan(q + 0x18), stamp);
        e[q + 0x1C] = group;
        b.NewParticleQueueCount++;
    }

    [Fact]
    public void NewParticlesMoveWithTheAccelerationAndBoundTheBox()
    {
        var b = Make(accel: new Vector3(0f, 0f, -0.002f));
        Queue(b, new Vector3(1f, 2f, 3f), new Vector3(0.001f, 0f, 0f), 1000);
        _dx8.TextureClock = 1100;
        b.UpdateBounds();
        float t = 100f;
        var expected = new Vector3((0f * 0.5f * t + 0.001f) * t + 1f, 2f, (-0.002f * 0.5f * t + 0f) * t + 3f);
        Assert.Equal(expected, b.Position0[0]);
        Assert.Equal(new Vector3(0.001f, 0f, t * -0.002f), b.Velocity[0]);
        Assert.Equal((byte)7, b.GroupID[0]);
        Assert.Equal((1, 1, 0, 0), (b.End, b.NonNewNum, b.NewNum, b.NewParticleQueueCount));
        Assert.Equal(1100u, b.LastUpdateTime);
        Assert.False(b.BoundingBoxDirty);
        float ms = b.MaxSize;
        float lo = expected.X - ms, hi = ms + expected.X;
        Assert.Equal((lo + hi) * 0.5f, b.BoxCenter.X);
        Assert.Equal((hi - lo) * 0.5f, b.BoxExtent.X);

        // 50 ms later the kinematic step runs on the live particle: (t * v + p) + (t * t * 0.5) * a.
        _dx8.TextureClock = 1150;
        var p0 = b.Position0[0];
        var v0 = b.Velocity[0];
        b.UpdateBounds();
        float dt = 50f, tt = dt * dt * 0.5f;
        Assert.Equal(dt * v0.Z + p0.Z + tt * -0.002f, b.Position0[0].Z);
        Assert.Equal(dt * -0.002f + v0.Z, b.Velocity[0].Z);

        // Past the 1000 ms age it is dropped and the box is cleared.
        _dx8.TextureClock = 2100;
        b.UpdateBounds();
        Assert.Equal((1, 0), (b.Start, b.NonNewNum));
        Assert.Equal(Vector3.Zero, b.BoxCenter);
        Assert.Equal(Vector3.Zero, b.BoxExtent);
    }

    [Fact]
    public void AnExpiredQueueEntryOnlyStampsItsSlot()
    {
        var b = Make();
        Queue(b, Vector3.One, Vector3.Zero, 0);
        _dx8.TextureClock = 1500;
        b.AddNewParticles();
        Assert.Equal(0u, b.TimeStamp[0]);
        Assert.Equal((0, 0, 0), (b.NewEnd, b.NewNum, b.NewParticleQueueCount));
    }

    [Fact]
    public void AFullBufferDropsItsOldest()
    {
        var b = Make(maxNum: 2);
        _dx8.TextureClock = 1001;
        Queue(b, new Vector3(0f), Vector3.Zero, 1000);
        Queue(b, new Vector3(1f), Vector3.Zero, 1000);
        b.AddNewParticles();
        Queue(b, new Vector3(2f), Vector3.Zero, 1000);
        b.AddNewParticles();
        b.UpdateBounds();
        Assert.Equal((1, 1, 2, 0), (b.Start, b.End, b.NonNewNum, b.NewNum));
        Assert.Equal(new Vector3(2f), b.Position0[0]);
    }

    [Fact]
    public void VisualStateFollowsTheSizeKeys()
    {
        var b = Make(size: F(1f, 0f, [0.5f], [3f]));
        Queue(b, Vector3.Zero, Vector3.Zero, 1000);
        _dx8.TextureClock = 1100;
        b.UpdateBounds();
        b.UpdateVisualState();
        float expected = EnbX87.MulU32(100, b.SizeKeyFrameDeltas[0]) + b.RandomSizeEntries[0] + b.SizeKeyFrameValues[0];
        Assert.Equal(expected, b.Size[0]);
        Assert.Equal(1.4f, b.Size[0], 4);
    }

    [Fact]
    public void LodSlotsCountTheThresholdDown()
    {
        var b = Make(maxNum: 32);
        int n = (int)b.LodCount;
        b.SetLodLevel(3);
        Assert.Equal(n - 4, b.LodLevel);
        Assert.Equal(3, b.GetLodLevel());
        Assert.Equal(b.Cost[3], b.GetCost());
        Assert.Equal(b.Value[3], b.GetValue());
        Assert.Equal(b.Value[4], b.GetPostIncrementValue());
        Assert.Equal((int)EnbX87.Ftol(b.Cost[3]), b.GetNumPolys());
        b.IncrementLod();
        Assert.Equal(4, b.GetLodLevel());
        b.SetLodLevel(-5);
        Assert.Equal(0, b.GetLodLevel());
        b.SetLodLevel(99);
        Assert.Equal(-1, b.LodLevel);
        Assert.Equal(n, b.GetLodLevel());
        Assert.Equal(b.Value[0], b.GetCost());
        Assert.Equal(b.Value[n], b.GetValue());
        Assert.Equal(b.LodBias, b.GetPostIncrementValue());
        Assert.Equal(n, b.GetLodCount());
        b.SetLodLevel(0);
        b.DecrementLod();
        Assert.Equal(n, b.LodLevel);
        b.DecrementLod();
        Assert.Equal(n, b.LodLevel);
        Assert.Equal(BitConverter.UInt32BitsToSingle((uint)n), b.GetCost());
        Assert.Equal(b.Cost[0x10], b.GetValue());
    }

    [Fact]
    public void BoundsSlotsRefreshFromTheParticles()
    {
        var b = Make();
        Queue(b, new Vector3(4f, 5f, 6f), Vector3.Zero, 1000);
        _dx8.TextureClock = 1010;
        var sphere = new EnbSphereClass();
        b.GetObjectSphere(ref sphere);
        var e = b.BoxExtent;
        Assert.Equal(b.BoxCenter, sphere.Center);
        Assert.Equal(MathF.Sqrt(e.X * e.X + e.Y * e.Y + e.Z * e.Z), sphere.Radius);
        var box = new EnbAABoxClass();
        b.GetObjectBox(ref box);
        Assert.Equal((b.BoxCenter, b.BoxExtent), (box.Center, box.Extent));
        b.OnFrameUpdate();
        Assert.Equal(0u, (uint)b.Bits & 0x2000u);
        ref readonly var s = ref b.GetBoundingSphere();
        Assert.Equal(new Vector3(4f, 5f, 6f), s.Center);
        Assert.Equal(0x2000u, (uint)b.Bits & 0x2000u);
    }
}
