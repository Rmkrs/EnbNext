using System.Buffers.Binary;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The avatar object 0077B870 part 1 (the base 00985DF0, the fields, 004C4430, the AvatarData copy, 004C2BB0
/// with 004BEBF0 / 004C0310 / 004C05D0, 0077D4A0).</summary>
public sealed unsafe class EnbAvatarObjectBaseTests
{
    private static EnbClientAvatarData Data(byte state = 2)
    {
        var data = new EnbClientAvatarData();
        data.Bytes[0xD] = state;
        return data;
    }

    private static float F(byte[] b, int o) => BinaryPrimitives.ReadSingleLittleEndian(b.AsSpan(o));

    [Fact]
    public void TheCtorWritesTheDefaultsInItsOrder()
    {
        var data = Data();
        for (int i = 0; i < 5; i++)
        {
            BinaryPrimitives.WriteSingleLittleEndian(data.Bytes.AsSpan(0xAC + i * 4), i + 1);
            BinaryPrimitives.WriteSingleLittleEndian(data.Bytes.AsSpan(0xC0 + i * 4), (i + 1) * 10);
        }
        var obj = new EnbClientAvatarObject(data, 0, 0, null);
        Assert.NotSame(data, obj.AvatarData);
        Assert.Equal(data.Bytes, obj.AvatarData.Bytes);
        Assert.Equal(2, obj.F20C);
        Assert.Equal(-1, obj.F24C);
        Assert.Equal(1, obj.F230);
        Assert.Equal(1, obj.F2F4);
        Assert.Equal(1, obj.F2F5);
        Assert.Equal(new[] { 1f, 1f, 1f }, new[] { obj.F2FC, obj.F300, obj.F304 });
        Assert.Equal(new[] { 1f, 0, 0, 0, 0, 1f, 0, 0, 0, 0, 1f, 0 }, obj.F330);
        Assert.Equal(-100f, obj.F378);
        Assert.Equal(new[] { -1, -1 }, obj.FDC);
        Assert.All(obj.FC0, Assert.Null);
        Assert.Equal(new[] { 1f, 2f, 3f, 4f, 5f }, obj.F274);
        Assert.Equal(new[] { 10f, 20f, 30f, 40f, 50f }, obj.F288);
        Assert.True(obj.Way318.Head != null && obj.Way318.Head == obj.Way318.First);
        Assert.True(obj.Way324.Head != null && obj.Way324.Head == obj.Way324.Head->Previous);
        Assert.Equal((0, 0), (obj.Way318.Count, obj.Way324.Count));
        Assert.Equal(0, obj.F221);
        // param_3 == 0: 0077D4A0 ran and cleared +0x233.
        Assert.Equal(0, obj.F233);
        Assert.Equal(-1, obj.GetClassId());
        Assert.Equal("", obj.Name);
    }

    [Fact]
    public void Param3SkipsTheReleaseUnlessTheDataIsNotACreationOne()
    {
        Assert.Equal(1, new EnbClientAvatarObject(Data(), 0, 1, null).F233);
        var data = Data();
        data.Bytes[8] = 1;
        Assert.Equal(0, new EnbClientAvatarObject(data, 0, 1, null).F233);
    }

    [Fact]
    public void ReleasePartsDropsEachPartAndTheModel()
    {
        var obj = new EnbClientAvatarObject(Data(), 0, 1, null);
        var model = new EnbNullRenderObjClass("M");
        var hair = new EnbNullRenderObjClass("H");
        model.AddRef();
        hair.AddRef();
        obj.F2B0 = model;
        obj.F2C8 = hair;
        obj.ReleaseParts();
        Assert.Null(obj.F2B0);
        Assert.Null(obj.F2C8);
        Assert.Equal(1, model.RefCount);
        Assert.Equal(1, hair.RefCount);
        Assert.Equal(0, obj.F233);
    }

    [Fact]
    public void CreationDataTakesTheIniColoursAndClampsTheBytes()
    {
        var files = new EnbReadFiles();
        EnbReadFiles.Looks = EnbRetailIniDocument.Parse(
            "[female_jenquai_explorer]\nSkinColor=0.5,0.25,1\nShirtPrimaryColor=1,2,3\nHairNum=3\nSkeleton=abc\n");
        try
        {
            var data = Data(0);
            BinaryPrimitives.WriteInt32LittleEndian(data.Bytes.AsSpan(0x10), 1);
            BinaryPrimitives.WriteInt32LittleEndian(data.Bytes.AsSpan(0x14), 2);
            BinaryPrimitives.WriteInt32LittleEndian(data.Bytes.AsSpan(0x18), 1);
            BinaryPrimitives.WriteSingleLittleEndian(data.Bytes.AsSpan(0x78), 9f);
            data.Bytes[0x24] = 7;
            data.Bytes[0x25] = 9;
            data.Bytes[0x26] = 2;
            data.Bytes[0x27] = 7;
            var obj = new EnbClientAvatarObject(data, 0, 0, null);
            var b = obj.AvatarData.Bytes;
            Assert.Equal(new[] { 0.5f, 0.25f, 1f }, new[] { F(b, 0x60), F(b, 0x64), F(b, 0x68) });
            Assert.Equal(new[] { 1f, 2f, 3f }, new[] { F(b, 0x6C), F(b, 0x70), F(b, 0x74) });
            // The default AvatarData's zero overwrites the shirt's secondary colour; the ini's HairNum is not copied.
            Assert.Equal(0f, F(b, 0x78));
            Assert.Equal(0, b[0x24]);
            Assert.Equal(5, b[0x25]);
            Assert.Equal(2, b[0x26]);
            Assert.Equal(4, b[0x27]);
            Assert.Equal(2, b[0x2C]);
            Assert.Equal(2, b[0xD]);
            Assert.Null(obj.AvatarData.Text);
            // The source is not touched.
            Assert.Equal(0, data.Bytes[0xD]);
        }
        finally
        {
            files.Dispose();
        }
    }

    [Fact]
    public void ADataAlreadyAtState2KeepsItsBytes()
    {
        var data = Data();
        data.Bytes[0x25] = 9;
        var obj = new EnbClientAvatarObject(data, 0, 0, null);
        Assert.Equal(9, obj.AvatarData.Bytes[0x25]);
    }
}
