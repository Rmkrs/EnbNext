using System.Buffers.Binary;
using System.Text;

namespace EnbNext.Net7.Tests;

public sealed class Net7PlayerSemanticDomainTests
{

    [Theory]
    [InlineData(0, "")]
    [InlineData(1, "0 secs")]
    [InlineData(59999, "59 secs")]
    [InlineData(60000, "0:01")]
    [InlineData(3599999, "0:59")]
    [InlineData(3600000, "1:00")]
    public void MissionTimerUsesRetailTruncationAndHourMinuteFormat(int remaining,string expected)
    {
        long? expiry=1000L+remaining;
        Assert.Equal(expected,EnbNext.Presentation.EnbPlayerMissions.TimerText(EnbNext.Presentation.EnbPlayerMissions.TimerDisplay(expiry,1000)));
        Assert.Equal("",EnbNext.Presentation.EnbPlayerMissions.TimerText(EnbNext.Presentation.EnbPlayerMissions.TimerDisplay(expiry,(uint)(1001+remaining))));
    }

    private static byte[] U8(byte value) => [value];

    private static byte[] U32(uint value)
    {
        byte[] b = new byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(b, value);
        return b;
    }

    private static byte[] I32(int value)
    {
        byte[] b = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(b, value);
        return b;
    }

    private static byte[] F32(float value) => I32(BitConverter.SingleToInt32Bits(value));

    private static byte[] Raw16(int a, int b, int c, int d)
    {
        byte[] result = new byte[16];
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(0, 4), a);
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(4, 4), b);
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(8, 4), c);
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(12, 4), d);
        return result;
    }

    private static byte[] Lp(string value)
    {
        byte[] text = Encoding.Latin1.GetBytes(value);
        byte[] result = new byte[2 + text.Length];
        BinaryPrimitives.WriteUInt16LittleEndian(result, checked((ushort)text.Length));
        text.CopyTo(result, 2);
        return result;
    }

    private static void WriteU32(Stream stream, uint value)
    {
        Span<byte> b = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(b, value);
        stream.Write(b);
    }
}
