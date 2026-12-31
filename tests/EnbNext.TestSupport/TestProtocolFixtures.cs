using System.Buffers.Binary;
using System.Text;
using EnbNext.Net7.Protocol;

namespace EnbNext.Net7.Tests;

internal static class TestProtocolFixtures
{

    public static byte[] BuildAvatarSelectionPayload(uint opaqueResult, uint fixedSessionId)
    {
        byte[] payload = new byte[0x18];
        BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(0, 4), opaqueResult);
        BinaryPrimitives.WriteUInt32BigEndian(payload.AsSpan(0x14, 4), fixedSessionId);
        return payload;
    }

    public static byte[] BuildCurrentGalaxyMap()
    {
        var frames = new List<byte[]>();
        frames.Add(BuildGalaxyFrame(3, Enumerable.Repeat((byte)0xFF, 63).ToArray()));

        for (int i = 0; i < 19; i++)
        {
            using var blob = new MemoryStream();
            WriteU32(blob, (uint)(0x0100 + i));
            WriteU32(blob, (uint)(0x10000000 + i));
            WriteCString(blob, $"SYS{i}");
            for (int f = 0; f < 7; f++)
                WriteF32(blob, i + f / 10f);
            blob.WriteByte((byte)i);
            frames.Add(BuildGalaxyFrame(5, blob.ToArray()));
        }

        var sectorIds = new List<uint>(86);
        for (int i = 0; i < 86; i++)
        {
            uint command = i < 75 ? 6u : i < 82 ? 7u : 8u;
            uint sectorId = (uint)(0x20000000 + i);
            sectorIds.Add(sectorId);
            using var blob = new MemoryStream();
            WriteU32(blob, (uint)(0x30000000 + i));
            WriteU32(blob, sectorId);
            WriteU32(blob, (uint)i);
            WriteCString(blob, $"SEC{i}");
            WriteU32(blob, command);
            WriteF32(blob, i + 0.1f);
            WriteF32(blob, i + 0.2f);
            WriteF32(blob, i + 0.3f);
            frames.Add(BuildGalaxyFrame(command, blob.ToArray()));
        }

        var gateBlobs = new List<byte[]>(199);
        for (int i = 0; i < 199; i++)
        {
            using var blob = new MemoryStream();
            WriteU32(blob, (uint)(0x40000000 + i));
            WriteU32(blob, sectorIds[i % sectorIds.Count]);
            WriteU32(blob, sectorIds[(i + 1) % sectorIds.Count]);
            gateBlobs.Add(blob.ToArray());
        }

        int baseSize = frames.Sum(x => x.Length) + gateBlobs.Sum(x => 12 + x.Length);
        int padding = Net7GalaxyMapCodec.CurrentFileSize - baseSize;
        if (padding < 0)
            throw new InvalidOperationException("Synthetic GalaxyMap fixture exceeded current file size.");
        byte[] firstGate = gateBlobs[0];
        Array.Resize(ref firstGate, firstGate.Length + padding);
        gateBlobs[0] = firstGate;
        frames.AddRange(gateBlobs.Select(blob => BuildGalaxyFrame(9, blob)));

        byte[] file = frames.SelectMany(x => x).ToArray();
        if (file.Length != Net7GalaxyMapCodec.CurrentFileSize || frames.Count != Net7GalaxyMapCodec.CurrentFrameCount)
            throw new InvalidOperationException("Synthetic GalaxyMap fixture geometry mismatch.");
        return file;
    }

    private static byte[] BuildGalaxyFrame(uint command, byte[] blob)
    {
        byte[] frame = new byte[12 + blob.Length];
        BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(0, 2), checked((ushort)frame.Length));
        BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(2, 2), 0x0097);
        BinaryPrimitives.WriteUInt32LittleEndian(frame.AsSpan(4, 4), command);
        BinaryPrimitives.WriteUInt32LittleEndian(frame.AsSpan(8, 4), checked((uint)blob.Length));
        blob.CopyTo(frame, 12);
        return frame;
    }

    private static void WriteU32(Stream stream, uint value)
    {
        Span<byte> bytes = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, value);
        stream.Write(bytes);
    }

    private static void WriteF32(Stream stream, float value)
        => WriteU32(stream, unchecked((uint)BitConverter.SingleToInt32Bits(value)));

    private static void WriteCString(Stream stream, string value)
    {
        stream.Write(Encoding.Latin1.GetBytes(value));
        stream.WriteByte(0);
    }

    private static void WriteFixedLatin1(Span<byte> destination, string value)
    {
        byte[] bytes = Encoding.Latin1.GetBytes(value);
        if (bytes.Length >= destination.Length)
            throw new ArgumentOutOfRangeException(nameof(value));
        bytes.CopyTo(destination);
        destination[bytes.Length] = 0;
    }

    private static void WriteFloat(Span<byte> destination, int offset, float value)
        => BinaryPrimitives.WriteUInt32LittleEndian(
            destination.Slice(offset, 4),
            unchecked((uint)BitConverter.SingleToInt32Bits(value)));
}
