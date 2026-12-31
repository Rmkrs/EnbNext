using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using EnbNext.Assets;

namespace EnbNext.RetailRender.Tests;

/// <summary>009A4540 with a base model that is not a composite: vt+0x14 / vt+0x1C go through the model's own vtable:
/// MeshClass 0093ED40 (the model's 0092A710) and the base 00462930, the boxes 00998880 and the base 00462930, the base
/// RenderObjClass slots 004628F0 / 00462930 (RET 4).</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbAggregateBaseTests
{
    private static byte[] Header(string name)
    {
        var b = new byte[0x14];
        BinaryPrimitives.WriteUInt32LittleEndian(b, 0x10000);
        Encoding.ASCII.GetBytes(name).CopyTo(b, 4);
        return ByteFile.Chunk(0x601, b);
    }

    private static byte[] Info(string baseModel)
    {
        var b = new byte[0x24];
        Encoding.ASCII.GetBytes(baseModel).CopyTo(b, 0);
        return ByteFile.Chunk(0x602, b);
    }

    private static byte[] Misc(uint flags)
    {
        var b = new byte[0x14];
        BinaryPrimitives.WriteInt32LittleEndian(b, 0x19);
        BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(4), flags);
        return ByteFile.Chunk(0x604, b);
    }

    private static EnbPrototypeClass Load(params byte[][] parts)
    {
        var loader = new EnbChunkLoadClass(new ByteFile(ByteFile.Container(0x600, [.. parts.SelectMany(p => p)])));
        Assert.True(loader.OpenChunk());
        return EnbAggregatePrototypeLoader.Instance.Load(loader)!;
    }

    private static T WithAssets<T>(Func<EnbW3DAssetManager, T> body)
    {
        var saved = EnbW3DAssetManager.Instance;
        try
        {
            var assets = new EnbW3DAssetManager();
            EnbW3DAssetManager.Instance = assets;
            return body(assets);
        }
        finally
        {
            EnbW3DAssetManager.Instance = saved;
        }
    }

    [Fact]
    public void AMeshBaseRenamesItsModel()
    {
        WithAssets(assets =>
        {
            var model = new EnbMeshModelClass { Name = "BASE" };
            assets.AddPrototype(new EnbMeshPrototype(new EnbMeshClass { Model = model }));
            var mesh = Assert.IsType<EnbMeshClass>(Load(Header("AGG"), Info("BASE"), Misc(1)).Create());
            // 0093ED40 -> 0092A710 on +0x8C: the model the clone shares with the prototype's mesh.
            Assert.Same(model, mesh.Model);
            Assert.Equal("AGG", mesh.GetName());
            Assert.Equal("AGG", model.Name);
            Assert.Equal(0x10000u, (uint)mesh.Bits & 0x10000u);
            return 0;
        });
    }

    [Fact]
    public void AnAxisAlignedBoxBaseCopiesTheName()
    {
        WithAssets(assets =>
        {
            var box = new byte[0x44];
            BinaryPrimitives.WriteUInt32LittleEndian(box, 0x10000);
            Encoding.ASCII.GetBytes("BASE").CopyTo(box, 8);
            BinaryPrimitives.WriteSingleLittleEndian(box.AsSpan(0x38), 1f);
            var loader = new EnbChunkLoadClass(new ByteFile(ByteFile.Chunk(0x740, box)));
            Assert.True(loader.OpenChunk());
            assets.AddPrototype(EnbBoxPrototypeLoader.Instance.Load(loader)!);
            var aab = Assert.IsType<EnbAABoxRenderObjClass>(Load(Header("AGG"), Info("BASE")).Create());
            Assert.Equal("AGG", aab.GetName());
            Assert.Equal(0u, (uint)aab.Bits & 0x10000u);
            // 00998880's strlen of a null name faults in retail.
            Assert.Throws<NullReferenceException>(() => aab.SetName(null));
            Assert.Equal("AGG", aab.GetName());
            return 0;
        });
    }

    [Fact]
    public void TheBaseSlotsSetNothing()
    {
        var mesh = new EnbMeshClass { Model = new EnbMeshModelClass { Name = "M" } };
        // vt+0x1C of MeshClass is the base 00462930.
        mesh.SetBaseModelName("X");
        Assert.Equal("M", mesh.GetName());
        // The dazzle keeps both base slots (00B123BC +0x14 / +0x1C = 0040EA57 / 0040507E).
        var dazzle = new EnbDazzleRenderObjClass(0);
        string? before = dazzle.GetName();
        dazzle.SetName("X");
        dazzle.SetBaseModelName("Y");
        Assert.Equal(before, dazzle.GetName());
    }
}
