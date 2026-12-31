using System.Numerics;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>One 0x20-byte decoration vertex 0047C6A0 appends: the transformed position, the rotated normal, the UV.</summary>
public struct EnbLandDecorationVertex
{
    /// <summary>+0x00.</summary>
    public Vector3 Position;
    /// <summary>+0x0C.</summary>
    public Vector3 Normal;
    /// <summary>+0x18.</summary>
    public Vector2 UV;
}

/// <summary>LandClass's decorations (0047A2F0 and its helpers).</summary>
public static unsafe class EnbLandDecorations
{
    /// <summary>0047C6A0(mesh, vertices, indices, baseIndex, tm, scale) (from its asm): the mesh's model (+0x8C); the UVs
    /// of pass 0 stage 0 of its current material (0047F520 on +0x7C); the triangles (+0x2C) and positions (+0x30) (data at
    /// +8), the normals through 0092C680. No triangles or no positions: 0. Per vertex (+0x28 of them): x, y, z = scale
    /// times the position; the point ((z m13 + y m12) + x m11) + m14, ((x m21 + z m23) + y m22) + m24, ((x m31 + z m33) +
    /// y m32) + m34; the normal through 008C26C0 (0 without normals); the UV (0 without UVs); appended (0047DE10). Per
    /// triangle (+0x24 of them): each of its three indices plus baseIndex appended as a word (0047E150 twice, the third
    /// inline), the largest index seen kept (an x87 compare of the two, __ftol back). The result is that largest index
    /// (the model's own, without baseIndex), 0 when there are no triangles.</summary>
    public static ushort AppendMesh(EnbMeshClass mesh, ref EnbHeapVector<EnbLandDecorationVertex> vertices, ref EnbHeapVector<ushort> indices,
        int baseIndex, in EnbMatrix3D tm, float scale)
    {
        var model = mesh.Model!;
        var uvs = StageUVs(model.CurrentMaterial, 0, 0);
        var triangles = model.PolygonIndices;
        var positions = model.Positions;
        var normals = Normals(model);
        if (triangles.IsNull || positions.IsNull) return 0;
        for (int i = 0; i < model.VertexCount; i++)
        {
            var p = positions[i];
            float x = scale * p.X, y = scale * p.Y, z = scale * p.Z;
            var v = new EnbLandDecorationVertex
            {
                Position = new Vector3(
                    z * tm.M13 + y * tm.M12 + x * tm.M11 + tm.M14,
                    x * tm.M21 + z * tm.M23 + y * tm.M22 + tm.M24,
                    x * tm.M31 + z * tm.M33 + y * tm.M32 + tm.M34),
            };
            if (!normals.IsNull) v.Normal = tm.RotateVector(normals[i]);
            if (!uvs.IsNull) v.UV = uvs[i];
            vertices.Append(v);
        }
        uint max = 0;
        for (int t = 0; t < model.PolygonCount; t++)
        {
            for (int k = 0; k < 3; k++)
            {
                uint index = triangles[t * 3 + k];
                if (index > max) max = index;
                indices.Append((ushort)(index + baseIndex));
            }
        }
        return (ushort)max;
    }

