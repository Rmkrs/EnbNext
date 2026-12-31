using System.Globalization;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Retail;

/// <summary>A property with one value of fixed size (delta_template.h; the value is at +0x84). Retail has one class per value type, each with its
/// own vtable and type tag but the same code, so the port has one per <typeparamref name="T"/>: a value type of its own (an enum, a struct) where
/// retail has a class of its own. A boolean is a <see cref="byte"/>. The decoders 007013F0, 00703490, 00703EC0, 00705640, 00706F60, 00757B00,
/// 004A6DF0 ... read the bytes of the value and nothing else (tag).</summary>
public unsafe struct EnbAuxDataValue<T> where T : unmanaged
{
    // 00B9432C "..\shared/auxdata/delta_template.h"; the float is compiled in delta_interpolator.cpp, with the path 00B73240.
    private static uint File => typeof(T) == typeof(float) ? 0x00B73240u : 0x00B9432Cu;
    private const uint ZeroText = 0x00B6E944;

    /// <summary>+0</summary>
    public EnbAuxDataProperty Property;
    /// <summary>+0x84</summary>
    public T Value;

    /// <summary>The vtable of the class.</summary>
    public static readonly EnbAuxDataPropertyVt* Table = MakeTable();
    /// <summary>Its type tag.</summary>
    public static readonly void* Tag = EnbRetailHeap.StaticTable<int>(typeof(EnbAuxDataValue<T>));

    private static EnbAuxDataPropertyVt* MakeTable()
    {
        var t = EnbRetailHeap.StaticTable<EnbAuxDataPropertyVt>(typeof(EnbAuxDataValue<T>));
        EnbAuxDataProperty.FillBase(t);
        t->DecodeOwn = &DecodeOwn;
        t->EncodeOwn = &EncodeOwn;
        return t;
    }

    /// <summary>00700B80, 00700B40, 00705AD0 (inline elsewhere): the name and the value it starts with.</summary>
    public static void Construct(EnbAuxDataValue<T>* self, byte* name, T value)
    {
        EnbAuxDataProperty.Construct(&self->Property, name);
        self->Value = value;
        self->Property.Vt = Table;
        self->Property.TypeTag = Tag;
    }

    /// <summary>The property as this class, or null when its tag is another one; a null property gives null.</summary>
    public static EnbAuxDataValue<T>* From(EnbAuxDataProperty* property)
        => property != null && property->TypeTag == Tag ? (EnbAuxDataValue<T>*)property : null;

    private static bool DecodeOwn(EnbAuxDataProperty* property, EnbByteBuffer* view, long* now)
    {
        T value = default;
        if (view->Read(&value, sizeof(T)) != sizeof(T))
        {
            EnbRetailReport.ReportAssertionFailure(ZeroText, File, 0x6E);
            return false;
        }
        if (sizeof(T) == 4) EnbFrameTexts.Property(property, *(uint*)&value); // Next's own
        ((EnbAuxDataValue<T>*)property)->Value = value;
        return true;
    }

    private static bool EncodeOwn(EnbAuxDataProperty* property, EnbByteBuffer* buffer)
    {
        if (buffer->Append(&((EnbAuxDataValue<T>*)property)->Value, sizeof(T)) == sizeof(T)) return true;
        EnbRetailReport.ReportAssertionFailure(ZeroText, File, 0x5B);
        return false;
    }
}

/// <summary>A 64-bit property, money (delta_money.cpp; constructor 004A7080, vtable 00AEAFB8; the value at +0x88).</summary>
public unsafe struct EnbAuxDataUInt64
{
    private const uint File = 0x00B73280, ZeroText = 0x00B6E944;

    /// <summary>+0</summary>
    public EnbAuxDataProperty Property;
    /// <summary>+0x88</summary>
    public ulong Value;

    /// <summary>00AEAFB8.</summary>
    public static readonly EnbAuxDataPropertyVt* Table = MakeTable();
    /// <summary>UInt64AuxDataPropertyTypeDescriptor.</summary>
    public static readonly void* Tag = EnbRetailHeap.StaticTable<int>(typeof(EnbAuxDataUInt64));

