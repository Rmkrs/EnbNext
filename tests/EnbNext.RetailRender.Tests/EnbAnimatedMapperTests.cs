using System.Buffers.Binary;
using System.Numerics;
using System.Text;

namespace EnbNext.RetailRender.Tests;

// The mappers stamp the sync time (DAT_00BFAE3C) from the asset manager global that other tests set.
[Collection("RetailRenderStatics")]
public sealed class EnbAnimatedMapperTests
{
    private static EnbDX8Wrapper Dx8(uint now, RecordingDX8Device? device = null)
    {
        var dx8 = new EnbDX8Wrapper(device ?? new RecordingDX8Device()) { Caps = TestCaps.Make() };
        dx8.SetSyncTime(now);
        return dx8;
    }

    private static EnbMapperArgs Args(string text) => EnbMapperArgs.FromText(text);

    [Fact]
    public void TheGridConstructorBuildsItsFrameTable()
    {
        var m = new EnbGridMapperClass(Args("FPS=10\nLog2Width=2\nOffset=21"), 0, 7);
        // 4 x 4 frames, Offset 21 % 16 = 5, 1000 / 10 ms per frame.
        Assert.Equal((16u, 5u, 5u, 100, 1, 0.25f, 7u), (m.Last, m.Offset, m.Frame, m.Period, m.Direction, m.Step, m.Time));
        Assert.True(m.IsTimeVariant());
        Assert.False(m.NeedsNormals());
    }

    [Fact]
    public void TheGridMatrixSelectsTheCellOfTheCurrentFrame()
    {
        var m = new EnbGridMapperClass(Args("FPS=10\nLog2Width=2\nOffset=5"), 0, 0);
        var matrix = m.ComputeTextureMatrix(Dx8(250));
        // Two frames on from 5: frame 7, column 3, row 1; 50 ms carried.
        Assert.Equal((7u, 50u, 250u), (m.Frame, m.Accumulated, m.Time));
        var expected = Matrix4x4.Identity;
        expected.M13 = 0.75f;
        expected.M23 = 0.25f;
        Assert.Equal(expected, matrix);
    }

    [Fact]
    public void ANegativeFrameRateRunsBackwardsThroughUnsignedArithmetic()
    {
        var m = new EnbGridMapperClass(Args("FPS=-10\nLog2Width=1\nOffset=1"), 0, 0);
        Assert.Equal((-1, 2u), (m.Direction, m.Frame));
        m.ComputeTextureMatrix(Dx8(300));
        // 3 * 0xFFFFFFFF + 2 = 0xFFFFFFFF, % 4 = 3.
        Assert.Equal(3u, m.Frame);
        m.Reset(400);
        Assert.Equal((2u, 0u, 400u), (m.Frame, m.Accumulated, m.Time));
    }

    [Fact]
    public void WithoutArgumentsEachMapperHasItsOwnDefaults()
    {
        // 1 frame in a second; a tenth of a turn; both waves 1 high and once in a second.
        Assert.Equal(1000, new EnbGridMapperClass(Args(""), 0, 0).Period);
        Assert.Equal(0.1f * 0.0062831854f, new EnbRotateMapperClass(Args(""), 0, 0).Speed);
        var wave = new EnbSineMapperClass(Args(""), 0, 0);
        Assert.Equal((1f, 1f, 0f, 1f, 1f, 0f), (wave.UAmp, wave.UFreq, wave.UPhase, wave.VAmp, wave.VFreq, wave.VPhase));
    }

    [Fact]
    public void ALineMayEndWithACarriageReturnAndANumberMayBeNegative()
    {
        var args = Args("Offset=-3\r\nWide=0Ch\r\nFPS=2.5\r\nUp=1\r\n");
        Assert.Equal((-3, 12, 2.5f), (args.GetInt("Offset"u8, 7), args.GetInt("Wide"u8, 7), args.GetFloat("FPS"u8, 7f)));
        Assert.True(args.GetBool("Up"u8, false));
        Assert.Equal(7, args.GetInt("Up\r"u8, 7));
    }

