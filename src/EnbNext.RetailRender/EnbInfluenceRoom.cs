using System.Numerics;
using EnbNext.Assets;

namespace EnbNext.RetailRender;

/// <summary>The influence / nebula object's room (0x34; CullableClass 008C8D70 with vtable 00B0776C: vt+0 0045CC10, vt+4
/// the scalar deleting destructor 00406E38 -> 007E9230 / 007E9260): +0x28 the room's render object (a CollectionClass
/// 00990240, wrapped in an HLodClass by 004061A4 when it is not one), +0x2C the boundary mesh, byte +0x30 the answer of
/// the boundary test (0093EC20) that means the point has left the room (1 only for room 0, set by 004061A4). Functions
/// (004061A4 as ConstructInfluenceOrNebulaClientObject_Type0A, 00990240), 009912B0, the vtable 00B0776C, 007E9230,
/// 007E9260, raw 007E87C0.</summary>
public sealed class EnbInfluenceRoom : EnbCullableClass
{
    /// <summary>+0x28.</summary>
    public EnbRenderObjClass? RenderObject;
    /// <summary>+0x2C.</summary>
    public EnbRenderObjClass? BoundaryMesh;
    /// <summary>+0x30.</summary>
    public bool LeaveAnswer;

    /// <summary>004061A4's room step for room i: the 0x34 object (008C8D70, vtable 00B0776C, +0x28 / +0x2C null, +0x30
    /// 0), +0x28 = a new empty CollectionClass 00990240, named "Room%02d" (00BA1614) through its vt+0x14.</summary>
    public static EnbInfluenceRoom Create(int index)
    {
        var room = new EnbInfluenceRoom();
        var collection = new EnbCollectionClass();
        room.RenderObject = collection;
        collection.SetName($"Room{index:00}");
        return room;
    }

    /// <summary>004061A4 after the sub-objects are added (raw 007E8B84..007E8C1E): +0x28 whose Class_ID (vt+0xC) is not
    /// 0x19 becomes a 0x130 HLodClass 0098BF30(its vt+0x10 name, [it], 1), and the old object is released (deleted at
    /// zero).</summary>
    public void WrapInHLod()
    {
        var obj = RenderObject!;
        if (obj.GetClassId() == 0x19) return;
        RenderObject = new EnbHLodClass(obj.GetName(), [obj], 1);
        obj.ReleaseRef();
    }

    /// <summary>The boundary mesh step of 004061A4: the "TempRoomPtrs[bidx]->BoundaryMesh == NULL" assert (influence line
    /// 0xD9, reported only; an earlier mesh is not released), then +0x2C = the mesh with a reference added.</summary>
    public void SetBoundaryMesh(EnbRenderObjClass mesh)
    {
        BoundaryMesh = mesh;
        mesh.AddRef();
    }

    /// <summary>004061A4's room build (007E8896..007E8CFE; the HLOD slots 0098D350..0098D4B0) over the hlod (vt+0xA8
    /// Get_Num_Bones rooms): a count of 0 or a Class_ID (vt+0xC) other than 0x19 reports (00B6E944, influence.cpp 00BA15E0,
    /// 0x119) and gives no rooms. Otherwise room i = <see cref="Create"/>(i); Get_Lod_Count (vt+0x1DC) not 1 reports
    /// (00BA15C0, 0xCB) and goes on; n = vt+0x1E0(0), the tree name (vt+0xCC) as "%s.%s" (00B70F54) with "NEBULA_ROOT"
    /// (00BA15B0). Per i &lt; n: bone = vt+0x1EC(0, i), the model vt+0x1E4(0, i) cloned (vt+8), added to the bone's room
    /// object (vt+0x68); its name (vt+0x10) compared without case (00A2A9A0, ASCII) with "%s.%s" of the tree name and the
    /// bone's name (vt+0xAC) and, when that differs, with the root name: a match makes a mesh (Class_ID 0) the room's
    /// boundary (a set one reports 00BA157C, 0xD9 first) and reports anything else (00B6E944, 0xDD); the clone released. Then
    /// per additional model i (vt+0x1F0): bone = vt+0x1FC(i), the model vt+0x1F4(i) cloned, the room's object wrapped (<see
    /// cref="WrapInHLod"/>), the clone added (vt+0x68) and released. Then per room: the bone transform (vt+0xB4(i)) set on
    /// the room object and the boundary mesh (vt+0x50), Set_Cull_Box 008C8DD0 from the boundary's box (vt+0xF4), and
    /// Add_Object (the system's vt+0x2C = 008D9360) with -1. Retail reads through a null model, boundary mesh or name
    /// untested: the port's dereference faults there as retail does.</summary>
    public static EnbInfluenceRoom[]? BuildRooms(EnbRenderObjClass hlod, EnbAABTreeCullSystem system,
        Action<uint, uint, int> report, out int count)
    {
        const uint File = 0x00BA15E0;
        count = hlod.GetNumBones();
        if (count == 0 || hlod.GetClassId() != 0x19)
        {
            report(0x00B6E944, File, 0x119);
            return null;
        }
        var h = (EnbHLodClass)hlod;
        var rooms = new EnbInfluenceRoom[count];
        try
        {
            for (int i = 0; i < count; i++) rooms[i] = Create(i);
            FillRooms(h, system, report, rooms);
        }
        catch
        {
            // Not retail's: nobody has the rooms yet, so they go here. What the system has of them goes with it.
            foreach (var room in rooms) room?.ReleaseRef();
            throw;
        }
        return rooms;
    }

