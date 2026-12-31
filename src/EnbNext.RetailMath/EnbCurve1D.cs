namespace EnbNext.RetailMath;

/// <summary>A key of a curve (0xC bytes).</summary>
public struct EnbCurve1DKey
{
    /// <summary>+0</summary>
    public float Point;
    /// <summary>+4</summary>
    public float Time;
    /// <summary>+8: the user's number; nothing in the curve reads it.</summary>
    public uint Extra;
}

/// <summary>The two tangents of a key (8 bytes).</summary>
public struct EnbHermiteTangent
{
    /// <summary>+0: toward the key before.</summary>
    public float In;
    /// <summary>+4: toward the next key.</summary>
    public float Out;
}

/// <summary>The vtable of a curve. +4 is an empty slot of the persistence base; +8 (factory), +0xC (save) and +0x10 (load, 008D4A00) belong
/// to the save files of the editor and are not ported.</summary>
public unsafe struct EnbCurve1DVt
{
    /// <summary>+0</summary>
    public delegate*<EnbCurve1D*, byte, void*> ScalarDeletingDestructor;
    /// <summary>+0x14</summary>
    public delegate*<EnbCurve1D*, float, float*, void> Evaluate;
    /// <summary>+0x18</summary>
    public delegate*<EnbCurve1D*, bool> IsLooping;
    /// <summary>+0x1C</summary>
    public delegate*<EnbCurve1D*, bool, void> SetLooping;
    /// <summary>+0x20</summary>
    public delegate*<EnbCurve1D*, int> KeyCount;
    /// <summary>+0x24</summary>
    public delegate*<EnbCurve1D*, int, float*, float*, uint*, void> GetKey;
    /// <summary>+0x28</summary>
    public delegate*<EnbCurve1D*, int, float, uint, void> SetKey;
    /// <summary>+0x2C</summary>
    public delegate*<EnbCurve1D*, float, float, uint, int> AddKey;
    /// <summary>+0x30</summary>
    public delegate*<EnbCurve1D*, int, void> RemoveKey;
    /// <summary>+0x34</summary>
    public delegate*<EnbCurve1D*, void> ClearKeys;
    /// <summary>+0x38, a spline's only</summary>
    public delegate*<EnbCurve1D*, int, float, float, void> SetTangents;
    /// <summary>+0x3C, a spline's only</summary>
    public delegate*<EnbCurve1D*, int, float*, float*, void> GetTangents;
    /// <summary>+0x40, a spline's only</summary>
    public delegate*<EnbCurve1D*, void> UpdateTangents;
}

/// <summary>Curve1DClass (0x24 bytes, constructor 008D43B0, vtable 00B0C6E8) and LinearCurve1DClass, which adds no field (vtable
/// 00AEA528, evaluation 008D4B60).</summary>
public unsafe struct EnbCurve1D
{
    /// <summary>+0</summary>
    public EnbCurve1DVt* Vt;
    /// <summary>+4: a byte of the persistence base, 0.</summary>
    public bool Byte4;
    /// <summary>+8</summary>
    public bool Looping;
    /// <summary>+0xC: the keys in the order of their times.</summary>
    public EnbHeapDynamicVector<EnbCurve1DKey> Keys;

    /// <summary>00AEA528.</summary>
    public static readonly EnbCurve1DVt* LinearTable = MakeLinearTable();

    private static EnbCurve1DVt* MakeLinearTable()
    {
        var t = EnbRetailHeap.StaticTable<EnbCurve1DVt>(typeof(EnbCurve1D));
        FillBase(t);
        t->Evaluate = &EvaluateLinear;
        return t;
    }

    /// <summary>The slots of 00B0C6E8 a derived class keeps.</summary>
    internal static void FillBase(EnbCurve1DVt* t)
    {
        t->ScalarDeletingDestructor = &Delete;
        t->IsLooping = &GetIsLooping;
        t->SetLooping = &SetLoopingBase;
        t->KeyCount = &GetKeyCount;
        t->GetKey = &GetKeyBase;
        t->SetKey = &SetKeyBase;
        t->AddKey = &AddKeyBase;
        t->RemoveKey = &RemoveKeyBase;
        t->ClearKeys = &ClearKeysBase;
        t->SetTangents = null;
        t->GetTangents = null;
        t->UpdateTangents = null;
    }

