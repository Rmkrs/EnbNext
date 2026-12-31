using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>One 0x20-byte element of the colour vector 00780810 builds on its stack (std::vector, insert 0062A0A0; the
/// element copy 0062A560 copies its eight dwords): two halves of +0 the index (not negative: the three colours are
/// forced to 1.0f) and +4 / +8 / +0xC the colour, the second half at +0x10..+0x1C.</summary>
public struct EnbShipColorizationEntry
{
    /// <summary>+0</summary>
    public int Index0;
    /// <summary>+4, +8, +0xC</summary>
    public float R0, G0, B0;
    /// <summary>+0x10</summary>
    public int Index1;
    /// <summary>+0x14, +0x18, +0x1C</summary>
    public float R1, G1, B1;
}

public static partial class EnbShipUtils
{
    /// <summary>0080FCE0(robj, entries, map, colours) (cdecl): 0080FD10(robj, entries, the map's +0x10 (<see cref="EnbEnvironmentMap.Axis"/>, the axis 00812390 hands to
    /// its grid mappers' +0x30), colours). The colours are the caller's +0x158 (the avatar object's AvatarData +0x60).</summary>
    public static void ColorizeModel(EnbRenderObjClass? robj, ReadOnlySpan<EnbShipColorizationEntry> entries,
        EnbEnvironmentMap map, EnbClientAvatarData colours) =>
        ColorizeTree(robj, entries, map.Axis, colours);

    /// <summary>0080FD10(robj, entries, axis, colours) (cdecl), in the asm order. A null robj reports
    /// ReportFailIfTriggered("robj" 00B7200C, 00BA7530, 0x12E). Class_ID (vt+0xC) not 0: each sub-object (vt+0x60 count
    /// read once, vt+0x64(i) referenced) gets 0080FD10 and is released. Class_ID 0: the name (vt+0x10) after its first
    /// '.' (strchr, + 1), else the whole name (vt+0x10 called again); <see cref="ColorizationKind"/> picks the region
    /// (the entry index); none -> return; else 00812390(robj, entries, region, axis, colours).</summary>
    public static void ColorizeTree(EnbRenderObjClass? robj, ReadOnlySpan<EnbShipColorizationEntry> entries, int axis,
        EnbClientAvatarData colours)
    {
        if (robj is null)
        {
            EnbClientGameObject.ReportFailIfTriggered?.Invoke(0x00B7200C, 0x00BA7530, 0x12E);
            return;
        }
        if (robj.GetClassId() != 0)
        {
            int count = robj.GetNumSubObjects();
            for (int i = 0; i < count; i++)
            {
                var sub = robj.GetSubObject(i);
                ColorizeTree(sub, entries, axis, colours);
                // The release has no test (a null sub-object faults in retail).
                (sub!).ReleaseRef();
            }
            return;
        }
        string name = robj.GetName()!;
        int dot = name.IndexOf('.');
        var text = name.AsSpan(dot + 1); // the whole name without one
        int region = ColorizationKind(text);
        if (region < 0) return;
        ApplyShipColorization(robj, entries, region, axis, ColoursOf(colours));
    }

    /// <summary>0080FD10's name test (0080FD6E), each _strncmp 00A26730 over the prefix's strlen and the next letter
    /// compared signed (CMP BL, JL / JLE): "SHIRT" (00BA7634) and a digit -> 0; else "ARM" (00BA7628) and a digit -> 0;
    /// else a strlen not below 5 and "HEAD" -> 0; else "PANT" (00BA762C) and a digit -> 1; else -1 (no 00812390
    /// call).</summary>
    public static int ColorizationKind(ReadOnlySpan<char> name)
    {
        if (PrefixAndDigit(name, "SHIRT")) return 0;
        if (PrefixAndDigit(name, "ARM")) return 0;
        if (name.Length >= 5 && name[0] == 'H' && name[1] == 'E' && name[2] == 'A' && name[3] == 'D') return 0;
        if (PrefixAndDigit(name, "PANT")) return 1;
        return -1;
    }

    // _strncmp(name, prefix, strlen(prefix)) == 0, then name[strlen(prefix)] (the terminator when the name is the prefix)
    // as a signed char between '0' and '9'.
    private static bool PrefixAndDigit(ReadOnlySpan<char> name, string prefix)
    {
        if (!name.StartsWith(prefix, StringComparison.Ordinal)) return false;
        int c = name.Length > prefix.Length ? (sbyte)(byte)name[prefix.Length] : 0;
        return c >= '0' && c <= '9';
    }

    /// <summary>0080EFF0(robj, regions, map) (cdecl): 0080F020(robj, regions, 0, the map's +0x10).</summary>
    public static void ColorizeShip(EnbRenderObjClass? robj, ReadOnlySpan<EnbShipColorizationEntry> regions, EnbEnvironmentMap map) =>
        ColorizeShip(robj, regions, 0, map.Axis);

    /// <summary>0080F020(robj, regions, region, axis) (cdecl). Without a robj it is reported (0x6D). A mesh gets the colours of the region (<see
    /// cref="ApplyShipColorization(EnbRenderObjClass, ReadOnlySpan{EnbShipColorizationEntry}, int, int, Vector3)"/>, black for a "~SK"). Else the parts, or with bones those on each
    /// bone; a bone whose name begins with '~' and two digits names the region of what hangs on it.</summary>
    public static void ColorizeShip(EnbRenderObjClass? robj, ReadOnlySpan<EnbShipColorizationEntry> regions, int region, int axis)
    {
        if (robj is null)
        {
            EnbClientGameObject.ReportFailIfTriggered?.Invoke(0x00B7200C, 0x00BA7530, 0x6D);
            return;
        }
        if (robj.GetClassId() == 0)
        {
            ApplyShipColorization(robj, regions, region, axis, Vector3.Zero);
            return;
        }
        int bones = robj.GetNumBones();
        if (bones <= 0)
        {
            int count = robj.GetNumSubObjects();
            for (int i = 0; i < count; i++)
            {
                var part = robj.GetSubObject(i);
                ColorizeShip(part, regions, region, axis);
                part!.ReleaseRef();
            }
            return;
        }
        for (int bone = 0; bone < bones; bone++)
        {
            string name = robj.GetBoneName(bone)!;
            int here = region;
            if (At(name, 0) == '~' && char.IsAsciiDigit(At(name, 1)) && char.IsAsciiDigit(At(name, 2))) here = (name[1] - '0') * 10 + (name[2] - '0');
            int count = robj.GetNumSubObjectsOnBone(bone);
            for (int i = 0; i < count; i++)
            {
                var part = robj.GetSubObjectOnBone(i, bone);
                ColorizeShip(part, regions, here, axis);
                part!.ReleaseRef();
            }
        }
    }

    /// <summary>00812390(robj, entries, region, axis, colours) (cdecl), part 1 in the asm order. No storage or a region
    /// not below the count (unsigned) -> ReportFailIfTriggered("current_region &gt;= reg_mat_defs.size" 00BA75F8,
    /// 00BA7530, 0x3AA), return. Each half of entry [region] (+0 with +4..+0xC, then +0x10 with +0x14..+0x1C) gets a new
    /// 0x34 mapper (<see cref="ColorizationMapper"/>; an index other than -2, -1 or not negative ->
    /// ReportAssertionFailure("0" 00B6E944, 00BA7530, 0x3C6 / 0x3E2) and return, the second releasing the first mapper),
    /// its stage word (2, 0xC, 0xB) and its colour (the entry's, or 0x3E800000 = 0.25f three times for an index not below
    /// 0). Then the material info (vt+0x148; none -> "!minfo" 00BA75B4, 0x3ED); its vertex materials (+0xC [i] below the
    /// count +0x18, each referenced; none -> "!vmat" 00BA75BC, 0x3F5) scanned by name (+0x1C): '~', 'S' / 's', then '1'
    /// (S1), '2' (S2), 'K' / 'k' (SK); none of the three -> return; RenderObjectEnsureUniqueModelData 00940300(robj, the
    /// model's (+0x8C) +0x84 list not empty: [+0x8C] != +0x88); the material info again (none -> "!minfo" 0x411); a count
    /// other than the first -> "vmat_count == minfo-&gt;Vertex_Material_Count" 00BA757C, 0x412. Each early return
    /// releases the material info, the second mapper, then the first. The rest (a count of 1 or more) follows in <see
    /// cref="ApplyShipColorizationMaterials"/>. </summary>
    public static void ApplyShipColorization(EnbRenderObjClass robj, EnbStdVector<EnbShipColorizationEntry> entries,
        int region, int axis, EnbClientAvatarData colours) => ApplyShipColorization(robj, entries.AsSpan(), region, axis, ColoursOf(colours));

    /// <summary>The same with the three colours of the argument.</summary>
    public static void ApplyShipColorization(EnbRenderObjClass robj, ReadOnlySpan<EnbShipColorizationEntry> entries,
        int region, int axis, Vector3 colours)
    {
        if ((uint)region >= (uint)entries.Length)
        {
            Fail(0x00BA75F8, 0x3AA);
            return;
        }
        var entry = entries[region];
        if (!ColorizationStage(entry.Index0, out int stage0))
        {
            Assert(0x3C6);
            return;
        }
        var colour0 = entry.Index0 < 0 ? new Vector3(entry.R0, entry.G0, entry.B0) : new Vector3(0.25f, 0.25f, 0.25f);
        // The second half re-reads the vector's storage (+4) as retail does; the element is the same.
        entry = entries[region];
        if (!ColorizationStage(entry.Index1, out int stage1))
        {
            Assert(0x3E2);
            return;
        }
        var colour1 = entry.Index1 < 0 ? new Vector3(entry.R1, entry.G1, entry.B1) : new Vector3(0.25f, 0.25f, 0.25f);
        var info = robj.GetMaterialInfo();
        if (info.IsNull)
        {
            Fail(0x00BA75B4, 0x3ED);
            return;
        }
        int count = info.VertexMaterials.Count;
        bool s1 = false, s2 = false, sk = false;
        for (int i = 0; i < count; i++)
        {
            var vmat = info.VertexMaterials[i];
            if (vmat is null)
            {
                Fail(0x00BA75BC, 0x3F5);
                info.ReleaseRef();
                return;
            }
            vmat.AddRef();
            string name = vmat.Name;
            if (At(name, 0) == '~' && At(name, 1) is 'S' or 's')
            {
                switch (At(name, 2))
                {
                    case '1': s1 = true; break;
                    case '2': s2 = true; break;
                    case 'K' or 'k': sk = true; break;
                }
            }
            vmat.ReleaseRef();
        }
        if (!s1 && !s2 && !sk)
        {
            info.ReleaseRef();
            return;
        }
        var mesh = (EnbMeshClass)robj;
        bool force = mesh.Model!.HasRangeRecords;
        EnbRenderObjectInstanceLocal.EnsureUniqueModelData(mesh, force);
        // StorePointerResult into a temporary, referenced into the slot, the old info released, the temporary released.
        var again = robj.GetMaterialInfo();
        if (!again.IsNull) again.AddRef();
        info.ReleaseRef();
        info = again;
        if (!again.IsNull) again.ReleaseRef();
        if (info.IsNull)
        {
            Fail(0x00BA75B4, 0x411);
            return;
        }
        if (count != info.VertexMaterials.Count)
        {
            Fail(0x00BA757C, 0x412);
            info.ReleaseRef();
            return;
        }
        // Retail makes both before it looks at the mesh, and lets go of what it does not need: most meshes need one or none. Nobody sees the difference.
        var first = s1 ? ColorizationMapper(entry.Index0, axis) : null;
        var second = s2 ? ColorizationMapper(entry.Index1, axis) : null;
        ApplyShipColorizationMaterials(mesh, info, count, first, stage0, colour0, second, stage1, colour1, colours, s1, s2, sk);
    }

    /// <summary>00812390's per-half mapper (008123E6..008127E3): AllocateMemory(0x34) and, for index -2,
    /// EnbAxisGridClassicMapperClass 00939EE0(0.0, 4, 0, 0xFF, axis, 1) with the stage word 2; -1:
    /// EnbAxisGridMapperClass 0093A890(0.0, 1, 0, 3, axis, 1) with 0xC; not negative: 0093A890(0.0, 2, 0, index, axis,
    /// 1) with 0xB; any other: null (the caller's assertion). 008138F0 stores the new mapper into a temporary (a plain
    /// pointer store), the slot takes a reference and the temporary is released, leaving the count 1.</summary>
    private static EnbAxisGridMapperClass ColorizationMapper(int index, int axis)
    {
        EnbAxisGridMapperClass mapper;
        if (index == -2)
        {
            mapper = new EnbAxisGridClassicMapperClass(0f, 4, 0, 0xFF, axis, 1, EnbTextureMapperClass.ConstructionTime());
        }
        else if (index == -1)
        {
            mapper = new EnbAxisGridMapperClass(0f, 1, 0, 3, axis, 1, EnbTextureMapperClass.ConstructionTime());
        }
        else
        {
            mapper = new EnbAxisGridMapperClass(0f, 2, 0, unchecked((uint)index), axis, 1, EnbTextureMapperClass.ConstructionTime());
        }
        mapper.AddRef();
        mapper.ReleaseRef();
        return mapper;
    }

    /// <summary>The stage word of the same cases; false for an index that is none of them.</summary>
    private static bool ColorizationStage(int index, out int stage)
    {
        stage = index switch { -2 => 2, -1 => 0xC, >= 0 => 0xB, _ => 0 };
        return stage != 0;
    }

    // A name byte, the terminator past the end (as the C string reads it).
    private static char At(string text, int i) => i < text.Length ? text[i] : '\0';

    /// <summary>00812390 from the count compare on: one vertex material (<see cref="ApplyShipColorizationOne"/>) or
    /// several (<see cref="ApplyShipColorizationSeveral"/>).</summary>
    private static void ApplyShipColorizationMaterials(EnbMeshClass mesh, EnbMaterialInfoClass info, int count,
        EnbAxisGridMapperClass? first, int stage0, Vector3 colour0, EnbAxisGridMapperClass? second, int stage1,
        Vector3 colour1, Vector3 colours, bool s1, bool s2, bool sk)
    {
        if (count != 1)
        {
            ApplyShipColorizationSeveral(mesh, info, count, first, stage0, colour0, second, stage1, colour1, colours, s1, s2);
            return;
        }
        ApplyShipColorizationOne(mesh, info, first, stage0, colour0, second, stage1, colour1, colours, s1, sk);
    }

    /// <summary>00812390's one-vertex-material path (00812B4B..00812BD5 and 00812D2A..00812F2C), in the asm order:
    /// vertex material 0 (+0xC [0], referenced; none -&gt; "!vmat" 00BA75BC, 0x417, the releases, return). No SK in the
    /// scan: +0x6C = 1; without S1 the second mapper referenced into +0x24 (the old one released) and Set_Ambient
    /// 0092EDC0 / Set_Diffuse 0092EE50 of the second colour with the second stage word, else the same with the first;
    /// the model (0093EDB0, referenced; none -&gt; "!meshmdl" 00BA7904, 0x433, the releases, return); the pass 0 shader
    /// (00813880) AND 0xFF0FFFFF OR (the stage word SHL 0x14) stored by 00497350 (00946D00); with a pass 0 per-polygon
    /// shader array (+0x7C's +0xE4) each polygon below the model's +0x24 (read once) gets its shader (00946FD0)
    /// rewritten the same way (008138B0 / 00946DF0); the model released. SK in the scan: both setters with the colours
    /// argument. Then the material, the material info, the second mapper and the first released.</summary>
    private static void ApplyShipColorizationOne(EnbMeshClass mesh, EnbMaterialInfoClass info,
        EnbAxisGridMapperClass? first, int stage0, Vector3 colour0, EnbAxisGridMapperClass? second, int stage1,
        Vector3 colour1, Vector3 colours, bool s1, bool sk)
    {
        var vmat = info.VertexMaterials[0];
        if (vmat is null)
        {
            Fail(0x00BA75BC, 0x417);
            info.ReleaseRef();
            second?.ReleaseRef();
            first?.ReleaseRef();
            return;
        }
        vmat.AddRef();
        if (!sk)
        {
            int stage;
            if (!s1)
            {
                SetColourMapper(vmat, second!);
                vmat.SetAmbient(colour1);
                vmat.SetDiffuse(colour1);
                stage = stage1;
            }
            else
            {
                SetColourMapper(vmat, first!);
                vmat.SetAmbient(colour0);
                vmat.SetDiffuse(colour0);
                stage = stage0;
            }
            var model = EnbRenderObjectInstanceLocal.GetModel(mesh);
            if (model is null)
            {
                Fail(0x00BA7904, 0x433);
                vmat.ReleaseRef();
                info.ReleaseRef();
                second?.ReleaseRef();
                first?.ReleaseRef();
                return;
            }
            model.CurrentMaterial.SetShader(StageShader(model.CurrentMaterial.Shaders[0], stage), 0);
            if (!model.CurrentMaterial.PolygonShaders[0].IsNull)
            {
                int polygons = model.PolygonCount;
                for (int i = 0; i < polygons; i++)
                    model.CurrentMaterial.SetPolygonShader(i, StageShader(model.CurrentMaterial.GetShader(i, 0), stage), 0);
            }
            model.ReleaseRef();
        }
        else
        {
            var rgb = colours;
            vmat.SetAmbient(rgb);
            vmat.SetDiffuse(rgb);
        }
        vmat.ReleaseRef();
        info.ReleaseRef();
        second?.ReleaseRef();
        first?.ReleaseRef();
    }

    /// <summary>00812390's several-vertex-material path (from 00812BDA, the 0x447 loop), in the asm order. Each vertex
    /// material i (+0xC [i], referenced; none -&gt; "!vmat" 00BA75BC, 0x447, the releases, return) named '~', 'S' / 's'
    /// and then: '1' -&gt; +0x6C = 1, the first mapper referenced into +0x24 (stage 1; the old one released), Set_Ambient
    /// 0092EDC0 and Set_Diffuse 0092EE50 of the first colour; '2' -&gt; the same with the second mapper and colour; 'K' /
    /// 'k' -&gt; both setters with the colours argument (the AvatarData +0x60 floats); then released. Then the model
    /// (0093EDB0, referenced; 0078A5F0 a plain store; none -&gt; "!meshmdl" 00BA7904, 0x45B, the releases, return). Its
    /// current description (+0x7C) without a pass 0 per-polygon shader array (+0xE4): no S1 and no S2 -&gt; nothing; both
    /// -&gt; "primary material present ..." 00BA78C0, 0x460, the releases, return; else the pass 0 shader (00813880,
    /// +0x94) with bits 20..23 cleared (AND 0xFF0FFFFF) OR the stage word of the present one (S1 the first's) shifted left
    /// 20, stored by 00497350 (00946D00 on +0x7C). With the array: each polygon i below the model's +0x24 takes the vertex
    /// material (00946F80, referenced) of its first vertex (the ushort at +0x2C's array + i * 6); named '~', 'S' / 's',
    /// '1' / '2' -&gt; its shader (00946FD0) rewritten the same way with the first / second stage word and stored by
    /// 008138B0 (00946DF0); the material released. Then the model, the material info, the second mapper and the first
    /// released.</summary>
    private static void ApplyShipColorizationSeveral(EnbMeshClass mesh, EnbMaterialInfoClass info, int count,
        EnbAxisGridMapperClass? first, int stage0, Vector3 colour0, EnbAxisGridMapperClass? second, int stage1,
        Vector3 colour1, Vector3 colours, bool s1, bool s2)
    {
        for (int i = 0; i < count; i++)
        {
            var vmat = info.VertexMaterials[i];
            if (vmat is null)
            {
                Fail(0x00BA75BC, 0x447);
                info.ReleaseRef();
                second?.ReleaseRef();
                first?.ReleaseRef();
                return;
            }
            vmat.AddRef();
            string name = vmat.Name;
            if (At(name, 0) == '~' && At(name, 1) is 'S' or 's')
            {
                char c = At(name, 2);
                if (c == '1')
                {
                    SetColourMapper(vmat, first!);
                    vmat.SetAmbient(colour0);
                    vmat.SetDiffuse(colour0);
                }
                else if (c == '2')
                {
                    SetColourMapper(vmat, second!);
                    vmat.SetAmbient(colour1);
                    vmat.SetDiffuse(colour1);
                }
                else if (c is 'K' or 'k')
                {
                    var rgb = colours;
                    vmat.SetAmbient(rgb);
                    vmat.SetDiffuse(rgb);
                }
            }
            vmat.ReleaseRef();
        }
        var model = EnbRenderObjectInstanceLocal.GetModel(mesh);
        if (model is null)
        {
            Fail(0x00BA7904, 0x45B);
            info.ReleaseRef();
            second?.ReleaseRef();
            first?.ReleaseRef();
            return;
        }
        if (model.CurrentMaterial.PolygonShaders[0].IsNull)
        {
            if (s1 && s2)
            {
                Fail(0x00BA78C0, 0x460);
                model.ReleaseRef();
                info.ReleaseRef();
                second?.ReleaseRef();
                first?.ReleaseRef();
                return;
            }
            if (s1 || s2)
            {
                uint shader = model.CurrentMaterial.Shaders[0];
                int stage = s1 ? stage0 : stage1;
                model.CurrentMaterial.SetShader(StageShader(shader, stage), 0);
            }
        }
        else
        {
            int polygons = model.PolygonCount;
            for (int i = 0; i < polygons; i++)
            {
                var vmat = model.CurrentMaterial.GetVertexMaterial(model.PolygonIndices![i * 3], 0);
                vmat?.AddRef();
                string name = vmat!.Name;
                if (At(name, 0) == '~' && At(name, 1) is 'S' or 's' && At(name, 2) is '1' or '2')
                {
                    uint shader = model.CurrentMaterial.GetShader(i, 0);
                    int stage = At(name, 2) == '1' ? stage0 : stage1;
                    model.CurrentMaterial.SetPolygonShader(i, StageShader(shader, stage), 0);
                }
                vmat.ReleaseRef();
            }
        }
        model.ReleaseRef();
        info.ReleaseRef();
        second?.ReleaseRef();
        first?.ReleaseRef();
    }

    // +0x6C = 1, then the mapper referenced, the old stage 1 mapper (+0x24) released, the new one stored.
    private static void SetColourMapper(EnbVertexMaterialClass vmat, EnbAxisGridMapperClass mapper)
    {
        vmat.Dirty = true;
        mapper.AddRef();
        vmat.Mappers[1]?.ReleaseRef();
        vmat.Mappers[1] = mapper;
    }

    // The shader word with bits 20..23 cleared (AND 0xFF0FFFFF) OR the stage word shifted left 20 (SHL 0x14).
    private static uint StageShader(uint shader, int stage) => (shader & 0xFF0FFFFFu) | unchecked((uint)(stage << 20));

    // The colours argument: the AvatarData +0x60, +0x64, +0x68 floats.
    private static Vector3 ColoursOf(EnbClientAvatarData colours) => new(
        BitConverter.Int32BitsToSingle(colours.ReadInt32(0x60)), BitConverter.Int32BitsToSingle(colours.ReadInt32(0x64)),
        BitConverter.Int32BitsToSingle(colours.ReadInt32(0x68)));
}
