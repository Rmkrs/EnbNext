using System.Buffers.Binary;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>HTreeClass (0x1C): +0x00 the name (char[16]), +0x10 the pivot count, +0x14 the pivot array (stride 0xB0),
/// +0x18 a float (1.0f). The pivots are one block of the retail heap, which <see cref="Destroy"/> frees, so whoever has a tree destroys it; their names stand beside them, and the copies of a tree share them.</summary>
public sealed unsafe class EnbHTreeClass
{
    /// <summary>+0x00 (char[16]).</summary>
    public string Name = "";
    /// <summary>+0x10.</summary>
    public int PivotCount { get; private set; }
    // +0x14 (null after a free)
    private EnbPivotClass* _pivots;
    // +0x00 of each pivot (char[16]): written when the tree is loaded, never after that
    private string[] _names = [];

    /// <summary>+0x14: the pivots; none after a free.</summary>
    public Span<EnbPivotClass> Pivots => new(_pivots, PivotCount);
    /// <summary>+0x00 of pivot i (0098A050).</summary>
    public string NameOf(int index) => _names[index];
    /// <summary>+0x18: 1.0f from 00988AD0 and every load (its readers are not traced).</summary>
    public float Value18 = 1f;

    /// <summary>00988AD0 (+0x10 0, +0x14 null, +0x18 1.0f) + 00988AF0: one fresh root pivot (009C5070) named
    /// "RootTransform".</summary>
    public EnbHTreeClass()
    {
        Make(s_rootName);
    }

    private static readonly string[] s_rootName = ["RootTransform"];

    private EnbHTreeClass(string[] names) => Make(names);

    /// <summary>new PivotClass[]: a pivot for each name, as 009C5070 builds it, in place of those there are.</summary>
    public void Make(string[] names)
    {
        EnbRetailHeap.FreeMemory(_pivots);
        _pivots = null;
        _names = names;
        PivotCount = names.Length;
        if (PivotCount == 0) return;
        _pivots = (EnbPivotClass*)EnbRetailHeap.AllocateMemory((uint)(PivotCount * sizeof(EnbPivotClass)));
        for (int i = 0; i < PivotCount; i++) EnbPivotClass.Construct(_pivots + i);
    }

    /// <summary>00988AD0 alone, as 00964130 makes a tree to load: no pivots, +0x18 = 1.0f.</summary>
    public static EnbHTreeClass CreateEmpty() => new([]);

    /// <summary>00988C60: a full copy, every pivot's fields, each parent remapped by the source parent's index (+0x10) into
    /// the new array.</summary>
    public static EnbHTreeClass CopyFrom(EnbHTreeClass source)
    {
        var tree = new EnbHTreeClass(source._names) { Name = source.Name, Value18 = source.Value18 };
        source.Pivots.CopyTo(tree.Pivots);
        for (int i = 0; i < source.PivotCount; i++)
            if (source._pivots[i].Parent != null) tree._pivots[i].Parent = tree.At(source._pivots[i].Parent->Index);
        return tree;
    }

