using EnbNext.App;
using EnbNext.Host.Sdl;
using SDL;

namespace EnbNext.Net7.Tests;

/// <summary>After a page of the browser nobody could type anything any more. Over the real window of SDL, hidden: what a page does with the keys leaves the text of the game alone.</summary>
[Collection(EnbRealDriverCollection.Name)]
public sealed unsafe class EnbPageTextTests(EnbRealDriver driver)
{
    [RealDriverFact, Trait("Category", "RealDriver")]
    public void APageNeverEndsTheTextOfTheGame() => driver.OnWindow(window =>
    {
        using var game = new SdlMessageWindow(window.Window);
        var pages = new EnbCefPages(window);
        bool Types() => SDL3.SDL_TextInputActive(window.Window);
        Assert.True(Types());
        var page = pages.Input();
        Assert.True(page.Press(1, true));
        Assert.True(Types()); // the page is typed in
        page.Release(1);
        Assert.False(page.Press(1, false));
        page.Focus(false); // a click beside it, another program in front, the page closed: all go this way
        Assert.True(Types());
        page.Focus(false);
        Assert.True(Types());
        Assert.True(pages.Input().Press(1, true));
        Assert.True(pages.Close(TimeSpan.Zero));
        Assert.True(Types());
    });

    [Fact]
    public void ThePointerHasTheShapeThePageWants()
    {
        Assert.Equal([SDL_SystemCursor.SDL_SYSTEM_CURSOR_DEFAULT, SDL_SystemCursor.SDL_SYSTEM_CURSOR_POINTER, SDL_SystemCursor.SDL_SYSTEM_CURSOR_TEXT, SDL_SystemCursor.SDL_SYSTEM_CURSOR_DEFAULT],
            new[] { 0, 2, 3, 999 }.Select(EnbCefPages.ShapeOf));
    }
}
