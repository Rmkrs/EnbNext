using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The game's users of the walled UI element 00976320: the rect3d.cpp quad 006E2290 (vtable 00AFFB08), its
/// subclass 00685860 (vtable 00AFC53C) and the screen quad 006E1AB0 (vtable 00AFF894), with the game helpers 006B7230
/// / 006B71E0 / 0051A4F0 / 0051A650.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbInterfaceElementUserTests : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _savedQueue = EnbRetailReport.DiagnosticManager;
    private readonly List<(uint File, int Line)> _reports = [];

    public EnbInterfaceElementUserTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, file, line, _, _) => _reports.Add((file, line));
    }

    public void Dispose() => EnbRetailReport.DiagnosticManager = _savedQueue;

    private static Vector3 P(EnbInterfaceElementRenderObj e, int i) => e.Model!.Positions![i];

    [Fact]
    public void TheRectQuadBuildsFourCornersWithTheColourShaderAndWhiteMaterial()
    {
        var quad = new EnbRect3DRenderObj(new Vector4(0.25f, 0.5f, 0.75f, 1f), new Vector4(0.1f, 0.9f, 0.3f, 0.2f));
        Assert.Equal(0x1000A, quad.GetClassId());
        Assert.NotEqual(0u, (uint)(quad.Bits & EnbRenderObjBits.ForceVisible));
        Assert.Equal(new Vector3(0.1f, 0.9f, 0f), P(quad, 0));
        Assert.Equal(new Vector3(0.3f + 0.1f, 0.9f, 0f), P(quad, 1));
        Assert.Equal(new Vector3(0.1f, 0.9f - 0.2f, 0f), P(quad, 2));
        Assert.Equal(new Vector3(0.3f + 0.1f, 0.9f - 0.2f, 0f), P(quad, 3));
        Assert.Equal(4, quad.FieldE0);
        Assert.Equal(0, quad.FieldE4);
        Assert.Equal(2, quad.NumPolys);
        Assert.Equal(new ushort[] { 0, 1, 2, 1, 3, 2 }, quad.Model!.PolygonIndices!.AsSpan(0, 6).ToArray());
        var material = quad.Model!.Material!;
        Assert.Equal(0x84B7u, material.Shaders[0]);
        Assert.Equal(0xFFFFFFFFu, material.UVArrays[0].Hash);
        Assert.All(material.UVArrays[0]!.AsSpan(0, 4).ToArray(), uv => Assert.Equal(Vector2.Zero, uv));
        Assert.Equal(1, quad.ColourFlags[0]);
        Assert.Equal(new Vector4(0.25f, 0.5f, 0.75f, 1f), quad.Colours[0]);
        // 0.25 / 0.5 / 0.75 / 1 * 255 chopped: 0x3F, 0x7F, 0xBF, 0xFF as z | w << 24 | x << 16 | y << 8.
        Assert.All(material.GetColourArray(0, false)!.AsSpan(0, 4).ToArray(), word => Assert.Equal(0xFF3F7FBFu, word));
        var vmat = quad.PeekMaterialInfo()!.VertexMaterials[quad.SlotIds90[0]]!;
        Assert.Equal(new Vector3(1f, 1f, 1f), vmat.GetEmissive());
        Assert.Equal(Vector3.Zero, vmat.GetDiffuse());
        var bits = (uint)quad.Model!.Bits;
        Assert.Equal(0x17u, bits & 0x17u);
        Assert.Equal(1f, quad.Transform.M11);
        Assert.Equal(0f, quad.Transform.M14);
    }

    [Fact]
    public void TheRectQuadQuietsASignallingNaNCornerThroughItsX87Load()
    {
        float snan = BitConverter.Int32BitsToSingle(0x7F800001);
        var quad = new EnbRect3DRenderObj(Vector4.One, new Vector4(snan, 0f, 1f, 1f));
        Assert.Equal(0x7FC00001, BitConverter.SingleToInt32Bits(P(quad, 0).X));
        Assert.Equal(0x7FC00001, BitConverter.SingleToInt32Bits(P(quad, 2).X));
    }

    [Fact]
    public void TheOwnedQuadSortsAtLevelOneAndItsCloneIsThePlainQuadWithAnAssertion()
    {
        var owned = new EnbRect3DOwnedRenderObj(null);
        Assert.Null(owned.FieldF8);
        Assert.Null(owned.FieldF4);
        Assert.Equal(1, owned.GetStaticSortLevel());
        Assert.Equal(0u, (uint)owned.Model!.Bits & 0x10u);
        Assert.Equal(new Vector4(0f, 0.7f, 0.1f, 0.5f), owned.Colours[0]);
        Assert.Equal(new Vector3(1f, -1f, 0f), P(owned, 3));
        var clone = owned.Clone();
        Assert.Equal(typeof(EnbRect3DRenderObj), clone.GetType());
        Assert.Equal(0x1000A, clone.GetClassId());
        Assert.Equal([(0x00B92CE8u, 0x5C)], _reports);
    }

    [Fact]
    public void TheScreenQuadMapsItsClampedRectIntoViewSpace()
    {
        var quad = new EnbScreenRectRenderObj(Vector4.One, new Vector2(0.25f, float.NaN), new Vector2(0.5f, 2f));
        Assert.Equal(0x10009, quad.GetClassId());
        Assert.Equal(new Vector3(0f, 0f, 0f), P(quad, 0));
        Assert.Equal(new Vector3(0f, -2f, 0f), P(quad, 1));
        Assert.Equal(new Vector3(1f, 0f, 0f), P(quad, 2));
        Assert.Equal(new Vector3(1f, -2f, 0f), P(quad, 3));
        Assert.Equal(-0.5f, quad.Transform.M14);
        Assert.Equal(1f, quad.Transform.M24);
        Assert.Equal(0x884B7u, quad.Model!.Material!.Shaders[0]);
        Assert.Equal(new ushort[] { 0, 1, 2, 1, 3, 2 }, quad.Model!.PolygonIndices!.AsSpan(0, 6).ToArray());
    }

    [Fact]
    public void TheScreenQuadSlotsResizeMoveAndRecolour()
    {
        var quad = new EnbScreenRectRenderObj(Vector4.One, Vector2.Zero, Vector2.One);
        quad.Model!.Bits = 0;
        quad.SetSize(new Vector2(0.25f, -1f));
        Assert.Equal(new Vector3(0f, 0f, 0f), P(quad, 1));
        Assert.Equal(new Vector3(0.5f, 0f, 0f), P(quad, 3));
        Assert.Equal(7u, (uint)quad.Model!.Bits);
        quad.SetScreenPosition(new Vector2(1f, 0.75f));
        Assert.Equal(1f, quad.Transform.M14);
        Assert.Equal(-0.5f, quad.Transform.M24);
        quad.SetColour(new Vector4(0f, 0f, 0f, 1f));
        Assert.Equal(new Vector4(0f, 0f, 0f, 1f), quad.Colours[0]);
        Assert.All(quad.Model!.Material!.GetColourArray(0, false)!.AsSpan(0, 4).ToArray(), word => Assert.Equal(0xFF000000u, word));
    }
}
