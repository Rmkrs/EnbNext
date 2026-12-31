using System.Numerics;
using System.Runtime.CompilerServices;

namespace EnbNext.RetailRender.Tests;

/// <summary>The ShatterPlanes slicing of a mesh 009AD930 with 009ADF30 / 009ADF70 and its 009AE070
/// call.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbShatterMeshSliceTests : IDisposable
{
    public void Dispose() => Clear();

    private static void Clear()
    {
        foreach (ref var piece in EnbShatterMeshBuilder.Pieces.AsSpan()) piece.Count = 0;
        for (int i = 0; i < EnbShatterMeshBuilder.Elements.Count; i++) EnbShatterMeshBuilder.Elements[i] = null;
        EnbShatterMeshBuilder.Elements.Count = 0;
        for (int i = 0; i < EnbShatterMeshBuilder.Planes.Count; i++) EnbShatterMeshBuilder.Planes[i] = null;
        EnbShatterMeshBuilder.Planes.Count = 0;
    }

    // One leaf node: everything in front (distance far behind the model) goes to piece 6.
    private static void OneLeafTree()
    {
        var n = (EnbShatterPlaneNode)RuntimeHelpers.GetUninitializedObject(typeof(EnbShatterPlaneNode));
        n.Normal = new Vector3(0f, 0f, 1f);
        n.Distance = -1000f;
        n.FrontLeaf = 6;
        n.BackLeaf = 7;
        EnbShatterMeshBuilder.Planes.Add(n);
    }

    private static EnbMeshClass Mesh(out EnbMeshModelClass model)
    {
        model = new EnbMeshModelClass();
        model.PolygonCount = 1;
        model.VertexCount = 3;
        model.PolygonIndices = [2, 0, 1];
        model.Positions = [new(0f, 0f, 0f), new(1f, 0f, 0f), new(0f, 1f, 0f)];
        model.Normals = [new(0f, 0f, 1f), new(0f, 1f, 0f), new(1f, 0f, 0f)];
        model.SphereRadius = 2.5f;
        var d = model.CurrentMaterial;
        d.PassCount = 1;
        d.VertexMaterials.Store(0, new EnbVertexMaterialClass());
        d.DiffuseColors = [0xFF000001u, 0xFF000002u, 0xFF000003u];
        d.DiffuseColorSource[0] = 1;
        d.UVArrays[1] = [new(0.1f, 0.2f), new(0.3f, 0.4f), new(0.5f, 0.6f)];
        d.UVSetIndex[0] = 1;
        d.UVSetIndex[1] = -1;
        var mesh = new EnbMeshClass { Model = model };
        var t = EnbMatrix3D.Identity;
        mesh.SetTransform(in t);
        return mesh;
    }

    [Fact]
    public void ColourGettersFollowTheSources()
    {
        var d = new EnbMaterialDescription { DiffuseColors = [1u], SpecularColors = [2u] };
        d.DiffuseColorSource[0] = 2;
        d.IlluminationColorSource[1] = 1;
        d.IlluminationColorSource[2] = 3;
        Assert.True(d.SpecularColors == EnbShatterMeshBuilder.ColourArrayA(d, 0));
        Assert.True(EnbShatterMeshBuilder.ColourArrayA(d, 1).IsNull);
        Assert.True(d.DiffuseColors == EnbShatterMeshBuilder.ColourArrayB(d, 1));
        Assert.True(EnbShatterMeshBuilder.ColourArrayB(d, 2).IsNull);
    }

    [Fact]
    public void ATriangleGoesThroughTheTreeIntoOneElement()
    {
        Clear();
        OneLeafTree();
        var mesh = Mesh(out var model);
        EnbShatterMeshBuilder.ShatterMesh(mesh, new Vector3(0f, 0f, 10f), new Vector3(1f, 1f, -1f));

        var piece = EnbShatterMeshBuilder.Pieces[6];
        Assert.Equal(1, piece.Count);
        Assert.Equal(0, EnbShatterMeshBuilder.Pieces[7].Count);
        ref var polygon = ref piece[0];
        Assert.Equal(3, polygon.VertexCount);
        // Corner 0 is index 2: its colour, UV pair (set 1) and normal; stage 1 has no set (reset 0).
        Assert.Equal(1, polygon.Vertices[0].PassCount);
        Assert.Equal(0xFF000003u, polygon.Vertices[0].ColourA[0]);
        Assert.Equal(0xFFFFFFFFu, polygon.Vertices[0].ColourB[0]);
        Assert.Equal(new Vector2(0.5f, 0.6f), polygon.Vertices[0].UV[0]);
        Assert.Equal(Vector2.Zero, polygon.Vertices[0].UV[1]);
        Assert.Equal(new Vector3(1f, 0f, 0f), polygon.Vertices[0].Normal);
        // Scaled to the sphere radius 5: the slice positions are twice the model's in size.
        float edge = Vector3.Distance(polygon.Vertices[1].Position, polygon.Vertices[2].Position);
        Assert.Equal(2f, edge, 4);
        Assert.Equal(3, EnbShatterMeshBuilder.SlicePositions.Size);

        Assert.Equal(1, EnbShatterMeshBuilder.Elements.Count);
        Assert.Equal(1, model.RefCount);
        // The element maps back onto the model: its world positions are the model's points (identity mesh transform).
        var e = EnbShatterMeshBuilder.Elements[0]!;
        var world = e.Model!.Positions![1] + new Vector3(e.Transform.M14, e.Transform.M24, e.Transform.M34);
        Assert.Equal(0f, world.X, 4);
        Assert.Equal(0f, world.Y, 4);
        Assert.Equal(0f, world.Z, 4);
    }

    [Fact]
    public void PerPolygonShadersStopTheSlice()
    {
        Clear();
        OneLeafTree();
        var mesh = Mesh(out var model);
        model.CurrentMaterial.PolygonShaders[0] = [0u];
        EnbShatterMeshBuilder.Pieces[6].Count = 0;
        EnbShatterMeshBuilder.ShatterMesh(mesh, new Vector3(0f, 0f, 10f), new Vector3(1f, 1f, -1f));
        Assert.Equal(0, EnbShatterMeshBuilder.Pieces[6].Count);
        Assert.Equal(0, EnbShatterMeshBuilder.Elements.Count);
        Assert.Equal(1, model.RefCount);
    }

    [Fact]
    public void NoTreeDoesNothing()
    {
        Clear();
        EnbShatterMeshBuilder.Pieces[2].Count = 5;
        var mesh = Mesh(out _);
        EnbShatterMeshBuilder.ShatterMesh(mesh, Vector3.Zero, Vector3.UnitZ);
        Assert.Equal(5, EnbShatterMeshBuilder.Pieces[2].Count);
        EnbShatterMeshBuilder.Pieces[2].Count = 0;
    }
}
