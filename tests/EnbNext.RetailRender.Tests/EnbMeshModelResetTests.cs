using System.Numerics;

namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbMeshModelResetTests
{
    [Fact]
    public void ResetGeometryMakesZeroedArraysAndAFreshMaterial()
    {
        var model = new EnbMeshModelClass { Name = "OLD", UserText = [1], ShadeIndices = [1], VertexInfluences = [1] };
        model.DefaultMaterial.Shaders[0] = 5;
        model.DefaultMaterial.UVSetIndex[0] = 0;
        model.AlternateMaterial = new EnbMaterialDescription();
        model.CurrentMaterial = model.AlternateMaterial;
        model.ResetGeometry(2, 3, 1);
        Assert.Equal(2, model.PolygonCount);
        Assert.Equal(3, model.VertexCount);
        Assert.Equal(new ushort[6], model.PolygonIndices.ToArray());
        Assert.Equal(new byte[2], model.PolygonSurfaceTypes.ToArray());
        Assert.Equal(new Vector3[3], model.Positions.ToArray());
        Assert.Equal(new Vector3[3], model.Normals.ToArray());
        Assert.Equal(0u, (uint)model.Bits);
        Assert.Null(model.Name);
        Assert.Null(model.UserText);
        Assert.True(model.ShadeIndices.IsNull);
        Assert.True(model.VertexInfluences.IsNull);
        var material = model.DefaultMaterial;
        Assert.Equal(1, material.PassCount);
        Assert.Equal(3, material.VertexCount);
        Assert.Equal(2, material.PolygonCount);
        Assert.All(material.UVSetIndex.ToArray(), i => Assert.Equal(-1, i));
        Assert.All(material.Shaders.ToArray(), s => Assert.Equal(0u, s));
        Assert.True(model.AlternateMaterial.IsNull);
        Assert.True(material == model.CurrentMaterial);
    }

    [Fact]
    public void NoPolygonsLeavesTheArraysNull()
    {
        var model = new EnbMeshModelClass();
        model.ResetGeometry(0, 3, 1);
        Assert.Equal(3, model.VertexCount);
        Assert.True(model.PolygonIndices.IsNull);
        Assert.True(model.PolygonSurfaceTypes.IsNull);
        Assert.True(model.Positions.IsNull);
        Assert.True(model.Normals.IsNull);
    }

    [Fact]
    public void AModelWithRangeRecordsDeletesThemThroughTheRenderer()
    {
        var model = new EnbMeshModelClass();
        var category = new CategoryView(new EnbRigidContainer(0x112, false), null, null, 0, null, 0);
        _ = new RangeView(3, model, category, 0, 0, false);
        var renderer = new EnbMeshRenderer(new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() });
        renderer.RegisteredModels.AddTail(model);
        var saved = EnbWW3D.MeshRenderer;
        EnbWW3D.MeshRenderer = renderer;
        try
        {
            model.ResetGeometry(1, 3, 1);
            Assert.Empty(model.Ranges().Items());
            Assert.DoesNotContain(model, renderer.RegisteredModels.Items());
            Assert.Contains(category, renderer.PendingCategories().Items());
        }
        finally
        {
            EnbWW3D.MeshRenderer = saved;
        }
    }
}