    /// <summary>0047A2F0(land, names, placements) (x87 for the float sequences). Nothing without placements. +0x190 /
    /// +0x191 = 0. Nothing more when the height field's +0x18 (Wrapping) is set. With +0x135 DAT_00BFAE52 (PriGradientFix) =
    /// 1 around the creation: per name the asset manager's Create_Render_Obj (DAT_00BFAEE0 vt+0x14; none: give up, the flag
    /// left as it is), its ".d" part 0047C580(obj, 1) appended to the first list and its ".s" part 0047C580(obj, 0) to the
    /// second (0047D690, null entries kept), the object released. The first ".d" mesh gives +0x178 its material info's
    /// texture 0 (vt+0x148, 00951E00), +0x17C its pass 0 shader (00946FD0 on the model's +0x7C) and +0x180 its vertex
    /// material 0; the first ".s" mesh +0x184 and +0x188 alike (no texture). Neither found: give up. Every other mesh must
    /// have the texture of +0x178 and the same shader and vertex material checksum (0092ED00, recomputed when dirty) as the
    /// first, else give up. Then +0x190 / +0x191 = found; per patch cell four vectors and two word counters. Per placement:
    /// with +0x190 the placement gets read and its ".d" mesh, if any, appended (0047C6A0) to the cell of (m14, m24)
    /// (00463E00, then __ftol(floor(u / (float)+0xFC)) and alike for v, each masked by +0x108, cell = +0xFC * cy + cx) with
    /// the cell's counter as the base index, the counter += result + 1. With +0x191 its ".s" mesh likewise on a copy of the
    /// transform turned onto the land: n = 00464290(m14, m24), m14 += n.x * 3.0f, m24 += n.y * 3.0f, m34 = n.z * 3.0f + m34
    /// (00AE7960); the axis (m23 n.z - m33 n.y, m33 n.x - m13 n.z, m13 n.y - m23 n.x); unless its squared length ((z^2 +
    /// y^2) + x^2) is at most 1e-4f (00AE7840) or unordered, the half angle acos(((m23 n.y + m33 n.z) + m13 n.x)) * 0.5
    /// (00A26B20, 00AE7930), the quaternion q = axis * sin, cos (FSIN / FCOS) applied to each column as q v q* in the asm's
    /// order (Rotate). Per cell, for the ".d" pair at slot +0 / +0x10 and the ".s" pair at +8 / +0x18: no vertices: both
    /// counts 0 and both buffers released; else the counts, a 0x112 vertex buffer of the vertex count (0094F330(0x112, n, 0,
    /// 0)) and an index buffer of the index count (009512C0(n, 0)), each filled whole (0094F030 / 0094F090, 00951160 /
    /// 009511D0). The lists are released at the end. Retail reads the placement only under +0x190: with +0x191 alone the
    /// ".s" pass reads the stack placement nothing in the call wrote: prototype 0, a zero transform, extra 0. The CRT calls
    /// of the raw: the four per-cell arrays are operator new[] of 0x10-byte elements built by the eh vector constructor
    /// iterator 00A26658 (0047ADF2 / 0047AE42 / 0047AE92 / 0047AEDC, element constructors 00402C39 and 0040570E, the count
    /// stored before the array) and freed by the eh vector destructor iterator 00A26564 (0047BD62 / 0047BD89 / 0047BDAD /
    /// 0047BDD1, last element first, element destructors 0040B48D and 0041186A) then operator delete 00412B7A.</summary>
    public static void Build(EnbLandClass land, EnbDX8Wrapper dx8, EnbStdVector<string> names,
        in EnbHeapVector<EnbLandDecorationPlacement> placements)
    {
        if (placements.Count < 1) return;
        int n = names.Count;
        var parts = new EnbStdVector<EnbRenderObjClass?>();
        var shadows = new EnbStdVector<EnbRenderObjClass?>();
        int cells = 0;
        EnbHeapVector<EnbLandDecorationVertex>* partVertices = null, shadowVertices = null;
        EnbHeapVector<ushort>* partIndices = null, shadowIndices = null;
        ushort* partBase = null, shadowBase = null;
        land.Field190 = false;
        land.Field191 = false;
        try
        {
            var field = land.HeightField!;
            if (field.Wrapping) return;
            var assets = EnbW3DAssetManager.Instance!;
            if (land.Field135) EnbMeshModelClass.PriGradientFix = true;
            for (int i = 0; i < n; i++)
            {
                var obj = assets.CreateRenderObj(names[i]);
                if (obj is null) return;
                parts.PushBack(FindPart(obj, true));
                shadows.PushBack(FindPart(obj, false));
                obj.ReleaseRef();
            }
            if (land.Field135) EnbMeshModelClass.PriGradientFix = false;

            bool hasParts = false;
            foreach (var obj in parts.AsSpan())
            {
                if (obj is not EnbMeshClass mesh) continue;
                var info = EnbRenderObjectInstanceLocal.GetMaterialInfo(mesh);
                var texture = info.Textures[0];
                texture.AddRef();
                land.DecorationTexture?.ReleaseRef();
                land.DecorationTexture = texture;
                land.Shader17C = mesh.Model!.CurrentMaterial.GetShader(0, 0);
                var material = info.VertexMaterials[0];
                material.AddRef();
                land.DecorationMaterial?.ReleaseRef();
                land.DecorationMaterial = material;
                hasParts = true;
                info.ReleaseRef();
                break;
            }
            bool hasShadows = false;
            foreach (var obj in shadows.AsSpan())
            {
                if (obj is not EnbMeshClass mesh) continue;
                var info = EnbRenderObjectInstanceLocal.GetMaterialInfo(mesh);
                land.Shader184 = mesh.Model!.CurrentMaterial.GetShader(0, 0);
                var material = info.VertexMaterials[0];
                material.AddRef();
                land.DecorationMaterialS?.ReleaseRef();
                land.DecorationMaterialS = material;
                hasShadows = true;
                info.ReleaseRef();
                break;
            }
            if (!hasParts && !hasShadows) return;
            for (int i = 0; i < n; i++)
            {
                if (hasParts && parts[i] is EnbMeshClass p && !Matches(p, land.DecorationTexture, land.Shader17C, land.DecorationMaterial!)) return;
                if (hasShadows && shadows[i] is EnbMeshClass s && !Matches(s, land.DecorationTexture, land.Shader184, land.DecorationMaterialS!)) return;
            }
            land.Field190 = hasParts;
            land.Field191 = hasShadows;

            cells = (int)land.PatchCount;
            partVertices = NewVectors<EnbLandDecorationVertex>(cells);
            partIndices = NewVectors<ushort>(cells);
            shadowVertices = NewVectors<EnbLandDecorationVertex>(cells);
            shadowIndices = NewVectors<ushort>(cells);
            partBase = NewCounters(cells);
            shadowBase = NewCounters(cells);
            int prototype = 0;
            EnbMatrix3D tm = default;
            float extra = 0f;
            foreach (ref readonly var placement in placements.Entries)
            {
                if (land.Field190)
                {
                    prototype = placement.Prototype;
                    tm = placement.Transform;
                    extra = placement.Extra;
                    if (PartOf(parts, prototype) is { } part)
                    {
                        int cell = Cell(land, field, tm.M14, tm.M24);
                        ushort r = AppendMesh((EnbMeshClass)part, ref partVertices[cell], ref partIndices[cell], partBase[cell], tm, extra);
                        partBase[cell] = (ushort)(partBase[cell] + r + 1);
                    }
                }
                if (land.Field191)
                {
                    if (PartOf(shadows, prototype) is { } shadow)
                    {
                        var m = tm;
                        int cell = Cell(land, field, m.M14, m.M24);
                        Rotate(ref m, field.NormalAt(m.M14, m.M24));
                        ushort r = AppendMesh((EnbMeshClass)shadow, ref shadowVertices[cell], ref shadowIndices[cell], shadowBase[cell], m, extra);
                        shadowBase[cell] = (ushort)(shadowBase[cell] + r + 1);
                    }
                }
            }
            for (int i = 0; i < cells; i++)
            {
                var slot = land.PatchSlots![i];
                Fill(dx8, slot, 0, partVertices[i].Entries, partIndices[i].Entries);
                Fill(dx8, slot, 2, shadowVertices[i].Entries, shadowIndices[i].Entries);
            }
        }
        finally
        {
            EnbRetailHeap.FreeMemory(shadowBase);
            EnbRetailHeap.FreeMemory(partBase);
            FreeVectors(shadowIndices, cells);
            FreeVectors(shadowVertices, cells);
            FreeVectors(partIndices, cells);
            FreeVectors(partVertices, cells);
            foreach (var obj in shadows.AsSpan()) obj?.ReleaseRef();
            foreach (var obj in parts.AsSpan()) obj?.ReleaseRef();
        }
    }

