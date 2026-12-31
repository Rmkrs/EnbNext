using System.Buffers.Binary;
using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>RingRenderObjClass 0x1E: the constructors 00910B20 / 00910DD0 / 00911190, the LOD meshes 00913730 /
/// 00913610 and the tiling step of 00911B30, the channel 00913F00, the animation step 00912680, the bounds, scale and
/// LOD slots, Obj_Look_At 008C2780 and the colour and vertices of 009116C0, on hand-computed values. The LOD tables
/// are process statics built once; these tests only read them or use their own mesh.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbRingRenderObjTests
{
    private static EnbRingRenderObjClass Make(Vector3 center = default, Vector3? extent = null)
        => new(new EnbW3dRingHeader { Name = "RING", Center = center, Extent = extent ?? new Vector3(1f, 1f, 1f), TextureName = "" });

    [Fact]
    public void Constructor_defaults_and_class_id()
    {
        var r = Make(new Vector3(1f, 2f, 3f), new Vector3(2f, 2f, 2f));
        Assert.Equal(0x1E, r.GetClassId());
        Assert.Equal("RING", r.GetName());
        Assert.Equal(new Vector3(0.75f, 0.75f, 0.75f), r.Color);
        Assert.Equal(1f, r.Alpha);
        Assert.Equal(new Vector2(0.5f, 0.5f), r.InnerRadius);
        Assert.Equal(new Vector2(1f, 1f), r.OuterRadius);
        Assert.Equal(5, r.TextureTiling);
        Assert.Equal(20, r.GetLodLevel());
        Assert.Equal(0x15, r.GetLodCount());
        Assert.False(r.Animating);
        Assert.Equal(0u, r.Flags);
        Assert.Equal(EnbSphereRenderObjClass.PresetShaderC01190, r.Shader);
        Assert.Equal(new Vector3(1f, 2f, 3f), r.CachedBox.Center);
        Assert.Equal(new Vector3(2f, 2f, 2f), r.CachedBox.Extent);
        Assert.Equal(0.25f, r.Material!.GetOpacity());
        Assert.Equal(new Vector3(1f, 1f, 1f), r.Material.GetEmissive());
        // level k has 10 + 2 (k - 1) segments and twice that many faces.
        Assert.Equal(20f, EnbRingRenderObjClass.LodCosts[1]);
        Assert.Equal(96f, EnbRingRenderObjClass.LodCosts[20]);
        Assert.Equal(96, r.GetNumPolys());
        Assert.Equal(96f, r.GetCost());
        Assert.Equal(float.MaxValue, r.Values[0]);
        Assert.Equal(-1f, r.Values[21]);
        float c = 20f;
        Assert.Equal((1f - 0.5f / (c * c)) * 1f / c, r.Values[1]);
        Assert.Equal(r.Values[20], r.GetValue());
        Assert.Equal(-1f, r.GetPostIncrementValue());

        var copy = (EnbRingRenderObjClass)r.Clone();
        Assert.Equal("RING", copy.GetName());
        Assert.Equal(new Vector3(2f, 2f, 2f), copy.ObjExtent);
        Assert.Equal(r.CachedBox.Center, copy.CachedBox.Center);
        Assert.NotSame(r.Material, copy.Material);
    }

    [Fact]
    public void Lod_mesh_level_one_layout()
    {
        Make();
        var m = EnbRingRenderObjClass.LodMeshes[1];
        Assert.Equal(10, m.Segments);
        Assert.Equal(22, m.VertexCount);
        Assert.Equal(20, m.FaceCount);
        Assert.Equal(1f, m.Size);
        Assert.Equal(new Vector2(0f, 1f), m.Circle[0]);
        // FCHS of sin(0): -0.0.
        Assert.True(float.IsNegative(m.Circle[0].X));
        Assert.Equal(m.Circle[0], m.Circle[1]);
        Assert.Equal(new Vector3(0f, 0f, 1f), m.Normals[5]);
        float step = BitConverter.UInt32BitsToSingle(0x40C90FDB) / 10f;
        float a = 0f + step;
        Assert.Equal(new Vector2(-(float)Math.Sin(a), (float)Math.Cos(a)), m.Circle[2]);
        Assert.Equal(new ushort[] { 0, 1, 2, 1, 2, 3 }, m.Faces[..6]);
        Assert.Equal(new ushort[] { 19, 20, 21 }, m.Faces[57..60]);
    }

    [Fact]
    public void Mesh_scale_and_tiling()
    {
        var m = new EnbRingMeshClass();
        m.Generate(1f, 4);
        Assert.Equal(new Vector2(0f, 0f), m.UVs[2]);
        Assert.Equal(new Vector2(0f, 1f), m.UVs[3]);
        m.ScaleTo(new Vector2(0.5f, 0.25f), new Vector2(2f, 3f));
        Assert.Equal(new Vector3(m.Circle[2].X * 0.5f, m.Circle[2].Y * 0.25f, 0f), m.Positions[2]);
        Assert.Equal(new Vector3(m.Circle[3].X * 2f, m.Circle[3].Y * 3f, 0f), m.Positions[3]);
        Assert.Equal(new Vector2(0.5f, 0.25f), m.InnerRadius);
        // unchanged radii: nothing rewritten.
        m.Positions[2] = default;
        m.ScaleTo(new Vector2(0.5f, 0.25f), new Vector2(2f, 3f));
        Assert.Equal(default, m.Positions[2]);
        m.ApplyTiling(2);
        Assert.Equal(2, m.TextureTiling);
        Assert.Equal(new Vector2(0.5f, 0f), m.UVs[2]);
        Assert.Equal(new Vector2(2f, 1f), m.UVs[9]);
    }

    [Fact]
    public void Vec2_channel_interpolates()
    {
        var c = new EnbPrimitiveChannel<EnbPrimitiveVec2Key>();
        c.Add(new(new Vector2(0f, 4f), 0f));
        c.Add(new(new Vector2(4f, 0f), 2f));
        c.Add(new(new Vector2(8f, 8f), 4f));
        Assert.Equal(new Vector2(1f, 3f), EnbRingRenderObjClass.Evaluate(c, 0.5f));
        Assert.Equal(0, c.LastIndex);
        Assert.Equal(new Vector2(6f, 4f), EnbRingRenderObjClass.Evaluate(c, 3f));
        Assert.Equal(1, c.LastIndex);
        Assert.Equal(new Vector2(8f, 8f), EnbRingRenderObjClass.Evaluate(c, 4f));
    }

    [Fact]
    public void Animate_outer_scale_sets_the_extent()
    {
        var r = Make();
        r.SetVisible(true);
        r.SetHidden(false);
        r.SetAnimationHidden(false);
        Assert.True(r.Animating);
        r.OuterScaleChannel.Add(new(new Vector2(2f, 3f), 0f));
        r.InnerScaleChannel.Add(new(new Vector2(4f, 5f), 0f));
        r.Animate();
        Assert.Equal(1f, r.Time);
        Assert.Equal(new Vector2(2f, 3f), r.OuterScale);
        Assert.Equal(new Vector2(4f, 5f), r.InnerScale);
        Assert.Equal(new Vector3(2f, 3f, 0f), r.ObjExtent);
        Assert.Equal(MathF.Sqrt(13f), r.Sphere.Radius);
        r.SetHidden(true);
        Assert.False(r.Animating);
        Assert.Equal(0f, r.Time);
    }

    [Fact]
    public void Bounds_scale_and_lod_slots()
    {
        var r = Make(new Vector3(1f, 0f, 0f), new Vector3(3f, 4f, 0f));
        var sphere = new EnbSphereClass();
        r.GetObjectSphere(ref sphere);
        Assert.Equal(5f, sphere.Radius);
        r.SetPosition(new Vector3(10f, 20f, 30f));
        Assert.Equal(new Vector3(11f, 20f, 30f), r.CachedBox.Center);

        r.InnerScaleChannel.Add(new(new Vector2(1f, 2f), 0f));
        r.Scale(1f);
        Assert.Equal(new Vector2(1f, 1f), r.InnerScale);
        r.Scale(2f);
        Assert.Equal(new Vector2(2f, 2f), r.OuterScale);
        Assert.Equal(new Vector2(2f, 4f), r.InnerScaleChannel.Keys[0].Value);
        r.Scale(1f, 3f, 100f);
        Assert.Equal(new Vector2(2f, 6f), r.InnerScale);
        Assert.Equal(new Vector2(2f, 12f), r.InnerScaleChannel.Keys[0].Value);

        r.SetLodLevel(42);
        Assert.Equal(20, r.GetLodLevel());
        r.IncrementLod();
        Assert.Equal(20, r.GetLodLevel());
        r.SetLodLevel(-3);
        r.DecrementLod();
        Assert.Equal(0, r.GetLodLevel());
        r.SetLodBias(-1f);
        Assert.Equal(0f, r.LodBias);

        var values = new float[22];
        var costs = new float[21];
        r.SetLodBias(2f);
        Assert.Equal(0, r.CalculateCostValueArrays(3f, values, costs));
        float c = 20f;
        Assert.Equal((1f - 0.5f / (c * c)) * 3f * 2f / c, values[1]);
        Assert.Equal(-1f, values[21]);
        Assert.Equal(96f, costs[20]);
    }

    [Fact]
    public void Look_at_along_x()
    {
        var m = EnbRingRenderObjClass.ObjLookAt(new Vector3(5f, 6f, 7f), new Vector3(6f, 6f, 7f));
        float r = EnbCollisionMath.InvSqrt(1f);
        Assert.Equal(new[] { 0f, 0f, -r, 5f }, new[] { m.M11, m.M12, m.M13, m.M14 });
        Assert.Equal(new[] { -1f, 0f, 0f, 6f }, new[] { m.M21, m.M22, m.M23, m.M24 });
        Assert.Equal(new[] { 0f, r, 0f, 7f }, new[] { m.M31, m.M32, m.M33, m.M34 });
        // straight up: the yaw falls back to (0, 1).
        var u = EnbRingRenderObjClass.ObjLookAt(default, new Vector3(0f, 0f, 2f));
        float r2 = EnbCollisionMath.InvSqrt(4f);
        float sinP = r2 * 2f;
        Assert.Equal(-sinP, u.M12);
        Assert.True(u.M13 == 0f && float.IsNegative(u.M13));
        Assert.Equal(-sinP, u.M33);
        Assert.Equal(0f, u.M32);
    }

    [Fact]
    public void Colour_packing_and_vertices()
    {
        // 0.5 * 255 = 127.5 chops to 127; additive: alpha * colour and an alpha byte of 255.
        Assert.Equal(0x7F7F7F7Fu, EnbRingRenderObjClass.PackColor(new Vector3(0.5f, 0.5f, 0.5f), 0.5f, false));
        Assert.Equal(0xFF3F7F00u | 0x1Fu, EnbRingRenderObjClass.PackColor(new Vector3(0.5f, 1f, 0.25f), 0.5f, true));
        var m = new EnbRingMeshClass();
        m.Generate(1f, 2);
        m.ApplyTiling(1);
        var buf = new byte[m.VertexCount * 0x2C];
        EnbRingRenderObjClass.WriteVertices(buf, m, 0x11223344u, true);
        Assert.Equal(0x11223344u, BinaryPrimitives.ReadUInt32LittleEndian(buf.AsSpan(0x2C + 0x18)));
        Assert.Equal(1f, BinaryPrimitives.ReadSingleLittleEndian(buf.AsSpan(0x2C + 0x20)));
        Assert.Equal(1f, BinaryPrimitives.ReadSingleLittleEndian(buf.AsSpan(0x2C + 0x14)));
        Assert.Equal(0.5f, BinaryPrimitives.ReadSingleLittleEndian(buf.AsSpan(2 * 0x2C + 0x1C)));
    }
}
