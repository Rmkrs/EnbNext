using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>The ShatterPlanes polygon primitives 009AC240 / 009AC340 / 009AC750 / 009AF0C0 / 009AC7D0 /
/// 009AC3F0.</summary>
public sealed class EnbShatterPolygonTests
{
    private static EnbShatterVertex Vertex(float x, float y, float z, int passes)
    {
        var v = new EnbShatterVertex { Position = new Vector3(x, y, z), Normal = new Vector3(0f, 1f, 0f), PassCount = passes };
        for (int k = 0; k < 4; k++)
        {
            v.ColourA[k] = 0x10u + (uint)k;
            v.ColourB[k] = 0x20u + (uint)k;
            v.UV[2 * k] = new Vector2(k, x);
            v.UV[2 * k + 1] = new Vector2(y, k);
        }
        return v;
    }

    [Fact]
    public void ResetWritesTheRetailDefaults()
    {
        var v = Vertex(1f, 2f, 3f, 2);
        EnbShatterMeshBuilder.ResetVertex(ref v);
        Assert.Equal(Vector3.Zero, v.Position);
        Assert.Equal(new Vector3(0f, 0f, 1f), v.Normal);
        Assert.Equal(0, v.PassCount);
        for (int k = 0; k < 4; k++)
        {
            Assert.Equal(0xFFFFFFFFu, v.ColourA[k]);
            Assert.Equal(0xFFFFFFFFu, v.ColourB[k]);
            Assert.Equal(Vector2.Zero, v.UV[2 * k]);
            Assert.Equal(Vector2.Zero, v.UV[2 * k + 1]);
        }
    }

    [Fact]
    public void CopyTakesOnlyTheSourcePasses()
    {
        var source = Vertex(1f, 2f, 3f, 1);
        var target = new EnbShatterVertex();
        EnbShatterMeshBuilder.ResetVertex(ref target);
        EnbShatterMeshBuilder.CopyVertex(ref target, ref source);
        Assert.Equal(source.Position, target.Position);
        Assert.Equal(1, target.PassCount);
        Assert.Equal(0x10u, target.ColourA[0]);
        Assert.Equal(0x20u, target.ColourB[0]);
        Assert.Equal(source.UV[1], target.UV[1]);
        Assert.Equal(0xFFFFFFFFu, target.ColourA[1]);
        Assert.Equal(Vector2.Zero, target.UV[2]);
    }

    [Fact]
    public void PolygonCopyTakesCountPlaneAndVertices()
    {
        var source = new EnbShatterPolygon { Field0 = 7, VertexCount = 2, Plane = new Vector4(1f, 2f, 3f, 4f) };
        source.Vertices[0] = Vertex(1f, 0f, 0f, 1);
        source.Vertices[1] = Vertex(0f, 1f, 0f, 1);
        source.Vertices[2] = Vertex(9f, 9f, 9f, 1);
        var target = new EnbShatterPolygon();
        EnbShatterMeshBuilder.CopyPolygon(ref target, ref source);
        Assert.Equal(7, target.Field0);
        Assert.Equal(2, target.VertexCount);
        Assert.Equal(source.Plane, target.Plane);
        Assert.Equal(new Vector3(0f, 1f, 0f), target.Vertices[1].Position);
        Assert.Equal(Vector3.Zero, target.Vertices[2].Position);
    }

    [Fact]
    public void GrowTakesAQuarterAtLeastFourAtLeastTheMinimum()
    {
        var piece = new EnbHeapSimpleDynVec<EnbShatterPolygon>();
        Assert.True(EnbShatterMeshBuilder.GrowPiece(ref piece, 0));
        Assert.Equal(4, piece.Capacity);
        // A new slot is constructed (009AEC60): white colours, which a copy with fewer passes leaves standing.
        Assert.Equal((0, 0xFFFFFFFFu, 0xFFFFFFFFu, 1f, 1f), (piece[3].VertexCount, piece[3].Vertices[23].ColourA[3], piece[3].Vertices[0].ColourB[0],
            piece[3].Vertices[23].Normal.Z, piece[3].Plane.Z));
        piece.Resize(40);
        EnbShatterMeshBuilder.GrowPiece(ref piece, 0);
        Assert.Equal(50, piece.Capacity);
        EnbShatterMeshBuilder.GrowPiece(ref piece, 80);
        Assert.Equal(80, piece.Capacity);
        piece.Free();
    }

