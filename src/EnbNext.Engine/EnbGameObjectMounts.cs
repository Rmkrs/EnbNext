using System.Globalization;
using System.Text;
using EnbNext.Assets;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>One 0x44-byte element of the game object's mount array (+0xC; 007251C0 fills it): +0 the bone index, +4..+0x30
/// the 3x4 mount matrix, +0x34 the flag byte, +0x38 an int, +0x3C the object mounted here from the other side
/// (00725610 writes the child's element), +0x40 the object mounted on this point.</summary>
public struct EnbGameObjectMountEntry
{
    /// <summary>+0</summary>
    public int Index;
    /// <summary>+4..+0x30</summary>
    public EnbMatrix3D Transform;
    /// <summary>+0x34</summary>
    public bool Flag;
    /// <summary>+0x38</summary>
    public int Value38;
    /// <summary>+0x3C</summary>
    public EnbClientGameObject? MountedOn;
    /// <summary>+0x40</summary>
    public EnbClientGameObject? Mounted;
}

/// <summary>The game object's mount array as retail keeps it: +0xC the count, +0x10 the capacity, +0x14 the elements.</summary>
public struct EnbGameObjectMountArray
{
    /// <summary>+0xC</summary>
    public int Count;
    /// <summary>+0x10</summary>
    public int Capacity;
    /// <summary>+0x14 (null until the first growth).</summary>
    public EnbGameObjectMountEntry[]? Data;

    /// <summary>The element at an index (the caller checks the range, as retail's readers do).</summary>
    public readonly ref EnbGameObjectMountEntry this[int index] => ref Data![index];

    /// <summary>00725E70(entry, at) (thiscall RET 8): at above the count is the count; at not below the capacity and count + 1
    /// not below it -> grow; then count not below the capacity and count + 1 not below it -> grow again (grow: max(10, (count +
    /// 1) * 2) zeroed elements, the old ones copied, the old block freed); the elements from at moved up one; the entry copied
    /// to at; the count + 1; returns 1.</summary>
    public bool Insert(in EnbGameObjectMountEntry entry, int at)
    {
        if (at > Count) at = Count;
        if (at >= Capacity && Count + 1 >= Capacity) Grow();
        if (Count >= Capacity && Count + 1 >= Capacity) Grow();
        if (at < Count) Array.Copy(Data!, at, Data!, at + 1, Count - at);
        Data![at] = entry;
        Count++;
        return true;
    }

    private void Grow()
    {
        int capacity = (Count + 1) * 2;
        if (capacity < 10) capacity = 10;
        var data = new EnbGameObjectMountEntry[capacity];
        if (Data is not null) Array.Copy(Data, data, Count);
        Data = data;
        Capacity = capacity;
    }
}

public partial class EnbClientGameObject
{
    /// <summary>The static ini document BE7D00 007251C0 loads from "cbasset.ini" (00B93BCC) while it is not loaded
    /// (IsIniDocumentLoaded 009C7B10); its guard BE7CF8 bit 0 and exit handler 007255F0.</summary>
    public static EnbRetailIniDocument? MountIni;

    /// <summary>+0xC / +0x10 / +0x14</summary>
    public EnbGameObjectMountArray Mounts;

    /// <summary>+0x18: the radius 007251C0 copies from vt+0x30.</summary>
    public float MountRadius;

    /// <summary>vt+0x30: GetClientObjectDistanceRadius 006F2CC0 (and the type 0x18 object's 0070DCD0): +0x9C.</summary>
    public virtual float GetDistanceRadius() => Radius;

