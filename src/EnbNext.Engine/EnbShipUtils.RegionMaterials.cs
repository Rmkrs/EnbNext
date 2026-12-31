using System.Globalization;
using System.Numerics;
using EnbNext.Assets;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>One 0x20-byte element of a game object's +0xC8 vector (shipu's reg_mat_defs, a std::vector; its size
/// 00700E30 = (end - begin) &gt;&gt; 5, 0 without storage): +0 the metal index (below 0: none), +4 / +8 / +0xC the colour.
/// 0080F470 reads only these; +0x10..+0x1C are kept as words.</summary>
public struct EnbRegionMaterialDef
{
    /// <summary>+0</summary>
    public int Metal;
    /// <summary>+4, +8, +0xC</summary>
    public float R, G, B;
    /// <summary>+0x10, +0x14, +0x18, +0x1C</summary>
    public int Word10, Word14, Word18, Word1C;
}

public partial class EnbClientGameObject
{
    /// <summary>+0xC8: the region material definitions (0x20-byte elements, on the retail heap) InitializeShipVisualEffects 006FCB70 hands
    /// to 0080F220 with the render object (+0xAC) when 00700E30 counts any. Packet 00735ED0 gives them.</summary>
    public EnbHeapVector<EnbRegionMaterialDef> RegionMaterialDefs;

    /// <summary>+0xD8: a text on the retail heap, empty from 006F2820; 00736140 gives it one, 006FBEF0 and 006FF7A0 read it.</summary>
    public EnbHeapString Text0D8;
}

public static partial class EnbShipUtils
{
    /// <summary>The static ini document 00BE8D30 0080F470 loads from "metal_equivalent_rgbs.ini" (00BA75D8,
    /// IniDocumentLoadFile 009C82E0) while it is not loaded (IsIniDocumentLoaded 009C7B10).</summary>
    public static EnbRetailIniDocument? MetalIni;

    private static readonly EnbRetailIniDocument EmptyIni = EnbRetailIniDocument.Parse("");

    /// <summary>The epsilon 00B07F48 (a double, 0x3F70624DE0000000: 0.004f widened) 0080F470 compares each colour
    /// difference with (FCOMP double).</summary>
    private static readonly double MetalEpsilon = BitConverter.Int64BitsToDouble(0x3F70624DE0000000);

    /// <summary>00700E30 (fastcall): the element count of a +0xC8 vector (0 without storage).</summary>
    public static int RegionMaterialCount(ReadOnlySpan<EnbRegionMaterialDef> defs) => defs.Length;

    /// <summary>0080F220(robj, defs) (cdecl): 0080F250(robj, defs, 0, false).</summary>
    public static void ApplyRegionMaterials(EnbRenderObjClass? robj, ReadOnlySpan<EnbRegionMaterialDef> defs) =>
        ApplyRegionMaterials(robj, defs, 0, false);

