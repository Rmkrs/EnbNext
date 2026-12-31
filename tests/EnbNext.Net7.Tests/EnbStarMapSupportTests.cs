using System.Numerics;
using EnbNext.Engine;
using EnbNext.Rendering.OpenGL;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>What the galaxy map looks at (galaxy_map_focal_point.cpp) and the two bars of the star map (starmap_pip_support.cpp). The expected numbers of a turn are worked out here with doubles
/// from the matrices the raw multiplies.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbStarMapSupportTests : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _reportBefore = EnbRetailReport.DiagnosticManager;
    private readonly List<(uint Text, uint File, int Line)> _told = [];

    public EnbStarMapSupportTests() => EnbRetailReport.DiagnosticManager = (_, _, file, line, _, text) => _told.Add((text.Address, file, line));

    public void Dispose() => EnbRetailReport.DiagnosticManager = _reportBefore;

    private static EnbGalaxyMapFocalPoint Point() => new() { Place00 = EnbMatrix3D.Identity, Distance30 = 10f, Nearest34 = 2f, Farthest38 = 30f };

    private static void Near(EnbMatrix3D expected, EnbMatrix3D actual, float by = 2e-6f)
    {
        float[] a = Rows(expected), b = Rows(actual);
        for (int i = 0; i < 12; i++) Assert.True(Math.Abs(a[i] - b[i]) <= by, $"{i}: {a[i]} and {b[i]}");
    }

    private static float[] Rows(in EnbMatrix3D m) => [m.M11, m.M12, m.M13, m.M14, m.M21, m.M22, m.M23, m.M24, m.M31, m.M32, m.M33, m.M34];

    // Rows of a rotation, the translation kept 0.
    private static EnbMatrix3D Of(double[,] r) => new()
    {
        M11 = (float)r[0, 0], M12 = (float)r[0, 1], M13 = (float)r[0, 2],
        M21 = (float)r[1, 0], M22 = (float)r[1, 1], M23 = (float)r[1, 2],
        M31 = (float)r[2, 0], M32 = (float)r[2, 1], M33 = (float)r[2, 2],
    };

    private static double[,] Times(double[,] a, double[,] b)
    {
        var r = new double[3, 3];
        for (int i = 0; i < 3; i++)
            for (int j = 0; j < 3; j++)
                for (int k = 0; k < 3; k++) r[i, j] += a[i, k] * b[k, j];
        return r;
    }

    private static double[,] AboutZ(double a) => new[,] { { Math.Cos(a), -Math.Sin(a), 0 }, { Math.Sin(a), Math.Cos(a), 0 }, { 0, 0, 1 } };
    private static double[,] AboutY(double a) => new[,] { { Math.Cos(a), 0, Math.Sin(a) }, { 0, 1, 0 }, { -Math.Sin(a), 0, Math.Cos(a) } };
    private static double[,] AboutX(double a) => new[,] { { 1, 0, 0 }, { 0, Math.Cos(a), -Math.Sin(a) }, { 0, Math.Sin(a), Math.Cos(a) } };

    [Fact]
    public void TheCameraIsBehindThePlace()
    {
        var point = Point();
        point.Place00 = Of(AboutX(0.5));
        (point.Place00.M14, point.Place00.M24, point.Place00.M34) = (3f, 4f, 5f);
        var camera = new EnbCameraClass();
        point.Apply(camera);
        var at = camera.Transform;
        Assert.Equal((3f, point.Place00.M23 * 10f + 4f, point.Place00.M33 * 10f + 5f), (at.M14, at.M24, at.M34));
        Assert.Equal((point.Place00.M22, point.Place00.M32), (at.M22, at.M32));
        Assert.Equal((3f, 10f), (point.Place00.M14, point.Distance30)); // itself unchanged
        camera.ReleaseRef();
        point.Apply(null);
        Assert.Equal([(0x00B78CB0u, 0x00B9E8F4u, 0x55)], _told);
    }

    [Fact]
    public void ItMovesWithTheMouseAndStaysOnTheMap()
    {
        var point = Point();
        point.Place00.M34 = 9f;
        point.Move(new Vector2(0.5f, 0.25f), new Vector2(-100f, -100f), new Vector2(100f, 100f));
        Assert.Equal((5f, -2.5f, 0f), (point.Place00.M14, point.Place00.M24, point.Place00.M34));

        // Turned by a quarter: its first column is the map's y.
        point.Place00 = Of(AboutZ(Math.PI / 2));
        point.Move(new Vector2(0.5f, 0.25f), new Vector2(-100f, -100f), new Vector2(100f, 100f));
        Assert.Equal((2.5f, 5f), (point.Place00.M14, point.Place00.M24), Close);

        point = Point();
        point.Move(new Vector2(-9f, 9f), new Vector2(-20f, -30f), new Vector2(40f, 50f));
        Assert.Equal((-20f, -30f), (point.Place00.M14, point.Place00.M24));
        point.Move(new Vector2(99f, -99f), new Vector2(-20f, -30f), new Vector2(40f, 50f));
        Assert.Equal((50f, 50f), (point.Place00.M14, point.Place00.M24)); // x too against the most of y
        point.Move(new Vector2(float.NaN, float.NaN), new Vector2(-20f, -30f), new Vector2(40f, 50f));
        Assert.Equal((-20f, -30f, 0f), (point.Place00.M14, point.Place00.M24, point.Place00.M34));
    }

    private static bool Close((float, float) a, (float, float) b) => Math.Abs(a.Item1 - b.Item1) < 1e-5f && Math.Abs(a.Item2 - b.Item2) < 1e-5f;

    [Fact]
    public void ItTurnsAndIsHeld()
    {
        const double degrees = 50.0 * Math.PI / 180.0;
        var point = Point();
        point.Turn(new Vector2(0.4f, 0.6f));
        Near(Of(Times(AboutZ(0.4 * degrees), AboutX(0.6 * degrees))), point.Place00);
        point.Turn(new Vector2(-0.1f, 0.2f));
        Near(Of(Times(AboutZ(0.3 * degrees), AboutX(0.8 * degrees))), point.Place00);

        // The tilt goes from 0 to 1 and no further.
        point = Point();
        point.Turn(new Vector2(0f, 2f));
        Near(Of(AboutX(1.0)), point.Place00);
        point.Turn(new Vector2(0f, -3f));
        Near(Of(AboutX(0.0)), point.Place00);
        // And the heading from -1 to 1.
        point.Turn(new Vector2(1.5f, 0f));
        Near(Of(AboutZ(1.0)), point.Place00);
        point.Turn(new Vector2(-1.3f, 0f)); // in two steps: one that passes a quarter turns the sign of its second row, and the tilt is then held too
        point.Turn(new Vector2(-1.3f, 0f));
        Near(Of(AboutZ(-1.0)), point.Place00);

        // One that leans, as only a file could make it, is brought upright.
        foreach (double lean in new[] { 1.4, -1.4 })
        {
            point.Place00 = Of(AboutY(lean));
            point.Turn(Vector2.Zero);
            Near(Of(AboutY(Math.Sign(lean))), point.Place00);
        }
    }

    /// <summary>The edges to the last bit of a float: the tilt is let be from 0 to 1, the lean and the heading from -1 to 1. The tangent of 1 lies between two floats.</summary>
    [Fact]
    public void WhatIsHeldBeginsAtTheEdgeItself()
    {
        const double edge = 1.5574077246549022; // tan(1)
        static bool Changes(EnbMatrix3D m)
        {
            var point = new EnbGalaxyMapFocalPoint { Place00 = m };
            point.Turn(Vector2.Zero);
            return !Rows(m).SequenceEqual(Rows(point.Place00));
        }

        float x = (float)edge;
        for (int i = 0; i < 4; i++) x = MathF.BitDecrement(x);
        int beyond = 0;
        for (int i = 0; i < 9; i++, x = MathF.BitIncrement(x))
        {
            bool over = x > edge;
            if (over) beyond++;
            Assert.Equal((x, over), (x, Changes(EnbMatrix3D.Identity with { M32 = x })));
            foreach (float side in new[] { x, -x })
            {
                Assert.Equal((side, over), (side, Changes(EnbMatrix3D.Identity with { M13 = side })));
                Assert.Equal((side, over), (side, Changes(EnbMatrix3D.Identity with { M21 = side })));
            }
        }
        Assert.InRange(beyond, 3, 6);
        // Level: 0 stays, also the one below it, and the least that is less does not.
        Assert.False(Changes(EnbMatrix3D.Identity));
        Assert.False(Changes(EnbMatrix3D.Identity with { M32 = -0f }));
        Assert.False(Changes(EnbMatrix3D.Identity with { M32 = 1e-30f }));
        Assert.True(Changes(EnbMatrix3D.Identity with { M32 = -1e-30f }));

        // What is held comes to the edge, from near and from far.
        foreach (double angle in new[] { 1.001, 1.3 })
        {
            var point = Point();
            point.Place00 = Of(AboutX(angle));
            point.Turn(Vector2.Zero);
            Near(Of(AboutX(1.0)), point.Place00);
            foreach (int side in new[] { 1, -1 })
            {
                point.Place00 = Of(AboutZ(side * angle));
                point.Turn(Vector2.Zero);
                Near(Of(AboutZ(side)), point.Place00);
            }
        }
        var level = Point();
        level.Place00 = Of(AboutX(-0.001));
        level.Turn(Vector2.Zero);
        Near(EnbMatrix3D.Identity, level.Place00);
    }

    /// <summary>00551270: the first and the third column of each row, a * cos - c * sin and a * sin + c * cos.</summary>
    [Fact]
    public void ATurnAroundYLeavesTheSecondColumnAndThePlace()
    {
        foreach (float angle in new[] { 0.7f, -2.5f })
        {
            var m = new EnbMatrix3D { M11 = 1f, M12 = 2f, M13 = 3f, M14 = 4f, M21 = -5f, M22 = 6f, M23 = 7f, M24 = 8f, M31 = 9f, M32 = 10f, M33 = -11f, M34 = 12f };
            var before = m;
            EnbMatrix3D.ApplyRotationC(ref m, angle);
            double cos = Math.Cos(angle), sin = Math.Sin(angle);
            float A(float a, float c) => (float)(a * cos - c * sin);
            float C(float a, float c) => (float)(a * sin + c * cos);
            Near(new EnbMatrix3D
            {
                M11 = A(1f, 3f), M12 = 2f, M13 = C(1f, 3f), M14 = 4f,
                M21 = A(-5f, 7f), M22 = 6f, M23 = C(-5f, 7f), M24 = 8f,
                M31 = A(9f, -11f), M32 = 10f, M33 = C(9f, -11f), M34 = 12f,
            }, m);
            Assert.Equal((before.M12, before.M22, before.M32, before.M14, before.M24, before.M34), (m.M12, m.M22, m.M32, m.M14, m.M24, m.M34));
        }
    }

    [Fact]
    public void ItComesNearerFasterFromClose()
    {
        var point = Point();
        point.Zoom(0.5f);
        Assert.Equal(10f - (1f / 10f + 1f) * 0.5f * 10f, point.Distance30);
        (point.Distance30, point.Nearest34) = (0.5f, 0.1f);
        point.Zoom(0.25f);
        Assert.Equal(0.25f, point.Distance30); // (1 / 1 + 1) * 0.25 * 0.5
        point.Zoom(1f);
        Assert.Equal(0.1f, point.Distance30);
        point.Zoom(-1000f);
        Assert.Equal(30f, point.Distance30);
        point.Zoom(float.NaN);
        Assert.Equal(0.1f, point.Distance30);
    }

    [Fact]
    public void ItGoesFromOneToTheOther()
    {
        var from = Point();
        var to = Point();
        to.Place00 = Of(Times(AboutZ(0.8), AboutX(0.6)));
        (to.Place00.M14, to.Place00.M24, to.Place00.M34, to.Distance30) = (10f, -20f, 5f, 20f);
        var now = new EnbGalaxyMapFocalPoint { Nearest34 = 7f, Farthest38 = 8f };
        now.Between(from, to, 0f);
        Near(from.Place00, now.Place00);
        now.Between(from, to, 1f);
        Near(to.Place00, now.Place00, 4e-6f);
        now.Between(from, to, 0.25f);
        Assert.Equal((2.5f, -5f, 1.25f, 12.5f, 7f, 8f), (now.Place00.M14, now.Place00.M24, now.Place00.M34, now.Distance30, now.Nearest34, now.Farthest38));
        // A quarter of the way round one axis: four of them make the whole turn.
        var quarter = now.Place00;
        (quarter.M14, quarter.M24, quarter.M34) = (0f, 0f, 0f);
        var twice = EnbMatrix3D.Multiply(quarter, quarter);
        var whole = to.Place00;
        (whole.M14, whole.M24, whole.M34) = (0f, 0f, 0f);
        Near(whole, EnbMatrix3D.Multiply(twice, twice), 1e-5f);

        // The same rotation written the other way round takes the short way, and two that are the same do not divide by 0.
        var q = Quaternion.Normalize(new Quaternion(0.1f, 0.2f, 0.3f, 0.9f));
        Assert.Equal(q, EnbMatrix3D.Interpolate(q, q, 0.5f), (a, b) => (a - b).Length() < 1e-6f);
        Assert.Equal(q, EnbMatrix3D.Interpolate(q, -q, 0.5f), (a, b) => (a - b).Length() < 1e-6f);
        Assert.Equal(Quaternion.Identity, EnbMatrix3D.Interpolate(Quaternion.Identity, Quaternion.Identity, 0.5f)); // the cosine is 1 here, and there is no angle to divide by
        // 0.04 apart: still along the arc, where the straight line between them would be 2e-4 too short.
        var near = Quaternion.CreateFromAxisAngle(Vector3.UnitX, 0.08f);
        Assert.Equal(1f, EnbMatrix3D.Interpolate(Quaternion.Identity, near, 0.5f).Length(), 1e-6f);
        var next = Quaternion.Normalize(new Quaternion(0.1005f, 0.2f, 0.3f, 0.9f));
        Assert.Equal((q + next) * 0.5f, EnbMatrix3D.Interpolate(q, next, 0.5f), (a, b) => (a - b).Length() < 1e-6f);
    }

    [Fact]
    public void ABarShowsWhichPartOfTheMapIsSeen()
    {
        var bar = new EnbStarMapLineRenderObj();
        Assert.Equal((MathF.Sqrt(3f), 2f, new Vector4(0.8f), 1f, 6), (bar.Length, bar.Width, bar.Color, bar.Size114, bar.GetClassId()));
        bar.SetRange(new Vector2(-100f, 80f), 50f);
        bar.SetPart(200f, 50f, 100f, true); // a quarter from the half on: 25 before it, 12.5 long
        var place = bar.Transform;
        Assert.Equal((12.5f, -75f, 79f, 0f), (bar.Length, place.M14, place.M24, place.M34));
        Assert.Equal((1f, 0f, 0f), (place.M11, place.M21, place.M31));
        bar.SetPart(200f, 50f, 100f, false);
        place = bar.Transform;
        Assert.Equal((12.5f, -99f, 55f, 0f), (bar.Length, place.M14, place.M24, place.M34));
        Assert.Equal((0f, -1f, 0f), (place.M11, place.M21, place.M31));
        Assert.Equal(12.5f, bar.Corners[7].X, 1e-4f);

        bar.SetPart(100f, 300f, 0f, true); // never more than all of it
        Assert.Equal((50f, -100f), (bar.Length, bar.Transform.M14));
        bar.SetPart(100f, float.NaN, 0f, true);
        Assert.Equal(50f, bar.Length);
        bar.SetPart(100f, 0f, 200f, true); // nothing: a thousandth, at the end
        Assert.Equal((0.001f, -50f), (bar.Length, bar.Transform.M14));
        Assert.Empty(_told);
        bar.SetPart(0f, 1f, 1f, true);
        bar.SetPart(float.NaN, 1f, 1f, false);
        Assert.Equal((0.001f, -50f), (bar.Length, bar.Transform.M14));
        Assert.Equal([(0x00B9F798u, 0x00B9F758u, 0xA2), (0x00B9F798u, 0x00B9F758u, 0xA2)], _told);

        // Let go while a scene has it: told.
        _told.Clear();
        bar.ReleaseRef();
        Assert.Empty(_told);
        var scene = new EnbSimpleSceneClass();
        bar = new EnbStarMapLineRenderObj { Scene = scene };
        bar.ReleaseRef();
        Assert.Equal([(0x00B9F748u, 0x00B9F758u, 0x97)], _told);
        scene.ReleaseRef();
    }

    [Fact]
    public void NothingIsMadeInAFrame()
    {
        var bar = new EnbStarMapLineRenderObj();
        var camera = new EnbCameraClass();
        var point = Point();
        var from = Point();
        var to = Point();
        to.Place00 = Of(Times(AboutZ(0.8), AboutX(0.6)));
        var savedAssets = EnbW3DAssetManager.Instance;
        var device = new EnbOpenGlDX8Device(new EnbGlApi(new(EnbGlProfileType.OpenGLES, 3, 0), EnbOpenGlDX8NoAllocationTests.Resolve), 10, 11, 12, 13, 14, 15, texTransformLocation: 20, texGenLocation: 21, texGenStateLocation: 22);
        EnbDynamicVBAccess.ReleaseGlobalBuffers();
        EnbDynamicIBAccess.ReleaseGlobalBuffers();
        EnbVertexMaterialPresets.Init();
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = new EnbDX8Wrapper(device) { Caps = EnbNext.RetailRender.Tests.TestCaps.Make() } };
        var rinfo = new EnbRenderInfoClass();
        void Frame()
        {
            point.Turn(new Vector2(0.01f, 0.02f));
            point.Move(new Vector2(0.01f, 0.02f), new Vector2(-9f, -9f), new Vector2(9f, 9f));
            point.Zoom(0.01f);
            point.Between(from, to, 0.3f);
            point.Apply(camera);
            bar.SetPart(100f, 30f, 20f, true);
            bar.Render(ref rinfo);
        }
        Frame();
        try { EnbNext.RetailRender.Tests.EnbAllocations.None(1000, Frame); }
        finally
        {
            EnbW3DAssetManager.Instance = savedAssets;
            EnbVertexMaterialPresets.Release();
            EnbDynamicVBAccess.ReleaseGlobalBuffers();
            EnbDynamicIBAccess.ReleaseGlobalBuffers();
        }
        bar.ReleaseRef();
        camera.ReleaseRef();
    }
}