    private static void FillRooms(EnbHLodClass h, EnbAABTreeCullSystem system, Action<uint, uint, int> report, EnbInfluenceRoom[] rooms)
    {
        const uint File = 0x00BA15E0;
        if (h.GetLodCount() != 1) report(0x00BA15C0, File, 0xCB);
        int n = h.GetLodModelCount(0);
        string tree = Format(h.GetHTree() is { } t ? t.Name : null);
        string rootName = tree + ".NEBULA_ROOT";
        for (int i = 0; i < n; i++)
        {
            int bone = h.GetLodModelBone(0, i);
            var model = h.PeekLodModel(0, i)!.Clone();
            try
            {
                rooms[bone].RenderObject!.AddSubObject(model);
                string boneName = tree + "." + Format(h.GetBoneName(bone));
                string name = model.GetName()!;
                if (AsciiEqualsIgnoreCase(name, boneName) || AsciiEqualsIgnoreCase(name, rootName))
                {
                    if (model.GetClassId() == 0)
                    {
                        if (rooms[bone].BoundaryMesh is not null) report(0x00BA157C, File, 0xD9);
                        rooms[bone].SetBoundaryMesh(model);
                    }
                    else report(0x00B6E944, File, 0xDD);
                }
            }
            finally { model.ReleaseRef(); }
        }
        int extra = h.GetAdditionalModelCount();
        for (int i = 0; i < extra; i++)
        {
            int bone = h.GetAdditionalModelBone(i);
            var model = h.PeekAdditionalModel(i)!.Clone();
            try
            {
                rooms[bone].WrapInHLod();
                rooms[bone].RenderObject!.AddSubObject(model);
            }
            finally { model.ReleaseRef(); }
        }
        for (int i = 0; i < rooms.Length; i++)
        {
            var room = rooms[i];
            var m = h.GetBoneTransform(i);
            room.RenderObject!.SetTransform(m);
            var boundary = room.BoundaryMesh!; // +0x2C vt+0x50 called untested (007E8F..): a room without one faults, as retail
            boundary.SetTransform(m);
            room.SetCullBox(boundary.GetBoundingBox(), false);
            system.AddObject(room, -1);
        }
    }

    /// <summary>"%s" of the MSVC printf: a null string prints "(null)".</summary>
    private static string Format(string? s) => s ?? "(null)";

    /// <summary>00A2A9A0 (_stricmp): ASCII letters folded, every other byte compared as is.</summary>
    public static bool AsciiEqualsIgnoreCase(ReadOnlySpan<char> a, ReadOnlySpan<char> b)
    {
        if (a.Length != b.Length) return false;
        for (int i = 0; i < a.Length; i++)
        {
            char x = a[i], y = b[i];
            if (x is >= 'A' and <= 'Z') x = (char)(x + 32);
            if (y is >= 'A' and <= 'Z') y = (char)(y + 32);
            if (x != y) return false;
        }
        return true;
    }

