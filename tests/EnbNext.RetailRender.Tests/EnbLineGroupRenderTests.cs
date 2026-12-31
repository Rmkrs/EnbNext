using System.Buffers.Binary;
using System.Numerics;
using EnbNext.RetailRender;
using Xunit;

namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbLineGroupRenderTests
{
    private static EnbLineGroupClass Group(int mode, int count)
    {
        var g = new EnbLineGroupClass();
        g.SetMode(mode);
        var pos = EnbShareBuffer<Vector3>.MakeZeroed(count);
        var tails = EnbShareBuffer<Vector3>.MakeZeroed(count);
        for (int i = 0; i < count; i++)
        {
            pos[i] = new Vector3(i, 10f, 20f);
            tails[i] = new Vector3(i, 0f, 0f);
        }
        g.SetArrays(pos, tails, default, default, default, default, default, count);
        return g;
    }

    [Fact]
    public void IndicesFollowTheMode()
    {
        var g = Group(0, 2);
        var ib = new ushort[24];
        g.FillIndices(ib);
        Assert.Equal(new ushort[] { 0, 2, 1, 0, 3, 2, 0, 1, 3, 1, 2, 3, 4, 6, 5, 4, 7, 6, 4, 5, 7, 5, 6, 7 }, ib);
        g.SetMode(1);
        var ib1 = new ushort[24];
        g.SetArrays(g.Positions, g.Tails, default, default,
            default, default, default, 1);
        g.FillIndices(ib1);
        Assert.Equal(new ushort[] { 0, 1, 2, 0, 3, 1, 1, 3, 4, 1, 4, 5, 1, 5, 2, 0, 2, 5, 0, 5, 3, 3, 5, 4 }, ib1);
    }

    [Fact]
    public void VerticesSpreadThePointsAlongTheDirections()
    {
        var g = Group(0, 1);
        g.SetDefaultSize(2f);
        g.SetDefaultU(0.25f);
        g.SetDefaultColor(new Vector3(1f, 0f, 0f));
        g.SetDefaultAlpha(1f);
        var vb = new byte[4 * 0x2C];
        Vector3[] dirs = [Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ];
        g.FillVertices(vb, dirs);
        float F(int at) => BinaryPrimitives.ReadSingleLittleEndian(vb.AsSpan(at));
        Assert.Equal(0f, F(0));
        Assert.Equal(1f, F(0x20));
        Assert.Equal(0u, BinaryPrimitives.ReadUInt32LittleEndian(vb.AsSpan(0x18)));
        Assert.Equal(2f, F(0x2C));
        Assert.Equal(10f, F(0x30));
        Assert.Equal(0xFFFF0000u, BinaryPrimitives.ReadUInt32LittleEndian(vb.AsSpan(0x2C + 0x18)));
        Assert.Equal(0.25f, F(0x2C + 0x1C));
        Assert.Equal(0f, F(0x2C + 0x20));
        Assert.Equal(12f, F(0x58 + 4));
        Assert.Equal(22f, F(0x84 + 8));
    }

    [Fact]
    public void ModeOneWritesHeadThenTail()
    {
        var g = Group(1, 1);
        g.SetDefaultSize(1f);
        var vb = new byte[6 * 0x2C];
        g.FillVertices(vb, [Vector3.UnitX, Vector3.UnitX, Vector3.UnitX]);
        float F(int at) => BinaryPrimitives.ReadSingleLittleEndian(vb.AsSpan(at));
        Assert.Equal(10f, F(4));
        Assert.Equal(0f, F(0x20));
        Assert.Equal(0f, F(3 * 0x2C + 4));
        Assert.Equal(1f, F(3 * 0x2C));
        Assert.Equal(1f, F(3 * 0x2C + 0x20));
    }

    [Fact]
    public void DirectionsAreTheThreeStaticAngles()
    {
        Assert.Equal((float)Math.Sin(BitConverter.UInt32BitsToSingle(0x3FC90FDB)), EnbLineGroupClass.Direction0.Y);
        Assert.Equal((float)Math.Cos(BitConverter.UInt32BitsToSingle(0x406A9280)), EnbLineGroupClass.Direction1.X);
        Assert.Equal(0f, EnbLineGroupClass.Direction2.Z);
    }

    [Fact]
    public void DirectionsGoThroughTransformAndView()
    {
        Span<Vector3> dirs = [Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ];
        var t = new EnbMatrix3D { M11 = 1f, M22 = 1f, M33 = 1f };
        EnbLineGroupClass.TransformDirections(dirs, Matrix4x4.Identity, t);
        Assert.Equal(Vector3.UnitX, dirs[0]);
        // A 90 degree turn about z in the transform: x goes to the transform's column, B = identity.
        var r = new EnbMatrix3D { M12 = -1f, M21 = 1f, M33 = 1f };
        dirs[0] = Vector3.UnitX;
        EnbLineGroupClass.TransformDirections(dirs, Matrix4x4.Identity, r);
        Assert.Equal(new Vector3(0f, -1f, 0f), dirs[0]);
    }

    [Fact]
    public void RenderReturnsAtOnceWithoutLines()
    {
        var g = new EnbLineGroupClass();
        uint shader = g.Shader;
        var ri107_18 = default(EnbRenderInfoClass);
        g.Render(ref ri107_18!, new EnbMatrix3D());
        Assert.Equal(shader, g.Shader);
    }
}
