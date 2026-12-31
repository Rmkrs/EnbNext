using System.Numerics;
using EnbNext.Assets;

namespace EnbNext.RetailRender.Tests;

/// <summary>What retail does where the port used to throw.</summary>
public sealed class EnbRetailFaithfulSweepTests
{
    [Fact]
    public void TheCStringCrcIsRetailsCrc32()
    {
        Assert.Equal(0xCBF43926u, EnbCRC.CString("123456789"));
        Assert.Equal(0xCBF43926u, EnbCRC.CString("123456789\0tail"));
    }

    [Fact]
    public void AShortVectorKeepsTheWordsTheCallLeft()
    {
        var ini = EnbRetailIniDocument.Parse("[S]\nK=2\nP=3,4\nE=x\n");
        float sectionCrc = BitConverter.UInt32BitsToSingle(EnbCRC.CString("S"));
        float keyCrc = BitConverter.UInt32BitsToSingle(EnbCRC.CString("K"));
        // 009CBDE0: one number; the key's CRC stays in the second word, the default's address word (0) in the third.
        Assert.Equal(new Vector3(2f, keyCrc, 0f), EnbRetailIni.GetVector3(ini, "S", "K", Vector3.One));
        Assert.Equal(new Vector3(3f, 4f, 0f), EnbRetailIni.GetVector3(ini, "S", "P", Vector3.One));
        // Nothing converted: the section's CRC stays in the first word too.
        var none = EnbRetailIni.GetVector3(ini, "S", "E", Vector3.One);
        Assert.Equal(BitConverter.SingleToUInt32Bits(sectionCrc), BitConverter.SingleToUInt32Bits(none.X));
        Assert.Equal(BitConverter.SingleToUInt32Bits(BitConverter.UInt32BitsToSingle(EnbCRC.CString("E"))), BitConverter.SingleToUInt32Bits(none.Y));
        // 009CBF60: the two-number form.
        Assert.Equal(new Vector2(2f, keyCrc), EnbRetailIni.GetVector2(ini, "S", "K", Vector2.One));
        // No value: the default.
        Assert.Equal(Vector3.One, EnbRetailIni.GetVector3(ini, "S", "missing", Vector3.One));
    }

    [Fact]
    public void ASourceFormatWithoutAnUnpackKeepsTheSlotBytes()
    {
        // 0099B250 with source format 0: the jump table falls through, every slot keeps its 0 bytes.
        var src = Enumerable.Range(1, 16).Select(i => (byte)i).ToArray();
        var dst = Enumerable.Repeat((byte)0xEE, 16).ToArray();
        var next = Enumerable.Repeat((byte)0xEE, 4).ToArray();
        EnbTextureLoadTask.CopyAndHalve(2, 2, dst, 8, 2, src, 8, 0, next, 4, [0f, 0f, 0f]);
        Assert.All(dst, b => Assert.Equal(0, b));
        Assert.All(next, b => Assert.Equal(0, b));
    }
}