    /// <summary>0080F250(robj, defs, index, weapon) (cdecl), in the asm order. A null robj
    /// reports ReportFailIfTriggered("!robj" 00B7200C, 00BA7530, 0xF9). Class_ID (vt+0xC) 0 (a mesh): with weapon set
    /// 0080F470(robj, defs, index), else nothing. Any other class: with no bones (vt+0xA8 not above 0) each sub-object
    /// (vt+0x64, referenced) gets 0080F250(it, defs, index, false) and is released; with bones, for each bone i the
    /// bone's index and flag start as the arguments; a name (vt+0xAC) starting '~' with two decimal digits after it
    /// takes the index d1 * 10 + d2, and when the argument flag is clear a name starting "~weap" (00BA7574, _strnicmp
    /// 5) sets the flag; then each object on the bone (vt+0x74 read once, vt+0x78(j, i) referenced) gets 0080F250(it,
    /// defs, the bone's index, the bone's flag) and is released. The sub-objects and bone objects are released without
    /// a test (a null one faults in retail).</summary>
    public static void ApplyRegionMaterials(EnbRenderObjClass? robj, ReadOnlySpan<EnbRegionMaterialDef> defs, int index, bool weapon)
    {
        if (robj is null)
        {
            EnbClientGameObject.ReportFailIfTriggered?.Invoke(0x00B7200C, 0x00BA7530, 0xF9);
            return;
        }
        if (robj.GetClassId() == 0)
        {
            if (weapon) ApplyRegionMetal(robj, defs, index);
            return;
        }
        int bones = robj.GetNumBones();
        if (bones <= 0)
        {
            int count = robj.GetNumSubObjects();
            for (int k = 0; k < count; k++)
            {
                var sub = robj.GetSubObject(k);
                ApplyRegionMaterials(sub, defs, index, false);
                (sub!).ReleaseRef();
            }
            return;
        }
        for (int bone = 0; bone < bones; bone++)
        {
            string name = robj.GetBoneName(bone)!;
            int boneIndex = index;
            bool boneWeapon = weapon;
            if (name.Length > 0 && name[0] == '~')
            {
                if (name.Length > 2 && name[1] >= '0' && name[1] <= '9' && name[2] >= '0' && name[2] <= '9')
                    boneIndex = (name[1] - '0') * 10 + (name[2] - '0');
                if (!weapon && EnbAttachEffectObject.StrNICmp(name, "~weap", 5) == 0) boneWeapon = true;
            }
            int n = robj.GetNumSubObjectsOnBone(bone);
            for (int j = 0; j < n; j++)
            {
                var obj = robj.GetSubObjectOnBone(j, bone);
                ApplyRegionMaterials(obj, defs, boneIndex, boneWeapon);
                (obj!).ReleaseRef();
            }
        }
    }

