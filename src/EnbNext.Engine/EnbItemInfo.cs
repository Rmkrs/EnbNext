using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A field of an item (8 bytes in retail: the number, and one word that is a whole number, a float or a pointer to a text).</summary>
public unsafe struct EnbItemField
{
    /// <summary>+0x00: which field, 0 to 37.</summary>
    public int Field;
    /// <summary>+0x04: its value, a whole number or the bits of a float.</summary>
    public int Number;
    /// <summary>+0x04 in retail too: its text, a block of its own.</summary>
    public byte* Text;
}

/// <summary>One effect of an item (0x58 bytes; the first 0x50 are the class of 008320D0).</summary>
public unsafe struct EnbItemEffect
{
    public EnbHeapString Text00;            // +0x00
    public EnbHeapString Text10;            // +0x10
    public EnbHeapString Text20;            // +0x20
    public EnbHeapVector<float> Values30;   // +0x30
    public EnbHeapVector<float> Values40;   // +0x40
    public int Field50;                     // +0x50
    public int Field54;                     // +0x54

    /// <summary>00834D30 with 008320D0.</summary>
    public void Construct()
    {
        Text00.Construct();
        Text10.Construct();
        Text20.Construct();
        Values30.Construct();
        Values40.Construct();
        Field50 = 0;
        Field54 = 0;
    }

    /// <summary>005293B0.</summary>
    public static void Copy(EnbItemEffect* to, EnbItemEffect* from)
    {
        to->Text00.ConstructCopy(in from->Text00);
        to->Text10.ConstructCopy(in from->Text10);
        to->Text20.ConstructCopy(in from->Text20);
        to->Values30.ConstructCopy(&from->Values30);
        to->Values40.ConstructCopy(&from->Values40);
        to->Field50 = from->Field50;
        to->Field54 = from->Field54;
    }

    /// <summary>005296D0: from the last to the first.</summary>
    public static void Destruct(EnbItemEffect* self)
    {
        self->Values40.Destruct();
        self->Values30.Destruct();
        self->Text20.Destruct();
        self->Text10.Destruct();
        self->Text00.Destruct();
    }

    /// <summary>00834F80 with 00832CA0. The second count is read over the first one. The numbers end where the frame ends.</summary>
    public void Read(EnbPacketEnvelope* from)
    {
        fixed (EnbItemEffect* self = &this)
        {
            EnbPacketReader.SharedString(from, &self->Text00);
            EnbPacketReader.SharedString(from, &self->Text10);
            EnbPacketReader.SharedString(from, &self->Text20);
            self->Values30.Clear();
            self->Values40.Clear();
            uint count = 0;
            float value = 0f;
            EnbPacketReader.Network32(from, &count);
            for (int i = 0; i < (int)count && EnbPacketReader.HasMore(from); i++)
            {
                EnbPacketReader.Network32ByLocal(from, (uint*)&value);
                self->Values30.Append(&value);
            }
            EnbPacketReader.Network32(from, &count);
            for (int i = 0; i < (int)count && EnbPacketReader.HasMore(from); i++)
            {
                EnbPacketReader.Network32ByLocal(from, (uint*)&value);
                self->Values40.Append(&value);
            }
            EnbPacketReader.Bytes(from, &self->Field50, 4);
            EnbPacketReader.Bytes(from, &self->Field54, 4);
        }
    }

    /// <summary>00834F20 with 00832B10: the bytes it takes in a packet.</summary>
    public static int Size(EnbItemEffect* self)
        => EnbPacketWriter.SharedStringSize(&self->Text00) + EnbPacketWriter.SharedStringSize(&self->Text10) + EnbPacketWriter.SharedStringSize(&self->Text20)
            + 4 + self->Values30.Count * 4 + 4 + self->Values40.Count * 4 + 8;
}

/// <summary>A list of effects and what goes for all of them (0x28 bytes, constructor 0083DB00).</summary>
public unsafe struct EnbItemEffectList
{
    public EnbHeapVector<EnbItemEffect> Effects;    // +0x00
    public long Time;                       // +0x10: a duration
    public float Field18;                   // +0x18
    public int Field1C;                     // +0x1C
    public int Field20;                     // +0x20

