using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>ENBAssetManager vt+0x78 0048B220 Create_Render_Obj(name, scale, hsv) with 0048BCF0 / 0048BE60, the 0x10
/// prototype (00AEA5A0) it adds under \"#%s!%gH%gS%gV%g\" (00B71F40), and the render state object's vt+0x40 0045F280
/// that calls it.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbAssetVariantCreateTests : IDisposable
{
    private readonly EnbW3DAssetManager? _saved = EnbW3DAssetManager.Instance;
    private readonly EnbGameAssetManager _manager = new() { Dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() } };

    public EnbAssetVariantCreateTests() => EnbW3DAssetManager.Instance = _manager;

    public void Dispose() => EnbW3DAssetManager.Instance = _saved;

    private (EnbMeshModelClass Model, EnbVertexMaterialClass Material) AddRock()
    {
        var model = new EnbMeshModelClass { Name = "Rock", VertexCount = 1, Positions = [new Vector3(1f, 2f, 3f)], Normals = [Vector3.UnitZ] };
        model.CurrentMaterial.DiffuseColors = [0xFFFF0000u];
        var material = new EnbVertexMaterialClass();
        material.SetAmbient(new Vector3(1f, 0f, 0f));
        model.MaterialInfo.VertexMaterials.Add(material);
        _manager.AddPrototype(new EnbMeshPrototype(new EnbMeshClass { Model = model }));
        return (model, material);
    }

    [InstalledRetailFact]
    public void BelowTheThresholdsItIsThePlainCreate()
    {
        var (model, _) = AddRock();
        int prototypes = _manager.Prototypes.Count;
        // |1.01f - 1| is 0.0099999905, not above 0.01f; a hue of exactly 1.0 and an s / v of 0.01f are not above theirs
        var plain = (EnbMeshClass)_manager.CreateRenderObj("rock", 1.01f, [1f, 0.01f, -0.01f])!;
        Assert.Same(model, plain.Model);
        Assert.Equal(prototypes, _manager.Prototypes.Count);
        Assert.Null(_manager.CreateRenderObj("missing", 1f, [0f, 0f, 0f]));
    }

    [InstalledRetailFact]
    public void AShiftMakesAUniqueRecolouredPrototypeUnderTheKey()
    {
        var (model, material) = AddRock();
        int prototypes = _manager.Prototypes.Count;
        var made = (EnbMeshClass)_manager.CreateRenderObj("Rock", 1f, [120f, 0f, 0f])!;
        Assert.Equal(prototypes + 1, _manager.Prototypes.Count);
        var prototype = _manager.FindPrototype("#rock!1H120S0V0");
        Assert.IsType<EnbGameAssetManager.EnbVariantPrototype>(prototype);
        Assert.Equal(0, prototype!.GetClassId());
        // the source prototype's model and material are untouched
        Assert.Equal(0xFFFF0000u, model.CurrentMaterial.DiffuseColors![0]);
        Assert.Equal(new Vector3(1f, 0f, 0f), material.GetAmbient());
        Assert.NotSame(model, made.Model);
        Assert.Equal(0xFF00FF00u, made.Model!.CurrentMaterial.DiffuseColors![0]);
        Assert.Equal(new Vector3(0f, 1f, 0f), made.Model.MaterialInfo.VertexMaterials[0].GetAmbient());
        // the second request is the cached prototype's clone, sharing its model
        var again = (EnbMeshClass)_manager.CreateRenderObj("ROCK", 1f, [120f, 0f, 0f])!;
        Assert.Equal(prototypes + 1, _manager.Prototypes.Count);
        Assert.Same(made.Model, again.Model);
    }

    [InstalledRetailFact]
    public void AScaleAloneMakesItsOwnKey()
    {
        var (model, _) = AddRock();
        var made = (EnbMeshClass)_manager.CreateRenderObj("rock", 2f, [0f, 0f, 0f])!;
        Assert.NotNull(_manager.FindPrototype("#rock!2H0S0V0"));
        Assert.Equal(0xFFFF0000u, made.Model!.CurrentMaterial.DiffuseColors![0]);
        Assert.Equal(new Vector3(2f, 4f, 6f), made.Model.Positions![0]);
        Assert.Equal(new Vector3(1f, 2f, 3f), model.Positions![0]);
    }

    [Fact]
    public void ANameOfTheFullBufferRunsOnIntoTheKey()
    {
        // 0048B220's copy of a 0x100-byte name runs on into the key buffer (EnbW3DAssetManager.FrameKey); no such object.
        Assert.Null(_manager.CreateRenderObj(new string('a', 0x100), 2f, [0f, 0f, 0f]));
    }

    [InstalledRetailFact]
    public void TheRenderStateObjectTakesTheVariantOrANullObject()
    {
        AddRock();
        var state = new EnbRenderStateObject(null, 1, 0, 0, "rock", 0, 0f);
        state.Slot40(1f, new[] { 120f, 0f, 0f });
        var mesh = Assert.IsType<EnbMeshClass>(state.RenderObj);
        Assert.Equal(1, mesh.RefCount);
        Assert.Equal(0xFF00FF00u, mesh.Model!.CurrentMaterial.DiffuseColors![0]);
        var missing = new EnbRenderStateObject(null, 2, 0, 0, "missing", 0, 0f);
        missing.Slot40(1f, new[] { 120f, 0f, 0f });
        Assert.Equal("NULL", Assert.IsType<EnbNullRenderObjClass>(missing.RenderObj).GetName());
    }
}
