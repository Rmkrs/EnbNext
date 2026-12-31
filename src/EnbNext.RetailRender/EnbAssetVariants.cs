using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>ENBAssetManager's colour-shifted render objects: the per-class colour shifts 0048D1F0 (mesh), 0048D710 (the
/// composite walk), 0048D850 (particle emitter), 0048DD00 (sphere) and 0048E0F0 (ring). Each is a thiscall on the asset
/// manager, which owns the recoloured texture table (0048CF90 / 0048CB40). The x87 runs at 24-bit precision: float
/// arithmetic throughout.</summary>
public static class EnbAssetVariants
{
    /// <summary>0048D710(composite, hsv): for each sub-object (vt+0x60 count, read once; vt+0x64 get) by its Class_ID
    /// (vt+0xC): 0 -> 0048D1F0, 0xF -> 0048D850, 0x19 -> 0048D710, 0x1D -> 0048DD00, 0x1E -> 0048E0F0, any other nothing;
    /// the sub-object released after (vt+0 at 0).</summary>
    public static void ShiftComposite(EnbW3DAssetManager manager, EnbRenderObjClass composite, ReadOnlySpan<float> hsv)
    {
        int count = composite.GetNumSubObjects();
        for (int i = 0; i < count; i++)
        {
            var sub = composite.GetSubObject(i)!;
            ShiftByClass(manager, sub, sub.GetClassId(), hsv);
            sub.ReleaseRef();
        }
    }

    /// <summary>The dispatch 0048D710 (and 0048B220) make on a Class_ID.</summary>
    public static void ShiftByClass(EnbW3DAssetManager manager, EnbRenderObjClass obj, int classId, ReadOnlySpan<float> hsv)
    {
        switch (classId)
        {
            case 0: ShiftMesh(manager, (EnbMeshClass)obj, hsv); break;
            case 0xF: ShiftEmitter(manager, (EnbParticleEmitterClass)obj, hsv); break;
            case 0x19: ShiftComposite(manager, obj, hsv); break;
            case 0x1D: ShiftSphere(manager, (EnbSphereRenderObjClass)obj, hsv); break;
            case 0x1E: ShiftRing(manager, (EnbRingRenderObjClass)obj, hsv); break;
        }
    }

    /// <summary>0048D1F0(mesh, hsv): the model (0093EDB0, referenced) and the material info (vt+0x148, referenced). Each vertex
    /// material (+0xC, count +0x18 re-read) has its ambient (0092ED90 / 0092EDC0), diffuse (0092EE20 / 0092EE50), emissive (0092EF40 /
    /// 0092EF70) and specular (0092EEB0 / 0092EEE0) read, put through ApplyHslColorAdjustment 004904B0 and stored, in that order. Then
    /// the current description's colour arrays 0 (diffuse) and 1 (specular) (0048FE60(+0x7C, n, 0), not made), each when present and
    /// the model has vertices (+0x28): every word unpacked (0048FFB0), 004904B0 on its r, g, b, clamped (00490070) and packed under
    /// FLDCW 0xC00 as chop(b) | chop(a) &lt;&lt; 24 | chop(r) &lt;&lt; 16 | chop(g) &lt;&lt; 8 (0048D38C..0048D3E0: the FMULs
    /// by 255.0 follow the FLDCW). Then each texture of the info (+0x24, count +0x30 re-read) that is set: 0048CF90(its name) else
    /// 0048CB40(it); a result replaces it in the model (009587E0), takes a reference, the slot's texture is released, the slot set,
    /// the reference dropped again. Last the info, then the model, released.</summary>
    public static void ShiftMesh(EnbW3DAssetManager manager, EnbMeshClass mesh, ReadOnlySpan<float> hsv)
    {
        var model = EnbRenderObjectInstanceLocal.GetModel(mesh)!;
        var info = mesh.GetMaterialInfo()!;
        for (int i = 0; i < info.VertexMaterials.Count; i++)
        {
            var material = info.VertexMaterials[i];
            material.SetAmbient(Adjust(material.GetAmbient(), hsv));
            material.SetDiffuse(Adjust(material.GetDiffuse(), hsv));
            material.SetEmissive(Adjust(material.GetEmissive(), hsv));
            material.SetSpecular(Adjust(material.GetSpecular(), hsv));
        }
        ShiftColourArray(model.CurrentMaterial.DiffuseColors, model.VertexCount, hsv);
        ShiftColourArray(model.CurrentMaterial.SpecularColors, model.VertexCount, hsv);
        for (int i = 0; i < info.Textures.Count; i++)
        {
            var texture = info.Textures[i];
            if (texture is null) continue;
            var shifted = manager.FindRecoloredTexture(texture.Name, hsv) ?? manager.RecolorTexture(texture, hsv);
            if (shifted is null) continue;
            model.ReplaceTexture(texture, shifted);
            shifted.AddRef();
            info.Textures.ReleaseSlot(i);
            info.Textures.Store(i, shifted);
            shifted.ReleaseRef();
        }
        info.ReleaseRef();
        model.ReleaseRef();
    }