    private static EnbAuxDataPropertyVt* MakeTable()
    {
        var t = EnbRetailHeap.StaticTable<EnbAuxDataPropertyVt>(typeof(EnbAuxDataUInt64));
        EnbAuxDataProperty.FillBase(t);
        t->DecodeOwn = &DecodeOwn;
        t->EncodeOwn = &EncodeOwn;
        return t;
    }

    /// <summary>ConstructUInt64AuxDataProperty 004A7080.</summary>
    public static void Construct(EnbAuxDataUInt64* self, byte* name, ulong value)
    {
        EnbAuxDataProperty.Construct(&self->Property, name);
        self->Value = value;
        self->Property.Vt = Table;
        self->Property.TypeTag = Tag;
    }

    /// <summary>The property as this class, or null.</summary>
    public static EnbAuxDataUInt64* From(EnbAuxDataProperty* property)
        => property != null && property->TypeTag == Tag ? (EnbAuxDataUInt64*)property : null;

    // 004A7470
    private static bool DecodeOwn(EnbAuxDataProperty* property, EnbByteBuffer* view, long* now)
    {
        ulong value = 0;
        if (view->Read(&value, 8) != 8)
        {
            EnbRetailReport.ReportAssertionFailure(ZeroText, File, 0x45);
            return false;
        }
        ((EnbAuxDataUInt64*)property)->Value = value;
        return true;
    }

    // 004A74F0
    private static bool EncodeOwn(EnbAuxDataProperty* property, EnbByteBuffer* buffer)
    {
        if (buffer->Append(&((EnbAuxDataUInt64*)property)->Value, 8) == 8) return true;
        EnbRetailReport.ReportAssertionFailure(ZeroText, File, 0x56);
        return false;
    }
}

/// <summary>A text (delta_string.cpp; constructor 004A78F0, vtable 00AEB0E4). The text at +0x84 is a block of the C runtime
/// (<see cref="EnbRuntimeHeap"/>), never null.</summary>
public unsafe struct EnbAuxDataString
{
    private const uint File = 0x00B732C8, ZeroText = 0x00B6E944, StringText = 0x00B732C0;

    /// <summary>+0</summary>
    public EnbAuxDataProperty Property;
    /// <summary>+0x84</summary>
    public byte* Value;

    /// <summary>00AEB0E4.</summary>
    public static readonly EnbAuxDataPropertyVt* Table = MakeTable();
    /// <summary>00BE3A9C.</summary>
    public static readonly void* Tag = EnbRetailHeap.StaticTable<int>(typeof(EnbAuxDataString));

    private static EnbAuxDataPropertyVt* MakeTable()
    {
        var t = EnbRetailHeap.StaticTable<EnbAuxDataPropertyVt>(typeof(EnbAuxDataString));
        EnbAuxDataProperty.FillBase(t);
        t->Delete = &Delete;
        t->DecodeOwn = &DecodeOwn;
        t->EncodeOwn = &EncodeOwn;
        return t;
    }

    /// <summary>ConstructStringAuxDataProperty 004A78F0; a null text is the empty one.</summary>
    public static void Construct(EnbAuxDataString* self, byte* name, byte* value)
    {
        EnbAuxDataProperty.Construct(&self->Property, name);
        self->Property.Vt = Table;
        self->Property.TypeTag = Tag;
        self->Value = EnbRuntimeHeap.StrDup(value == null ? EnbInternedText.Empty : value);
    }

    /// <summary>The property as this class, or null.</summary>
    public static EnbAuxDataString* From(EnbAuxDataProperty* property)
        => property != null && property->TypeTag == Tag ? (EnbAuxDataString*)property : null;

    // 004A79B0 (004A79E0)
    private static void* Delete(EnbAuxDataProperty* property, byte flags)
    {
        EnbRuntimeHeap.Free(((EnbAuxDataString*)property)->Value);
        if ((flags & 1) != 0) EnbRetailHeap.FreeMemory(property);
        return property;
    }