    /// <summary>0080F470(mesh, defs, index) (cdecl), in the asm order. An index not below the vector's size (or no
    /// storage) reports ReportFailIfTriggered("current_region &gt;= reg_mat_defs.size" 00BA75F8, 00BA7530, 0x9D) and
    /// returns. The ini 00BE8D30 loaded when it is not; the colour = the element's +4..+0xC, or with a metal index not
    /// below 0 the floats R / G / B (009CA770, default 1.0) of the section "Metal-%02d" (00BA75C8). The material info
    /// (vt+0x148, referenced; null: "!minfo" line 0xB4); its vertex material count (+0x18) n; each vertex material i (+0xC
    /// [i], referenced; null: "!vmat" line 0xBA, return) whose name (+0x1C) starts "~s1" (00BA75C4, 3) has its diffuse
    /// (0092EE20) and ambient (0092ED90) compared, x, y, z of each, with the colour: |a - b| (float) above the epsilon
    /// (FCOMP double; unordered is not) on any -&gt; the material released; RenderObjectEnsureUniqueModelData
    /// 00940300(mesh, the model's range list +0x84 not empty); the material info again (vt+0x148; null: "!minfo" line
    /// 0xD9, return); a count other than n: "vmat_count != minfo-&gt;Vertex_Material_ Count" (00BA757C) line 0xDA, return;
    /// n 1: material 0 (null: "!vmat" line 0xDF, return) gets Set_Ambient 0092EDC0 and Set_Diffuse 0092EE50 of the colour
    /// without a name test; else each material (null: "!vmat" line 0xEB, return) whose name starts "~s1" gets both; then
    /// the walk ends. The materials and the info are released; every report is ReportFailIfTriggered with
    /// 00BA7530.</summary>
    public static void ApplyRegionMetal(EnbRenderObjClass robj, ReadOnlySpan<EnbRegionMaterialDef> defs, int index)
    {
        if ((uint)index >= (uint)defs.Length)
        {
            Fail(0x00BA75F8, 0x9D);
            return;
        }
        var ini = MetalIni ??= EnbClientGameObject.Files is { } files ? EnbRenderStateListStore.ReadIni(files, "metal_equivalent_rgbs.ini") : null;
        ref readonly var def = ref defs[index];
        var colour = new Vector3(def.R, def.G, def.B);
        if (def.Metal >= 0)
        {
            string section = "Metal-" + def.Metal.ToString("00", CultureInfo.InvariantCulture);
            var doc = ini ?? EmptyIni;
            float r = EnbRetailIni.GetFloat(doc, section, "R", 1.0f);
            float g = EnbRetailIni.GetFloat(doc, section, "G", 1.0f);
            float b = EnbRetailIni.GetFloat(doc, section, "B", 1.0f);
            colour = new Vector3(r, g, b);
        }
        var mesh = ((EnbMeshClass)robj);
        var info = mesh.GetMaterialInfo();
        if (info.IsNull)
        {
            Fail(0x00BA75B4, 0xB4);
            return;
        }
        int n = info.VertexMaterials.Count;
        for (int i = 0; i < n; i++)
        {
            var vmat = info.VertexMaterials[i];
            if (vmat is null)
            {
                Fail(0x00BA75BC, 0xBA);
                info.ReleaseRef();
                return;
            }
            vmat.AddRef();
            if (EnbAttachEffectObject.StrNICmp(vmat.Name, "~s1", 3) != 0 || !Differs(vmat.GetDiffuse(), vmat.GetAmbient(), colour))
            {
                vmat.ReleaseRef();
                continue;
            }
            vmat.ReleaseRef();
            bool force = mesh.Model!.HasRangeRecords;
            EnbRenderObjectInstanceLocal.EnsureUniqueModelData(mesh, force);
            var again = mesh.GetMaterialInfo();
            if (!again.IsNull) again.AddRef();
            info.ReleaseRef();
            info = again;
            if (!again.IsNull) again.ReleaseRef();
            if (info.IsNull)
            {
                Fail(0x00BA75B4, 0xD9);
                return;
            }
            if (n != info.VertexMaterials.Count)
            {
                Fail(0x00BA757C, 0xDA);
                info.ReleaseRef();
                return;
            }
            if (n == 1)
            {
                var only = info.VertexMaterials[0];
                if (only is null)
                {
                    Fail(0x00BA75BC, 0xDF);
                    info.ReleaseRef();
                    return;
                }
                only.AddRef();
                only.SetAmbient(colour);
                only.SetDiffuse(colour);
                only.ReleaseRef();
            }
            else
            {
                for (int k = 0; k < n; k++)
                {
                    var m = info.VertexMaterials[k];
                    if (m is null)
                    {
                        Fail(0x00BA75BC, 0xEB);
                        info.ReleaseRef();
                        return;
                    }
                    m.AddRef();
                    if (EnbAttachEffectObject.StrNICmp(m.Name, "~s1", 3) == 0)
                    {
                        m.SetAmbient(colour);
                        m.SetDiffuse(colour);
                    }
                    m.ReleaseRef();
                }
            }
            break;
        }
        info.ReleaseRef();
    }

    private static void Fail(uint expression, int line) => EnbClientGameObject.ReportFailIfTriggered?.Invoke(expression, 0x00BA7530, line);

    // The six FLD / FSUB float / FABS / FCOMP double tests of 0080F470 in the asm order: diffuse x, y, z, then ambient
    // x, y, z, each against r, g, b; TEST AH,0x41 / JZ takes only a greater value.
    private static bool Differs(Vector3 diffuse, Vector3 ambient, Vector3 c) =>
        (double)MathF.Abs(diffuse.X - c.X) > MetalEpsilon || (double)MathF.Abs(diffuse.Y - c.Y) > MetalEpsilon ||
        (double)MathF.Abs(diffuse.Z - c.Z) > MetalEpsilon || (double)MathF.Abs(ambient.X - c.X) > MetalEpsilon ||
        (double)MathF.Abs(ambient.Y - c.Y) > MetalEpsilon || (double)MathF.Abs(ambient.Z - c.Z) > MetalEpsilon;
}
