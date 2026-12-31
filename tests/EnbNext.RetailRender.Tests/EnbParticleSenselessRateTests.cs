using System.Buffers.Binary;
using System.Diagnostics;
using System.Numerics;
using System.Text;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender.Tests;

/// <summary>The numbers of an emitter that would keep a frame busy for ever or for minutes: they are told and bounded where the definition is
/// loaded, in its setter and where the emitter is made. The numbers of the installed emitters are far from it and stay.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbParticleSenselessRateTests : IDisposable
{
    private readonly EnbW3DAssetManager? _saved = EnbW3DAssetManager.Instance;
    private readonly EnbRetailReport.DiagnosticQueue? _savedReports = EnbRetailReport.DiagnosticManager;
    private readonly EnbDX8Wrapper _dx8 = new(new RecordingDX8Device()) { Caps = TestCaps.Make(), TextureClock = 1000 };
    private readonly List<string> _told = [];

    public EnbParticleSenselessRateTests()
    {
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = _dx8 };
        EnbRetailReport.DiagnosticManager = (_, _, _, _, _, argument) => _told.Add(argument.Text is { } text ? Encoding.ASCII.GetString(text) : "");
    }

    public void Dispose()
    {
        EnbW3DAssetManager.Instance = _saved;
        EnbRetailReport.DiagnosticManager = _savedReports;
    }

    private static EnbParticleProperty<float> F(float start) => new() { Start = start };

    private static EnbParticleEmitterClass Make(float rate, int burst = 1, float start = 0f, bool follows = false, int most = 0) =>
        new(rate, burst, null, Vector3.Zero, new EnbSolidBoxRandomizer(Vector3.Zero), 0f, 0f, new EnbParticleProperty<Vector3> { Start = Vector3.One },
            F(1f), F(1f), F(0f), 0f, F(0f), F(0f), Vector3.Zero, 1f, start, null, 0, most, 0, false, 0, 0, null, follows);

    /// <summary>A count of particles below 0 has no arrays. The emitter never asks for one: 2 is the least (0097D180).</summary>
    [Theory]
    [InlineData(-5f, 1, 0)]
    [InlineData(float.NaN, -1, -7)]
    [InlineData(float.NegativeInfinity, 3, int.MinValue)]
    [InlineData(-1e30f, int.MinValue, -1)]
    [InlineData(1e30f, int.MaxValue, 1)]
    [InlineData(1000f, -1, int.MaxValue)]
    public unsafe void NoNumberOfAnEmitterMakesABufferWithoutRoom(float rate, int burst, int most)
    {
        uint before = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        var emitter = Make(rate, burst, most: most);
        var buffer = emitter.Buffer!;
        Assert.InRange(buffer.MaxNum, 2, EnbParticleEmitterClass.MostParticles);
        Assert.Equal((buffer.MaxNum, buffer.MaxNum, buffer.MaxNum * 32), (buffer.Position0.Length, buffer.TimeStamp.Length, buffer.NewParticleQueue.Length));
        emitter.ReleaseRef();
        Assert.True(buffer.Freed);
        Assert.Equal(before, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
    }

    /// <summary>Not in retail: a constructor that ends in a fault leaves no block, of itself or of its buffer.</summary>
    [Fact]
    public unsafe void AnEmitterWhoseConstructorFailsLeavesNothing()
    {
        // Without a randomizer for the speed the constructor reads through a null (0097D180 tests it neither); with lines and without their properties its buffer fails.
        static EnbParticleEmitterClass NoRandomizer() => new(1f, 1, null, Vector3.Zero, null, 0f, 0f, new EnbParticleProperty<Vector3> { Start = Vector3.One },
            F(1f), F(1f), F(0f), 0f, F(0f), F(0f), Vector3.Zero, 1f, 0f, null, 0, 0, 0, false, 0, 0, null, false);
        static EnbParticleEmitterClass NoLine() => new(1f, 1, null, Vector3.Zero, new EnbSolidBoxRandomizer(Vector3.Zero), 0f, 0f, new EnbParticleProperty<Vector3> { Start = Vector3.One },
            F(1f), F(1f), F(0f), 0f, F(0f), F(0f), Vector3.Zero, 1f, 0f, null, 0, 0, 0, false, 2, 0, null, false);
        uint before = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        int buffers = EnbParticleBufferClass.LiveCount;
        for (int i = 0; i < 10; i++)
        {
            Assert.ThrowsAny<Exception>(NoRandomizer);
            Assert.ThrowsAny<Exception>(NoLine);
        }
        var good = Make(1f);
        var buffer = good.Buffer!;
        good.Buffer = null;                 // its copy has none to copy
        Assert.ThrowsAny<Exception>(good.Clone);
        good.Buffer = buffer;
        good.ReleaseRef();
        Assert.Equal((before, buffers), (EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks(), EnbParticleBufferClass.LiveCount));
    }

    // A frame of that many milliseconds, on a thread of its own: a loop that never ends is a red test and not a run that stands still.
    private static void Frame(EnbParticleEmitterClass emitter, uint milliseconds)
    {
        Exception? fault = null;
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        var thread = new Thread(() =>
        {
            try
            {
                dx8.PreviousTextureClock = dx8.TextureClock - milliseconds;
                emitter.Emit();
            }
            catch (Exception e) { fault = e; }
        }) { IsBackground = true };
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(60)), "the emission does not end");
        Assert.Null(fault);
    }

    [Theory]
    [InlineData(1000.5f)]
    [InlineData(1e7f)]
    [InlineData(float.MaxValue)]
    [InlineData(float.PositiveInfinity)]
    public void ARateAboveAThousandIsAThousandAndAFrameEnds(float rate)
    {
        foreach (bool follows in new[] { false, true })
        {
            _told.Clear();
            var emitter = Make(rate, follows: follows);
            Assert.StartsWith("an emission rate of ", Assert.Single(_told));
            Assert.Equal((1, 2000), (emitter.EmitRate, emitter.Buffer!.MaxNum));
            emitter.Restart();
            Frame(emitter, 30);
            Assert.Equal((29, 1), (emitter.Buffer.NewParticleQueueCount, emitter.EmitRemain));
            emitter.ReleaseRef();
        }
    }

    /// <summary>What retail does with these is defined and stays; a rate so small that its time does not fit gave 0 as well.</summary>
    [Theory]
    [InlineData(1000f, 1)]
    [InlineData(999f, 1)]
    [InlineData(400f, 2)]
    [InlineData(0.1f, 10000)]
    [InlineData(0f, 1000)]
    [InlineData(-5f, 1000)]
    [InlineData(float.NaN, 1000)]
    [InlineData(1e-30f, int.MaxValue)]
    [InlineData(float.Epsilon, int.MaxValue)]
    public void TheOtherRatesKeepTheirStep(float rate, int step)
    {
        var emitter = Make(rate);
        Assert.Empty(_told);
        Assert.Equal(step, emitter.EmitRate);
        emitter.Restart();
        Frame(emitter, 30);
        emitter.ReleaseRef();
    }

    [Theory]
    [InlineData(16385)]
    [InlineData(int.MaxValue)]
    [InlineData(-1)]
    public void ABurstIsBounded(int burst)
    {
        var emitter = Make(10f, burst, most: 100);
        Assert.StartsWith($"an emitter of {(uint)burst} particles in one step", Assert.Single(_told));
        Assert.Equal(EnbParticleEmitterClass.MostParticles, emitter.BurstSize);
        emitter.ReleaseRef();
    }

    [Theory]
    [InlineData(1e6f, 1, 16384)]
    [InlineData(1e6f, 100, 163)]
    [InlineData(4.2949673e6f, 16384, 1)]
    [InlineData(float.PositiveInfinity, 1, 16384)]
    public void AStartFarAheadIsBounded(float start, int burst, int steps)
    {
        var emitter = Make(1000f, burst, start, most: 0);
        Assert.Contains(_told, t => t.StartsWith("an emitter that starts ", StringComparison.Ordinal));
        Assert.Equal(steps, emitter.InitialRemain);
        emitter.Restart();
        Frame(emitter, 10);
        Assert.Equal(1, emitter.EmitRemain);
        emitter.ReleaseRef();
    }

    private static EnbMatrix3D At(float angle, Vector3 place)
    {
        var m = EnbMatrix3D.Identity;
        EnbMatrix3D.ApplyRotationA(ref m, angle);
        (m.M14, m.M24, m.M34) = (place.X, place.Y, place.Z);
        return m;
    }

    /// <summary>A first frame in which no time went by: retail divides by it, and the particles of an emitter that starts ahead have no
    /// place. Here they are born where the emitter is, turned and not moving with it.</summary>
    [Theory]
    [InlineData(0u)]
    [InlineData(30u)]
    public void AParticleAlwaysHasAPlace(uint milliseconds)
    {
        foreach (float inherit in new[] { 0f, 0.5f })
        {
            var emitter = Make(100f, 2, 0.105f);
            emitter.SetTransform(At(1f, new Vector3(1f, 2f, 3f)));
            emitter.Restart();
            emitter.VelInheritFactor = inherit;
            var now = new Vector3(5f, 7f, 11f);
            emitter.SetTransform(At(2f, now));
            Frame(emitter, milliseconds);
            var buffer = emitter.Buffer!;
            Assert.True(buffer.NewParticleQueueCount >= 20);
            for (int i = 0; i < buffer.NewParticleQueueCount; i++)
                for (int k = 0; k < 6; k++)
                {
                    float v = BinaryPrimitives.ReadSingleLittleEndian(buffer.NewParticleQueue.AsSpan(i * 0x20 + k * 4));
                    Assert.True(float.IsFinite(v), $"particle {i}, number {k}");
                    if (milliseconds == 0) Assert.Equal(k < 3 ? now[k] : 0f, v);
                }
            emitter.ReleaseRef();
        }
    }

    /// <summary>The farthest installed start is 100 seconds; the most particles it makes at once are 800.</summary>
    [Fact]
    public void AnInstalledStartIsKept()
    {
        var emitter = Make(1f, 8, 100f);
        Assert.Empty(_told);
        Assert.Equal(100000, emitter.InitialRemain);
        emitter.ReleaseRef();
    }

    [Theory]
    [InlineData(2000f, 1000f, 1)]
    [InlineData(1000f, 1000f, 0)]
    [InlineData(0f, 0f, 1)]
    [InlineData(-3f, -3f, 1)]
    public void TheDefinitionTellsAndKeepsASaneRate(float rate, float kept, int reports)
    {
        var chunk = new byte[8 + 0x14C];
        BinaryPrimitives.WriteUInt32LittleEndian(chunk, 0x503);
        BinaryPrimitives.WriteUInt32LittleEndian(chunk.AsSpan(4), 0x14C);
        BinaryPrimitives.WriteSingleLittleEndian(chunk.AsSpan(8 + 0x128 - 0x18), rate);
        var definition = new EnbParticleEmitterDefinition();
        Assert.Equal(0, definition.LoadInfo(new EnbChunkLoadClass(new ByteFile(chunk))));
        Assert.Equal((kept, reports), (definition.EmissionRate, _told.Count));
        Assert.All(_told, t => Assert.StartsWith("W3D chunk 503: an emission rate of ", t));
    }

    [Fact]
    public void TheSetterTellsAndTakesAThousand()
    {
        var definition = new EnbParticleEmitterDefinition();
        definition.SetEmissionRate(1000f);
        Assert.Empty(_told);
        definition.SetEmissionRate(float.PositiveInfinity);
        Assert.Equal((1000f, 1), (definition.EmissionRate, _told.Count));
    }
}
