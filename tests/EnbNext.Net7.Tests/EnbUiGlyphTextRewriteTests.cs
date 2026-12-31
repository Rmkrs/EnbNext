using EnbNext.Assets;
using EnbNext.Presentation;
namespace EnbNext.Net7.Tests;

// A text element's glyphs take its next text in place and are composed into its own texture (006D8DC0): the same
// texture and run objects, the run's storage kept while the text fits, and a new revision.
public sealed class EnbUiGlyphTextRewriteTests
{
    private static EnbUiGlyph Cell(EnbUiGlyphAtlas page, short x, short destination)
        => new(page, x, 1, 2, 2, destination, 0);

    [Fact]
    public void RewriteKeepsStorageAndRunsOnlyOverTheText()
    {
        var page = new EnbUiGlyphAtlas();
        page.Write(1, 1, 2, 2, [255, 255, 255, 255], [255, 255, 255, 255]);
        page.Write(3, 1, 2, 2, [0, 0, 0, 0], [0, 0, 0, 0]);
        var run = new EnbUiGlyphRun([Cell(page, 1, 0), Cell(page, 1, 2), Cell(page, 1, 4)], new EnbRgb(1, 1, 1), 200);
        var texture = run.ComposeInto(null, 6, 2);
        int revision = texture.Revision;
        var storage = run.Glyphs;
        Assert.Equal(6 * 2, texture.SurfacePixels.Length);

        long before = GC.GetAllocatedBytesForCurrentThread();
        run.Rewrite([Cell(page, 3, 0)], new EnbRgb(1, 0, 0));
        Assert.Same(texture, run.ComposeInto(texture, 2, 2));
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0, allocated);
        Assert.Same(storage, run.Glyphs);
        Assert.Equal(1, run.Count);
        Assert.Equal(1, run.Span.Length);
        Assert.Null(run.Glyphs[1].Page);
        Assert.Equal(new EnbRgb(1, 0, 0), run.Fill);
        Assert.Equal(revision + 1, texture.Revision);
        Assert.Equal((2, 2), (texture.Width, texture.Height));
        // The picture is composed again from the new glyphs (an empty cell: nothing drawn).
        var narrow = texture.SurfacePixels.ToArray();
        Assert.Equal(2 * 2, narrow.Length);
        Assert.All(narrow, p => Assert.Equal(default, p));
    }

    [Fact]
    public void LongerTextGrowsTheRun()
    {
        var page = new EnbUiGlyphAtlas();
        var run = new EnbUiGlyphRun([Cell(page, 1, 0)], new EnbRgb(1, 1, 1), 200);
        run.Rewrite([Cell(page, 1, 0), Cell(page, 1, 2), Cell(page, 1, 4)], new EnbRgb(1, 1, 1));
        Assert.Equal(3, run.Count);
        Assert.True(run.Glyphs.Length >= 3);
        Assert.Equal((short)4, run.Span[2].DestinationX);
    }

    [Fact]
    public void OnlyASurfaceIsWrittenInPlace()
    {
        var texture = EnbTextureImage.CreateRuntimeArgb8(1, 1, [default(EnbColor32)]);
        Assert.False(texture.IsSurface);
        Assert.Throws<InvalidOperationException>(() => texture.Resize(2, 2));
    }
}