    /// <summary>0048D850(emitter, hsv): the buffer's (+0xF8) colour keys (00962AC0); the start, then the random, then
    /// each key value (count unsigned) through ConvertRgbToHsl 00490150, the shift step (v by 0048F3A0) and
    /// ConvertHslToRgb 004902D0, on one hsv scratch; the keys put back (0095EF40) when +0xF8 is set and freed. Then the
    /// buffer's texture (00963600, referenced): 0048CF90(its name) else 0048CB40(it); a result is set (00963640) and its
    /// reference dropped; the texture's reference dropped.</summary>
    public static void ShiftEmitter(EnbW3DAssetManager manager, EnbParticleEmitterClass emitter, ReadOnlySpan<float> hsv)
    {
        var keys = emitter.Buffer!.GetColorKeyFrames();
        var scratch = new HsvScratch();
        keys.Start = scratch.Shift(keys.Start, hsv, inline: false);
        keys.Rand = scratch.Shift(keys.Rand, hsv, inline: false);
        for (uint k = 0; k < keys.NumKeyFrames; k++) keys.Values![k] = scratch.Shift(keys.Values![k], hsv, inline: false);
        emitter.Buffer?.SetColorKeyFrames(keys);
        var texture = emitter.Buffer!.GetTexture();
        if (texture is null) return;
        var shifted = manager.FindRecoloredTexture(texture.Name, hsv) ?? manager.RecolorTexture(texture, hsv);
        if (shifted is not null)
        {
            emitter.Buffer!.SetTexture(shifted);
            shifted.ReleaseRef();
        }
        texture.ReleaseRef();
    }

    /// <summary>0048DD00(sphere, hsv): with no colour keys (+0xE0 below 1) the colour +0x168..+0x170 shifted with v
    /// clamped inline; else each 0x10 key at +0xD8 has its value shifted with v by 0048F3A0 (its time kept), one hsv
    /// scratch for all. Then the texture +0x1B4, when set: 0048CF90(its name) else 0048CB40(it); a result is set
    /// (0090C070) and its reference dropped.</summary>
    public static void ShiftSphere(EnbW3DAssetManager manager, EnbSphereRenderObjClass sphere, ReadOnlySpan<float> hsv)
    {
        var scratch = new HsvScratch();
        ref var keys = ref sphere.ColorChannel.Keys;
        if (keys.Count < 1) sphere.Color = scratch.Shift(sphere.Color, hsv, inline: true);
        else
            for (int k = 0; k < keys.Count; k++)
                keys[k] = new EnbPrimitiveVec3Key(scratch.Shift(keys[k].Value, hsv, inline: false), keys[k].Time);
        var texture = sphere.Texture;
        if (texture is null) return;
        var shifted = manager.FindRecoloredTexture(texture.Name, hsv) ?? manager.RecolorTexture(texture, hsv);
        if (shifted is null) return;
        sphere.SetTexture(shifted);
        shifted.ReleaseRef();
    }

    /// <summary>0048E0F0(ring, hsv): 0048DD00's steps on the ring: keys +0x100 (count +0x108), the colour
    /// +0x1A4..+0x1AC, the texture +0x1D0 set by 00911640.</summary>
    public static void ShiftRing(EnbW3DAssetManager manager, EnbRingRenderObjClass ring, ReadOnlySpan<float> hsv)
    {
        var scratch = new HsvScratch();
        ref var keys = ref ring.ColorChannel.Keys;
        if (keys.Count < 1) ring.Color = scratch.Shift(ring.Color, hsv, inline: true);
        else
            for (int k = 0; k < keys.Count; k++)
                keys[k] = new EnbPrimitiveVec3Key(scratch.Shift(keys[k].Value, hsv, inline: false), keys[k].Time);
        var texture = ring.Texture;
        if (texture is null) return;
        var shifted = manager.FindRecoloredTexture(texture.Name, hsv) ?? manager.RecolorTexture(texture, hsv);
        if (shifted is null) return;
        ring.SetTexture(shifted);
        shifted.ReleaseRef();
    }

    private static Vector3 Adjust(Vector3 colour, ReadOnlySpan<float> hsv)
    {
        Span<float> rgb = [colour.X, colour.Y, colour.Z];
        EnbHslAdjust.ApplyHslColorAdjustment(rgb, hsv);
        return new Vector3(rgb[0], rgb[1], rgb[2]);
    }

    private static void ShiftColourArray(EnbShareBuffer<uint> colours, int vertexCount, ReadOnlySpan<float> hsv)
    {
        if (colours.IsNull || vertexCount <= 0) return;
        Span<float> c = stackalloc float[4];
        for (int i = 0; i < vertexCount; i++)
        {
            EnbHslAdjust.Unpack(c, colours[i]);
            EnbHslAdjust.ApplyHslColorAdjustment(c[..3], hsv);
            EnbPointGroupClass.ClampColour(c);
            colours[i] = (uint)(EnbHslAdjust.Chop255(c[2]) | EnbHslAdjust.Chop255(c[3]) << 24
                | EnbHslAdjust.Chop255(c[0]) << 16 | EnbHslAdjust.Chop255(c[1]) << 8);
        }
    }

    // The hsv stack slot one shift function reuses. ConvertRgbToHsl leaves the hue as it was when no channel equals the
    // maximum (only with a NaN): after an earlier colour that is the earlier hue (kept); on the first colour nothing in
    // the call wrote the slot, so 0.
    private sealed class HsvScratch
    {
        private readonly float[] _hsv = new float[3];

        public Vector3 Shift(Vector3 colour, ReadOnlySpan<float> shift, bool inline)
        {
            Span<float> rgb = [colour.X, colour.Y, colour.Z];
            EnbHslAdjust.ConvertRgbToHsl(_hsv, rgb);
            if (inline) EnbHslAdjust.ShiftHsvInline(_hsv, shift);
            else EnbHslAdjust.ShiftHsv(_hsv, shift);
            EnbHslAdjust.ConvertHslToRgb(rgb, _hsv);
            return new Vector3(rgb[0], rgb[1], rgb[2]);
        }
    }
}
