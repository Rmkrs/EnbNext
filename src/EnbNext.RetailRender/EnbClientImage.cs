using System.Buffers.Binary;
using System.Security.Cryptography;

namespace EnbNext.RetailRender;

/// <summary>A table that stands in client.exe, read at run time from the installed file: only its own bytes, found by the
/// section table, and checked against the sha256 of the traced client. In retail the image lies in memory anyway; reading the
/// whole file (8.6 MB) for a table of some hundred bytes stopped the frame that asked first.</summary>
public static class EnbClientImage
{
    private const int HeaderLength = 0x1000;

    /// <summary>length bytes at the address; no section that holds them, or another hash, throws naming the file.</summary>
    public static byte[] Read(string clientExecutablePath, uint va, int length, string sha256, string what)
    {
        using var file = File.OpenHandle(clientExecutablePath);
        Span<byte> header = stackalloc byte[HeaderLength];
        long offset = Offset(header[..Fill(file, header, 0)], RandomAccess.GetLength(file), va, length);
        if (offset < 0) throw new InvalidDataException($"{clientExecutablePath}: no PE section holds {what} at 0x{va:X8}");
        byte[] bytes = new byte[length];
        Span<byte> hash = stackalloc byte[SHA256.HashSizeInBytes];
        if (Fill(file, bytes, offset) != length || SHA256.HashData(bytes, hash) != hash.Length || !hash.SequenceEqual(Convert.FromHexString(sha256)))
            throw new InvalidDataException($"{clientExecutablePath}: {what} at 0x{va:X8} not as in the traced client.exe (sha256)");
        return bytes;
    }

    private static int Fill(Microsoft.Win32.SafeHandles.SafeFileHandle file, Span<byte> into, long offset)
    {
        int have = 0;
        for (int n; have < into.Length && (n = RandomAccess.Read(file, into[have..], offset + have)) > 0;) have += n;
        return have;
    }

    // PE32: e_lfanew at 0x3C; the COFF header after "PE\0\0" (sections +2, size of the optional header +16); ImageBase at +28 of
    // the optional header; 40 bytes for each section (VirtualAddress +12, SizeOfRawData +16, PointerToRawData +20).
    private static long Offset(ReadOnlySpan<byte> image, long fileLength, uint va, int length)
    {
        try
        {
            int pe = BinaryPrimitives.ReadInt32LittleEndian(image[0x3C..]);
            if (BinaryPrimitives.ReadUInt32LittleEndian(image[pe..]) != 0x00004550) return -1;
            int coff = pe + 4;
            int sections = BinaryPrimitives.ReadUInt16LittleEndian(image[(coff + 2)..]);
            int optional = coff + 20;
            int table = optional + BinaryPrimitives.ReadUInt16LittleEndian(image[(coff + 16)..]);
            uint rva = va - BinaryPrimitives.ReadUInt32LittleEndian(image[(optional + 28)..]);
            for (int s = 0; s < sections; s++)
            {
                var entry = image.Slice(table + s * 40, 40);
                uint start = BinaryPrimitives.ReadUInt32LittleEndian(entry[12..]); // an address before it is far behind its end
                uint raw = BinaryPrimitives.ReadUInt32LittleEndian(entry[16..]);
                uint pointer = BinaryPrimitives.ReadUInt32LittleEndian(entry[20..]);
                if ((ulong)(rva - start) + (uint)length <= raw && (ulong)pointer + raw <= (ulong)fileLength)
                    return pointer + (long)(rva - start);
            }
        }
        catch (ArgumentOutOfRangeException) { }
        return -1;
    }
}