    // 004A7CA0: a 16-bit length and so many bytes into a new block, then the old one freed. Data that is too short leaves the text.
    private static bool DecodeOwn(EnbAuxDataProperty* property, EnbByteBuffer* view, long* now)
    {
        ushort length = 0;
        if (view->Read(&length, 2) != 2)
        {
            EnbRetailReport.ReportAssertionFailure(ZeroText, File, 0x76);
            return false;
        }
        var fresh = (byte*)EnbRuntimeHeap.Malloc((uint)length + 1);
        if (view->Read(fresh, length) != length)
        {
            EnbRetailReport.ReportAssertionFailure(ZeroText, File, 0x82);
            EnbRuntimeHeap.Free(fresh);
            return false;
        }
        fresh[length] = 0;
        EnbFrameTexts.Property(property, view->Position - length, length); // Next's own
        var self = (EnbAuxDataString*)property;
        EnbRuntimeHeap.Free(self->Value);
        self->Value = fresh;
        return true;
    }

    // 004A7BB0
    private static bool EncodeOwn(EnbAuxDataProperty* property, EnbByteBuffer* buffer)
    {
        byte* text = ((EnbAuxDataString*)property)->Value;
        if (text == null)
        {
            EnbRetailReport.ReportAssertionFailure(StringText, File, 0x54);
            text = EnbInternedText.Empty;
        }
        int bytes = 0;
        while (text[bytes] != 0) bytes++;
        ushort length = (ushort)bytes;
        if (buffer->Append(&length, 2) != 2)
        {
            EnbRetailReport.ReportAssertionFailure(ZeroText, File, 0x5E);
            return false;
        }
        if (buffer->Append(text, length) == length) return true;
        EnbRetailReport.ReportAssertionFailure(ZeroText, File, 100);
        return false;
    }
}

/// <summary>A time (delta_time.cpp; constructor 004A8150, vtable 00AEB1EC): 64 bits of milliseconds at +0x88. The packet has 32 bits, from which the
/// time difference of the packet is taken; 0 stays 0.</summary>
public unsafe struct EnbAuxDataTime
{
    private const uint File = 0x00B73318, ZeroText = 0x00B6E944, DurationText = 0x00B73118, DurationFile = 0x00B7312C;

    /// <summary>+0</summary>
    public EnbAuxDataProperty Property;
    /// <summary>+0x88</summary>
    public long Value;

    /// <summary>00AEB1EC.</summary>
    public static readonly EnbAuxDataPropertyVt* Table = MakeTable();
    /// <summary>TimeAuxDataPropertyTypeId.</summary>
    public static readonly void* Tag = EnbRetailHeap.StaticTable<int>(typeof(EnbAuxDataTime));

    private static EnbAuxDataPropertyVt* MakeTable()
    {
        var t = EnbRetailHeap.StaticTable<EnbAuxDataPropertyVt>(typeof(EnbAuxDataTime));
        EnbAuxDataProperty.FillBase(t);
        t->DecodeOwn = &DecodeOwn;
        t->EncodeOwn = &EncodeOwn;
        return t;
    }

    /// <summary>ConstructTwoWordAuxDataProperty 004A8150.</summary>
    public static void Construct(EnbAuxDataTime* self, byte* name, long value)
    {
        EnbAuxDataProperty.Construct(&self->Property, name);
        self->Value = value;
        self->Property.Vt = Table;
        self->Property.TypeTag = Tag;
    }

    /// <summary>The property as this class, or null.</summary>
    public static EnbAuxDataTime* From(EnbAuxDataProperty* property)
        => property != null && property->TypeTag == Tag ? (EnbAuxDataTime*)property : null;

    // 004A81D0
    private static bool DecodeOwn(EnbAuxDataProperty* property, EnbByteBuffer* view, long* now)
    {
        int time = 0;
        if (view->Read(&time, 4) != 4)
        {
            EnbRetailReport.ReportAssertionFailure(ZeroText, File, 0x1F);
            return false;
        }
        ((EnbAuxDataTime*)property)->Value = time == 0 ? 0 : time - *now;
        return true;
    }

    // 004A8270
    private static bool EncodeOwn(EnbAuxDataProperty* property, EnbByteBuffer* buffer)
    {
        int time = ToInt32(((EnbAuxDataTime*)property)->Value);
        if (buffer->Append(&time, 4) == 4) return true;
        EnbRetailReport.ReportAssertionFailure(ZeroText, File, 0x3A);
        return false;
    }