    /// <summary>008D43B0.</summary>
    internal static void ConstructBase(EnbCurve1D* self)
    {
        self->Byte4 = false;
        self->Looping = false;
        self->Keys.Construct();
    }

    /// <summary>A new linear curve: AllocateMemory(0x24), 008D43B0, vtable 00AEA528 (inline at 004890C8 and 00489896).</summary>
    public static EnbCurve1D* NewLinear()
    {
        var self = EnbRetailHeap.AllocateMemory<EnbCurve1D>();
        ConstructBase(self);
        self->Vt = LinearTable;
        return self;
    }

    /// <summary>vt+0(1), nothing for a null pointer.</summary>
    public static void Free(EnbCurve1D* curve)
    {
        if (curve != null) curve->Vt->ScalarDeletingDestructor(curve, 1);
    }

    // 00489370 (008D4510)
    private static void* Delete(EnbCurve1D* self, byte flags)
    {
        self->Keys.Destruct();
        if ((flags & 1) != 0) EnbRetailHeap.FreeMemory(self);
        return self;
    }

    /// <summary>008D4560, the assignment: the loop flag and the keys. It is the base's, so a spline's tangents stay as they were.</summary>
    public static EnbCurve1D* Assign(EnbCurve1D* self, EnbCurve1D* other)
    {
        self->Looping = other->Looping;
        self->Keys.Assign(ref other->Keys);
        return self;
    }

    // 008D4600
    private static bool GetIsLooping(EnbCurve1D* self) => self->Looping;

    // 008D4610
    internal static void SetLoopingBase(EnbCurve1D* self, bool looping) => self->Looping = looping;

    // 008D4660
    private static int GetKeyCount(EnbCurve1D* self) => self->Keys.ActiveCount;

    // 008D4670
    private static void GetKeyBase(EnbCurve1D* self, int index, float* point, float* time, uint* extra)
    {
        if (point != null) *point = self->Keys.Vector[index].Point;
        if (time != null) *time = self->Keys.Vector[index].Time;
        if (extra != null) *extra = self->Keys.Vector[index].Extra;
    }

    // 008D46C0: the time stays.
    internal static void SetKeyBase(EnbCurve1D* self, int index, float point, uint extra)
    {
        self->Keys.Vector[index].Point = point;
        self->Keys.Vector[index].Extra = extra;
    }

    // 008D46F0: before the first key whose time is not less; the index is the answer also when there was no room.
    internal static int AddKeyBase(EnbCurve1D* self, float point, float time, uint extra)
    {
        int index = 0;
        while (index < self->Keys.ActiveCount && !(time <= self->Keys.Vector[index].Time)) index++;
        self->Keys.Insert(index, new EnbCurve1DKey { Point = point, Time = time, Extra = extra });
        return index;
    }

    // 008D47C0
    internal static void RemoveKeyBase(EnbCurve1D* self, int index) => self->Keys.Delete(index);

    // 008D4810
    internal static void ClearKeysBase(EnbCurve1D* self) => self->Keys.Clear();

    /// <summary>Find_Interval 008D4820: the keys around the time and the part of the way between them. A looping curve joins its
    /// last key to its first over 1 - last + first. Any other time ends at the first key (from the second on) that is not
    /// less.</summary>
    internal static void FindInterval(EnbCurve1D* self, float time, out int index0, out int index1, out float fraction)
    {
        var keys = self->Keys.Vector;
        int count = self->Keys.ActiveCount;
        if (self->Looping)
        {
            if (!(time >= keys[0].Time))
            {
                index0 = count - 1;
                index1 = 0;
                float rest = 1f - keys[index0].Time;
                float at = rest + time;
                fraction = at / (rest + keys[0].Time);
                return;
            }
            if (time > keys[count - 1].Time)
            {
                index0 = count - 1;
                index1 = 0;
                float at = time - keys[index0].Time;
                float rest = 1f - keys[index0].Time;
                fraction = at / (rest + keys[0].Time);
                return;
            }
        }
        int i = 0;
        while (time > keys[i + 1].Time) i++;
        index0 = i;
        index1 = i + 1;
        float part = time - keys[i].Time;
        fraction = part / (keys[i + 1].Time - keys[i].Time);
    }

