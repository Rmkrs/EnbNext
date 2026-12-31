using System.Buffers.Binary;
using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>SphereRenderObjClass 0x1D: the constructors 0090B470 / 0090B740 / 0090BB00, the LOD meshes 0090E8E0 / 0090E640,
/// the channels 00910020 / 0090FAC0 / 0090ADF0, the animation step 0090D6E0, the bounds, the scale and LOD slots, the
/// static-sort level 0093CE90 / 0093CE00 and the matrices and vertices of 0090C4D0 / 0090C0F0, on hand-computed values. The
/// LOD tables are process statics built once; these tests only read them.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbSphereRenderObjTests
{
    private static EnbSphereRenderObjClass Make(Vector3 center = default, Vector3? extent = null)
        => new(new EnbW3dSphereHeader { Name = "SPHERE", Center = center, Extent = extent ?? new Vector3(1f, 1f, 1f), TextureName = "" });

    [Fact]
    public void Constructor_defaults_and_class_id()
    {
        var s = Make(new Vector3(1f, 2f, 3f), new Vector3(2f, 2f, 2f));
        Assert.Equal(0x1D, s.GetClassId());
        Assert.Equal("SPHERE", s.GetName());
        Assert.Equal(new Vector3(0.75f, 0.75f, 0.75f), s.Color);
        Assert.Equal(1f, s.Alpha);
        Assert.Equal(10, s.GetLodLevel());
        Assert.Equal(0xB, s.GetLodCount());
        Assert.True(s.Animating);
        Assert.Equal(1u, s.Flags);
        Assert.Equal(EnbSphereRenderObjClass.PresetShaderC01190, s.Shader);
        Assert.Equal(new Vector3(1f, 2f, 3f), s.CachedBox.Center);
        Assert.Equal(0.25f, s.Material!.GetOpacity());
        Assert.Equal(new Vector3(1f, 1f, 1f), s.Material.GetEmissive());
        Assert.True(s.Material.Lighting);
        // level k has 7 + k - 1 slices and stacks: 2 * n * n faces.
        Assert.Equal(98f, EnbSphereRenderObjClass.LodCosts[1]);
        Assert.Equal(512f, EnbSphereRenderObjClass.LodCosts[10]);
        Assert.Equal(512, s.GetNumPolys());
        Assert.Equal(512f, s.GetCost());
        Assert.Equal(float.MaxValue, s.Values[0]);
        Assert.Equal(-1f, s.Values[11]);
        float c = 98f;
        Assert.Equal((1f - 0.5f / (c * c)) * 1f / c, s.Values[1]);
        Assert.Equal(s.Values[10], s.GetValue());
        Assert.Equal(-1f, s.GetPostIncrementValue());
    }

    [Fact]
    public void Lod_mesh_level_one_layout()
    {
        Make();
        var m = EnbSphereRenderObjClass.LodMeshes[1];
        Assert.Equal(7, m.Slices);
        Assert.Equal(7, m.Stacks);
        Assert.Equal(58, m.VertexCount);
        Assert.Equal(98, m.FaceCount);
        Assert.Equal(new Vector3(0f, 0f, 1f), m.Positions[0]);
        Assert.Equal(new Vector2(0.5f, 0f), m.UVs[0]);
        Assert.Equal(-1f, m.Positions[57].Z);
        Assert.Equal(new Vector2(0.5f, 1f), m.UVs[57]);
        // vertex 1: stack 0 (v = 1/8), slice 0: (-0, -sin(pi/8), cos(pi/8)).
        Assert.Equal(0f, m.Positions[1].X);
        Assert.Equal(-0.38268343, m.Positions[1].Y, 1e-6);
        Assert.Equal(0.92387953, m.Positions[1].Z, 1e-6);
        Assert.Equal(new Vector2(0f, 0.125f), m.UVs[1]);
        Assert.Equal(1f, m.Positions[1].Length(), 1e-5);
        Assert.Equal(1f, m.Normals[1].Length(), 1e-5);
        // strips: row 0 is 9, 1, 10, 2, ...; the first face (9, 1, 10), the second (1, 2, 10).
        Assert.Equal(new ushort[] { 9, 1, 10, 1, 2, 10 }, m.Faces[..6]);
        // the fans after the 6 * 14 strip faces: (0, 2, 1) and, from the last vertex down, (57, 55, 56).
        Assert.Equal(new ushort[] { 0, 2, 1 }, m.Faces[(84 * 3)..(84 * 3 + 3)]);
        Assert.Equal(new ushort[] { 57, 55, 56 }, m.Faces[(91 * 3)..(91 * 3 + 3)]);
        Assert.Equal(16, m.StripLength);
        Assert.Equal(6, m.StripCount);
        Assert.Equal(9, m.FanLength);
    }

    [Fact]
    public void Direction_colours_from_the_identity_rotation()
    {
        var m = new EnbSphereMeshClass();
        m.Generate(1f, 7, 7);
        // identity rotation: the axis (1, 0, 0); f = |n.x * intensity|; not inverse -> alpha 1 - f.
        m.UpdateColors(new EnbSphereVector(Quaternion.Identity, 1f), false, false, true);
        Assert.Equal(new Vector4(1f, 1f, 1f, 1f), m.Colors[0]);
        float f = MathF.Abs(m.Normals[3].X * 1f);
        Assert.Equal(new Vector4(1f, 1f, 1f, 1f - f), m.Colors[3]);
        m.UpdateColors(new EnbSphereVector(Quaternion.Identity, 1f), true, true, false);
        Assert.Equal(new Vector4(f, f, f, 0f), m.Colors[3]);
        // +0x39 is never written (0): the same inputs without alpha mode compare equal, so the alpha-mode colours stay.
        m.UpdateColors(new EnbSphereVector(Quaternion.Identity, 1f), true, false, false);
        Assert.Equal(new Vector4(f, f, f, 0f), m.Colors[3]);
        // unchanged inputs (w is not compared): nothing rewritten.
        m.Colors[3] = default;
        m.UpdateColors(new EnbSphereVector(new Quaternion(0f, 0f, 0f, 5f), 1f), true, false, false);
        Assert.Equal(default, m.Colors[3]);
        // intensity 4 clamps to 1.
        m.UpdateColors(new EnbSphereVector(Quaternion.Identity, 400f), true, false, false);
        Assert.Equal(new Vector4(1f, 1f, 1f, 1f), m.Colors[3]);
    }

    [Fact]
    public void Channels_interpolate_and_keep_the_last_index()
    {
        var a = new EnbPrimitiveChannel<EnbPrimitiveFloatKey>();
        a.Add(new(0f, 0f));
        a.Add(new(10f, 1f));
        a.Add(new(20f, 3f));
        Assert.Equal(5f, EnbSphereRenderObjClass.Evaluate(a, 0.5f));
        Assert.Equal(0, a.LastIndex);
        Assert.Equal(15f, EnbSphereRenderObjClass.Evaluate(a, 2f));
        Assert.Equal(1, a.LastIndex);
        Assert.Equal(20f, EnbSphereRenderObjClass.Evaluate(a, 3f));
        Assert.Equal(1, a.LastIndex);
        Assert.Equal(2.5f, EnbSphereRenderObjClass.Evaluate(a, 0.25f));
        Assert.Equal(0, a.LastIndex);

        var v = new EnbPrimitiveChannel<EnbPrimitiveVec3Key>();
        v.Add(new(new Vector3(0f, 2f, 4f), 0f));
        v.Add(new(new Vector3(4f, 2f, 0f), 2f));
        Assert.Equal(new Vector3(1f, 2f, 3f), EnbSphereRenderObjClass.Evaluate(v, 0.5f));
        Assert.Equal(new Vector3(4f, 2f, 0f), EnbSphereRenderObjClass.Evaluate(v, 5f));

        var d = new EnbPrimitiveChannel<EnbPrimitiveVectorKey>();
        d.Add(new(new EnbSphereVector(Quaternion.Identity, 0f), 0f));
        d.Add(new(new EnbSphereVector(Quaternion.Identity, 2f), 1f));
        var r = EnbSphereRenderObjClass.Evaluate(d, 0.5f);
        Assert.Equal(1f, r.Intensity);
        Assert.Equal(1f, r.Rotation.W, 1e-6);
    }

    [Fact]
    public void Animate_with_no_duration_samples_time_one()
    {
        var s = Make();
        s.AlphaChannel.Add(new(0f, 0f));
        s.AlphaChannel.Add(new(0.5f, 2f));
        s.ScaleChannel.Add(new(new Vector3(2f, 2f, 2f), 0f));
        s.Animate();
        Assert.Equal(1f, s.Time);
        Assert.Equal(0.25f, s.Alpha);
        Assert.Equal(new Vector3(2f, 2f, 2f), s.ScaleFactor);
        Assert.Equal(new Vector3(2f, 2f, 2f), s.Box.Extent);
        Assert.Equal(MathF.Sqrt(12f), s.Sphere.Radius);
        // not animating: nothing.
        s.Animating = false;
        s.Time = 0.5f;
        s.Animate();
        Assert.Equal(0.5f, s.Time);
    }

    [Fact]
    public void Visibility_setters_drive_the_animating_state()
    {
        var s = Make();
        s.SetVisible(true);
        s.SetHidden(false);
        s.SetAnimationHidden(false);
        s.Time = 0.7f;
        s.SetHidden(true);
        Assert.False(s.Animating);
        Assert.Equal(0f, s.Time);
        s.SetHidden(false);
        Assert.True(s.Animating);
    }

    [Fact]
    public void Bounds_scale_and_lod_slots()
    {
        var s = Make(new Vector3(1f, 0f, 0f), new Vector3(3f, 4f, 0f));
        var sphere = new EnbSphereClass();
        s.GetObjectSphere(ref sphere);
        Assert.Equal(5f, sphere.Radius);
        Assert.Equal(new Vector3(1f, 0f, 0f), sphere.Center);
        s.SetPosition(new Vector3(10f, 20f, 30f));
        Assert.Equal(new Vector3(11f, 20f, 30f), s.CachedBox.Center);
        s.UpdateCachedBoundingVolumes();
        Assert.Equal(new Vector3(11f, 20f, 30f), s.Sphere.Center);
        Assert.Equal(5f, s.Sphere.Radius);

        s.ScaleChannel.Add(new(new Vector3(1f, 2f, 3f), 0f));
        s.Scale(1f);
        Assert.Equal(new Vector3(1f, 1f, 1f), s.ScaleFactor);
        s.Scale(2f);
        Assert.Equal(new Vector3(2f, 2f, 2f), s.ScaleFactor);
        Assert.Equal(new Vector3(2f, 4f, 6f), s.ScaleChannel.Keys[0].Value);
        s.Scale(1f, 2f, 3f);
        Assert.Equal(new Vector3(2f, 4f, 6f), s.ScaleFactor);

        s.SetLodLevel(42);
        Assert.Equal(10, s.GetLodLevel());
        s.IncrementLod();
        Assert.Equal(10, s.GetLodLevel());
        s.SetLodLevel(-3);
        s.DecrementLod();
        Assert.Equal(0, s.GetLodLevel());
        Assert.Equal(0, s.GetNumPolys());
        s.SetLodBias(-1f);
        Assert.Equal(0f, s.LodBias);

        var values = new float[12];
        var costs = new float[11];
        s.SetLodBias(2f);
        Assert.Equal(0, s.CalculateCostValueArrays(3f, values, costs));
        float c = 98f;
        Assert.Equal((1f - 0.5f / (c * c)) * 3f * 2f / c, values[1]);
        Assert.Equal(BitConverter.UInt32BitsToSingle(0x358637BD), costs[0]);
        Assert.Equal(512f, costs[10]);
    }

    [Fact]
    public void Clone_copies_the_assigned_members()
    {
        var s = Make(new Vector3(1f, 2f, 3f));
        s.Color = new Vector3(0.1f, 0.2f, 0.3f);
        s.Duration = 4f;
        s.Flags = 7;
        s.Shader = 0x1234;
        s.LodBias = 3f;
        s.ColorChannel.Add(new(new Vector3(1f, 0f, 0f), 0f));
        s.ColorChannel.LastIndex = 0;
        var c = Assert.IsType<EnbSphereRenderObjClass>(s.Clone());
        Assert.Equal("SPHERE", c.GetName());
        Assert.Equal(s.Color, c.Color);
        Assert.Equal(4f, c.Duration);
        Assert.Equal(7u, c.Flags);
        Assert.Equal(0x1234u, c.Shader);
        Assert.Equal(1f, c.LodBias);
        Assert.Equal(10, c.LodLevel);
        Assert.Single(c.ColorChannel.Keys.Entries.ToArray());
        Assert.Equal(new Vector3(1f, 2f, 3f), c.ObjCenter);
        Assert.NotSame(s.Material, c.Material);
    }

    [Fact]
    public void Static_sort_levels()
    {
        Assert.Equal(0, EnbSphereRenderObjClass.StaticSortLevel(0));
        Assert.Equal(0, EnbSphereRenderObjClass.StaticSortLevel(0x40000));
        Assert.Equal(0, EnbSphereRenderObjClass.StaticSortLevel(0x40000 | 0x8000 | 0xA0));
        Assert.Equal(10, EnbSphereRenderObjClass.StaticSortLevel(0x4000 | 0x20));
        Assert.Equal(15, EnbSphereRenderObjClass.StaticSortLevel(0x4000 | 0x60));
        Assert.Equal(20, EnbSphereRenderObjClass.StaticSortLevel(0x8000 | 0x20));
        Assert.Equal(20, EnbSphereRenderObjClass.StaticSortLevel(0x40000 | 0x20));
    }

    [Fact]
    public void World_and_camera_aligned_view()
    {
        var t = new EnbMatrix3D { M11 = 1f, M22 = 1f, M33 = 1f, M14 = 5f, M24 = 6f, M34 = 7f };
        var w = EnbSphereRenderObjClass.ScaledWorld(t, 2f, 3f, 4f);
        Assert.Equal(new Matrix4x4(2f, 0f, 0f, 0f, 0f, 3f, 0f, 0f, 0f, 0f, 4f, 0f, 5f, 6f, 7f, 1f), w);
        var view = Matrix4x4.CreateTranslation(1f, 1f, 1f);
        var v = EnbSphereRenderObjClass.CameraAlignedView(view, new Vector3(1f, 2f, 3f), 2f, 3f, 4f);
        Assert.Equal(new Matrix4x4(0f, 0f, 2f, 0f, 3f, 0f, 0f, 0f, 0f, 4f, 0f, 0f, 2f, 3f, 4f, 1f), v);
    }

    [Fact]
    public void Vertices_pack_the_colour_under_chop()
    {
        var m = new EnbSphereMeshClass();
        m.Generate(1f, 7, 7);
        m.Colors[0] = new Vector4(1f, 0f, 0f, 0.5f);
        var buf = new byte[m.VertexCount * 0x2C];
        EnbSphereRenderObjClass.WriteVertices(buf, m, true, true);
        Assert.Equal(0x7FFF0000u, BinaryPrimitives.ReadUInt32LittleEndian(buf.AsSpan(0x18)));
        Assert.Equal(1f, BinaryPrimitives.ReadSingleLittleEndian(buf.AsSpan(8)));
        Assert.Equal(0.5f, BinaryPrimitives.ReadSingleLittleEndian(buf.AsSpan(0x1C)));
        EnbSphereRenderObjClass.WriteVertices(buf, m, false, false);
        Assert.Equal(0xFFFFFFFFu, BinaryPrimitives.ReadUInt32LittleEndian(buf.AsSpan(0x18)));
    }
}