    /// <summary>vt+4 = 007251C0(baseId) (thiscall RET 4, thunk 004170FD). The ini BE7D00 (cbasset.ini) loaded when it is
    /// not; a matrix M = identity; baseId -1 -> nothing else. Else +0x18 = the +4 object's vt+0x30; for i = 0..
    /// IniGetString("BASE-%d" 00B93BC0, "Mount%d" 00B94FA0, "" 00BDA908, 0x100) until it gives nothing; each value split
    /// by strtok_r 009DEBF0 on " \t" (00B94F9C): token 0 the index (atoi 00A276D7), token 1 into M (00831950), token 2 the
    /// flag (atoi != 0; default 1), token 3 +0x38 (atoi; default 0), more tokens ignored; the element (index, M (kept for
    /// the next line), flag, +0x38, 0, 0) appended by 00725E70. No element at the end -> one element (0, identity, flag 0,
    /// 0, 0, 0).</summary>
    public void LoadMountTable(int baseId)
    {
        var ini = MountIni ??= Files is { } files ? EnbRenderStateListStore.ReadIni(files, "cbasset.ini") : null;
        ini ??= EnbRetailIniDocument.Parse("");
        var matrix = EnbMatrix3D.Identity;
        if (baseId == -1) return;
        MountRadius = GetDistanceRadius();
        string section = "BASE-" + baseId.ToString(CultureInfo.InvariantCulture);
        int i = 0;
        string value = EnbRetailIni.GetString(ini, section, "Mount0", "", 0x100);
        while (value.Length != 0)
        {
            var entry = new EnbGameObjectMountEntry { Transform = EnbMatrix3D.Identity, Flag = true };
            var tokens = new EnbCrtStrtok(value);
            int k = 0;
            for (string? token = tokens.Next(" \t"); token is not null; token = tokens.Next(" \t"), k++)
            {
                switch (k)
                {
                    case 0: entry.Index = Atoi(token); break;
                    case 1: matrix = ParseMountMatrix(token); break;
                    case 2: entry.Flag = Atoi(token) != 0; break;
                    case 3: entry.Value38 = Atoi(token); break;
                }
            }
            entry.Transform = matrix;
            Mounts.Insert(entry, Mounts.Count);
            i++;
            value = EnbRetailIni.GetString(ini, section, "Mount" + i.ToString(CultureInfo.InvariantCulture), "", 0x100);
        }
        if (Mounts.Count == 0)
            Mounts.Insert(new EnbGameObjectMountEntry { Transform = EnbMatrix3D.Identity }, 0);
    }

    /// <summary>00831950(matrix, text) (cdecl): the text copied, then three rows of four strtok_r 009DEBF0 tokens on ","
    /// (00B6E8F8), each atof 00A278F6 stored as float, row by row. A missing token is atof of null (a fault in retail: thrown
    /// here).</summary>
    public static EnbMatrix3D ParseMountMatrix(string text)
    {
        var tokens = new EnbCrtStrtok(text);
        Span<float> v = stackalloc float[12];
        for (int n = 0; n < 12; n++)
            v[n] = EnbDazzleTables.Atof(tokens.Next(",")!);
        return new EnbMatrix3D
        {
            M11 = v[0], M12 = v[1], M13 = v[2], M14 = v[3],
            M21 = v[4], M22 = v[5], M23 = v[6], M24 = v[7],
            M31 = v[8], M32 = v[9], M33 = v[10], M34 = v[11],
        };
    }

    /// <summary>+8: the object at the root of the mount chain (004133B3: the object itself; 00725610 sets the mounted
    /// object's to the mount's, 007257F0 back to the object itself). 00725AD0 reads its vt+0x28.</summary>
    public EnbClientGameObject SpatialRoot
    {
        get => _spatialRoot ?? this;
        set => _spatialRoot = ReferenceEquals(value, this) ? null : value;
    }
    private EnbClientGameObject? _spatialRoot;

    /// <summary>vt+0x14 (006F2C50 in the vtables 00B0070C / 00B02294: nothing, RET 0xC): 00725610 tells the mounted object
    /// (mount, mount index, own index).</summary>
    public virtual void OnMounted(EnbClientGameObject mount, int mountIndex, int ownIndex) { }