    // 008D4B60
    private static void EvaluateLinear(EnbCurve1D* self, float time, float* value)
    {
        var keys = self->Keys.Vector;
        if (!self->Looping)
        {
            if (!(time >= keys[0].Time))
            {
                *value = keys[0].Point;
                return;
            }
            if (time >= keys[self->Keys.ActiveCount - 1].Time)
            {
                *value = keys[self->Keys.ActiveCount - 1].Point;
                return;
            }
        }
        FindInterval(self, time, out int index0, out int index1, out float fraction);
        float step = keys[index1].Point - keys[index0].Point;
        *value = step * fraction + keys[index0].Point;
    }
}

/// <summary>CatmullRomSpline1DClass (0x40 bytes, vtable 00AEA4B8): the curve, +0x24 the tangents are to be made again, +0x28 a tangent pair per
/// key.</summary>
public unsafe struct EnbCatmullRomSpline1D
{
    /// <summary>+0</summary>
    public EnbCurve1D Curve;
    /// <summary>+0x24</summary>
    public bool TangentsDirty;
    /// <summary>+0x28</summary>
    public EnbHeapDynamicVector<EnbHermiteTangent> Tangents;

    /// <summary>00AEA4B8.</summary>
    public static readonly EnbCurve1DVt* Table = MakeTable();

    private static EnbCurve1DVt* MakeTable()
    {
        var t = EnbRetailHeap.StaticTable<EnbCurve1DVt>(typeof(EnbCatmullRomSpline1D));
        EnbCurve1D.FillBase(t);
        t->ScalarDeletingDestructor = &Delete;
        t->Evaluate = &Evaluate;
        t->SetLooping = &SetLooping;
        t->SetKey = &SetKey;
        t->AddKey = &AddKey;
        t->RemoveKey = &RemoveKey;
        t->ClearKeys = &ClearKeys;
        t->SetTangents = &SetTangents;
        t->GetTangents = &GetTangents;
        t->UpdateTangents = &UpdateTangents;
        return t;
    }

    /// <summary>A new spline: AllocateMemory(0x40) and the constructor, inline at 004890FD, 00489175, 00489932 and 00489A0F.</summary>
    public static EnbCurve1D* New()
    {
        var self = EnbRetailHeap.AllocateMemory<EnbCatmullRomSpline1D>();
        EnbCurve1D.ConstructBase(&self->Curve);
        self->TangentsDirty = true;
        self->Tangents.Construct();
        self->Curve.Vt = Table;
        return &self->Curve;
    }

    // 004893A0 (004893F0)
    private static void* Delete(EnbCurve1D* curve, byte flags)
    {
        var self = (EnbCatmullRomSpline1D*)curve;
        self->Tangents.Destruct();
        self->Curve.Keys.Destruct();
        if ((flags & 1) != 0) EnbRetailHeap.FreeMemory(self);
        return self;
    }

    // 008D67A0
    private static void SetLooping(EnbCurve1D* curve, bool looping)
    {
        if (looping == curve->Looping) return;
        EnbCurve1D.SetLoopingBase(curve, looping);
        ((EnbCatmullRomSpline1D*)curve)->TangentsDirty = true;
    }

    // 008D68D0
    private static void SetKey(EnbCurve1D* curve, int index, float point, uint extra)
    {
        EnbCurve1D.SetKeyBase(curve, index, point, extra);
        ((EnbCatmullRomSpline1D*)curve)->TangentsDirty = true;
    }

    // 008D6900
    private static int AddKey(EnbCurve1D* curve, float point, float time, uint extra)
    {
        var self = (EnbCatmullRomSpline1D*)curve;
        int index = EnbCurve1D.AddKeyBase(curve, point, time, extra);
        self->TangentsDirty = true;
        self->Tangents.Insert(index, default);
        return index;
    }

    // 008D69C0
    private static void RemoveKey(EnbCurve1D* curve, int index)
    {
        var self = (EnbCatmullRomSpline1D*)curve;
        self->Tangents.Delete(index);
        EnbCurve1D.RemoveKeyBase(curve, index);
        self->TangentsDirty = true;
    }

    // 008D6A10
    private static void ClearKeys(EnbCurve1D* curve)
    {
        var self = (EnbCatmullRomSpline1D*)curve;
        self->Tangents.Clear();
        EnbCurve1D.ClearKeysBase(curve);
        self->TangentsDirty = true;
    }