    public void Construct()
    {
        Effects.Construct();
        Time = 0;
        Field18 = 0f;
        Field1C = 0;
        Field20 = 0;
    }

    /// <summary>0083E040: without effects only their count is there. The effects end where the frame ends.</summary>
    public void Read(EnbPacketEnvelope* from)
    {
        uint count = 0;
        EnbPacketReader.Network32(from, &count);
        if (count == 0) return;
        Effects.Clear(&EnbItemEffect.Destruct);
        for (int i = 0; i < (int)count && EnbPacketReader.HasMore(from); i++)
        {
            EnbItemEffect effect = default;
            effect.Construct();
            effect.Read(from);
            Effects.Append(&effect, &EnbItemEffect.Copy, &EnbItemEffect.Destruct);
            EnbItemEffect.Destruct(&effect);
        }
        uint time = 0;
        EnbPacketReader.Network32(from, &time);
        Time = (int)time;
        fixed (EnbItemEffectList* self = &this)
        {
            EnbPacketReader.Network32ByLocal(from, (uint*)&self->Field18);
            EnbPacketReader.Network32(from, (uint*)&self->Field1C);
            EnbPacketReader.Network32(from, (uint*)&self->Field20);
        }
    }

    /// <summary>0083DE70.</summary>
    public readonly int Size()
    {
        if (Effects.Count == 0) return 4;
        int size = 4;
        for (var effect = Effects.First; effect != Effects.Last; effect++) size += EnbItemEffect.Size(effect);
        if (Time > int.MaxValue) EnbRetailReport.ReportFailIfTriggered(0x00B73118, 0x00B7312C, 0xBE);
        return size + 0x10;
    }
}

/// <summary>What an item is (Common/item_info.cpp, 0x90 bytes, table 00B08C34 over RefCountClass): its fields, each a number, a float or a
/// text by the table 00BF34E0, and two lists of effects. The packet 0x25 brings it, and the client's item definition shares it.</summary>
public unsafe struct EnbItemInfo
{
    /// <summary>The number of fields there are.</summary>
    public const int FieldCount = 0x26;
    /// <summary>The kinds of a field's value.</summary>
    public const byte Number = 1, Real = 2, Text = 4;

    private const uint File = 0x00BAE220, False = 0x00B6F5E0;

    public EnbHeapRefCountClass Counted;            // +0x00
    public EnbHeapVector<EnbItemField> Fields;      // +0x08
    public fixed byte FieldIndex[FieldCount];       // +0x18: where each field lies in the vector, 0xFF without it
    public EnbItemEffectList Effects40;             // +0x40
    public EnbItemEffectList Effects68;             // +0x68

    /// <summary>00B08C34.</summary>
    public static readonly EnbHeapRefCountClassVt* Table = MakeTable();

    /// <summary>00BF34E0, filled at start-up by 0083F320.</summary>
    public static ReadOnlySpan<byte> FieldTypes =>
    [
        Real, Text, Number, Number, Number, Number, Number, Number, Number, Real, Real, Text, Number, Text, Number, Number, Number, Number, Number, Number,
        Real, Real, Number, Real, Number, Real, Real, Text, Number, Number, Number, Number, Number, Number, Real, Number, Real, Real,
    ];

    private static EnbHeapRefCountClassVt* MakeTable()
    {
        var table = EnbRetailHeap.StaticTable<EnbHeapRefCountClassVt>(typeof(EnbItemInfo));
        table->DeleteThis = &EnbHeapRefCountClass.DeleteThis;
        table->ScalarDeletingDestructor = &Delete;
        return table;
    }

    /// <summary>AllocateMemory(0x90) and the constructor 0083F490: one reference, no fields.</summary>
    public static EnbItemInfo* Create()
    {
        var self = EnbRetailHeap.AllocateMemory<EnbItemInfo>();
        self->Counted.RefCount = 1;
        self->Fields.Construct();
        self->Effects40.Construct();
        self->Effects68.Construct();
        self->Counted.Vt = Table;
        new Span<byte>(self->FieldIndex, FieldCount).Fill(0xFF);
        return self;
    }

