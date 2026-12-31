namespace EnbNext.RetailRender.Tests;

public sealed class EnbMeshColorChunkTests
{
    private static EnbChunkLoadClass Open(uint id, params byte[] payload)
    {
        var loader = new EnbChunkLoadClass(new ByteFile(ByteFile.Chunk(id, payload)));
        Assert.True(loader.OpenChunk());
        return loader;
    }

    private static (EnbMeshModelClass Model, EnbMeshLoadContext Context) Setup()
    {
        var model = new EnbMeshModelClass();
        model.ResetGeometry(1, 3, 1);
        var context = new EnbMeshLoadContext();
        context.Material.Reset(1, 3, 1);
        return (model, context);
    }

    private static readonly byte[] Three = [1, 2, 3, 9, 4, 5, 6, 9, 7, 8, 0xFF, 9];

    [Fact]
    public void VertexColorsAreOpaqueWordsAndSetTheSource()
    {
        var (model, context) = Setup();
        context.CurrentPass = 1;
        Assert.Equal(0, model.ReadVertexColors(Open(0x0D, Three), ref context));
        Assert.Equal(new uint[] { 0xFF010203, 0xFF040506, 0xFF0708FF }, model.CurrentMaterial.DiffuseColors.ToArray());
        Assert.Equal(1, model.CurrentMaterial.DiffuseColorSource[1]);
        var kept = model.CurrentMaterial.DiffuseColors;
        model.CurrentMaterial.DiffuseColorSource[1] = 0;
        Assert.Equal(0, model.ReadVertexColors(Open(0x0D, [0, 0, 0, 0]), ref context));
        Assert.True(kept == model.CurrentMaterial.DiffuseColors);
        Assert.Equal(1, model.CurrentMaterial.DiffuseColorSource[1]);
    }

    [Fact]
    public void DiffuseChannelGoesToTheDefaultThenTheContext()
    {
        var (model, context) = Setup();
        Assert.Equal(0, model.ReadDiffuseColorChannel(Open(0x3B, Three), ref context));
        Assert.Equal(new uint[] { 0x09010203, 0x09040506, 0x090708FF }, model.DefaultMaterial.DiffuseColors.ToArray());
        Assert.Equal(0, model.ReadDiffuseColorChannel(Open(0x3B, Three), ref context));
        Assert.False(context.Material.DiffuseColors.IsNull);
        Assert.Equal(1, context.Material.DiffuseColorSource[0]);
    }

    [Fact]
    public void ThePrelitIdReplacesOnlyTheAlphas()
    {
        var (model, context) = Setup();
        context.PrelitChunkId = 0x24;
        model.DefaultMaterial.DiffuseColors = [0x11223344, 0x55667788, 0x99AABBCC];
        Assert.Equal(0, model.ReadDiffuseColorChannel(Open(0x3B, Three), ref context));
        Assert.Equal(new uint[] { 0x09223344, 0x09667788, 0x09AABBCC }, model.DefaultMaterial.DiffuseColors.ToArray());
    }

    [Fact]
    public void IlluminationCreatesOpaqueWordsAndIsSeen()
    {
        var (model, context) = Setup();
        Assert.Equal(0, model.ReadIlluminationChannel(Open(0x3C, Three), ref context));
        Assert.Equal(new uint[] { 0xFF010203, 0xFF040506, 0xFF0708FF }, model.DefaultMaterial.DiffuseColors.ToArray());
        Assert.True(context.IlluminationSeen);
        Assert.Equal(1, model.DefaultMaterial.DiffuseColorSource[0]);
    }

    [Fact]
    public void AShortReadKeepsTheStaleBuffer()
    {
        // Retail ignores the short read: the buffer keeps the previous record.
        var (model, context) = Setup();
        Assert.Equal(0, model.ReadVertexColors(Open(0x0D, 1, 2, 3, 4), ref context));
        Assert.Equal(0xFF010203u, model.DefaultMaterial.DiffuseColors![0]);
    }

    [Fact]
    public void DigOnExistingDcgMultipliesPerChannel()
    {
        var (model, context) = Setup();
        model.DefaultMaterial.DiffuseColors = [0xFFFFFFFF, 0x80FF8040, 0x7F000000];
        Assert.Equal(0, model.ReadIlluminationChannel(Open(0x3C, 255, 255, 255, 1, 128, 64, 255, 0, 9, 9, 9, 0xFF), ref context));
        float k = BitConverter.Int32BitsToSingle(0x3B808081);
        static uint Chop(float x) => (uint)(int)Math.Truncate((double)x * 255.0);
        float rk = 255f * k, gk = 128f * k, bk = 64f * k, ak = 128f * k;
        uint expected = Chop(ak) << 24 | Chop((128f * rk) * k) << 16 | Chop((64f * gk) * k) << 8 | Chop((255f * bk) * k);
        Assert.Equal(new uint[] { 0xFFFFFFFF, expected, Chop(127f * k) << 24 }, model.DefaultMaterial.DiffuseColors.ToArray());
        Assert.Equal(255u, Chop(255f * k));
        Assert.Equal(1, model.DefaultMaterial.DiffuseColorSource[0]);
    }
}