    // 008D6A30: the dirty flag stays, so tangents set after a key was added are made again at the next evaluation.
    private static void SetTangents(EnbCurve1D* curve, int index, float tangentIn, float tangentOut)
    {
        var self = (EnbCatmullRomSpline1D*)curve;
        self->Tangents.Vector[index].In = tangentIn;
        self->Tangents.Vector[index].Out = tangentOut;
    }

    // 008D6A50
    private static void GetTangents(EnbCurve1D* curve, int index, float* tangentIn, float* tangentOut)
    {
        var self = (EnbCatmullRomSpline1D*)curve;
        *tangentIn = self->Tangents.Vector[index].In;
        *tangentOut = self->Tangents.Vector[index].Out;
    }

    // 008D5B20. A looping spline's last key is a copy of its first, so both ends take the slope from the second key to the last but
    // one. The ends are weighted by their two intervals whether the spline loops or not. Fewer than two keys: the tangents 0 and the
    // dirty flag kept.
    private static void UpdateTangents(EnbCurve1D* curve)
    {
        var self = (EnbCatmullRomSpline1D*)curve;
        int count = curve->Keys.ActiveCount;
        var tangents = self->Tangents.Vector;
        if (count < 2)
        {
            for (int i = 0; i < count; i++) tangents[i] = default;
            return;
        }
        var keys = curve->Keys.Vector;
        int last = count - 1;
        tangents[0].In = 0f;
        tangents[last].Out = 0f;
        if (curve->Looping)
        {
            tangents[0].Out = (keys[1].Point - keys[last - 1].Point) * 0.5f;
            tangents[last].In = tangents[0].Out;
        }
        else
        {
            tangents[0].Out = (keys[1].Point - keys[0].Point) * 0.25f;
            tangents[last].In = (keys[last].Point - keys[last - 1].Point) * 0.25f;
        }
        float lastTime = keys[last].Time - keys[last - 1].Time;
        float firstTime = keys[1].Time - keys[0].Time;
        float both = firstTime + lastTime;
        float firstWeight = (firstTime + firstTime) / both;
        float lastWeight = (lastTime + lastTime) / both;
        tangents[last].In = lastWeight * tangents[last].In;
        tangents[0].Out = firstWeight * tangents[0].Out;
        for (int i = 1; i < last; i++)
        {
            tangents[i].In = (keys[i + 1].Point - keys[i - 1].Point) * 0.5f;
            tangents[i].Out = tangents[i].In;
            float span = keys[i + 1].Time - keys[i - 1].Time;
            float after = keys[i + 1].Time - keys[i].Time;
            float outWeight = (after + after) / span;
            float before = keys[i].Time - keys[i - 1].Time;
            float inWeight = (before + before) / span;
            tangents[i].In = inWeight * tangents[i].In;
            tangents[i].Out = outWeight * tangents[i].Out;
        }
        self->TangentsDirty = false;
    }

    // 008D67C0: the Hermite sum in the order the stack adds it.
    private static void Evaluate(EnbCurve1D* curve, float time, float* value)
    {
        var self = (EnbCatmullRomSpline1D*)curve;
        int count = curve->Keys.ActiveCount;
        var keys = curve->Keys.Vector;
        if (count == 1)
        {
            *value = keys[0].Point;
            return;
        }
        if (!curve->Looping)
        {
            if (!(time >= keys[0].Time))
            {
                *value = keys[0].Point;
                return;
            }
            if (time > keys[count - 1].Time)
            {
                *value = keys[count - 1].Point;
                return;
            }
        }
        if (self->TangentsDirty) curve->Vt->UpdateTangents(curve);
        EnbCurve1D.FindInterval(curve, time, out int index0, out int index1, out float t);
        var tangents = self->Tangents.Vector;
        float t2 = t * t;
        float t3 = t2 * t;
        float twoT3 = t3 + t3;
        float threeT2 = t2 * 3f;
        float outPart = t3 - (t2 + t2);
        outPart += t;
        outPart *= tangents[index0].Out;
        float point0 = twoT3 - threeT2;
        point0 += 1f;
        point0 *= keys[index0].Point;
        float sum = outPart + point0;
        float point1 = threeT2 - twoT3;
        point1 *= keys[index1].Point;
        sum += point1;
        float inPart = t3 - t2;
        inPart *= tangents[index1].In;
        *value = sum + inPart;
    }
}