    /// <summary>00479D00(land, number) (the decompile is broken): random decorations from "decoration.ini" (00B71A70)
    /// section "%d" (00B71A6C) of number: NUM_DECOS (009CA1C0, 0); none or fewer: nothing. MIN_SCALE (009CA770, 1.0),
    /// MAX_SCALE (2.0), NUM_PROTOS (0); per i the name PROTO%d (IniGetString 009CAEA0, default "TDTREE01A", 0x400) appended
    /// (0047D440 at the end). No names: nothing. A stack generator seeded 0x1105 (009D03B0); NUM_DECOS times: the prototype
    /// Range(count - 1) (the inline 009D0410 rejection loop), scale = draw * (MAX - MIN) + MIN (009D0580); then a = draw, b
    /// = draw, p = 00463BF0(b, a) until the land has no sea (+0xE8) or p.z is above +0x160 (FCOMP, TEST AH,0x41: equal or
    /// unordered draws again); angle = draw * 6.2831855f (00AE9B28), c = cos, s = sin (FCOS / FSIN), the transform m11 = c
    /// + 0, m12 = 0 - s, m13 = 0, m14 = p.x; m21 = s + 0, m22 = c - 0, m23 = 0, m24 = p.y; m31 = 0 + 0, m32 = 0 - 0, m33 =
    /// 1, m34 = p.z; appended (0047D930). Then 0047A2F0 (Build) with both lists. The CRT calls: 00A27C60 is the stack probe
    /// for the 0x109C-byte frame (00479D1A); 00A266DA is sprintf, writing the section "%d" (00479D5C) and each key
    /// "PROTO%d" (00479E16) of a signed int, which the invariant ToString of an int gives.</summary>
    public static void Generate(EnbLandClass land, EnbDX8Wrapper dx8, IEnbFileFactory files, int number)
    {
        var ini = EnbRenderStateListStore.ReadIni(files, "decoration.ini") ?? EnbNext.Assets.EnbRetailIniDocument.Parse("");
        string section = number.ToString(System.Globalization.CultureInfo.InvariantCulture);
        int decos = EnbRetailIni.GetInt(ini, section, "NUM_DECOS", 0);
        if (decos <= 0) return;
        float min = EnbRetailIni.GetFloat(ini, section, "MIN_SCALE", 1f);
        float max = EnbRetailIni.GetFloat(ini, section, "MAX_SCALE", 2f);
        int protos = EnbRetailIni.GetInt(ini, section, "NUM_PROTOS", 0);
        var names = new EnbStdVector<string>();
        for (int i = 0; i < protos; i++)
            names.PushBack(EnbRetailIni.GetString(ini, section, "PROTO" + i.ToString(System.Globalization.CultureInfo.InvariantCulture), "TDTREE01A", 0x400));
        if (names.Count <= 0) return;
        EnbHeapVector<EnbLandDecorationPlacement> placements = default;
        placements.Construct();
        var random = new EnbRandomGenerator(0x1105);
        var field = land.HeightField!;
        for (int n = decos; n != 0; n--)
        {
            int prototype = Range(random, names.Count - 1);
            float scale = random.NextFloat() * (max - min) + min;
            Vector3 p;
            while (true)
            {
                float a = random.NextFloat();
                float b = random.NextFloat();
                p = field.GridPoint(b, a);
                if (!land.HasSea || p.Z > land.SeaLevel) break;
            }
            float angle = random.NextFloat() * BitConverter.Int32BitsToSingle(0x40C90FDB);
            double c = Math.Cos(angle);
            float s = (float)Math.Sin(angle);
            var tm = new EnbMatrix3D
            {
                M11 = (float)(c + 0.0), M12 = 0f - s, M13 = 0f, M14 = p.X,
                M21 = s + 0f, M22 = (float)(c - 0.0), M23 = 0f, M24 = p.Y,
                M31 = 0f + 0f, M32 = 0f - 0f, M33 = 1f, M34 = p.Z,
            };
            placements.Append(new EnbLandDecorationPlacement { Prototype = prototype, Transform = tm, Extra = scale });
        }
        try
        {
            Build(land, dx8, names, placements);
        }
        finally
        {
            placements.Destruct();
        }
    }

