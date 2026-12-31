using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>009AE070 (the shatter pieces' elements built from a mesh model) and 009AE900.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbInterfaceMeshElementTests : IDisposable
{
    public void Dispose() => Clear();

    private static void Clear()
    {
        foreach (ref var piece in EnbShatterMeshBuilder.Pieces.AsSpan()) piece.Count = 0;
        for (int i = 0; i < EnbShatterMeshBuilder.Elements.Count; i++) EnbShatterMeshBuilder.Elements[i] = null;
        EnbShatterMeshBuilder.Elements.Count = 0;
    }

    private static EnbShatterPolygon Triangle()
    {
        var polygon = new EnbShatterPolygon { VertexCount = 3 };
        for (int v = 0; v < 3; v++)
        {
            ref var vertex = ref polygon.Vertices[v];
            vertex.Position = new Vector3(v, 2f * v, 3f);
            vertex.Normal = new Vector3(0f, 0f, 1f);
            vertex.ColourA[0] = 0x11223300u + (uint)v;
            vertex.ColourB[0] = 0x00FFFFFFu;
            vertex.UV[0] = new Vector2(v * 0.5f, 1f - v * 0.5f);
            vertex.UV[1] = new Vector2(9f, 9f);
        }
        return polygon;
    }

    private static EnbMeshClass Mesh(out EnbMeshModelClass model)
    {
        model = new EnbMeshModelClass();
        model.CurrentMaterial.VertexMaterials.Store(0, new EnbVertexMaterialClass());
        model.CurrentMaterial.Shaders[0] = 0x1234u;
        model.Bits |= (EnbMeshModelBits)0x10;
        var mesh = new EnbMeshClass { Model = model };
        var t = new EnbMatrix3D { M11 = 1f, M22 = 1f, M33 = 1f, M14 = 10f, M24 = 20f, M34 = 30f };
        mesh.SetTransform(in t);
        return mesh;
    }

    [Fact]
    public void ModulateMultipliesTheChannelsAndTruncates()
    {
        Assert.Equal(0xFFFFFFFFu, EnbShatterMeshBuilder.Modulate(0xFFFFFFFFu, 0x00FFFFFFu));
        Assert.Equal(0x80000000u, EnbShatterMeshBuilder.Modulate(0x80FFFFFFu, 0u));
        Assert.Equal(0u, EnbShatterMeshBuilder.Modulate(0u, 0xFFFFFFFFu));
    }

    [Fact]
    public void APieceBecomesOneCentredElementOnTheMeshTransform()
    {
        Clear();
        EnbShatterMeshBuilder.Pieces[3].Add(Triangle());
        var mesh = Mesh(out var model);
        var transform = new EnbMatrix3D { M11 = 1f, M22 = 1f, M33 = 1f, M14 = 1f };
        int[] layout = [1, 1, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0];
        EnbShatterMeshBuilder.BuildElements(in transform, mesh, layout);

        Assert.Equal(1, EnbShatterMeshBuilder.Elements.Count);
        var e = EnbShatterMeshBuilder.Elements[0]!;
        Assert.Equal(1, e.RefCount);
        Assert.Equal(1, model.RefCount);
        Assert.Equal(3, e.FieldE0);
        Assert.Equal(0, e.FieldE4);
        var m = e.Model!;
        Assert.Equal(1, m.Material!.PassCount);
        Assert.Equal(0x1234u, m.Material.Shaders[0]);
        Assert.NotEqual((EnbMeshModelBits)0, m.Bits & (EnbMeshModelBits)0x10);
        Assert.Equal((EnbMeshModelBits)3, m.Bits & (EnbMeshModelBits)7);
        var colours = m.Material.GetColourArray(0, false)!;
        Assert.Equal(0x11223301u, colours[1]);
        var uv = m.Material.UVArrays[0]!;
        Assert.Equal(new Vector2(1f, 0f), uv[2]);
        Assert.True(m.Material.UVArrays[1].IsNull);
        Assert.Equal(new Vector3(0f, 0f, 1f), m.Normals![2]);
        // Centred positions plus the element's translation give the transformed points on the mesh.
        for (int v = 0; v < 3; v++)
        {
            var world = m.Positions![v] + new Vector3(e.Transform.M14, e.Transform.M24, e.Transform.M34);
            Assert.Equal(v + 1f + 10f, world.X, 4);
            Assert.Equal(2f * v + 20f, world.Y, 4);
            Assert.Equal(33f, world.Z, 4);
        }
    }

    [Fact]
    public void TheNextBuildReleasesTheOldElementsAndColourBModulates()
    {
        Clear();
        EnbShatterMeshBuilder.Pieces[0].Add(Triangle());
        var mesh = Mesh(out _);
        var transform = new EnbMatrix3D { M11 = 1f, M22 = 1f, M33 = 1f };
        int[] layout = [1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0];
        EnbShatterMeshBuilder.BuildElements(in transform, mesh, layout);
        var first = EnbShatterMeshBuilder.Elements[0]!;
        // Colour A off: 0 modulated by B stays 0.
        Assert.Equal(0u, first.Model!.Material!.GetColourArray(0, false)![0]);
        EnbShatterMeshBuilder.BuildElements(in transform, mesh, layout);
        Assert.Equal(0, first.RefCount);
        Assert.Equal(1, EnbShatterMeshBuilder.Elements.Count);
        Assert.NotSame(first, EnbShatterMeshBuilder.Elements[0]);
    }
}