    [Fact]
    public void AZeroFrameRateHoldsTheOffsetFrame()
    {
        var m = new EnbGridMapperClass(Args("FPS=0\nOffset=3"), 0, 0);
        Assert.Equal((0, 1, 3u), (m.Direction, m.Period, m.Frame));
        m.ComputeTextureMatrix(Dx8(1000));
        Assert.Equal((3u, 0u), (m.Frame, m.Accumulated));
    }

    [Fact]
    public void TheEnvironmentGridsHalveTheCellAndPickTheirCoordinateSource()
    {
        var device = new RecordingDX8Device();
        var dx8 = Dx8(100, device);
        var classic = new EnbGridClassicEnvironmentMapperClass(Args("FPS=10\nLog2Width=1"), 0, 0);
        var matrix = classic.ComputeTextureMatrix(dx8);
        var expected = new Matrix4x4(0.25f, 0, 0, 0.75f, 0, 0.25f, 0, 0.25f, 0, 0, 1f, 0, 0, 0, 0, 1f);
        Assert.Equal(expected, matrix);
        Assert.True(classic.NeedsNormals());
        classic.Apply(dx8, 0);
        Assert.Contains("SetTextureStageState 0 B 10000", device.Calls);
        var reflection = new EnbGridEnvironmentMapperClass(Args("FPS=10\nLog2Width=1"), 1, 0);
        Assert.Equal(expected, reflection.ComputeTextureMatrix(dx8));
        reflection.Apply(dx8, 0);
        Assert.Contains("SetTextureStageState 1 B 30000", device.Calls);
        Assert.IsType<EnbGridEnvironmentMapperClass>(reflection.Clone());
    }

    [Fact]
    public void RotateTurnsAroundTheCentreAndWrapsAtTwoPi()
    {
        var m = new EnbRotateMapperClass(Args("Speed=1\nUCenter=0.5\nVCenter=0.5\nUScale=2"), 0, 0);
        Assert.Equal(0.0062831854f, m.Speed);
        var still = m.ComputeTextureMatrix(Dx8(0));
        Assert.Equal((2f, 0f, 0f, 1f, 0f), (still.M11, still.M12, still.M13, still.M22, still.M23));
        var quarter = m.ComputeTextureMatrix(Dx8(250));
        Assert.Equal(1.5707964f, m.Angle);
        Assert.Equal(-2f, quarter.M12, 5);
        Assert.Equal(1f, quarter.M21, 5);
        // u: -((c*0.5 - s*0.5) - 0.5) * 2 with c = 0, s = 1: 2; v: -((s*0.5 + c*0.5) - 0.5): 0.
        Assert.Equal(2f, quarter.M13, 5);
        Assert.Equal(0f, quarter.M23, 5);
        m.ComputeTextureMatrix(Dx8(1250));
        Assert.Equal(1.5707964f, m.Angle, 5);
        m.Reset(5);
        Assert.Equal((0f, 5u), (m.Angle, m.Time));
    }

    [Fact]
    public void SineMovesTheOffsetsAlongTheirWaves()
    {
        var m = new EnbSineMapperClass(Args("UPhase=0.5\nVAmp=2"), 0, 10);
        var matrix = m.ComputeTextureMatrix(Dx8(10));
        Assert.Equal((1f, 0f), (matrix.M13, matrix.M23));
        m.ComputeTextureMatrix(Dx8(260));
        Assert.Equal(EnbX87.MulU32(250, 0.0062831854f), m.Accumulated);
        var clone = Assert.IsType<EnbSineMapperClass>(m.Clone());
        Assert.Equal((0f, 2f, 0.5f), (clone.Accumulated, clone.VAmp, clone.UPhase));
    }