    /// <summary>00479F3B..00479F92: a draw in [0, hi] (hi below 0: [hi, 0]): 0 for hi = 0; else the range's bit width
    /// as a mask (all bits for 32) and 009D0410 draws masked until one is at most the range (none when range + 1
    /// wraps), plus the low end.</summary>
    public static int Range(EnbRandomGenerator random, int hi)
    {
        if (hi == 0) return 0;
        int lo = 0, top = hi;
        if (hi < 0) { lo = hi; top = 0; }
        uint range = (uint)(top - lo);
        int bit = 31;
        if ((range & 0x80000000u) == 0)
        {
            while (bit > 0)
            {
                bit--;
                if ((range & (1u << bit)) != 0) break;
            }
        }
        bit++;
        uint mask = ~(0xFFFFFFFFu << (bit & 0x1F));
        if (mask == 0) mask = 0xFFFFFFFFu;
        uint e = range + 1;
        if (e > range)
        {
            do e = random.NextUInt32() & mask;
            while (e > range);
        }
        return (int)(e + (uint)lo);
    }

    /// <summary>0047C580(obj, detail) (cdecl): a mesh (Class_ID vt+0xC = 0) whose name (vt+0x10) contains ".d" or else
    /// ".D" (detail) / ".s" or else ".S" (strstr 00A26870; 00B71A90 / 00B71A8C, 00B71A88 / 00B71A84) is the result,
    /// referenced; any other mesh or no name: null. Anything else: its sub-objects (vt+0x60 read once, vt+0x64) in order
    /// until one gives a result, each sub-object's reference (vt+0x64 adds one) released after its search when it is not
    /// null (asm 0047C5FF..0047C648).</summary>
    public static EnbRenderObjClass? FindPart(EnbRenderObjClass obj, bool detail)
    {
        if (obj.GetClassId() == 0)
        {
            var name = obj.GetName();
            if (name is null) return null;
            if (name.Contains(detail ? ".d" : ".s", StringComparison.Ordinal) || name.Contains(detail ? ".D" : ".S", StringComparison.Ordinal))
            {
                obj.AddRef();
                return obj;
            }
            return null;
        }
        EnbRenderObjClass? found = null;
        int count = obj.GetNumSubObjects();
        for (int i = 0; i < count && found is null; i++)
        {
            var sub = obj.GetSubObject(i);
            found = FindPart(sub!, detail);
            sub?.ReleaseRef();
        }
        return found;
    }