    /// <summary>004061A4's nebula fog fields from nebula.ini (007E8D7B..007E8F46): the section's FogColorR / G / B
    /// (ConfigGetInteger 009CA1C0, 0) each FILD times 1/255 (00AE8BB4) and stored as a float, then FogNearRange (009CA770,
    /// 0.0) and FogFarRange (1.0). Between also reads SkyBoxColorR / G / B (before its fog colour) the same way.</summary>
    public static (Vector3 Colour, float Near, float Far) ReadNebulaFog(EnbRetailIniDocument ini, string section)
    {
        int r = EnbRetailIni.GetInt(ini, section, "FogColorR", 0);
        int g = EnbRetailIni.GetInt(ini, section, "FogColorG", 0);
        int b = EnbRetailIni.GetInt(ini, section, "FogColorB", 0);
        var colour = new Vector3(Unpack(r), Unpack(g), Unpack(b));
        float near = EnbRetailIni.GetFloat(ini, section, "FogNearRange", 0f);
        float far = EnbRetailIni.GetFloat(ini, section, "FogFarRange", 1f);
        return (colour, near, far);
    }

    /// <summary>The Between section's SkyBoxColorR / G / B, as <see cref="ReadNebulaFog"/> reads a colour.</summary>
    public static Vector3 ReadSkyBoxColour(EnbRetailIniDocument ini)
        => new(Unpack(EnbRetailIni.GetInt(ini, "Between", "SkyBoxColorR", 0)),
            Unpack(EnbRetailIni.GetInt(ini, "Between", "SkyBoxColorG", 0)),
            Unpack(EnbRetailIni.GetInt(ini, "Between", "SkyBoxColorB", 0)));

    /// <summary>FILD (exact) then FMUL float 00AE8BB4 (1/255) at 24-bit precision, FSTP float.</summary>
    public static float Unpack(int v) => (float)EnbAABTreeCullSystem.Pc24(v * (double)OneOver255);

    /// <summary>00AE8BB4 (0x3B808081).</summary>
    private static readonly float OneOver255 = BitConverter.Int32BitsToSingle(0x3B808081);

    /// <summary>004061A4's tail on the 0x137 object (007E8F46..007E8FDE): its sub-object 0 (vt+0x64(0), referenced); the material info (vt+0x148, referenced) and its first vertex material (+0xC [0])
    /// referenced and given the emissive colour (0092EF70); a mesh (Class_ID 0) then has its model (0093EDB0, referenced) take pass 0's shader (+0x7C, +0x94) as (w &amp; ~0x1800) | 0x400 through 00497330 /
    /// 00497350 (00946D00), the model released; the sub-object released. Retail never releases the info and the material (raw 007E8F5E..007E8FDE): once the model is gone nothing points at them, and nobody
    /// sees it, so they are released here. A missing sub-object, material info or vertex material is read through untested, as retail; the sub-object is cast to MeshClass for vt+0x148 (only 0093ED80 is
    /// ported).</summary>
    public static void ApplyNebulaMaterial(EnbRenderObjClass obj, Vector3 emissive)
    {
        var sub = obj.GetSubObject(0)!;
        var mesh = (EnbMeshClass)sub;
        var info = mesh.GetMaterialInfo()!;
        var material = info.VertexMaterials[0]!;
        material.AddRef();
        material.SetEmissive(emissive);
        if (sub.GetClassId() == 0)
        {
            var model = EnbRenderObjectInstanceLocal.GetModel(mesh)!;
            var description = model.CurrentMaterial;
            description.SetShader((description.Shaders[0] & ~0x1800u) | 0x400u, 0);
            model.ReleaseRef();
        }
        material.ReleaseRef();
        info.ReleaseRef();
        sub.ReleaseRef();
    }

    /// <summary>007E9260: +0x28 released (deleted at zero) and 0, +0x2C released and 0, then the cullable base 008C8DC0
    /// (nothing).</summary>
    protected override void Destruct()
    {
        RenderObject?.ReleaseRef();
        RenderObject = null;
        BoundaryMesh?.ReleaseRef();
        BoundaryMesh = null;
    }
}
