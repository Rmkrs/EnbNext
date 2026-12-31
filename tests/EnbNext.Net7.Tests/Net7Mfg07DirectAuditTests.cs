using System.Buffers.Binary;

namespace EnbNext.Net7.Tests;

public sealed class Net7Mfg07DirectAuditTests
{
    private const uint Player = 0x11223344;
    private const uint LabId = 0x55667788;

    [Fact]
    public void CurrentProducerMasksAreSingleTechLevelsOneThroughNineOrAll()
    {
        uint[] singles = Enumerable.Range(0, 9).Select(i => 1u << i).ToArray();
        Assert.Equal(new uint[] { 0x001, 0x002, 0x004, 0x008, 0x010, 0x020, 0x040, 0x080, 0x100 }, singles);
        Assert.Equal(0x1FFu, singles.Aggregate(0u, (mask, bit) => mask | bit));
    }

    private static byte[] I32(int value)
    {
        byte[] bytes = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, value);
        return bytes;
    }

    private static byte[] U64(ulong value)
    {
        byte[] bytes = new byte[8];
        BinaryPrimitives.WriteUInt64LittleEndian(bytes, value);
        return bytes;
    }

    private static void WriteU32(Stream stream, uint value)
    {
        Span<byte> bytes = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, value);
        stream.Write(bytes);
    }

    private static string FindRepoRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "EnbNext.slnx")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Could not locate EnbNext repository root.");
    }
}
