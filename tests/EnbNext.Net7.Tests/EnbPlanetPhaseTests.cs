using System.Numerics;
using System.Runtime.CompilerServices;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The planet steps 0075B7B0 / 0075B8F0 / 0075BB50 and the mappers' Mapper_ID (vt+8).</summary>
public sealed class EnbPlanetPhaseTests
{
    private sealed class Holder(string name, EnbRenderObjClass sub) : EnbRenderObjClass
    {
        public override string? GetName() => name;
        public override int GetNumSubObjects() => 1;
        public override EnbRenderObjClass? GetSubObject(int index) { sub.AddRef(); return sub; }
        public override EnbRenderObjClass Clone() => new Holder(name, sub);
        public override int GetClassId() => 0x1B;
    }

    private static EnbTextureClass Texture(string name)
    {
        var texture = (EnbTextureClass)RuntimeHelpers.GetUninitializedObject(typeof(EnbTextureClass));
        texture.Name = name;
        return texture;
    }

    private static (EnbMeshClass Mesh, EnbLinearOffsetMapperClass Day, EnbLinearOffsetMapperClass Other) Planet()
    {
        var model = new EnbMeshModelClass();
        var d = model.CurrentMaterial;
        d.PassCount = 2;
        var vm0 = new EnbVertexMaterialClass();
        var vm1 = new EnbVertexMaterialClass();
        var day = new EnbLinearOffsetMapperClass(EnbMapperArgs.FromText("UPerSec=1000\nVPerSec=500\nUOffset=0.25\nVOffset=0.5"), 1, 0);
        var other = new EnbLinearOffsetMapperClass(EnbMapperArgs.FromText("UPerSec=1000\nUOffset=0.25"), 0, 0);
        vm0.Mappers[0] = other;
        vm1.Mappers[1] = day;
        d.VertexMaterials.Store(0, vm0);
        d.VertexMaterials.Store(1, vm1);
        d.Textures.Store(0, Texture("plt_cloud.tga"));
        d.Textures.Store(3, Texture("PLT_DN03.tga"));
        return (new EnbMeshClass { Model = model }, day, other);
    }

    [Fact]
    public void MapperIdsAreTheVtableConstants()
    {
        Assert.Equal(1, new EnbLinearOffsetMapperClass(EnbMapperArgs.Empty, 0, 0).GetMapperId());
        Assert.Equal(8, new EnbScaleTextureMapperClass(EnbMapperArgs.Empty, 0).GetMapperId());
        Assert.Equal(0xA, new EnbRotateMapperClass(EnbMapperArgs.Empty, 0, 0).GetMapperId());
    }

    [Fact]
    public void SetPhaseWritesOnlyTheDayNightLinearOffsetMapper()
    {
        var (mesh, day, other) = Planet();
        EnbPlanetPhase.SetPhase(mesh, 0.375f);
        Assert.Equal(0.375f, day.UCurrent);
        Assert.Equal(0f, day.VCurrent);
        Assert.Equal(0f, day.UPerMs);
        Assert.True(float.IsNegative(day.UPerMs));
        Assert.Equal(0f, day.VPerMs);
        Assert.Equal(0.25f, other.UCurrent);
        Assert.Equal(-1f, other.UPerMs);
        Assert.Equal(1, mesh.Model!.RefCount);
    }

    [Fact]
    public void SpinActsOnlyOnPlanetNamesThroughTheSubObjects()
    {
        var (mesh, day, _) = Planet();
        EnbPlanetPhase.Spin(new Holder("SUN01", mesh), 2f);
        Assert.Equal(0.5f, day.VCurrent);
        EnbPlanetPhase.Spin(new Holder("Plt03B", mesh), 2f);
        Assert.Equal(2f, day.UCurrent);
        Assert.Equal(0f, day.VCurrent);
        EnbPlanetPhase.Spin(null, 1f);
        Assert.False(EnbPlanetPhase.StartsWithLowered("pl", "plt"));
        Assert.True(EnbPlanetPhase.StartsWithLowered("PLT", "plt"));
    }

    [Theory]
    [InlineData(0f, 1f, 0f, 0.75f)]
    [InlineData(0f, -1f, 0f, 0.25f)]
    [InlineData(1f, 0f, 0f, 1f)]
    [InlineData(-1f, 0f, 0f, 0.5f)]
    public void FaceLightTurnsTheTerminatorByTheAngleBetweenCameraAndLight(float lx, float ly, float lz, float phase)
    {
        var (mesh, day, _) = Planet();
        var planet = new Holder("plt01", mesh);
        planet.SetTransform(new EnbMatrix3D { M11 = 1, M22 = 1, M33 = 1, M14 = 5, M24 = 0, M34 = 0 });
        EnbPlanetPhase.FaceLight(planet, new Vector3(lx, ly, lz), new Vector3(15, 0, 0));
        Assert.Equal(phase, day.UCurrent, 6);
    }
}
