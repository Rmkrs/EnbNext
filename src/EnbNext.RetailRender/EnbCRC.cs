namespace EnbNext.RetailRender;

/// <summary>CRC::Memory 009E5320 over the reflected CRC-32 table 00BCAB9C (polynomial 0xEDB88320; the table
/// EnbW3DAssetManager.HashName walks too).</summary>
public static class EnbCRC
{
    private static readonly uint[] Table = BuildTable();

    /// <summary>009E5320: register ~seed, per byte crc = table[(crc ^ b) &amp; 0xFF] ^ (crc &gt;&gt; 8), result complemented.</summary>
    public static uint Memory(ReadOnlySpan<byte> bytes, uint seed)
    {
        uint crc = ~seed;
        foreach (byte b in bytes) crc = Table[(crc ^ b) & 0xFF] ^ (crc >> 8);
        return ~crc;
    }

    /// <summary>ComputeCStringCrc32 009D4840(text, 0): the same register walk over the text's bytes (each char's low byte)
    /// up to the first 0.</summary>
    public static uint CString(string text)
    {
        uint crc = ~0u;
        foreach (char c in text)
        {
            byte b = (byte)c;
            if (b == 0) break;
            crc = Table[(crc ^ b) & 0xFF] ^ (crc >> 8);
        }
        return ~crc;
    }

    /// <summary>The stack words 009CBDE0 / 009CBF60 scan into, as the call leaves them before its sscanf: the section's
    /// CRC (009D4840, written over the section argument), the key's CRC (written over the key argument), then the third
    /// argument word, the default's address, which the call never writes: 0 here (a native address the port does not
    /// have). A number the scan does not convert keeps its word's bits.</summary>
    public static void ScanSlots(string section, string key, Span<float> slots)
    {
        slots[0] = BitConverter.UInt32BitsToSingle(CString(section));
        slots[1] = BitConverter.UInt32BitsToSingle(CString(key));
        if (slots.Length > 2) slots[2] = 0f;
    }

    private static uint[] BuildTable()
    {
        var table = new uint[256];
        for (uint i = 0; i < 256; i++)
        {
            uint value = i;
            for (int bit = 0; bit < 8; bit++) value = (value & 1) != 0 ? 0xEDB88320 ^ (value >> 1) : value >> 1;
            table[i] = value;
        }
        return table;
    }
}