    /// <summary>vt+0x18 (006F2C70: nothing, RET 0xC): 007257F0 tells the unmounted object (mount, mount index, own index).</summary>
    public virtual void OnUnmounted(EnbClientGameObject mount, int mountIndex, int ownIndex) { }

    /// <summary>00725A90 (thunk 004074B9): the element's +0 (the bone index) for an index in range, else -1.</summary>
    public int GetMountIndex(int index) => index >= 0 && index < Mounts.Count ? Mounts[index].Index : -1;

    /// <summary>vt+0xC = 00725610(child, i, j) (thiscall RET 0xC). No child -> 0. This element i and the child's element j
    /// (null when out of range); both: this element +0x40 = child, the child's +0x3C = this, the child +8 = this +8; with
    /// both render objects (+4's +0xAC) this one's vt+0x84 Add_Sub_Object_To_Bone(the child's, element i's +0, -1 when out
    /// of range); the child +0x1C = 008C2CD0(element i's matrix, this +0x1C); the child vt+0x14 (this, i, j); the child
    /// (+4's +0x94 not 0x1D) then this (the same test) each vt+0x34(00725C60(itself, (0, 0, 0), its +0x18)); returns 1. Else
    /// 0.</summary>
    public bool Mount(EnbClientGameObject? child, int i, int j)
    {
        if (child is null) return false;
        bool have = i >= 0 && i < Mounts.Count;
        bool childHas = j >= 0 && j < child.Mounts.Count;
        if (!have || !childHas) return false;
        Mounts[i].Mounted = child;
        child.Mounts[j].MountedOn = this;
        child.SpatialRoot = SpatialRoot;
        if (RenderObject is { } robj && child.RenderObject is { } childRobj)
            robj.AddSubObjectToBone(childRobj, GetMountIndex(i));
        child.LocalTransform = EnbMatrix3D.MultiplyTransform(Mounts[i].Transform, LocalTransform);
        child.PlaceWhatItCarries();
        child.OnMounted(this, i, j);
        if (child.ObjectType != 0x1D) child.SetRadius(child.ComputeMountRadius(0f, 0f, 0f, child.MountRadius));
        if (ObjectType != 0x1D) SetRadius(ComputeMountRadius(0f, 0f, 0f, MountRadius));
        return true;
    }

    /// <summary>The object this one hangs on: the +0x3C of its elements. <see cref="MoveOnto"/> sees to it that there is one at most.</summary>
    public EnbClientGameObject? Carrier
    {
        get
        {
            for (int i = 0; i < Mounts.Count; i++)
                if (Mounts[i].MountedOn is { } carrier) return carrier;
            return null;
        }
    }

    // Not as in retail: 00725610 and 007257F0 (0072567B..007256D7 and 00725917..0072594E) set the root (+8) and the place (+0x1C) of the one object only. What
    // that one carries keeps the root and the place it had, also when its carrier hangs on nothing any more or is mounted for the first time, and 00725AD0 asks
    // a root that is gone. As deep as the chain: EnbPositionUpdateChecks.MostMounts.
    private void PlaceWhatItCarries()
    {
        for (int i = 0; i < Mounts.Count; i++)
        {
            if (Mounts[i].Mounted is not { } child) continue;
            child.SpatialRoot = SpatialRoot;
            child.LocalTransform = EnbMatrix3D.MultiplyTransform(Mounts[i].Transform, LocalTransform);
            child.PlaceWhatItCarries();
        }
    }