    /// <summary>0083F550 with 0083F580.</summary>
    private static void* Delete(EnbHeapRefCountClass* counted, byte flags)
    {
        var self = (EnbItemInfo*)counted;
        for (var field = self->Fields.First; field != self->Fields.Last; field++)
        {
            if (FieldTypes[field->Field] == Text) EnbRetailHeap.FreeMemory(field->Text);
        }
        self->Effects40.Effects.Clear(&EnbItemEffect.Destruct);
        self->Effects68.Effects.Clear(&EnbItemEffect.Destruct);
        self->Effects68.Effects.Destruct();
        self->Effects40.Effects.Destruct();
        self->Fields.Destruct();
        if ((flags & 1) != 0) EnbRetailHeap.FreeMemory(self);
        return self;
    }

    /// <summary>00840030: a count of one byte, that many fields, the two lists. The fields end where the frame ends. Not as in retail: a field
    /// that does not exist is reported as one without a kind is, and left out (retail looks its kind up behind the table and writes its place
    /// behind the object); a text gets a 0 behind its bytes, which end with one already in a whole frame; one longer than the frame is empty.</summary>
    public static void Read(EnbItemInfo* self, EnbPacketEnvelope* from)
    {
        byte count = 0;
        EnbPacketReader.Bytes(from, &count, 1);
        self->Fields.Reserve(count);
        EnbItemField field = default;
        for (int i = 0; i < count && EnbPacketReader.HasMore(from); i++)
        {
            EnbPacketReader.Bytes(from, &field.Field, 4);
            byte type = (uint)field.Field < FieldCount ? FieldTypes[field.Field] : (byte)0;
            field.Text = null;
            if (type is Number or Real) EnbPacketReader.Bytes(from, &field.Number, 4);
            else if (type == Text) field.Text = ReadText(from);
            else
            {
                EnbRetailReport.ReportAssertionFailure(False, File, 0x143);
                continue;
            }
            self->Fields.Append(&field);
            self->FieldIndex[field.Field] = (byte)(self->Fields.Count - 1);
        }
        self->Effects40.Read(from);
        self->Effects68.Read(from);
    }

    private static byte* ReadText(EnbPacketEnvelope* from)
    {
        short length = 0;
        EnbPacketReader.Bytes(from, &length, 2);
        return EnbPacketReader.CountedText(from, &length);
    }

    // The field, or null. A place behind the list is reported (line 0xDF; raw 0083FD91, 00841031) and is none.
    private static EnbItemField* Find(EnbItemInfo* self, int field)
    {
        byte at = self->FieldIndex[field];
        if (at == 0xFF) return null;
        if (at < self->Fields.Count) return self->Fields.First + at;
        EnbRetailReport.ReportFailIfTriggered(0x00BAE2C8, File, 0xDF);
        return null;
    }

    /// <summary>ItemTemplateInfoHasAttribute 0083FD60(field) (RET 4).</summary>
    public static bool Has(EnbItemInfo* self, int field) => Find(self, field) != null;

