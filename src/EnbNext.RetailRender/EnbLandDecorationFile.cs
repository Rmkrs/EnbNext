namespace EnbNext.RetailRender;

/// <summary>One 0x38-byte placement 004795D0 appends (0047D930) to the second vector MainView 005137F0 passes.</summary>
public struct EnbLandDecorationPlacement
{
    /// <summary>+0x00: the prototype index (the record's first byte; above the name count it becomes 0).</summary>
    public int Prototype;
    /// <summary>+0x04: the rotation of the record's quaternion (008D2C10) with the translation (x, y, the land height
    /// 00464600 at (x, y)).</summary>
    public EnbMatrix3D Transform;
    /// <summary>+0x34: the record's +0x1C.</summary>
    public float Extra;
}

/// <summary>004795D0(land, names, placements, name): the land's decoration file (land%04d.dcb, 00B76654).</summary>
public static class EnbLandDecorationFile
{
    /// <summary>004795D0: nothing without the height field (+0x90). The file (ResolveFile through the factory); not
    /// available (vt+0x14(0)): nothing. Open(1); the magic 0xDEC0DEC0 (4 bytes) and the name count (4); per name 32 bytes
    /// (a short read stops), the text to its NUL appended as a string (00432D50); the placement count (4); per placement
    /// 32 bytes (a short read stops): +0x00 the prototype (low byte; greater than the name count gives 0), +0x04 the
    /// quaternion (x, y, z, w) through 008D2C10, +0x14 x, +0x18 y, +0x1C kept at entry +0x34; the translation (x, y,
    /// 00464600(x, y)). Close (vt+0x38) only after the placement count was read; the file given back always.</summary>
    public static void Load(EnbLandHeightField? field, IEnbFileFactory files, string name,
        EnbStdVector<string> names, ref EnbNext.RetailMath.EnbHeapVector<EnbLandDecorationPlacement> placements)
    {
        if (field is null) return;
        if (files.GetFile(name) is not { } file) return;
        try
        {
            if (!file.IsAvailable(0)) return;
            file.Open(1);
            Span<byte> word = stackalloc byte[4];
            if (file.Read(word) != 4 || BitConverter.ToUInt32(word) != 0xDEC0DEC0u) return;
            if (file.Read(word) != 4) return;
            uint nameCount = BitConverter.ToUInt32(word);
            var record = new byte[0x20];
            for (uint i = 0; i < nameCount; i++)
            {
                Array.Clear(record);
                if (file.Read(record) != 0x20) return;
                int end = Array.IndexOf(record, (byte)0);
                // No NUL: strlen runs on past acStack_2c into local_c (the saved SEH head, a stack address that is not
                // modelled: read as 0), so the 32 bytes are the name.
                if (end < 0) end = 0x20;
                names.PushBack(System.Text.Encoding.Latin1.GetString(record, 0, end));
            }
            if (file.Read(word) != 4) return;
            uint count = BitConverter.ToUInt32(word);
            for (uint i = 0; i < count; i++)
            {
                if (file.Read(record) != 0x20) return;
                var q = new System.Numerics.Quaternion(F(record, 4), F(record, 8), F(record, 12), F(record, 16));
                var m = EnbMatrix3D.FromQuaternion(q);
                float x = F(record, 0x14), y = F(record, 0x18);
                float z = field.HeightAt(x, y);
                m.M14 = x;
                m.M24 = y;
                m.M34 = z;
                int proto = record[0];
                if (nameCount < (uint)proto) proto = 0;
                placements.Append(new EnbLandDecorationPlacement { Prototype = proto, Transform = m, Extra = F(record, 0x1C) });
            }
            file.Close();
        }
        finally
        {
            files.ReturnFile(file);
        }
    }

    private static float F(byte[] b, int offset) => BitConverter.ToSingle(b, offset);
}
