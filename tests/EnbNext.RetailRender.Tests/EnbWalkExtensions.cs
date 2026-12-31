namespace EnbNext.RetailRender.Tests;

/// <summary>The renderer's walks, which are structs for foreach alone, as sequences for the tests.</summary>
internal static class EnbWalkExtensions
{
    public static IEnumerable<EnbTextureClass> Textures(this EnbW3DAssetManager manager)
    {
        foreach (var texture in manager.WalkTextures()) yield return texture;
    }

    public static IEnumerable<EnbRenderStateClass> All(this EnbRenderStateListClass.StateWalk states)
    {
        foreach (var state in states) yield return state;
    }

    public static unsafe EnbD3DXBlit.ResampleTap[][]? Taps(uint from, uint to, bool wrap)
    {
        if (EnbD3DXBlit.ResampleTaps(from, to, wrap) is not { } block) return null;
        var all = new EnbD3DXBlit.ResampleTap[from][];
        byte* part = block.First;
        for (uint i = 0; i < from; i++) all[i] = EnbD3DXBlit.ResampleBlock.Taps(part, out part).ToArray();
        block.Free();
        return all;
    }
}
