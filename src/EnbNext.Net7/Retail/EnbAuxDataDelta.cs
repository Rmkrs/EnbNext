using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Retail;

/// <summary>The two ways an update of an AuxData tree is written (app\shared\auxdata\encode.cpp). The packets 1B and 1C read them into the tree of
/// their object. (004A3FA0), (004A8FD0, 004A9350, 004A9390, 004A9400, 004A9710). The writing side (004A8CA0, 004A8E60, 004A91E0,
/// 004A9A70..004AAB60) hangs on 004A3D50, which nothing calls: it is the server's.</summary>
public static unsafe class EnbAuxDataDelta
{
    private const uint File = 0x00B73364, FalseText = 0x00B6F5E0;

    /// <summary>SelectAndDecodeAuxDataDelta 004A3FA0: the first byte says which. <paramref name="now"/> is taken from every time in the
    /// data. Retail does not look at the answer, nor at whether there was a byte: with an empty view it takes the low byte of the view's
    /// address for it, where the port takes 0.</summary>
    public static bool Apply(EnbAuxDataObject* root, EnbByteBuffer* view, long* now)
    {
        byte kind = 0;
        view->Read(&kind, 1);
        return kind == 0 ? ApplyIndices(root, view, now) : ApplyBits(root, view, now);
    }

    /// <summary>ApplyAuxDataDeltaPacket 004A8FD0 (00AEB29C): three lists by number: the properties with data, those that became valid, those that
    /// are not valid any more. False when it ends too early; what was read stays. Not as in retail: a number that is not there ends the packet
    /// after its report, where retail goes on through the null pointer.</summary>
    public static bool ApplyIndices(EnbAuxDataObject* root, EnbByteBuffer* view, long* now)
    {
        var lookup = EnbAuxDataLookup.Of(root);
        int count = 0, index;
        if (view->Read(&count, 4) != 4) return false;
        for (int i = 0; i < count; i++)
        {
            index = 0;
            if (view->Read(&index, 4) != 4) return false;
            var property = lookup->Resolve(index);
            if (property == null) return false;
            if (!property->Vt->Decode(property, view, now)) return false;
        }
        count = 0;
        if (view->Read(&count, 4) != 4) return false;
        for (int i = 0; i < count; i++)
        {
            index = 0;
            if (view->Read(&index, 4) != 4) return false;
            var property = lookup->Resolve(index);
            if (property == null) return false;
            property->Vt->MarkValid(property);
        }
        count = 0;
        if (view->Read(&count, 4) != 4) return false;
        for (int i = 0; i < count; i++)
        {
            index = 0;
            if (view->Read(&index, 4) != 4) return false;
            var property = lookup->Resolve(index);
            if (property == null) return false;
            property->Vt->MarkInvalid(property);
        }
        return true;
    }

    // What the packet says about a property (+0x10 of the visitor).
    private const int HasData = 0, IsValid = 1, IsInvalid = 2;

    // The visitor in the codec 00BE3AB0 (0x18 bytes, one for the program, made by 004A9970); here on the stack: a call sets all it reads.
    private struct BitReader
    {
        /// <summary>+4 of the codec</summary>
        public EnbAuxDataVisitor Visitor;
        /// <summary>+8</summary>
        public EnbByteBuffer* View;
        /// <summary>+0xC</summary>
        public long* Now;
        /// <summary>+0x10</summary>
        public bool Failed;
        /// <summary>+0x14</summary>
        public int What;
    }

    // 00AEB2A0
    private static readonly EnbAuxDataVisitorVt* s_readerTable = MakeReaderTable();

    private static EnbAuxDataVisitorVt* MakeReaderTable()
    {
        var t = EnbRetailHeap.StaticTable<EnbAuxDataVisitorVt>(typeof(EnbAuxDataDelta));
        t->VisitValue = &ReadValue;
        t->VisitObject = &ReadObject;
        return t;
    }

    /// <summary>004A9350 (00AEB2AC): the tree is walked, and each object says in bits which of its properties follow. The answer is turned
    /// round in retail: true when it failed.</summary>
    public static bool ApplyBits(EnbAuxDataObject* root, EnbByteBuffer* view, long* now)
    {
        BitReader reader;
        reader.Visitor.Vt = s_readerTable;
        reader.View = view;
        reader.Now = now;
        reader.Failed = false;
        reader.What = HasData;
        root->Property.Vt->Accept(&root->Property, &reader.Visitor);
        return !reader.Failed;
    }

    // 004A9390
    private static void ReadValue(EnbAuxDataVisitor* visitor, EnbAuxDataProperty* property)
    {
        var reader = (BitReader*)visitor;
        if (reader->What == HasData) reader->Failed = !property->Vt->Decode(property, reader->View, reader->Now);
        else if (reader->What == IsValid) property->Vt->MarkValid(property);
        else if (reader->What == IsInvalid) property->Vt->MarkInvalid(property);
    }

    // 004A9710: four bits: this is about the object as a whole, there is data, valid, not valid. Not the whole: the byte is read again,
    // because the bits of the lists follow in it.
    private static bool ReadHeader(BitReader* reader, bool* whole, bool* data, bool* valid, bool* invalid)
    {
        int position = reader->View->Position;
        EnbBitSet bits = default;
        bits.Construct(4);
        if (reader->View->Read(bits.Bytes, (int)bits.ByteCount) != (int)bits.ByteCount)
        {
            bits.Destruct();
            return false;
        }
        *whole = bits.IsSet(0);
        *data = bits.IsSet(1);
        *valid = bits.IsSet(2);
        *invalid = bits.IsSet(3);
        if (!*whole) reader->View->SetPosition(position);
        bits.Destruct();
        return true;
    }

    // 004A9400: an object that is named reads its own four bits, whatever the bits above it say about it.
    private static void ReadObject(EnbAuxDataVisitor* visitor, EnbAuxDataObject* aggregate)
    {
        var reader = (BitReader*)visitor;
        uint count = (uint)aggregate->Count;
        bool whole, data, valid, invalid;
        if (!ReadHeader(reader, &whole, &data, &valid, &invalid))
        {
            reader->Failed = true;
            return;
        }
        var property = &aggregate->Property;
        if (whole)
        {
            if (data) reader->Failed = !property->Vt->Decode(property, reader->View, reader->Now);
            else if (valid) property->Vt->MarkValid(property);
            else if (invalid) property->Vt->MarkInvalid(property);
            else EnbRetailReport.ReportAssertionFailure(FalseText, File, 0x191);
            return;
        }
        // Behind the four bits: a bit per property for each list there is.
        uint size = 4, dataAt = 0, validAt = 0, invalidAt = 0;
        if (data)
        {
            dataAt = size;
            size += count;
        }
        if (valid)
        {
            validAt = size;
            size += count;
        }
        if (invalid)
        {
            invalidAt = size;
            size += count;
        }
        EnbBitSet bits = default;
        bits.Construct(size);
        if (reader->View->Read(bits.Bytes, (int)bits.ByteCount) != (int)bits.ByteCount) reader->Failed = true;
        else
        {
            for (uint i = 0; i < count; i++)
            {
                bool hasData = data && bits.IsSet(dataAt + i);
                bool isValid = valid && bits.IsSet(validAt + i);
                bool isInvalid = invalid && bits.IsSet(invalidAt + i);
                if (hasData || isValid || isInvalid)
                {
                    reader->What = hasData ? HasData : isValid ? IsValid : IsInvalid;
                    var child = aggregate->Begin[i];
                    child->Vt->Accept(child, visitor);
                }
                if (reader->Failed) break;
            }
        }
        bits.Destruct();
    }
}