    /// <summary>shared/duration.h, inline at 004A6413 and 004A8270: cut to 32 bits; above them it is reported (0xBE), below not.</summary>
    internal static int ToInt32(long time)
    {
        if (time > int.MaxValue)
        {
            EnbRetailReport.ReportFailIfTriggered(DurationText, DurationFile, 0xBE);
            return int.MaxValue;
        }
        return time < int.MinValue ? int.MinValue : (int)time;
    }
}

/// <summary>A value that changes with time by itself (delta_interpolator.cpp; 0x250 bytes, constructor 004A6110, vtable 00AEAE54): an object of an
/// end time, a change per millisecond and a start value, and what it last came to.</summary>
public unsafe struct EnbAuxDataInterpolatedFloat
{
    /// <summary>+0</summary>
    public EnbAuxDataObject Object;
    /// <summary>+0xA0 "EndTime"</summary>
    public EnbAuxDataTime EndTime;
    /// <summary>+0x130 "ChangePerTick"</summary>
    public EnbAuxDataValue<float> ChangePerTick;
    /// <summary>+0x1B8 "StartValue"</summary>
    public EnbAuxDataValue<float> StartValue;
    /// <summary>+0x240: the time of the last evaluation before the end.</summary>
    public long LastTime;
    /// <summary>+0x248</summary>
    public float LastValue;
    /// <summary>+0x24C: the end time has passed.</summary>
    public bool Ended;

    private static readonly byte* s_endTime = EnbInternedText.Intern("EndTime"u8);
    private static readonly byte* s_changePerTick = EnbInternedText.Intern("ChangePerTick"u8);
    private static readonly byte* s_startValue = EnbInternedText.Intern("StartValue"u8);

    /// <summary>00AEAE54.</summary>
    public static readonly EnbAuxDataPropertyVt* Table = MakeTable();

    private static EnbAuxDataPropertyVt* MakeTable()
    {
        var t = EnbRetailHeap.StaticTable<EnbAuxDataPropertyVt>(typeof(EnbAuxDataInterpolatedFloat));
        EnbAuxDataObject.FillObject(t);
        t->FinalizeIncomingUpdate = &FinalizeIncomingUpdate;
        return t;
    }

    /// <summary>004A6110; its tag is the object's.</summary>
    public static void Construct(EnbAuxDataInterpolatedFloat* self, byte* name)
    {
        EnbAuxDataObject.ConstructPart(&self->Object, name);
        EnbAuxDataTime.Construct(&self->EndTime, s_endTime, 0);
        EnbAuxDataValue<float>.Construct(&self->ChangePerTick, s_changePerTick, 0f);
        EnbAuxDataValue<float>.Construct(&self->StartValue, s_startValue, 0f);
        self->Clear();
        self->Object.Property.Vt = Table;
        self->Object.Register(&self->EndTime.Property);
        self->Object.Register(&self->ChangePerTick.Property);
        self->Object.Register(&self->StartValue.Property);
    }

    private void Clear()
    {
        Ended = false;
        LastTime = 0;       // 00BE3A88, a time that nothing sets
        LastValue = 0f;
    }

    // 004A68E0
    private static void FinalizeIncomingUpdate(EnbAuxDataProperty* self, EnbAuxDataProperty* source)
    {
        ((EnbAuxDataInterpolatedFloat*)self)->Clear();
        EnbAuxDataProperty.FinalizeIncomingUpdateBase(self, source);
    }