    /// <summary>The q v q* turn of 0047A2F0 (0047B2B7..0047B76E, x87 order) after the offset along n.</summary>
    public static void Rotate(ref EnbMatrix3D m, Vector3 n)
    {
        float ty = n.Y * 3f;
        float tx = n.X * 3f;
        m.M14 = m.M14 + tx;
        m.M24 = m.M24 + ty;
        m.M34 = n.Z * 3f + m.M34;
        float ax = m.M23 * n.Z - m.M33 * n.Y;
        float ay = m.M33 * n.X - m.M13 * n.Z;
        float az = m.M13 * n.Y - m.M23 * n.X;
        float len = (az * az + ay * ay) + ax * ax;
        if (!(len > BitConverter.Int32BitsToSingle(0x38D1B717))) return;
        float dot = (m.M23 * n.Y + m.M33 * n.Z) + m.M13 * n.X;
        // 00A26B20 (EnbX87.CrtAcos), FMUL 0.5 at 24 bits, FSTP float; FSIN / FCOS give extended results stored as floats.
        float half = (float)(EnbX87.CrtAcos(dot) * 0.5);
        float s = (float)Math.Sin(half);
        float c = (float)Math.Cos(half);
        float qx = ax * s, qy = ay * s, qz = az * s;
        float nx = -qx, ny = -qy, nz = -qz;
        Turn(m.M11, m.M21, m.M31, qx, qy, qz, nx, ny, nz, c, out float r11, out float r21, out float r31);
        Turn(m.M12, m.M22, m.M32, qx, qy, qz, nx, ny, nz, c, out float r12, out float r22, out float r32);
        Turn(m.M13, m.M23, m.M33, qx, qy, qz, nx, ny, nz, c, out float r13, out float r23, out float r33);
        m.M11 = r11; m.M12 = r12; m.M13 = r13;
        m.M21 = r21; m.M22 = r22; m.M23 = r23;
        m.M31 = r31; m.M32 = r32; m.M33 = r33;
    }

    // One column (x, y, z): t = q v (w part included), then t q*, each sum in the asm's order.
    private static void Turn(float x, float y, float z, float qx, float qy, float qz, float nx, float ny, float nz, float c,
        out float rx, out float ry, out float rz)
    {
        float t1 = (z * qy - y * qz) + c * x;
        float t2 = y * c - (z * qx - qz * x);
        float t3 = (y * qx - qy * x) + z * c;
        float w = -((z * qz + y * qy) + qx * x);
        rx = ((nz * t2 - ny * t3) + c * t1) + w * nx;
        ry = (c * t2 + ny * w) - (nz * t1 - t3 * nx);
        rz = ((ny * t1 - t2 * nx) + c * t3) + nz * w;
    }

    private static int Cell(EnbLandClass land, EnbLandHeightField field, float x, float y)
    {
        field.WorldToGrid(x, y, out float u, out float v);
        uint cx = (uint)EnbX87.Ftol(EnbX87.CrtFloor(u / (float)land.PatchGridWidth));
        uint cy = (uint)EnbX87.Ftol(EnbX87.CrtFloor(v / (float)land.PatchGridWidth));
        return (int)(land.PatchGridWidth * (cy & land.PatchGridMask) + (cx & land.PatchGridMask));
    }

