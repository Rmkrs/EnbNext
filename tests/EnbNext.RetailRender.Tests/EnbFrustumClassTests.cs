using System.Numerics;

namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbFrustumClassTests
{
    private static EnbFrustumClass Built()
    {
        var frustum = new EnbFrustumClass();
        frustum.Build(EnbMatrix3D.Identity, new Vector2(-1, -1), new Vector2(1, 1), -1f, -100f);
        return frustum;
    }

    private static EnbAABoxClass Box(float z) => new() { Center = new Vector3(0, 0, z), Extent = new Vector3(0.5f) };

    [Fact]
    public void BoxesAreInsideOutsideOrIntersecting()
    {
        var frustum = Built();
        Assert.Equal(2, frustum.TestBox(Box(-10)));
        Assert.Equal(1, frustum.TestBox(Box(10)));
        Assert.Equal(8, frustum.TestBox(Box(-1)));
        Assert.Equal(1, frustum.TestBox(Box(-200)));
    }

    [Fact]
    public void ConstantsAreRetails()
    {
        Assert.Equal(0x358637BDu, BitConverter.SingleToUInt32Bits(EnbFrustumClass.Epsilon));
        foreach (float v in new[] { 1f, 2f, 16f, 0.25f, 123.456f })
            Assert.Equal(1.0 / Math.Sqrt(v), EnbCollisionMath.InvSqrt(v), 1e-3 / Math.Sqrt(v));
    }

    [Fact]
    public void Plane5LengthSumsXYZ()
    {
        // A vector whose two summation orders differ in the last bit.
        Vector3 v = default;
        float xyz = 0, zyx = 0;
        for (int i = 1; i < 100000 && xyz == zyx; i++)
        {
            v = new Vector3(1f + i * 1e-3f, 0.3f + i * 7e-4f, 1e4f + i * 0.37f);
            xyz = v.X * v.X + v.Y * v.Y + v.Z * v.Z;
            zyx = v.Z * v.Z + v.Y * v.Y + v.X * v.X;
        }
        Assert.NotEqual(xyz, zyx);
        double scale = EnbCollisionMath.InvSqrt(xyz);       // 004481EC..004481FA
        Assert.Equal(new Vector3((float)(scale * v.X), (float)(scale * v.Y), (float)(scale * v.Z)), EnbFrustumClass.Normalize(v));
        Assert.Equal(Vector3.Zero, EnbFrustumClass.Normalize(Vector3.Zero));
    }

    [Fact]
    public void PlaneNormalsAreUnitLength()
    {
        foreach (var plane in Built().Planes)
            Assert.Equal(1f, new Vector3(plane.X, plane.Y, plane.Z).Length(), 5);
    }

    /// <summary>A turned frustum away from the origin: the four corners of each side lie on its plane, the other four behind it.</summary>
    [Fact]
    public void EachPlaneGoesThroughItsFourCorners()
    {
        var turn = Matrix4x4.CreateFromYawPitchRoll(0.7f, -0.4f, 1.1f);
        var frustum = new EnbFrustumClass();
        frustum.Build(new EnbMatrix3D
        {
            M11 = turn.M11, M12 = turn.M21, M13 = turn.M31, M14 = 30, M21 = turn.M12, M22 = turn.M22, M23 = turn.M32, M24 = -50,
            M31 = turn.M13, M32 = turn.M23, M33 = turn.M33, M34 = 70,
        }, new Vector2(-1, -0.75f), new Vector2(1, 0.75f), -2f, -20f);
        int[][] sides = [[0, 1, 2, 3], [0, 1, 4, 5], [0, 2, 4, 6], [2, 3, 6, 7], [1, 3, 5, 7], [4, 5, 6, 7]];
        for (int i = 0; i < 6; i++)
            for (int k = 0; k < 8; k++)
            {
                var plane = frustum.Planes[i];
                float above = Vector3.Dot(new Vector3(plane.X, plane.Y, plane.Z), frustum.Corners[k]) - plane.W;
                if (sides[i].Contains(k)) Assert.Equal(0f, above, 1e-3f);
                else Assert.True(above < -1f, $"plane {i}, corner {k}: {above}");
            }
    }

    private static EnbMatrix3D Turned(Random random)
    {
        var turn = Matrix4x4.CreateFromYawPitchRoll(random.NextSingle() * 6, random.NextSingle() * 6, random.NextSingle() * 6);
        float At() => (random.NextSingle() - 0.5f) * 3000;
        return new EnbMatrix3D
        {
            M11 = turn.M11, M12 = turn.M21, M13 = turn.M31, M14 = At(), M21 = turn.M12, M22 = turn.M22, M23 = turn.M32, M24 = At(),
            M31 = turn.M13, M32 = turn.M23, M33 = turn.M33, M34 = At(),
        };
    }

    /// <summary>008DD7A0's sums as the FPU adds them (raw, rev14a), to the last bit: a sum begins with the first two.</summary>
    [Fact]
    public void TheSumsAreAddedInTheOrderOfTheRaw()
    {
        var random = new Random(7);
        int[] corner = [0, 0, 0, 2, 1, 4], a = [1, 4, 2, 3, 5, 6], b = [3, 5, 6, 7, 7, 7];
        for (int round = 0; round < 300; round++)
        {
            var m = Turned(random);
            var frustum = new EnbFrustumClass();
            frustum.Build(m, new Vector2(-1.1f, -0.7f), new Vector2(1.1f, 0.7f), -1.3f, -977f);
            var own = new EnbFrustumClass();
            own.Build(EnbMatrix3D.Identity, new Vector2(-1.1f, -0.7f), new Vector2(1.1f, 0.7f), -1.3f, -977f);
            for (int i = 0; i < 8; i++)
            {
                var p = own.Corners[i];
                Assert.Equal(new Vector3(((p.Y * m.M12 + p.X * m.M11) + p.Z * m.M13) + m.M14, ((p.X * m.M21 + p.Z * m.M23) + p.Y * m.M22) + m.M24,
                    ((p.X * m.M31 + p.Z * m.M33) + p.Y * m.M32) + m.M34), frustum.Corners[i]);
            }
            for (int i = 0; i < 6; i++)
            {
                Vector3 c = frustum.Corners[corner[i]], e1 = frustum.Corners[a[i]] - c, e2 = frustum.Corners[b[i]] - c;
                var n = new Vector3(e2.Y * e1.Z - e2.Z * e1.Y, e2.Z * e1.X - e1.Z * e2.X, e1.Y * e2.X - e2.Y * e1.X);
                float x = n.X * n.X, y = n.Y * n.Y, z = n.Z * n.Z;
                double scale = EnbCollisionMath.InvSqrt(i == 5 ? (x + y) + z : i == 1 ? (z + y) + x : (x + z) + y);
                n = new Vector3((float)(scale * n.X), (float)(scale * n.Y), (float)(scale * n.Z));
                (x, y, z) = (n.X * c.X, n.Y * c.Y, n.Z * c.Z);
                float d = i switch { 0 or 4 => (z + x) + y, 1 => (z + y) + x, 2 => (y + x) + z, 3 => (y + z) + x, _ => (x + z) + y };
                Assert.Equal(new Vector4(n, d), frustum.Planes[i]);
            }
        }
    }

    /// <summary>008E2000's two sums (raw, rev14e): boxes at a plane, where the last bit decides.</summary>
    [Fact]
    public void ABoxAtAPlaneIsDecidedByTheOrderOfTheRaw()
    {
        var random = new Random(11);
        int near = 0, far = 0;
        for (int round = 0; round < 20000; round++)
        {
            var frustum = new EnbFrustumClass();
            var n = Vector3.Normalize(new(random.NextSingle() - 0.5f, random.NextSingle() - 0.5f, random.NextSingle() - 0.5f));
            var centre = new Vector3(random.NextSingle() - 0.5f, random.NextSingle() - 0.5f, random.NextSingle() - 0.5f) * 3000;
            var e = new Vector3(3, 4, 5);
            var signed = new Vector3(n.X < 0 ? -e.X : e.X, n.Y < 0 ? -e.Y : e.Y, n.Z < 0 ? -e.Z : e.Z);
            Vector3 low = -signed + centre, high = signed + centre;
            // One plane through the box's near or far corner; the others far away.
            for (int i = 0; i < 6; i++) frustum.Planes[i] = new Vector4(0, 0, 1, 1e9f);
            bool atNear = (round & 1) == 0;
            frustum.Planes[2] = new Vector4(n, Vector3.Dot(atNear ? low : high, n));
            float d = frustum.Planes[2].W;
            float s = ((low.Z * n.Z + low.X * n.X) + low.Y * n.Y) - d, t = ((high.Y * n.Y + high.Z * n.Z) + high.X * n.X) - d;
            int expected = EnbFrustumClass.Epsilon < s ? 1 : EnbFrustumClass.Epsilon < t || -EnbFrustumClass.Epsilon <= t ? 8 : 2;
            Assert.Equal(expected, frustum.TestBox(new EnbAABoxClass { Center = centre, Extent = e }));
            if (atNear && expected == 1 != EnbFrustumClass.Epsilon < ((low.Y * n.Y + low.X * n.X) + low.Z * n.Z) - d) near++;
            if (!atNear && t < -EnbFrustumClass.Epsilon != ((high.X * n.X + high.Z * n.Z) + high.Y * n.Y) - d < -EnbFrustumClass.Epsilon) far++;
        }
        Assert.True(near > 0 && far > 0); // boxes that another order decides otherwise are among them
    }

    /// <summary>The box of the corners: a minimum takes what is no number, and what comes after it; a maximum does not.</summary>
    [Fact]
    public void ACornerThatIsNoNumberIsAMinimumAndNoMaximum()
    {
        var frustum = new EnbFrustumClass();
        frustum.Build(EnbMatrix3D.Identity, new Vector2(-1, -1), new Vector2(float.NaN, 1), -1f, -100f); // corners 1, 3, 5 and 7
        Assert.True(float.IsNaN(frustum.Corners[7].X) && !float.IsNaN(frustum.Corners[6].X));
        Assert.True(float.IsNaN(frustum.BoundsMin.X));
        Assert.Equal(100f, frustum.BoundsMax.X);
    }

    /// <summary>008C3B20: +0x2D8 has the rotation row by row.</summary>
    [Fact]
    public void TheCamerasRotationLiesRowByRow()
    {
        var camera = new EnbCameraClass();
        var m = Turned(new Random(3));
        camera.SetTransform(m);
        camera.UpdateProjection();
        Assert.Equal([m.M11, m.M12, m.M13, m.M21, m.M22, m.M23, m.M31, m.M32, m.M33], camera.Rotation);
    }

    [Fact]
    public void CornersAreAtTheTwoDepths()
    {
        var frustum = Built();
        for (int i = 0; i < 4; i++) Assert.Equal(-1f, frustum.Corners[i].Z);
        for (int i = 4; i < 8; i++) Assert.Equal(-100f, frustum.Corners[i].Z);
        Assert.Equal(new Vector3(-100, -100, -100), frustum.BoundsMin);
        Assert.Equal(new Vector3(100, 100, -1), frustum.BoundsMax);
    }
}
