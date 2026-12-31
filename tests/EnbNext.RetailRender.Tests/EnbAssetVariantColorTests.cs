using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>The per-class colour shifts 0048D1F0 (mesh, with 009587E0 / 00978170), 0048D710 (composite), 0048D850
/// (emitter), 0048DD00 (sphere) and 0048E0F0 (ring). A hue shift of 120 takes pure red to pure green exactly (h 0 ->
/// 120, sector 2, f 0: (p, v, t) = (0, 1, 0)).</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbAssetVariantColorTests : IDisposable
{
    private static readonly float[] Green = [120f, 0f, 0f];
    private readonly EnbW3DAssetManager? _saved = EnbW3DAssetManager.Instance;
    private readonly EnbMeshRenderer? _savedRenderer = EnbWW3D.MeshRenderer;
    private readonly EnbDX8Wrapper _dx8 = new(new RecordingDX8Device()) { Caps = TestCaps.Make() };
    private readonly EnbW3DAssetManager _manager;

    public EnbAssetVariantColorTests()
    {
        _manager = new EnbW3DAssetManager { Dx8 = _dx8 };
        EnbW3DAssetManager.Instance = _manager;
        EnbDynamicVBAccess.ReleaseGlobalBuffers();
        EnbVertexMaterialPresets.Init();
    }

    public void Dispose()
    {
        EnbVertexMaterialPresets.Release();
        EnbW3DAssetManager.Instance = _saved;
        EnbWW3D.MeshRenderer = _savedRenderer;
        EnbDynamicVBAccess.ReleaseGlobalBuffers();
    }

    private static Vector3 Expected(Vector3 c, float[] hsv)
    {
        Span<float> rgb = [c.X, c.Y, c.Z];
        EnbHslAdjust.ApplyHslColorAdjustment(rgb, hsv);
        return new Vector3(rgb[0], rgb[1], rgb[2]);
    }

    private (EnbMeshClass Mesh, EnbMeshModelClass Model, EnbVertexMaterialClass Material, EnbTextureClass Texture) Mesh()
    {
        var model = new EnbMeshModelClass { VertexCount = 2, PolygonCount = 1 };
        model.CurrentMaterial.PassCount = 1;
        model.CurrentMaterial.DiffuseColors = [0xFFFF0000u, 0x80336699u];
        var material = new EnbVertexMaterialClass();
        material.SetAmbient(new Vector3(1f, 0f, 0f));
        material.SetDiffuse(new Vector3(0.2f, 0.4f, 0.6f));
        material.SetEmissive(new Vector3(0f, 0f, 0f));
        material.SetSpecular(new Vector3(0.5f, 0.5f, 0.25f));
        model.MaterialInfo.VertexMaterials.Add(material);
        var texture = new EnbTextureClass(_dx8, "rock.tga", 0, 0, false);
        model.MaterialInfo.AddTexture(texture);
        model.CurrentMaterial.SetTexture(texture, 0, 0);
        return (new EnbMeshClass { Model = model }, model, material, texture);
    }

    [InstalledRetailFact]
    public void TheMeshShiftsItsMaterialColoursItsVertexColoursAndItsTextures()
    {
        var (mesh, model, material, texture) = Mesh();
        var diffuse = material.GetDiffuse();
        var specular = material.GetSpecular();
        EnbAssetVariants.ShiftMesh(_manager, mesh, Green);
        Assert.Equal(new Vector3(0f, 1f, 0f), material.GetAmbient());
        Assert.Equal(Expected(diffuse, Green), material.GetDiffuse());
        Assert.Equal(Vector3.Zero, material.GetEmissive());
        Assert.Equal(Expected(specular, Green), material.GetSpecular());
        // 255 * 1/255 (0x3B808081) rounds to 1.0, so full red packs as full green.
        Assert.Equal(0xFF00FF00u, model.CurrentMaterial.DiffuseColors![0]);
        Assert.Equal(EnbHslAdjust.AdjustArgb(0x80336699u, Green), model.CurrentMaterial.DiffuseColors[1]);
        var shifted = model.MaterialInfo.Textures[0];
        Assert.NotSame(texture, shifted);
        Assert.Equal("rock.tga", shifted.Name);
        Assert.Equal(Green, shifted.HsvShift);
        Assert.Same(shifted, model.CurrentMaterial.Textures[0]);
        // the table's reference, the info's and the description's
        Assert.Equal(3, shifted.RefCount);
        // the source lost the info's and the description's
        Assert.Equal(1, texture.RefCount);
        Assert.Equal(1, model.RefCount);
        Assert.Equal(1, model.MaterialInfo.RefCount);
        Assert.Same(shifted, _manager.FindRecoloredTexture("rock.tga", Green));
    }

    [InstalledRetailFact]
    public void ASecondShiftFindsTheRecolouredTexture()
    {
        var (first, _, _, texture) = Mesh();
        EnbAssetVariants.ShiftMesh(_manager, first, Green);
        var made = first.Model!.MaterialInfo.Textures[0];
        var second = new EnbMeshClass { Model = new EnbMeshModelClass { VertexCount = 0, PolygonCount = 1 } };
        second.Model.CurrentMaterial.PassCount = 1;
        second.Model.MaterialInfo.AddTexture(texture);
        second.Model.CurrentMaterial.SetTexture(texture, 0, 0);
        EnbAssetVariants.ShiftMesh(_manager, second, Green);
        Assert.Same(made, second.Model.MaterialInfo.Textures[0]);
        Assert.Same(made, second.Model.CurrentMaterial.Textures[0]);
    }

    [Fact]
    public void AVertexColourOutsideTheUnitRangeIsClampedBeforeThePack()
    {
        // v + 0.5 above 1 is clamped by the shift itself; a shift of -2 on v gives black, alpha kept.
        var model = new EnbMeshModelClass { VertexCount = 1 };
        model.CurrentMaterial.DiffuseColors = [0x7F123456u];
        var mesh = new EnbMeshClass { Model = model };
        EnbAssetVariants.ShiftMesh(_manager, mesh, [0f, 0f, -2f]);
        Assert.Equal((uint)EnbHslAdjust.Chop255(0x7F * EnbHslAdjust.ByteScale) << 24, model.CurrentMaterial.DiffuseColors[0]);
    }

    [InstalledRetailFact]
    public void ARegisteredModelMovesItsRangeToACategoryOfTheNewTexture()
    {
        var renderer = new EnbMeshRenderer(_dx8);
        EnbWW3D.MeshRenderer = renderer;
        var (mesh, model, _, texture) = Mesh();
        var container = new EnbRigidContainer(0x112, false);
        var category = new CategoryView(container, texture, null, 7, null, 0);
        container.Categories(0).AddTail(category);
        var record = new RangeView(3, model, category, 0, 0, false);
        category.Ranges().AddTail(record);
        EnbAssetVariants.ShiftMesh(_manager, mesh, Green);
        var shifted = model.MaterialInfo.Textures[0];
        Assert.NotEqual(category, record.Category);
        Assert.Same(shifted, record.Category.Texture(0));
        Assert.Equal(7u, record.Category.Shader);
        Assert.Equal(record, Assert.Single(record.Category.Ranges().Items()));
        Assert.Empty(category.Ranges().Items());
        // the old category, left without a range, leaves the pass list; the container is then empty too
        Assert.Equal(record.Category, Assert.Single(container.Categories(0).Items()));
        Assert.Contains(category, renderer.PendingCategories().Items());
        Assert.DoesNotContain(container, renderer.PendingFVFContainerDeletes.Items());
    }

    [Fact]
    public void TheSameTextureMovesNothing()
    {
        var renderer = new EnbMeshRenderer(_dx8);
        var model = new EnbMeshModelClass();
        var container = new EnbRigidContainer(0x112, false);
        var category = new CategoryView(container, null, null, 0, null, 0);
        container.Categories(0).AddTail(category);
        var record = new RangeView(3, model, category, 0, 0, false);
        category.Ranges().AddTail(record);
        container.ReplaceModelTexture(model, null, null, 0, 0, renderer);
        Assert.Equal(category, record.Category);
    }

    [Fact]
    public void TheSphereShiftsItsColourWithoutKeysAndEachKeyOtherwise()
    {
        var sphere = new EnbSphereRenderObjClass(new EnbW3dSphereHeader { Name = "S", Extent = Vector3.One, TextureName = "" });
        sphere.Color = new Vector3(1f, 0f, 0f);
        EnbAssetVariants.ShiftSphere(_manager, sphere, Green);
        Assert.Equal(new Vector3(0f, 1f, 0f), sphere.Color);

        sphere.Color = new Vector3(1f, 0f, 0f);
        sphere.ColorChannel.Add(new EnbPrimitiveVec3Key(new Vector3(1f, 0f, 0f), 0f));
        sphere.ColorChannel.Add(new EnbPrimitiveVec3Key(new Vector3(0f, 0f, 1f), 2f));
        EnbAssetVariants.ShiftSphere(_manager, sphere, Green);
        Assert.Equal(new Vector3(1f, 0f, 0f), sphere.Color);
        Assert.Equal(new EnbPrimitiveVec3Key(new Vector3(0f, 1f, 0f), 0f), sphere.ColorChannel.Keys[0]);
        // blue: h 240 + 120 = 360, wrapped only above 360, then 360 counts as 0: red
        Assert.Equal(new EnbPrimitiveVec3Key(new Vector3(1f, 0f, 0f), 2f), sphere.ColorChannel.Keys[1]);
    }

    [Fact]
    public void TheSingleColourClampsVInlineAndAKeyThrough0048F3A0()
    {
        // both clamps agree on finite values: v 0.5 + 0.75 -> 1
        var ring = new EnbRingRenderObjClass(default) { Color = new Vector3(0.5f, 0f, 0f) };
        EnbAssetVariants.ShiftRing(_manager, ring, [0f, 0f, 0.75f]);
        Assert.Equal(new Vector3(1f, 0f, 0f), ring.Color);
        ring.ColorChannel.Add(new EnbPrimitiveVec3Key(new Vector3(0.5f, 0.5f, 0.5f), 1f));
        EnbAssetVariants.ShiftRing(_manager, ring, [0f, 0f, 0.75f]);
        // grey: s 0, h -1 kept unshifted, then + 360 = 359: r = g = b = v
        Assert.Equal(new EnbPrimitiveVec3Key(new Vector3(1f, 1f, 1f), 1f), ring.ColorChannel.Keys[0]);
    }

    private static EnbParticleProperty<float> F(float start) => new() { Start = start };

    [Fact]
    public void TheEmitterShiftsTheStartTheRandomAndTheKeys()
    {
        var emitter = new EnbParticleEmitterClass(4f, 0, new EnbSolidSphereRandomizer(2f), Vector3.Zero, new EnbSolidSphereRandomizer(1f), 0f, 0f,
            new EnbParticleProperty<Vector3> { Start = new Vector3(1f, 0f, 0f) }, F(1f), F(1f), F(0f), 0f, F(0f), F(0f), Vector3.Zero,
            2f, 0f, null, 0, 0, 0, false, 2, 0, EnbParticleLineProperties.Default, false);
        EnbAssetVariants.ShiftEmitter(_manager, emitter, Green);
        var keys = emitter.Buffer!.GetColorKeyFrames();
        Assert.Equal(new Vector3(0f, 1f, 0f), keys.Start);
        Assert.Equal(0u, keys.NumKeyFrames);
    }

    private sealed class Composite(params EnbRenderObjClass[] subs) : EnbRenderObjClass
    {
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override int GetClassId() => 0x19;
        public override int GetNumSubObjects() => subs.Length;
        public override EnbRenderObjClass? GetSubObject(int index)
        {
            subs[index].AddRef();
            return subs[index];
        }
    }

    [Fact]
    public void TheCompositeShiftsEachSubObjectByItsClassAndReleasesIt()
    {
        var ring = new EnbRingRenderObjClass(default) { Color = new Vector3(1f, 0f, 0f) };
        var sphere = new EnbSphereRenderObjClass(new EnbW3dSphereHeader { Name = "S", Extent = Vector3.One, TextureName = "" }) { Color = new Vector3(1f, 0f, 0f) };
        EnbAssetVariants.ShiftComposite(_manager, new Composite(new Composite(ring), sphere), Green);
        Assert.Equal(new Vector3(0f, 1f, 0f), ring.Color);
        Assert.Equal(new Vector3(0f, 1f, 0f), sphere.Color);
        Assert.Equal(1, ring.RefCount);
        Assert.Equal(1, sphere.RefCount);
    }
}