    /// <summary>EvaluateDeltaInterpolatedFloatPropertyAtTime 004A6380: without a change the start value. A value that goes up ends at 1 and one
    /// that goes down at 0, at the end time; before it, the way still to go is taken from that end, and it is not less (up) or more (down) than
    /// the start value.</summary>
    public float Evaluate(long* now)
    {
        float change = ChangePerTick.Value;
        // C3 of the compare with 0: also a change that is no number.
        if (change == 0f || float.IsNaN(change)) return StartValue.Value;
        if (*now >= EndTime.Value)
        {
            Ended = true;
            LastValue = change < 0f ? 0f : 1f;
            return LastValue;
        }
        int left = EnbAuxDataTime.ToInt32(EndTime.Value - *now);
        // FILD and one FMUL. A double holds the product up to 2^29 ms (six days) before the end, so it is rounded once as in retail;
        // further away it can be rounded twice.
        float way = (float)((double)left * change);
        if (change < 0f)
        {
            LastValue = -way;
            if (LastValue > 1f) LastValue = 1f;
            if (LastValue > StartValue.Value) LastValue = StartValue.Value;
        }
        else
        {
            LastValue = 1f - way;
            if (LastValue < 0f) LastValue = 0f;
            if (LastValue < StartValue.Value) LastValue = StartValue.Value;
        }
        LastTime = *now;
        return LastValue;
    }
}

/// <summary>The arrays (delta_array.h): an object whose properties are elements of one class with the names "0", "1", ..., each a block of its own.
/// Retail has a class per element type (00703550, 00703780, 00701900 ...) with the same code.</summary>
public static unsafe class EnbAuxDataArray
{
    /// <summary>The object without elements, with the table that deletes them, and its tag.</summary>
    public static void ConstructEmpty(EnbAuxDataObject* self, byte* name, void* tag)
    {
        EnbAuxDataObject.ConstructPart(self, name);
        self->Property.Vt = EnbAuxDataObject.ArrayTable;
        self->Property.TypeTag = tag;
    }

    /// <summary>FormatStringToBuffer("%d"), into the 0x100 bytes the constructors have on the stack.</summary>
    public static void ElementName(int index, byte* into)
    {
        index.TryFormat(new Span<byte>(into, 0xFF), out int written, default, CultureInfo.InvariantCulture);
        into[written] = 0;
    }

    /// <summary>ConstructFloatAuxDataProperty 00703550, ConstructFixedArrayAuxDataProperty 00703780, 00701900: elements of a fixed-size
    /// value.</summary>
    public static void Construct<T>(EnbAuxDataObject* self, byte* name, int count, T value) where T : unmanaged
    {
        ConstructEmpty(self, name, EnbAuxDataArrayTag<T>.Tag);
        byte* text = stackalloc byte[0x100];
        for (int i = 0; i < count; i++)
        {
            ElementName(i, text);
            var element = EnbRetailHeap.AllocateMemory<EnbAuxDataValue<T>>();
            EnbAuxDataValue<T>.Construct(element, text, value);
            self->Register(&element->Property);
        }
    }

    /// <summary>00701B60: elements that are texts.</summary>
    public static void ConstructStrings(EnbAuxDataObject* self, byte* name, int count, byte* value)
    {
        ConstructEmpty(self, name, EnbAuxDataArrayTag<EnbAuxDataString>.Tag);
        byte* text = stackalloc byte[0x100];
        for (int i = 0; i < count; i++)
        {
            ElementName(i, text);
            var element = EnbRetailHeap.AllocateMemory<EnbAuxDataString>();
            EnbAuxDataString.Construct(element, text, value);
            self->Register(&element->Property);
        }
    }

    /// <summary>The arrays whose elements are objects (00701D70, 007014B0, 00702240 ...): <paramref name="construct"/> is the element's
    /// constructor.</summary>
    public static void ConstructObjects<T>(EnbAuxDataObject* self, byte* name, int count, delegate*<T*, byte*, void> construct) where T : unmanaged
    {
        ConstructEmpty(self, name, EnbAuxDataArrayTag<T>.Tag);
        byte* text = stackalloc byte[0x100];
        for (int i = 0; i < count; i++)
        {
            ElementName(i, text);
            var element = EnbRetailHeap.AllocateMemory<T>();
            construct(element, text);
            self->Register((EnbAuxDataProperty*)element);
        }
    }
}

/// <summary>The type tag of the array class of an element type.</summary>
public static unsafe class EnbAuxDataArrayTag<T> where T : unmanaged
{
    /// <summary>00C41584, 00C415D8, 00C415DC, ...</summary>
    public static readonly void* Tag = EnbRetailHeap.StaticTable<int>(typeof(EnbAuxDataArrayTag<T>));
}
