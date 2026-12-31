using System.Numerics;
using EnbNext.Assets;
using EnbNext.Net7.Retail;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The kinds of damage a ship can show (proj_decal_manager.cpp, sclient +0x133C, made by 00741180 from "proj_dec.ini"): 0xC bytes each {the
/// size, the texture, whether it is lit}. (007633E0); (00763050).</summary>
public sealed class EnbProjectedDecalManager
{
    private const uint File = 0x00B9B458, NoSize = 0x00B9B43C, NoTexture = 0x00B9B42C, BadIndex = 0x00B9B4C8;

    private readonly EnbProjectedDecalDefinition[] _definitions;
    private readonly EnbTextureClass?[] _textures;

    /// <summary>LoadProjectileDecalConfig 00763050: the sections "Decal000", "Decal001", ... to the first that is missing. The texture of each repeats in
    /// neither direction. One without a size or a texture is reported and stays, so that the numbers of the others are right.</summary>
    public EnbProjectedDecalManager(EnbRetailIniDocument document, EnbW3DAssetManager assets)
    {
        _definitions = [.. new EnbProjectedDecalCatalog(document).Entries];
        _textures = new EnbTextureClass?[_definitions.Length];
        for (int i = 0; i < _textures.Length; i++)
        {
            var texture = _textures[i] = assets.GetTexture(_definitions[i].Texture, 0, 0, true);
            if (texture != null) texture.AddressU = texture.AddressV = 1;
            if (!(_definitions[i].BaseSize > 0f)) EnbRetailReport.ReportAssertionFailure(NoSize, File, 0x29);
            if (texture == null) EnbRetailReport.ReportAssertionFailure(NoTexture, File, 0x2A);
        }
    }

    /// <summary>+4 .. +8: how many there are.</summary>
    public int Count => _definitions.Length;

    /// <summary>The end of it: the textures are released.</summary>
    public void Destroy()
    {
        for (int i = 0; i < _textures.Length; i++)
        {
            _textures[i]?.ReleaseRef();
            _textures[i] = null;
        }
    }

    /// <summary>007633E0(generator, the entry of the tree, render object) (raw): the generator looks from outside at the middle of the object. It stands one
    /// diameter away in the entry's direction and sees as deep as that, from half a radius on; its width is the kind's size times the entry's scale. The
    /// texture goes into stage 0 of its pass, with the preset shader 00C01190: lit by a new material (all white, without gloss or glow), or
    /// with neither gradient. The first two axes are as long as the level part of the direction, so what comes straight from above or below shows nothing.
    /// <para>False, and nothing set, for a kind there is not (retail's report). Not in retail: false too, with the report of a kind without a size, when the
    /// width is not above 0 or anything of it is no finite number.</para></summary>
    public bool SetUp(EnbDecalGeneratorClass generator, in EnbDamageVisual visual, EnbRenderObjClass obj)
    {
        if ((uint)visual.AssetId >= (uint)_definitions.Length)
        {
            EnbRetailReport.ReportFailIfTriggered(BadIndex, File, 0x36);
            return false;
        }
        var kind = _definitions[visual.AssetId];
        float dx = visual.Direction.X, dy = visual.Direction.Y, dz = visual.Direction.Z;
        float ny = -dy;
        ref readonly var sphere = ref obj.GetBoundingSphere();
        float radius = sphere.Radius;
        float far = radius + radius;
        var m = new EnbMatrix3D
        {
            M11 = ny, M12 = -(dx * dz), M13 = dx, M14 = sphere.Center.X + far * dx,
            M21 = dx, M22 = dz * ny, M23 = dy, M24 = sphere.Center.Y + far * dy,
            M31 = 0f, M32 = dx * dx - ny * dy, M33 = dz, M34 = sphere.Center.Z + far * dz,
        };
        float half = visual.Scale * kind.BaseSize * 0.5f;
        if (!(half > 0f) || !float.IsFinite(half) || !(far > 0f) || !float.IsFinite(m.M12 + m.M14 + m.M22 + m.M24 + m.M32 + m.M34))
        {
            EnbRetailReport.ReportFailIfTriggered(NoSize, File, 0x36);
            return false;
        }
        generator.SetTransform(m);
        generator.SetOrthoProjection(-half, half, -half, half, radius * 0.5f, far);
        var pass = generator.MaterialPass!;
        pass.SetTexture(_textures[visual.AssetId], 0);
        uint shader = EnbSphereRenderObjClass.PresetShaderC01190;
        if (kind.Lighting)
        {
            var material = new EnbVertexMaterialClass();
            material.SetAmbient(Vector3.One);
            material.SetDiffuse(Vector3.One);
            material.SetSpecular(Vector3.Zero);
            material.SetEmissive(Vector3.Zero);
            pass.SetMaterial(material);
            material.ReleaseRef();
        }
        else
        {
            shader &= 0xFFFFE3FF;
        }
        pass.SetShader(shader);
        return true;
    }
}

public unsafe partial class EnbClientGameObject
{
    /// <summary>+0x4C: the decals of the damage (006F2820: 00981520 with 3 pools of 15, 10 and 5); ended last in 006F2FE0. An object without a
    /// client (the live view, tests) has none.</summary>
    public readonly EnbMultiFixedPoolDecalSystem Decals = null!;

    /// <summary>006FD310, types 0, 1 and 0x19: when the last update changed an entry of "DamageSpot", "DamageLine" or "DamageBlotch", its old decal goes and the new one goes
    /// onto the render object; an entry with a negative kind has none. When one of the three arrays changed, all decals of those that did not go away: the server sends the
    /// ones there still are again. Retail reports a number of pools other than three; there are always three here.</summary>
    private void UpdateDecals()
    {
        if (_objectType is not (0 or 1 or 0x19)) return;
        if (((IEnbGameObjectFrameClient)Client!).DecalManager is not { } manager)
        {
            ReportFailIfTriggered?.Invoke(0x00B9420C, CoFile, 0x704);
            return;
        }
        var spots = FindChangedVisuals(EnbAuxDataNames.DamageSpot);
        var lines = FindChangedVisuals(EnbAuxDataNames.DamageLine);
        var blotches = FindChangedVisuals(EnbAuxDataNames.DamageBlotch);
        if (spots == null && lines == null && blotches == null) return;
        UpdateDecals(manager, spots, 0);
        UpdateDecals(manager, lines, 1);
        UpdateDecals(manager, blotches, 2);
    }

    private EnbAuxDataObject* FindChangedVisuals(byte* text)
    {
        EnbAuxDataName name = default;
        name.Construct(text);
        var array = EnbAuxDataTrees.FindArray<EnbDamageVisual>(AuxDataTree, &name);
        return array != null && array->Property.State > 1 ? array : null;
    }

    private void UpdateDecals(EnbProjectedDecalManager manager, EnbAuxDataObject* array, int pool)
    {
        if (array == null)
        {
            Decals.RemoveAll(pool);
            return;
        }
        for (int i = 0; i < Decals.SizeOf(pool); i++)
        {
            if (i >= array->End - array->Begin)
            {
                ReportAssertionFailure?.Invoke(0x00B80078, 0x00B80094, 0x5D);
                return;
            }
            var entry = (EnbAuxDataValue<EnbDamageVisual>*)array->Begin[i];
            if (entry->Property.State <= 1) continue;
            if (entry->Value.AssetId < 0)
            {
                Decals.Remove(pool, i);
                continue;
            }
            Decals.Pool = pool;
            Decals.Slot = i;
            var generator = Decals.LockGenerator();
            if (manager.SetUp(generator, entry->Value, RenderObject!)) RenderObject!.CreateDecal(generator, EnbWW3D.MeshRenderer!);
            Decals.UnlockGenerator(generator);
        }
    }
}