    /// <summary>ItemTemplateInfoTryGetInt32 00840A20(field, value) (RET 8): false without the field, which leaves the value; one that is no whole number is reported (line 0x18E).</summary>
    public static bool TryGetNumber(EnbItemInfo* self, int field, ref int value)
    {
        var found = Find(self, field);
        if (found == null) return false;
        if (FieldTypes[field] != Number)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00BAE2F8, File, 0x18E);
            return false;
        }
        value = found->Number;
        return true;
    }

    /// <summary>ItemTemplateInfoTryGetFloat 00840AC0(field, value) (RET 8): the same of a float (line 0x19B).</summary>
    public static bool TryGetReal(EnbItemInfo* self, int field, ref float value)
    {
        var found = Find(self, field);
        if (found == null) return false;
        if (FieldTypes[field] != Real)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00BAE32C, File, 0x19B);
            return false;
        }
        value = BitConverter.Int32BitsToSingle(found->Number);
        return true;
    }

    /// <summary>ItemTemplateInfoTryGetString 008409D0 as far as it is asked for: the text of a field that is one; null without it (retail's text is empty then).</summary>
    public static byte* FindText(EnbItemInfo* self, int field)
    {
        var found = Find(self, field);
        return found == null || FieldTypes[field] != Text ? null : found->Text;
    }

    // 00841000: the field, made when it is not there.
    private static EnbItemField* FindOrAdd(EnbItemInfo* self, int field)
    {
        var found = Find(self, field);
        if (found != null) return found;
        EnbItemField made = default;
        made.Field = field;
        self->FieldIndex[field] = (byte)self->Fields.Count;
        self->Fields.Append(&made);
        return self->Fields.Last - 1;
    }

    /// <summary>ItemTemplateInfo_ApplyEncodedDeltaString 008417B0(text) (RET 4; decompile), for one just made: what an item has other than its kind, "field:value^field:value". A 0, a float within a ten-thousandth of it and an empty text are left out. Reported:
    /// a part without ":" (line 0x21F), a field below 0 (0x22B) or above the last (0x22F). The same field twice: the last one counts; retail keeps the block of a text that is written twice.</summary>
    public static void ApplyDelta(EnbItemInfo* self, ReadOnlySpan<byte> text)
    {
        while (EnbItemEffectValues.Next(ref text, (byte)'^', out var part))
        {
            int at = part.IndexOf((byte)':');
            if (at < 0)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00BAE3B4, File, 0x21F);
                continue;
            }
            int field = ToNumber(part[..at]);
            if (field is < 0 or >= FieldCount)
            {
                EnbRetailReport.ReportFailIfTriggered(field < 0 ? 0x00BAE390u : 0x00BAE370u, File, field < 0 ? 0x22B : 0x22F);
                continue;
            }
            var value = part[(at + 1)..];
            switch (FieldTypes[field])
            {
                case Text:
                    if (value.IsEmpty) break;
                    var into = FindOrAdd(self, field);
                    EnbRetailHeap.FreeMemory(into->Text);
                    into->Text = null;
                    into->Text = (byte*)EnbRetailHeap.AllocateMemory((uint)value.Length + 1);
                    value.CopyTo(new Span<byte>(into->Text, value.Length));
                    into->Text[value.Length] = 0;
                    break;
                case Real:
                    float real = ToReal(value);
                    if (!(real > -0.0001f) || real >= 0.0001f) FindOrAdd(self, field)->Number = BitConverter.SingleToInt32Bits(real);
                    break;
                case Number:
                    int number = ToNumber(value);
                    if (number != 0) FindOrAdd(self, field)->Number = number;
                    break;
            }
        }
    }

    private static int ToNumber(ReadOnlySpan<byte> text) => EnbCrtCType.Installed.Atoi(text, 0);

    /// <summary>atof 00A278F6: the number the text begins with, 0 for none.</summary>
    internal static float ToReal(ReadOnlySpan<byte> text)
    {
        int at = 0;
        while (at < text.Length && text[at] is (byte)' ' or >= 9 and <= 13) at++;
        text = text[at..];
        int end = 0;
        if (end < text.Length && text[end] is (byte)'+' or (byte)'-') end++;
        int digits = SkipDigits(text, ref end);
        if (end < text.Length && text[end] == '.')
        {
            end++;
            digits += SkipDigits(text, ref end);
        }
        if (digits == 0) return 0f;
        int whole = end;
        if (end < text.Length && text[end] is (byte)'e' or (byte)'E')
        {
            end++;
            if (end < text.Length && text[end] is (byte)'+' or (byte)'-') end++;
            if (SkipDigits(text, ref end) == 0) end = whole;
        }
        return double.TryParse(text[..end], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double value) ? (float)value : 0f;
    }

    private static int SkipDigits(ReadOnlySpan<byte> text, ref int at)
    {
        int from = at;
        while (at < text.Length && text[at] is >= (byte)'0' and <= (byte)'9') at++;
        return at - from;
    }

    /// <summary>0083FE30: the bytes it takes in a packet, from the fields.</summary>
    public static int Size(EnbItemInfo* self)
    {
        int size = 1;
        for (var field = self->Fields.First; field != self->Fields.Last; field++)
        {
            size += 4;
            if (FieldTypes[field->Field] == Text) size += EnbPacketWriter.CStringSize(field->Text) + 2;
            else size += 4;
        }
        return size + self->Effects40.Size() + self->Effects68.Size();
    }
}
