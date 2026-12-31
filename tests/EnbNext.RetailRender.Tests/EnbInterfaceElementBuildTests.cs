using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>The UI element's building methods (00976010, 00976A60, 00976D40, 00976760, 00976970, 0067EA70 and
/// the vt+0x1C4..vt+0x1E4 slots).</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbInterfaceElementBuildTests : IDisposable
{
    private readonly EnbW3DAssetManager? _saved = EnbW3DAssetManager.Instance;
    private readonly RecordingDX8Device _device = new();
    private readonly EnbDX8Wrapper _dx8;

    public EnbInterfaceElementBuildTests()
    {
        _dx8 = new EnbDX8Wrapper(_device) { Caps = TestCaps.Make() };
        EnbDynamicVBAccess.ReleaseGlobalBuffers();
        EnbDynamicIBAccess.GpuBuffer = null;
        EnbDynamicIBAccess.GpuCapacity = 5000;
        EnbDynamicIBAccess.GpuCursor = 0;
        EnbDynamicIBAccess.GpuInUse = false;
        EnbDynamicIBAccess.StagingBuffer = null;
        EnbDynamicIBAccess.StagingCapacity = 0;
        EnbDynamicIBAccess.StagingCursor = 0;
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = _dx8 };
    }

    public void Dispose()
    {
        EnbW3DAssetManager.Instance = _saved;
        EnbDynamicVBAccess.ReleaseGlobalBuffers();
        EnbDynamicIBAccess.GpuBuffer = null;
        EnbDynamicIBAccess.StagingBuffer = null;
    }

    private static EnbInterfaceElementRenderObj Strip(int vertices)
    {
        var element = new EnbInterfaceElementRenderObj(2, 4);
        element.Model!.Material!.PassCount = 1;
        for (int i = 0; i < vertices; i++)
        {
            element.SetNextVertexPosition(i, i * 2, 0f);
            element.AppendVertex();
        }
        return element;
    }

    [Fact]
    public void AStripOfFourVerticesMakesTwoTrianglesTheSecondSwapped()
    {
        var element = Strip(4);
        Assert.Equal(4, element.FieldE0);
        Assert.Equal(2, element.NumPolys);
        Assert.Equal(2, element.Model!.DynamicPolygonCount);
        Assert.Equal(4, element.Model.DynamicVertexCount);
        // The third vertex (strip count 3, odd) keeps the order; the fourth (even) swaps the last two.
        Assert.Equal(new ushort[] { 0, 1, 2, 1, 3, 2 }, element.Model.PolygonIndices.Items().Take(6).ToArray());
        Assert.Equal(new Vector3(3f, 6f, 0f), element.Model.Positions![3]);
    }

    [Fact]
    public void AFanUsesItsCentreAsTheFirstIndex()
    {
        var element = new EnbInterfaceElementRenderObj(2, 4);
        element.Model!.Material!.PassCount = 1;
        element.FieldEC = 1;
        element.FieldE8 = 7;
        for (int i = 0; i < 3; i++) element.AppendVertex();
        Assert.Equal(new ushort[] { 7, 1, 2 }, element.Model.PolygonIndices.Items().Take(3).ToArray());
    }

    [Fact]
    public void AColourBlockWithItsByteWritesTheClampedPackedColour()
    {
        var element = new EnbInterfaceElementRenderObj(2, 4);
        element.Model!.Material!.PassCount = 1;
        element.AppendVertex();
        element.SetVertexColour(1, new Vector4(1f, 0.5f, 2f, -1f), 0);
        // Vertex 0 (below +0xE0) got the block's old colour (1, 1, 1, 1).
        var words = element.Model.Material.DiffuseColors!;
        Assert.Equal(0xFFFFFFFFu, words[0]);
        Assert.Equal(1, element.ColourFlags[0]);
        // (1, 0.5, 1 after the clamp, 0 after the clamp): z | w << 24 | x << 16 | y << 8, 0.5 * 255 chopped to 127.
        Assert.Equal(0x00FF7FFFu, words[1]);
        element.AppendVertex();
        Assert.Equal(0x00FF7FFFu, words[1]);
        Assert.Equal(new Vector4(1f, 0.5f, 2f, -1f), element.Colours[0]);
    }

    [Fact]
    public void AVertexMaterialSlotFindsAnExistingMaterialOrAppendsIt()
    {
        var element = new EnbInterfaceElementRenderObj(2, 4);
        element.Model!.Material!.PassCount = 1;
        var a = new EnbVertexMaterialClass();
        var b = new EnbVertexMaterialClass();
        Assert.Equal(0, element.SetVertexMaterialSlot(a, false, 0));
        Assert.Same(a, element.Model.Material.VertexMaterials[0]);
        Assert.Equal(0, element.SetVertexMaterialSlot(a, false, 0));
        Assert.Single(element.PeekMaterialInfo()!.VertexMaterials.Items());
        // A different material while the byte is clear: the current one fills the per-vertex array and the byte is set.
        Assert.Equal(1, element.SetVertexMaterialSlot(b, false, 0));
        Assert.Equal(1, element.SlotBytesA0[0]);
        var perVertex = element.Model.Material.PolygonVertexMaterials[0]!;
        Assert.Same(a, perVertex[3]);
        element.AppendVertex();
        Assert.Same(b, perVertex[0]);
        Assert.Same(a, element.Model.Material.VertexMaterials[0]);
    }

    [Fact]
    public void InPlaceAppendsEvenAKnownMaterial()
    {
        var element = new EnbInterfaceElementRenderObj(2, 4);
        element.Model!.Material!.PassCount = 1;
        var a = new EnbVertexMaterialClass();
        element.SetVertexMaterialSlot(a, false, 0);
        element.SlotIds90[0] = -1;
        Assert.Equal(1, element.SetVertexMaterialSlot(a, true, 0));
        Assert.Equal(2, element.PeekMaterialInfo()!.VertexMaterials.Count);
    }

    [Fact]
    public void TheTextureSlotGivesTheTextureToThePassAndThenPerPolygon()
    {
        var element = new EnbInterfaceElementRenderObj(2, 4);
        element.Model!.Material!.PassCount = 1;
        var a = new EnbTextureClass(_dx8, "a.tga", 0, 0, false);
        var b = new EnbTextureClass(_dx8, "b.tga", 0, 0, false);
        Assert.Equal(0, element.SetTextureSlot(a, false, 0));
        Assert.Same(a, element.Model.Material.Textures[0]);
        Assert.Equal(1, element.SetTextureSlot(b, false, 0));
        Assert.Equal(1, element.SlotBytesB4[0]);
        for (int i = 0; i < 3; i++) element.AppendVertex();
        var perPolygon = element.Model.Material.PolygonTextures[0]!;
        Assert.Same(b, perPolygon[0]);
        Assert.Same(a, perPolygon[1]);
    }

    [Fact]
    public void RebuildMakesANewModelAndEmptiesTheIds()
    {
        var element = Strip(3);
        // The old model stays for the look below: a freed block would be given again at once.
        var old = element.Model;
        old.AddRef();
        element.SlotIds90[1] = 4;
        element.Rebuild(6, 8);
        Assert.True(old != element.Model);
        Assert.Equal(1, old.RefCount);
        old.ReleaseRef();
        Assert.Equal(6, element.Model!.PolygonCount);
        Assert.Equal(-1, element.SlotIds90[1]);
        Assert.Equal(0, element.NumPolys);
    }

    [Fact]
    public void TranslateMovesTheAppendedVertices()
    {
        var element = Strip(3);
        element.Translate(new Vector3(1f, 2f, 3f));
        Assert.Equal(new Vector3(3f, 6f, 3f), element.Model!.Positions![2]);
        Assert.Equal(Vector3.Zero, element.Model.Positions[3]);
        Assert.Equal(3u, (uint)element.Model.Bits & 3u);
    }

    [Fact]
    public void ABuiltStripRendersItsTriangles()
    {
        var element = Strip(4);
        element.Transform.M34 = -10f;
        var info = new EnbRenderInfoClass(new EnbCameraClass());
        element.Render(ref info);
        Assert.Equal(["DrawIndexedPrimitive 4 0 4 0 2"],
            _device.Calls.Where(call => call.StartsWith("DrawIndexedPrimitive", StringComparison.Ordinal)).ToArray());
    }
}
