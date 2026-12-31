using System.Numerics;

namespace EnbNext.RetailRender.Tests;

// 0097A230 reads WW3D's camera, sorting renderer and skip byte, process globals as in retail.
[Collection("RetailRenderStatics")]
public sealed class EnbCategoryTailTests
{
    private static EnbMeshModelClass Triangle(uint extraBits = 0)
    {
        var model = new EnbMeshModelClass
        {
            VertexCount = 3, PolygonCount = 1, PolygonIndices = [0, 1, 2],
            Positions = [Vector3.Zero, Vector3.UnitX, Vector3.UnitY], Normals = [Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ],
            BoxMin = Vector3.Zero, BoxMax = new Vector3(1, 1, 0), SphereCenter = new Vector3(0.5f, 0.5f, 0), SphereRadius = 0.75f,
        };
        model.Bits |= (EnbMeshModelBits)extraBits;
        model.CurrentMaterial.UVArrays[0] = [Vector2.Zero, Vector2.UnitX, Vector2.UnitY];
        return model;
    }

    private sealed class Scene : IDisposable
    {
        public readonly RecordingDX8Device Device = new();
        public readonly EnbMeshRenderer Renderer;
        public readonly EnbCameraClass Camera = new();
        public EnbRenderInfoClass Info;

        public Scene()
        {
            Renderer = new EnbMeshRenderer(new EnbDX8Wrapper(Device) { Caps = TestCaps.Make() });
            Info = new EnbRenderInfoClass(Camera);
            EnbWW3D.CurrentCamera = Camera;
            EnbWW3D.SortingRenderer = new EnbSortingRenderer();
            EnbWW3D.SkipFlaggedMeshes = false;
        }

        public EnbMeshClass Draw(EnbMeshModelClass model, Vector3 position, Action<EnbMeshClass>? setup = null)
        {
            var mesh = new EnbMeshClass { Model = model };
            mesh.SetPosition(position);
            setup?.Invoke(mesh);
            mesh.Render(ref Info, Renderer, false);
            Renderer.Flush();
            return mesh;
        }

        public int Draws => Device.Calls.Count(c => c.StartsWith("DrawIndexedPrimitive", StringComparison.Ordinal));

        public Matrix4x4 LastWorld()
        {
            int n = -1;
            foreach (var call in Device.Calls)
                if (call.StartsWith("SetTransform", StringComparison.Ordinal)) { n++; if (call == "SetTransform 100") last = n; }
            return Device.Transforms[last];
        }

        private int last = -1;

        public void Dispose()
        {
            EnbWW3D.CurrentCamera = null;
            EnbWW3D.SortingRenderer = null;
            EnbWW3D.SkipFlaggedMeshes = false;
        }
    }

    [Fact]
    public void ASortedModelGoesToTheSortingListInsteadOfDrawing()
    {
        using var scene = new Scene();
        scene.Renderer.TriangleSorting = true;
        var model = Triangle((uint)EnbMeshModelBits.Sort);
        var mesh = scene.Draw(model, new Vector3(0, 0, -10));
        Assert.Equal(0, scene.Draws);
        var node = EnbWW3D.SortingRenderer!.List.Head!;
        var record = Assert.Single(model.Ranges().Items());
        Assert.Equal(((ushort)record.IndexStart, (ushort)1, (ushort)record.MinVertex, (ushort)record.VertexSpan),
            (node.StartIndex, node.PolygonCount, node.MinIndex, node.VertexCount));
        Assert.Equal(mesh.GetBoundingSphere(), node.Sphere);
    }

    [Fact]
    public void TheBaseVertexIsTheMeshs()
    {
        using var scene = new Scene();
        scene.Draw(Triangle(), new Vector3(0, 0, -10), mesh => mesh.BaseVertex = 5);
        Assert.Equal(1, scene.Draws);
        // Flush 0097AF40 ends with 00924EC0(0, 0), so the base is read from the device bind before the draw.
        int draw = scene.Device.Calls.FindIndex(c => c.StartsWith("DrawIndexedPrimitive", StringComparison.Ordinal));
        Assert.Equal("SetIndices 5", scene.Device.Calls.Take(draw).Last(c => c.StartsWith("SetIndices", StringComparison.Ordinal)));
    }

    [Fact]
    public void TheSkipByteAndTheMeshFlagTogetherSkipTheDraw()
    {
        using var scene = new Scene();
        EnbWW3D.SkipFlaggedMeshes = true;
        var model = Triangle();
        scene.Draw(model, new Vector3(0, 0, -10), mesh => mesh.SkipWhenFlagged = true);
        Assert.Equal(0, scene.Draws);
        Assert.Null(Assert.Single(model.Ranges().Items()).Category.TaskHead);
        scene.Draw(model, new Vector3(0, 0, -10));
        Assert.Equal(1, scene.Draws);
    }

    [Fact]
    public void AModelFacingTheCameraLooksFromItsPositionAtTheCamera()
    {
        using var scene = new Scene();
        scene.Draw(Triangle(0x800), new Vector3(0, 0, -10));
        // 008C29B0((0, 0, -10), (0, 0, 0)): straight up the z axis, so the first rotation is the identity and the second
        // turns x into -z; the D3D world is that 3x4 with its rows as columns.
        var expected = new Matrix4x4(0, 0, 1, 0, 0, 1, 0, 0, -1, 0, 0, 0, 0, 0, -10, 1);
        Assert.Equal(expected, scene.LastWorld());
    }

    [Fact]
    public void AModelAlongTheCameraAxisUsesTheAxisAsItsTarget()
    {
        using var scene = new Scene();
        // The default camera's transform is the identity: its axis column (M13, M23, M33) is +z.
        scene.Draw(Triangle(0x200), new Vector3(0, 0, -10));
        var expected = new Matrix4x4(0, 0, 1, 0, 0, 1, 0, 0, -1, 0, 0, 0, 0, 0, -10, 1);
        Assert.Equal(expected, scene.LastWorld());
    }

    [Fact]
    public void BuildTransformBetweenPointsTurnsXTowardsTheTarget()
    {
        var m = EnbMatrix3D.BuildTransformBetweenPoints(new Vector3(1, 2, 3), new Vector3(1, 3, 3), 0f);
        // dx 0, dy 1: cy 0, sy 1; len = lxy = 1: c 1, s 0.
        Assert.Equal((0f, -1f, 0f, 1f), (m.M11, m.M12, m.M13, m.M14));
        Assert.Equal((1f, 0f, 0f, 2f), (m.M21, m.M22, m.M23, m.M24));
        Assert.Equal((0f, 0f, 1f, 3f), (m.M31, m.M32, m.M33, m.M34));
        var same = EnbMatrix3D.BuildTransformBetweenPoints(new Vector3(4, 5, 6), new Vector3(4, 5, 6), 0f);
        Assert.Equal(EnbMatrix3D.Identity with { M14 = 4, M24 = 5, M34 = 6 }, same);
    }
}