    private static bool Matches(EnbMeshClass mesh, EnbTextureClass? texture, uint shader, EnbVertexMaterialClass material)
    {
        var info = EnbRenderObjectInstanceLocal.GetMaterialInfo(mesh);
        var t = info.Textures[0];
        uint sh = mesh.Model!.CurrentMaterial.GetShader(0, 0);
        var vm = info.VertexMaterials[0];
        info.ReleaseRef();
        if (t != texture || sh != shader) return false;
        uint mine = Checksum(vm);
        return mine == Checksum(material);
    }

    private static uint Checksum(EnbVertexMaterialClass vm)
    {
        if (vm.Dirty)
        {
            vm.Checksum = vm.ComputeChecksum();
            vm.Dirty = false;
        }
        return vm.Checksum;
    }

    // Not in retail, which reads past the list: a prototype the file has no name for (004795D0 lets the count itself pass) is left out.
    private static EnbRenderObjClass? PartOf(EnbStdVector<EnbRenderObjClass?> parts, int prototype)
        => (uint)prototype < (uint)parts.Count ? parts[prototype] : null;

    // operator new[] of empty vectors, and its end: the last one first.
    private static EnbHeapVector<T>* NewVectors<T>(int count) where T : unmanaged
    {
        var a = (EnbHeapVector<T>*)EnbRetailHeap.AllocateMemory(checked((uint)count * (uint)sizeof(EnbHeapVector<T>)));
        for (int i = 0; i < count; i++) a[i].Construct();
        return a;
    }

    private static void FreeVectors<T>(EnbHeapVector<T>* vectors, int count) where T : unmanaged
    {
        if (vectors == null) return;
        for (int i = count - 1; i >= 0; i--) vectors[i].Destruct();
        EnbRetailHeap.FreeMemory(vectors);
    }

    private static ushort* NewCounters(int count)
    {
        var a = (ushort*)EnbRetailHeap.AllocateMemory(checked((uint)count * sizeof(ushort)));
        new Span<ushort>(a, count).Clear();
        return a;
    }

    private static void Fill(EnbDX8Wrapper dx8, EnbLandPatchSlot slot, int k, ReadOnlySpan<EnbLandDecorationVertex> vertices,
        ReadOnlySpan<ushort> indices)
    {
        int vc = vertices.Length, ic = indices.Length;
        if (vc < 1)
        {
            slot.Field10[k] = 0;
            slot.Field10[k + 1] = 0;
            (slot.Refs[k] as EnbRefCountClass)?.ReleaseRef();
            slot.Refs[k] = null;
            (slot.Refs[k + 1] as EnbRefCountClass)?.ReleaseRef();
            slot.Refs[k + 1] = null;
            return;
        }
        slot.Field10[k] = (uint)vc;
        slot.Field10[k + 1] = (uint)ic;
        var vb = EnbVertexBufferClass.CreateStatic(dx8, 0x112, (ushort)vc, 0);
        (slot.Refs[k] as EnbRefCountClass)?.ReleaseRef();
        slot.Refs[k] = vb;
        var ib = EnbIndexBufferClass.CreateDevice(dx8, (ushort)ic, 0);
        (slot.Refs[k + 1] as EnbRefCountClass)?.ReleaseRef();
        slot.Refs[k + 1] = ib;
        var dst = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, EnbLandDecorationVertex>(vb.LockWriteAll());
        vertices.CopyTo(dst);
        vb.UnlockWrite();
        var w = ib.Lock(0, ib.IndexCount);
        indices.CopyTo(w);
        ib.Unlock();
    }

    /// <summary>0047F520(material, pass, stage): the UV set index at +0x2C + (pass * 2 + stage) * 4; -1 or no UV array
    /// object there: null; else its data.</summary>
    public static EnbShareBuffer<Vector2> StageUVs(EnbMaterialDescription material, int pass, int stage)
    {
        int set = material.UVSetIndex[stage + pass * 2];
        return set == -1 ? default : material.UVArrays[set];
    }

    /// <summary>0092C680 (EnbMeshModelClass.GetNormals): with Bits 0x4 the model's vt+0x10 recomputes them first; the
    /// normals (+0x34 data).</summary>
    public static EnbShareBuffer<Vector3> Normals(EnbMeshModelClass model) => model.GetNormals();
}