    [Fact]
    public void FitPlaneIsTheNewellNormalAndTheCentroidDistance()
    {
        var p = new EnbShatterPolygon { VertexCount = 3 };
        p.Vertices[0] = Vertex(0f, 0f, 2f, 0);
        p.Vertices[1] = Vertex(1f, 0f, 2f, 0);
        p.Vertices[2] = Vertex(0f, 1f, 2f, 0);
        EnbShatterMeshBuilder.FitPlane(ref p);
        Assert.Equal(new Vector4(0f, 0f, 1f, 2f), p.Plane);
    }

    [Fact]
    public void FitPlaneKeepsTheX87Order()
    {
        var p = new EnbShatterPolygon { VertexCount = 3 };
        p.Vertices[0] = Vertex(0.3f, 1.7f, 2.9f, 0);
        p.Vertices[1] = Vertex(5.1f, -0.7f, 1.3f, 0);
        p.Vertices[2] = Vertex(-2.2f, 4.4f, 0.1f, 0);
        EnbShatterMeshBuilder.FitPlane(ref p);
        float a = 0f, b = 0f, c = 0f, sx = 0f, sy = 0f, sz = 0f;
        for (int i = 0; i < 3; i++)
        {
            var v = p.Vertices[i].Position;
            var n = p.Vertices[(i + 1) % 3].Position;
            a += (v.Z + n.Z) * (v.Y - n.Y);
            b += (v.Z - n.Z) * (v.X + n.X);
            c += (v.X - n.X) * (n.Y + v.Y);
            sx += v.X; sy += v.Y; sz += v.Z;
        }
        float length = MathF.Sqrt((c * c + b * b) + a * a);
        float nx = a / length, ny = b / length, nz = c / length;
        float d = (nx * (sx / 3f) + nz * (sz / 3f)) + ny * (sy / 3f);
        Assert.Equal(BitConverter.SingleToInt32Bits(nx), BitConverter.SingleToInt32Bits(p.Plane.X));
        Assert.Equal(BitConverter.SingleToInt32Bits(nz), BitConverter.SingleToInt32Bits(p.Plane.Z));
        Assert.Equal(BitConverter.SingleToInt32Bits(d), BitConverter.SingleToInt32Bits(p.Plane.W));
    }

    [Fact]
    public void LerpMixesPositionNormalAndUVsButNotColours()
    {
        var a = Vertex(0f, 0f, 0f, 1);
        var b = Vertex(4f, 2f, 0f, 2);
        b.Normal = new Vector3(1f, 0f, 0f);
        var result = new EnbShatterVertex();
        EnbShatterMeshBuilder.ResetVertex(ref result);
        EnbShatterMeshBuilder.LerpVertex(ref a, ref b, 0.5f, ref result);
        Assert.Equal(1, result.PassCount);
        Assert.Equal(new Vector3(2f, 1f, 0f), result.Position);
        float f = EnbCollisionMath.InvSqrt(0.5f);
        Assert.Equal(new Vector3(f * 0.5f, f * 0.5f, 0f), result.Normal);
        Assert.Equal(new Vector2(0f, 2f), result.UV[0]);
        Assert.Equal(new Vector2(1f, 0f), result.UV[1]);
        Assert.Equal(Vector2.Zero, result.UV[2]);
        Assert.Equal(0xFFFFFFFFu, result.ColourA[0]);
    }

    [Fact]
    public void LerpLeavesAZeroNormalUnscaled()
    {
        var a = Vertex(0f, 0f, 0f, 0);
        var b = Vertex(1f, 0f, 0f, 0);
        a.Normal = Vector3.Zero;
        b.Normal = Vector3.Zero;
        var result = new EnbShatterVertex();
        EnbShatterMeshBuilder.LerpVertex(ref a, ref b, 0.25f, ref result);
        Assert.Equal(Vector3.Zero, result.Normal);
        Assert.Equal(0.25f, result.Position.X);
    }
}