    private EnbPivotClass* At(int index)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)index, (uint)PivotCount, nameof(index));
        return _pivots + index;
    }

    /// <summary>The pivot names 0098A2D0 scales y by the scale's z for (its stack table, 0-terminated): RIGHTFOREARM
    /// 00BBB670 .. LEFTTHUMB 00BBB5FC.</summary>
    private static readonly string[] AvatarHandPivots =
        ["RIGHTFOREARM", "RIGHTHAND", "LEFTFOREARM", "LEFTHAND", "RIGHTINDEX", "RIGHTFINGERS", "RIGHTTHUMB", "LEFTINDEX", "LEFTFINGERS", "LEFTTHUMB"];

    /// <summary>0098A2D0(tree, scale) (cdecl): a new 0x1C tree copied from it (00988C60). For each pivot i of the copy, the
    /// source pivot's (+0x14 + i * 0xB0) parent (+0x14) set: the y factor is scale.y, or scale.z when the pivot's name
    /// equals (strcmp) one of the hand pivots; the child's world translation (+0x54 / +0x64 / +0x74) and the parent's each
    /// multiplied per axis (x by scale.x, y by the factor, z by scale.z, each stored as a float), the parent's transform
    /// inverted (008C2BC0), the differences (child - parent) rotated by it (008C26C0) into the copy's pivot base
    /// translation (+0x24 / +0x34 / +0x44).</summary>
    public static EnbHTreeClass ScaleForAvatar(EnbHTreeClass source, System.Numerics.Vector3 scale)
    {
        var tree = CopyFrom(source);
        for (int i = 0; i < tree.PivotCount; i++)
        {
            ref readonly var pivot = ref source.Pivots[i];
            if (pivot.Parent == null) continue;
            ref readonly var parent = ref *pivot.Parent;
            float f = scale.Y;
            foreach (string name in AvatarHandPivots)
            {
                if (source._names[i] == name)
                {
                    f = scale.Z;
                    break;
                }
            }
            float cx = pivot.Transform.M14 * scale.X;
            float cy = pivot.Transform.M24 * f;
            float cz = scale.Z * pivot.Transform.M34;
            float px = parent.Transform.M14 * scale.X;
            float py = parent.Transform.M24 * f;
            float pz = scale.Z * parent.Transform.M34;
            var inverse = parent.Transform.OrthonormalInverse();
            float dx = cx - px;
            float dy = cy - py;
            float dz = cz - pz;
            var d = inverse.RotateVector(new System.Numerics.Vector3(dx, dy, dz));
            ref var m = ref tree.Pivots[i].BaseTransform;
            m.M14 = d.X;
            m.M24 = d.Y;
            m.M34 = d.Z;
        }
        return tree;
    }

    /// <summary>009C5120(pivot): with +0xAC the control transform's rotation (translation 0) multiplies the pivot (008C2CD0)
    /// and its translation (+0x88 / +0x98 / +0xA8) is added; else the whole control transform multiplies it.</summary>
    public static void ApplyControl(ref EnbPivotClass pivot)
    {
        if (pivot.ControlWorldTranslation != 0)
        {
            var rotation = pivot.ControlTransform;
            rotation.M14 = 0f; rotation.M24 = 0f; rotation.M34 = 0f;
            var m = EnbMatrix3D.MultiplyTransform(pivot.Transform, rotation);
            m.M14 = pivot.ControlTransform.M14 + m.M14;
            m.M24 = pivot.ControlTransform.M24 + m.M24;
            m.M34 = pivot.ControlTransform.M34 + m.M34;
            pivot.Transform = m;
            return;
        }
        pivot.Transform = EnbMatrix3D.MultiplyTransform(pivot.Transform, pivot.ControlTransform);
    }

    // Pivot 0 takes the root and is visible (the head of 009895B0 / 00989670 / 00989890 / 00989BC0).
    private void SetRoot(in EnbMatrix3D root)
    {
        Pivots[0].Transform = root;
        Pivots[0].Visible = 1;
    }

    // Each pivot i >= 1: its parent's transform times its base (008C2CD0).
    private static void Chain(ref EnbPivotClass pivot) => pivot.Transform = EnbMatrix3D.MultiplyTransform(pivot.Parent->Transform, pivot.BaseTransform);

    // A translation t (already scaled) added through the pivot's rotation: m3 = ((tz * m2 + ty * m1) + tx * m0) + m3, and
    // the same for rows 1 and 2, each step a float.
    private static void AddTranslation(ref EnbPivotClass pivot, float tx, float ty, float tz)
    {
        var m = pivot.Transform;
        m.M14 = ((tz * m.M13 + ty * m.M12) + tx * m.M11) + m.M14;
        m.M24 = ((tz * m.M23 + ty * m.M22) + tx * m.M21) + m.M24;
        m.M34 = ((tz * m.M33 + ty * m.M32) + tx * m.M31) + m.M34;
        pivot.Transform = m;
    }

    // The pivot times the rotation of q (008D2C10, then 007E6E40).
    private static void Rotate(ref EnbPivotClass pivot, System.Numerics.Quaternion q)
        => pivot.Transform = EnbMatrix3D.Multiply(pivot.Transform, EnbMatrix3D.FromQuaternion(q));

    /// <summary>009895B0(root): pivot 0 = root and visible; each pivot i &gt;= 1 its parent's transform times its base
    /// (008C2CD0), visible, and when captured (+0x79) 009C5120.</summary>
    public void UpdateBasePose(in EnbMatrix3D root)
    {
        SetRoot(root);
        for (int i = 1; i < PivotCount; i++)
        {
            ref var pivot = ref _pivots[i];
            Chain(ref pivot);
            pivot.Visible = 1;
            if (pivot.Captured != 0) ApplyControl(ref pivot);
        }
    }

    /// <summary>00989670(root, anim, frame): pivot 0 = root and visible; n = anim vt+0x34; each pivot i &gt;= 1 chained as
    /// 009895B0; for i below n the translation (vt+0x1C) times the scale +0x18 (x, y stored, z in the register) added
    /// through the pivot's rotation, the orientation (vt+0x24) multiplied in (008D2C10, 007E6E40) and the visibility
    /// vt+0x30; a captured pivot then 009C5120 and visible. Pivots at or past n keep their visibility.</summary>
    public void UpdateAnimation(in EnbMatrix3D root, EnbHAnimClass anim, float frame)
    {
        SetRoot(root);
        int n = anim.GetNumPivots();
        for (int i = 1; i < PivotCount; i++)
        {
            ref var pivot = ref _pivots[i];
            Chain(ref pivot);
            if (i < n)
            {
                var t = anim.GetTranslation(i, frame);
                float s = Value18;
                AddTranslation(ref pivot, t.X * s, t.Y * s, s * t.Z);
                Rotate(ref pivot, anim.GetOrientation(i, frame));
                pivot.Visible = (byte)(anim.GetVisibility(i, frame) ? 1 : 0);
            }
            if (pivot.Captured != 0)
            {
                ApplyControl(ref pivot);
                pivot.Visible = 1;
            }
        }
    }

    /// <summary>00989890(root, anim0, frame0, anim1, frame1, ratio): as 00989670 over the smaller pivot count of the two;
    /// the translations blended b = t1 * r + t0 * (1 - r) (1.0 at 00AE9AA0 less r, each product and sum a float), times
    /// the scale and added through the rotation; the orientations slerped by r (008D2030) and multiplied in; visible when
    /// anim0's vt+0x30 is, else anim1's.</summary>
    public void UpdateBlend(in EnbMatrix3D root, EnbHAnimClass anim0, float frame0, EnbHAnimClass anim1, float frame1, float ratio)
    {
        SetRoot(root);
        int n0 = anim0.GetNumPivots();
        int n = n0 < anim1.GetNumPivots() ? anim0.GetNumPivots() : anim1.GetNumPivots();
        for (int i = 1; i < PivotCount; i++)
        {
            ref var pivot = ref _pivots[i];
            Chain(ref pivot);
            if (i < n)
            {
                var t0 = anim0.GetTranslation(i, frame0);
                var t1 = anim1.GetTranslation(i, frame1);
                float s = Value18;
                float x1 = t1.X * ratio, y1 = t1.Y * ratio, z1 = t1.Z * ratio;
                float u = 1f - ratio;
                float x0 = t0.X * u, y0 = t0.Y * u, z0 = t0.Z * u;
                float bx = x1 + x0, by = y0 + y1, bz = z0 + z1;
                AddTranslation(ref pivot, bx * s, by * s, bz * s);
                var q = EnbQuaternionSlerp.Slerp(anim0.GetOrientation(i, frame0), anim1.GetOrientation(i, frame1), ratio);
                Rotate(ref pivot, q);
                pivot.Visible = (byte)(anim0.GetVisibility(i, frame0) || anim1.GetVisibility(i, frame1) ? 1 : 0);
            }
            if (pivot.Captured != 0)
            {
                ApplyControl(ref pivot);
                pivot.Visible = 1;
            }
        }
    }

    /// <summary>00989BC0(root, combo): n = the smallest vt+0x34 of the combo's animations (00931C00; none or 100000 left
    /// gives 0). Each pivot i &gt;= 1 chained; for i below n, over the entries with an animation (00931BE0): the frame
    /// (00931C30), the weight (00931C90) times the pivot map's weight for i when the entry has a map (00931CE0); a weight
    /// of 0.0 is skipped; else the translation (vt+0x1C) times weight * scale summed, the weight summed, and the
    /// orientation (vt+0x24) taken as is for the first used entry, else slerped toward it by weight / weight sum (008D2030).
    /// With a non-zero weight sum the sum is added through the rotation and the orientation multiplied in. Visible when
    /// any entry's animation says so (stopping at the first). A captured pivot then 009C5120 and visible.</summary>
    public void UpdateCombo(in EnbMatrix3D root, EnbHAnimComboClass combo)
    {
        SetRoot(root);
        int n = 100000;
        if (combo.Count > 0)
        {
            for (int j = 0; j < combo.Count; j++)
            {
                int pivots = combo.Entries[j].Anim!.GetNumPivots();
                if (n >= pivots) n = combo.Entries[j].Anim!.GetNumPivots();
            }
            if (n == 100000) n = 0;
        }
        else n = 0;
        for (int i = 1; i < PivotCount; i++)
        {
            ref var pivot = ref _pivots[i];
            Chain(ref pivot);
            if (i < n)
            {
                float ax = 0f, ay = 0f, az = 0f, sum = 0f;
                var q = System.Numerics.Quaternion.Identity;
                int used = 0;
                for (int j = 0; j < combo.Count; j++)
                {
                    var entry = combo.Entries[j];
                    if (entry.Anim is not { } anim) continue;
                    float frame = entry.Frame;
                    float weight = entry.Weight;
                    if (!entry.PivotMap.IsNull) weight = weight * entry.PivotMap.Weights[i];
                    if (weight == 0f) continue;
                    used++;
                    var t = anim.GetTranslation(i, frame);
                    float ws = weight * Value18;
                    float tx = t.X * ws, ty = t.Y * ws, tz = ws * t.Z;
                    ax = tx + ax;
                    ay = ay + ty;
                    az = az + tz;
                    sum = weight + sum;
                    var qj = anim.GetOrientation(i, frame);
                    q = used == 1 ? qj : EnbQuaternionSlerp.Slerp(q, qj, weight / sum);
                }
                if (sum != 0f)
                {
                    AddTranslation(ref pivot, ax, ay, az);
                    Rotate(ref pivot, q);
                }
                pivot.Visible = 0;
                for (int j = 0; j < combo.Count && pivot.Visible == 0; j++)
                    if (combo.Entries[j].Anim is { } anim)
                        pivot.Visible |= (byte)(anim.GetVisibility(i, combo.Entries[j].Frame) ? 1 : 0);
            }
            if (pivot.Captured != 0)
            {
                ApplyControl(ref pivot);
                pivot.Visible = 1;
            }
        }
    }

    /// <summary>00989370(anim, i, frame, root, out): out = the identity; with an animation, out and 0 &lt;= i &lt; the pivot
    /// count: from pivot i up while it has a parent: the animation's transform of that pivot's index (vt+0x2C) with its
    /// translation times the scale +0x18, the pivot's base times it (008C2CD0), and that times out into out; finally root
    /// times out (008C2CD0) and true. Else false.</summary>
    public bool SimpleEvaluatePivot(EnbHAnimClass? anim, int index, float frame, in EnbMatrix3D root, out EnbMatrix3D result)
    {
        result = EnbMatrix3D.Identity;
        if (anim is null || index < 0 || index >= PivotCount) return false;
        for (var pivot = _pivots + index; pivot->Parent != null; pivot = pivot->Parent)
        {
            var m = anim.GetTransform(pivot->Index, frame);
            float s = Value18;
            m.M14 = m.M14 * s;
            m.M24 = m.M24 * s;
            m.M34 = m.M34 * s;
            result = EnbMatrix3D.MultiplyTransform(EnbMatrix3D.MultiplyTransform(pivot->BaseTransform, m), result);
        }
        result = EnbMatrix3D.MultiplyTransform(root, result);
        return true;
    }

    /// <summary>00989490(i, root, out): as 00989370 with the identity in place of the animation's transform.</summary>
    public bool SimpleEvaluatePivot(int index, in EnbMatrix3D root, out EnbMatrix3D result)
    {
        result = EnbMatrix3D.Identity;
        if (index < 0 || index >= PivotCount) return false;
        for (var pivot = _pivots + index; pivot->Parent != null; pivot = pivot->Parent)
            result = EnbMatrix3D.MultiplyTransform(EnbMatrix3D.MultiplyTransform(pivot->BaseTransform, EnbMatrix3D.Identity), result);
        result = EnbMatrix3D.MultiplyTransform(root, result);
        return true;
    }

    internal bool IsNameOf(int index, ReadOnlySpan<char> name) => index < PivotCount && EnbInfluenceRoom.AsciiEqualsIgnoreCase(_names[index], name);

    /// <summary>0098A000(name): the first pivot whose name matches (_stricmp 00A2A9A0); 0 when none does.</summary>
    public int GetBoneIndex(ReadOnlySpan<char> name)
    {
        for (int i = 0; i < PivotCount; i++)
            if (EnbInfluenceRoom.AsciiEqualsIgnoreCase(_names[i], name)) return i;
        return 0;
    }

    /// <summary>0098A070(i) (thiscall, RET 4): pivot i's parent (+0x14) -&gt; the parent's index (+0x10); 0 without a
    /// parent.</summary>
    public int GetParentIndex(int index)
    {
        var parent = Pivots[index].Parent;
        if (parent != null) return parent->Index;
        return 0;
    }

    /// <summary>0098A0A0(scale): nothing when it equals 1.0f (FCOMP, TEST AH,0x40). Otherwise every pivot's base
    /// translation (+0x24 / +0x34 / +0x44: the base transform's M14 / M24 / M34) and then +0x18 times the scale.</summary>
    public void Scale(float scale)
    {
        if (scale == 1f || float.IsNaN(scale)) return;
        for (int i = 0; i < PivotCount; i++)
        {
            ref var m = ref Pivots[i].BaseTransform;
            m.M14 = m.M14 * scale;
            m.M24 = m.M24 * scale;
            m.M34 = m.M34 * scale;
        }
        Value18 = scale * Value18;
    }

    /// <summary>0098A130(i): captured.</summary>
    public void CaptureBone(int index) => Pivots[index].Captured = 1;
    /// <summary>0098A150(i): not captured.</summary>
    public void ReleaseBone(int index) => Pivots[index].Captured = 0;
    /// <summary>0098A170(i): +0x79.</summary>
    public bool IsBoneCaptured(int index) => Pivots[index].Captured != 0;
    /// <summary>0098A190(i, m, worldTranslation): +0xAC = the flag, +0x7C = m.</summary>
    public void ControlBone(int index, in EnbMatrix3D transform, bool worldTranslation)
    {
        Pivots[index].ControlWorldTranslation = (byte)(worldTranslation ? 1 : 0);
        Pivots[index].ControlTransform = transform;
    }

    /// <summary>00988C20, the tree's destructor body (00964090 and 00988EC0 call it): a pivot array at +0x14 freed
    /// through the array delete 00412B7A (its count word at -4 read, no per-pivot destructor) and +0x14 = 0; then +0x10
    /// = 0 and +0x18 = 1.0f whether or not there was an array. Nothing else is released.</summary>
    public void Destroy()
    {
        EnbRetailHeap.FreeMemory(_pivots);
        _pivots = null;
        PivotCount = 0;
        Value18 = 1f;
    }

    /// <summary>00988EC0(loader): the pivots freed, +0x10 = 0, +0x18 = 1.0f; the first chunk must be 0x101 holding a 0x24-byte
    /// header (version, the 16-byte name to +0x00, the pivot count at +0x14); a version below 0x30000 adds a root pivot;
    /// count pivots made by 009C5070; then every following 0x102 chunk read by 00989060 (with the root flag for that
    /// version). 1 when the header is missing or short, or a pivot chunk fails (the pivots then freed); else 0.</summary>
    public int Load(EnbChunkLoadClass loader)
    {
        Destroy();
        if (!loader.OpenChunk()) return 1;
        if (loader.CurChunkId() != 0x101) return 1;
        Span<byte> header = stackalloc byte[0x24];
        if (loader.Read(header) != 0x24) return 1;
        loader.CloseChunk();
        uint version = BinaryPrimitives.ReadUInt32LittleEndian(header);
        int count = BinaryPrimitives.ReadInt32LittleEndian(header[0x14..]);
        if (!loader.CanHold(count, 0x3C)) return 1; // not in retail
        if (version < 0x30000) count++;
        Name = CString(header.Slice(4, 16));
        var names = new string[Math.Max(0, count)]; // each one is read with its pivot, or the tree goes
        Make(names);
        bool there = false;
        while (loader.OpenChunk())
        {
            if (loader.CurChunkId() == 0x102)
            {
                if (!LoadPivots(loader, version < 0x30000))
                {
                    Destroy();
                    return 1;
                }
                there = true;
            }
            loader.CloseChunk();
        }
        if (!there) // a tree without its pivots; not in retail
        {
            loader.Report("no pivots");
            Destroy();
            return 1;
        }
        return 0;
    }

    /// <summary>00989060(loader, rootFlag) (asm 00989060..00989329): with the flag pivot 0 is the root (index 0, no parent,
    /// identity base and transform, visible, "RootTransform" 00BBB5EC) and the records fill from pivot 1. Each 0x3C-byte
    /// record: the 16-byte name, the parent index (+0x10), the translation (+0x14), Euler angles (+0x20, unread), the
    /// rotation quaternion (+0x2C, x y z w). The pivot's index is its place; its base transform starts as the identity, the
    /// translation goes in as row . t + m[r,3] in the code's order (z*m[r,2] + y*m[r,1], then + x*m[r,0], then + m[r,3]),
    /// then the base is multiplied by the quaternion's basis (008D2C10, 007E6E40). The parent index + 1 with the flag; -1
    /// is no parent. A short read gives false. At the end pivot 0's transform is the identity and it is visible.</summary>
    private bool LoadPivots(EnbChunkLoadClass loader, bool rootFlag)
    {
        int first = 0;
        if (rootFlag)
        {
            EnbPivotClass.Construct(_pivots);
            _names[0] = "RootTransform";
            first = 1;
        }
        Span<byte> record = stackalloc byte[0x3C];
        for (int i = first; i < PivotCount; i++)
        {
            if (loader.Read(record) != 0x3C) return false;
            ref var pivot = ref _pivots[i];
            _names[i] = CString(record[..16]);
            pivot.Index = i;
            var m = EnbMatrix3D.Identity;
            float x = F(record, 0x14), y = F(record, 0x18), z = F(record, 0x1C);
            m.M14 = z * m.M13 + y * m.M12 + x * m.M11 + m.M14;
            m.M24 = z * m.M23 + y * m.M22 + x * m.M21 + m.M24;
            m.M34 = z * m.M33 + y * m.M32 + x * m.M31 + m.M34;
            var q = new System.Numerics.Quaternion(F(record, 0x2C), F(record, 0x30), F(record, 0x34), F(record, 0x38));
            pivot.BaseTransform = EnbMatrix3D.Multiply(m, EnbMatrix3D.FromQuaternion(q));
            int parent = BinaryPrimitives.ReadInt32LittleEndian(record[0x10..]);
            if (rootFlag) parent++;
            // Not in retail, whose walk over the tree (00988A20 and its callers) goes to each pivot's parent, which stands before it, without a test:
            // every pivot but the first has one.
            if (i == 0 ? parent != -1 && parent != 0 : (uint)parent >= (uint)i)
            {
                loader.Report($"pivot {i} has the parent {parent}");
                return false;
            }
            pivot.Parent = parent == -1 ? null : _pivots + parent;
        }
        Pivots[0].Transform = EnbMatrix3D.Identity;
        Pivots[0].Visible = 1;
        return true;
    }

    /// <summary>A char[] field up to its first 0 (or its whole length).</summary>
    internal static string CString(ReadOnlySpan<byte> bytes)
    {
        int end = bytes.IndexOf((byte)0);
        return System.Text.Encoding.Latin1.GetString(end < 0 ? bytes : bytes[..end]);
    }

    private static float F(ReadOnlySpan<byte> bytes, int offset) => BinaryPrimitives.ReadSingleLittleEndian(bytes[offset..]);
}