    [Fact]
    public void StepJumpsWholeStepsAndKeepsTheRemainder()
    {
        var m = new EnbStepMapperClass(Args("UStep=0.25\nVStep=-0.5\nSPS=10"), 0, 0);
        Assert.Equal(10f * 0.001f, m.StepsPerMs);
        var matrix = m.ComputeTextureMatrix(Dx8(250));
        // 2.5 steps: two taken, u = 0.5 (floor 0), v = -1 (floor -1 leaves 0).
        Assert.Equal((0.5f, 0f), (m.U, m.V));
        Assert.Equal(250f - EnbX87.DivI32(2, m.StepsPerMs), m.Accumulated);
        Assert.Equal((0.5f, 0f), (matrix.M13, matrix.M23));
        m.Reset(9);
        Assert.Equal((0f, 0f, 0f, 9u), (m.U, m.V, m.Accumulated, m.Time));
    }

    [Fact]
    public void StepWithClampFixHoldsTheOffsets()
    {
        var m = new EnbStepMapperClass(Args("UStep=0.75\nVStep=-0.75\nSPS=1000\nClampFix=T"), 0, 0);
        m.ComputeTextureMatrix(Dx8(2));
        Assert.Equal((1f, -1f), (m.U, m.V));
    }

    [Fact]
    public void ZigZagRisesForHalfThePeriodAndFallsBack()
    {
        var m = new EnbZigZagMapperClass(Args("UPerSec=1000\nVPerSec=-1000\nPeriod=-1"), 0, 0);
        Assert.Equal((1000f, 500f), (m.Period, m.Half));
        var rising = m.ComputeTextureMatrix(Dx8(400));
        Assert.Equal((400f, -400f), (rising.M13, rising.M23));
        var falling = m.ComputeTextureMatrix(Dx8(700));
        Assert.Equal((300f, -300f), (falling.M13, falling.M23));
        m.ComputeTextureMatrix(Dx8(2100));
        Assert.Equal(100f, m.Accumulated);
        var flat = new EnbZigZagMapperClass(Args("UPerSec=1000"), 0, 0).ComputeTextureMatrix(Dx8(400));
        Assert.Equal(0f, flat.M13);
    }

    [Fact]
    public void TheAttrBytesMakeTheAnimatedMappers()
    {
        var info = new byte[0x20];
        BinaryPrimitives.WriteUInt32LittleEndian(info, 0x70000 | 0x0E00);
        var chunks = ByteFile.Chunk(0x2E, Encoding.ASCII.GetBytes("FPS=20\0"))
            .Concat(ByteFile.Chunk(0x2D, info)).ToArray();
        var loader = new EnbChunkLoadClass(new ByteFile(ByteFile.Container(0x2B, chunks)));
        Assert.True(loader.OpenChunk());
        var vm = new EnbVertexMaterialClass();
        Assert.Equal(0, vm.Load(loader));
        Assert.Equal(50, Assert.IsType<EnbGridMapperClass>(vm.Mappers[0]).Period);
        Assert.IsType<EnbGridClassicEnvironmentMapperClass>(vm.Mappers[1]);
        foreach (var (attr, type) in new (uint, Type)[] { (0x80000, typeof(EnbRotateMapperClass)), (0x90000, typeof(EnbSineMapperClass)),
            (0xA0000, typeof(EnbStepMapperClass)), (0xB0000, typeof(EnbZigZagMapperClass)), (0xF0000, typeof(EnbGridEnvironmentMapperClass)) })
        {
            BinaryPrimitives.WriteUInt32LittleEndian(info, attr);
            var l = new EnbChunkLoadClass(new ByteFile(ByteFile.Container(0x2B, ByteFile.Chunk(0x2D, info))));
            Assert.True(l.OpenChunk());
            var v = new EnbVertexMaterialClass();
            Assert.Equal(0, v.Load(l));
            Assert.IsType(type, v.Mappers[0]);
        }
    }
}
