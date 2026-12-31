using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using EnbNext.DrawTrace;

namespace EnbNext.RetailRender.Tests.DrawTrace;

[Collection("RetailRenderStatics")]
public sealed class NewPathStaticMeshesTests
{
    // The mesh of the static-meshes fixture (EnbR4W3dRenderResourceTests.BuildResolvedResource(shaderId: 0)): its full
    // W3D name, three vertices, one triangle and the W3D shader {depth LEQUAL, depth write, dst ZERO, src ONE, gradient
    // MODULATE, texturing, post-detail colour 2} packed as ShaderClass. The model is loaded from FixtureFile().
    private const uint FixtureShader = 3 | 0x8 | 0x10 | (1u << 10) | (1u << 14) | 0x10000 | (2u << 20);
    private static readonly Vector2[] FixtureUVs = [new(0.10f, 0.20f), new(0.50f, 0.75f), new(0.90f, 1.25f)];

    private static byte[] Words(params uint[] values)
    {
        var bytes = new byte[values.Length * 4];
        for (int i = 0; i < values.Length; i++) BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(i * 4), values[i]);
        return bytes;
    }

    private static byte[] Floats(params float[] values)
    {
        var bytes = new byte[values.Length * 4];
        for (int i = 0; i < values.Length; i++) BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(i * 4), values[i]);
        return bytes;
    }

    // The stored v of a W3D UV: 009BC8F0 loads 1 - v.
    private static float StoredV(float v) => 1f - v;

    /// <summary>The fixture mesh as a W3D file: one 0x00 mesh container (0x1F header, 0x02 vertices, 0x03 normals, 0x20
    /// triangles, 0x28 material info, 0x29 shader, 0x38 pass with a 0x3A shader id and a 0x48 stage holding a 0x4A UV
    /// set). Attributes 0x2000 (two-sided) make PostLoad 009BCC40 clear the shader's 0x80000, as the fixture's shader
    /// has no cull bit.</summary>
    internal static byte[] FixtureFile()
    {
        var header = new byte[0x74];
        void Put(int word, uint value) => BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(word * 4), value);
        void PutF(int word, float value) => BinaryPrimitives.WriteSingleLittleEndian(header.AsSpan(word * 4), value);
        Put(0, 0x40002);
        Put(1, 0x2000);
        Encoding.ASCII.GetBytes("SHIPMESH").CopyTo(header, 8);
        Encoding.ASCII.GetBytes("SHIPROOT").CopyTo(header, 24);
        Put(10, 1);
        Put(11, 3);
        PutF(0x16, 1); PutF(0x17, 1); PutF(0x18, 1);
        PutF(0x19, 0.5f); PutF(0x1A, 0.5f); PutF(0x1B, 0.5f);
        PutF(0x1C, 0.8660254f);
        // W3dShaderStruct: depth compare 3, depth mask 1, dest blend 0, primary gradient 1, secondary 0, src blend 1,
        // texturing 1, post-detail colour 2 (009957E0 builds FixtureShader from 0x8441B).
        var shader = new byte[16];
        shader[0] = 3; shader[1] = 1; shader[5] = 1; shader[7] = 1; shader[8] = 1; shader[9] = 2;
        var uv = new float[6];
        for (int i = 0; i < 3; i++) { uv[i * 2] = FixtureUVs[i].X; uv[i * 2 + 1] = StoredV(FixtureUVs[i].Y); }
        return ByteFile.Container(0x00,
        [
            .. ByteFile.Chunk(0x1F, header),
            .. ByteFile.Chunk(0x02, Floats(1, 0, 0, 0, 1, 0, 0, 0, 1)),
            .. ByteFile.Chunk(0x03, Floats(1, 0, 0, 0, 1, 0, 0, 0, 1)),
            .. ByteFile.Chunk(0x20, [.. Words(0, 1, 2, 0), .. Floats(0, 0, 0, 0)]),
            .. ByteFile.Chunk(0x28, Words(1, 0, 1, 0)),
            .. ByteFile.Chunk(0x29, shader),
            .. ByteFile.Container(0x38,
                [.. ByteFile.Chunk(0x3A, Words(0)), .. ByteFile.Container(0x48, ByteFile.Chunk(0x4A, Floats(uv)))]),
        ]);
    }

    private static EnbMeshClass[] LoadFixture(int count)
    {
        var factory = new TestFileFactory();
        factory.Files["shiproot.w3d"] = new ByteFile(FixtureFile());
        var manager = new EnbW3DAssetManager { FileFactory = factory };
        manager.Load3DAssets("shiproot.w3d");
        return Enumerable.Range(0, count).Select(_ => (EnbMeshClass)manager.CreateRenderObj("SHIPROOT.SHIPMESH")!).ToArray();
    }

    // An object's world: its orientation and position, then the scale of the base asset.
    private static Matrix4x4 World(Vector3 position, float scale, Quaternion orientation)
    {
        var rigid = Matrix4x4.CreateFromQuaternion(orientation);
        rigid.Translation = position;
        return Matrix4x4.CreateScale(scale) * rigid;
    }

    [Fact]
    public void NewPathMatchesTheGolden()
    {
        var device = new RecordingDX8Device();
        var renderer = new EnbMeshRenderer(new EnbDX8Wrapper(device) { Caps = TestCaps.Make() });
        var meshes = LoadFixture(3);
        var objects = new (ulong Identity, Vector3 Position, float Scale, EnbMeshClass Mesh)[]
        {
            (1, new Vector3(100, 200, 300), 1f, meshes[0]),
            (2, new Vector3(-50, 0, 10), 2f, meshes[1]),
            (3, new Vector3(0, 0, -400), .5f, meshes[2]),
        };
        var recorder = new NewPathDrawTraceRecorder(device, renderer);
        for (int frame = 0; frame < 4; frame++)
        {
            recorder.BeginFrame(frame);
            var camera = new EnbCameraClass { ZFar = 5000f };
            var eye = EnbMatrix3D.Identity; eye.M34 = 1000f;
            camera.SetTransform(eye);
            var info = new EnbRenderInfoClass(camera);
            foreach (var (identity, position, scale, mesh) in objects)
            {
                // Object 1 moves +1 X per frame; object 3 turns 30 degrees about Z per frame.
                var place = identity == 1 ? position + new Vector3(frame, 0, 0) : position;
                var turn = identity == 3 ? Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 6 * frame) : Quaternion.Identity;
                mesh.SetTransform(NewPathDrawTraceRecorder.FromD3D(World(place, scale, turn)));
                recorder.Object(mesh, identity);
                mesh.Render(ref info, renderer, staticSortAdmission: true);
            }
            recorder.Flush();
        }
        DrawTraceGolden.AssertMatches(recorder.Result("static-meshes"));
    }

    [Fact]
    public void TheLoadedModelIsTheFixture()
    {
        var meshes = LoadFixture(3);
        var model = meshes[0].Model!;
        Assert.Same(model, meshes[1].Model);
        Assert.Same(model, meshes[2].Model);
        Assert.Equal("SHIPROOT.SHIPMESH", model.Name);
        Assert.Equal(new ushort[] { 0, 1, 2 }, model.PolygonIndices.ToArray());
        Assert.Equal([new(1, 0, 0), new(0, 1, 0), new(0, 0, 1)], model.Positions.ToArray());
        Assert.Equal([Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ], model.Normals.ToArray());
        // PostLoad's 009BCE00 (asset manager +0x4075 on): a one-pass model gets the per-pass fog bits 0093B3C0 (depth
        // compare 1, no dest blend: 0x100 set, 0x200 cleared).
        Assert.Equal((FixtureShader & ~0x200u) | 0x100, model.CurrentMaterial.Shaders[0]);
        var uvs = model.CurrentMaterial.UVArrays[model.CurrentMaterial.UVSetIndex[0]]!;
        for (int i = 0; i < 3; i++)
        {
            Assert.Equal(FixtureUVs[i].X, uvs[i].X);
            // v loads as 1 - stored v in float (009BC8F0), as retail's load does: 1 - 0.8f is one ulp below 0.20f.
            Assert.Equal(1f - StoredV(FixtureUVs[i].Y), uvs[i].Y);
            Assert.Equal(FixtureUVs[i].Y, uvs[i].Y, 1e-6f);
        }
        Assert.Equal((Vector3.Zero, Vector3.One, new Vector3(0.5f), 0.8660254f), (model.BoxMin, model.BoxMax, model.SphereCenter, model.SphereRadius));
    }
}