    /// <summary>What packet 4A does with its two objects: the other one hangs on this one's place, by its element 0. Not as in retail: 00733BB0 calls <see
    /// cref="Mount"/> whatever there was before, and that writes the new links only. An object that hung on another one then hangs on both: it is drawn and moved
    /// for each, and the removal of the first (00725120) ends it while the second still points at it. One that was on the place before stays on the bone, with a
    /// pointer to a carrier that knows it no more. Here the newest word of the server holds: the object leaves its old carrier and the place's old object leaves
    /// the place, both by <see cref="Unmount"/>, and then it is mounted. Where it hangs already nothing changes. A ring and a chain that is too long are refused
    /// (<see cref="EnbPositionUpdateChecks.RefusesMount"/>). The server never sends the packet in the 977 sessions that are recorded, so how it means a second one
    /// is not known.</summary>
    public bool MoveOnto(EnbClientGameObject child, int i)
    {
        // Retail's own no, before anything is let go.
        if (i < 0 || i >= Mounts.Count || child.Mounts.Count == 0) return false;
        if (ReferenceEquals(Mounts[i].Mounted, child)) return true;
        if (EnbPositionUpdateChecks.RefusesMount(this, child)) return false;
        child.Carrier?.Unmount(child, -1, -1);
        if (Mounts[i].Mounted is { } before) Unmount(before, i, -1);
        return Mount(child, i, 0);
    }

    /// <summary>vt+0x10 = 007257F0(child, i, j) (thiscall RET 0xC). No child -> 0. i == -1: the last element of this whose
    /// +0x40 is the child; j == -1: the last element of the child whose +0x3C is this. Both elements, this one's +0x40 the
    /// child and the child's +0x3C this: with both render objects this one's vt+0x6C Remove_Sub_Object(the child's); both
    /// links 0; the child +8 = the child +4 (itself), its +0x1C the identity; the child vt+0x18(this, i, j); the child then
    /// this vt+0x34(00725C60(itself, (0, 0, 0), its +0x18)) unless 0x1D; returns 1. Else 0.</summary>
    public bool Unmount(EnbClientGameObject? child, int i, int j)
    {
        if (child is null) return false;
        if (i == -1)
            for (int k = 0; k < Mounts.Count; k++)
                if (ReferenceEquals(Mounts[k].Mounted, child)) i = k;
        if (j == -1)
            for (int k = 0; k < child.Mounts.Count; k++)
                if (ReferenceEquals(child.Mounts[k].MountedOn, this)) j = k;
        if (i < 0 || i >= Mounts.Count || j < 0 || j >= child.Mounts.Count) return false;
        if (!ReferenceEquals(Mounts[i].Mounted, child) || !ReferenceEquals(child.Mounts[j].MountedOn, this)) return false;
        if (RenderObject is { } robj && child.RenderObject is { } childRobj)
            robj.RemoveSubObject(childRobj);
        Mounts[i].Mounted = null;
        child.Mounts[j].MountedOn = null;
        child.SpatialRoot = child;
        child.LocalTransform = EnbMatrix3D.Identity;
        child.PlaceWhatItCarries();
        child.OnUnmounted(this, i, j);
        if (child.ObjectType != 0x1D) child.SetRadius(child.ComputeMountRadius(0f, 0f, 0f, child.MountRadius));
        if (ObjectType != 0x1D) SetRadius(ComputeMountRadius(0f, 0f, 0f, MountRadius));
        return true;
    }

    /// <summary>vt+8 = 00725120 (fastcall): for each element (the count read each time): a mounted object -> its vt+8, this vt+0x10(it, i, 0), the
    /// client (+4's +0x7C) vt+0x44 (SClientRemoveGameObjectAndNotify) with its object id (+4's +0x90), its deleting destructor; none but a +0x3C ->
    /// that object's vt+0x10(this, -1, -1). ProcessRemovePacket 007362F0 calls it between the client's vt+0x44 and the destructor. <para>Not as in
    /// retail: there an element that holds an object is not looked at for its +0x3C (the jump at 00725179). Element 0 is the one an object hangs by,
    /// and for most the only one it carries on; so the middle one of a chain of three goes away and its carrier keeps the pointer to the freed block.
    /// Here it leaves its carrier too.</para></summary>
    public void DestroyMounts()
    {
        for (int i = 0; i < Mounts.Count; i++)
        {
            if (Mounts[i].Mounted is { } child)
            {
                child.DestroyMounts();
                Unmount(child, i, 0);
                (Client!).RemoveGameObjectAndNotify(child.ObjectId);
                child.Destroy();
            }
            Mounts[i].MountedOn?.Unmount(this, -1, -1);
        }
    }

    /// <summary>00725C60(p, r) (thiscall RET 8): for each element whose mounted object (+0x40) has the type 0x1D (+4's +0x94): t = its +0x28 / +0x38 /
    /// +0x48 (the local translation); v = t + p (float each); s = (v.y*v.y + v.z*v.z) + v.x*v.x; not 0 (FCOMP 0.0 00AE7244, TEST AH,0x40: equal or
    /// unordered skips) -> v times 00447C40(s); v times the object's +0x18; d = sqrt(((v.z + t.z - p.z)^2 + (v.y + t.y - p.y)^2) + (v.x + t.x -
    /// p.x)^2) (FSTP float, FSQRT, FSTP float); d above r (TEST AH,0x41: less, equal and unordered keep r) -> r = d; r = 00725C60(that object, t, r).
    /// Returns r. Retail goes into an object again for every element that holds it, so a chain of objects on two elements each takes twice as long
    /// with every one more. What is found below an object depends on that object only and the largest counts, so one walk goes into it once.</summary>
    public float ComputeMountRadius(float px, float py, float pz, float r) => ComputeMountRadius(px, py, pz, r, EnbPositionUpdateChecks.NextWalk());

    private float ComputeMountRadius(float px, float py, float pz, float r, uint walk)
    {
        for (int k = 0; k < Mounts.Count; k++)
        {
            var c = Mounts[k].Mounted;
            if (c is null || c.ObjectType != 0x1D) continue;
            float t0 = c.LocalTransform.M14, t1 = c.LocalTransform.M24, t2 = c.LocalTransform.M34;
            float a = t0 + px;
            float b = t1 + py;
            float z = t2 + pz;
            float aa = a * a;
            float sum = (b * b + z * z) + aa;
            if (sum != 0f && !float.IsNaN(sum))
            {
                double inv = EnbCollisionMath.InvSqrt((z * z + b * b) + aa);
                a = (float)(a * inv);
                b = (float)(b * inv);
                z = (float)(inv * z);
            }
            float s = c.MountRadius;
            a *= s;
            b *= s;
            z *= s;
            float dx = (a + t0) - px;
            float dy = (b + t1) - py;
            float dz = (z + t2) - pz;
            float d2 = (dz * dz + dy * dy) + dx * dx;
            float d = MathF.Sqrt(d2);
            if (d > r) r = d;
            if (c.LinkWalk == walk) continue;
            c.LinkWalk = walk;
            r = c.ComputeMountRadius(t0, t1, t2, r, walk);
        }
        return r;
    }

    private static int Atoi(string token) => EnbCrtCType.Installed.Atoi(Encoding.Latin1.GetBytes(token), 0);
}

/// <summary>strtok_r 009DEBF0(text, delimiters, save) over one text: with the save at the end -> null; else the delimiters
/// skipped (strspn 00A2BA90; at the end -> null), the token up to the next delimiter (strcspn 00A29040), that delimiter cut
/// and the save moved past it.</summary>
public sealed class EnbCrtStrtok(string text)
{
    private int _at;

    /// <summary>The next token, or null.</summary>
    public string? Next(string delimiters)
    {
        if (_at >= text.Length) return null;
        int start = _at;
        int span = Cspn(start, delimiters);
        if (span == 0)
        {
            while (_at < text.Length && delimiters.IndexOf(text[_at]) >= 0) _at++;
            if (_at >= text.Length) return null;
            start = _at;
            span = Cspn(start, delimiters);
        }
        int end = start + span;
        _at = end < text.Length ? end + 1 : end;
        return text.Substring(start, span);
    }

    private int Cspn(int from, string delimiters)
    {
        int i = from;
        while (i < text.Length && text[i] != '\0' && delimiters.IndexOf(text[i]) < 0) i++;
        return i - from;
    }
}
