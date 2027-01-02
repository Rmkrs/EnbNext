using EnbNext.Presentation;

namespace EnbNext.Net7.Tests;

/// <summary>For the tests of the windows of the Modern UI on the ported client: each frame, model, picture, text and icon with its place, light and colour, the places the mouse finds, what is said about each, and the card of the one under it, as recorded (<see cref="NextFixed"/>).</summary>
internal static class NextModernSame
{
    /// <summary>That part of the interface is put there and made so large, as Edit mode does it.</summary>
    public static void Put(EnbOwnDesk desk, string folder, EnbUiGroup part, EnbUiPlacement place)
    {
        var layout = new EnbUiLayoutProfiles(Path.Combine(folder, "layouts.json"));
        layout.SetContext(false, desk.Size);
        layout.Begin();
        layout.Create("Mine", false);
        layout.Set(part, place);
        Assert.True(layout.Save(), layout.Error);
        desk.Layout = layout;
    }

    /// <summary>With the mouse where it is; how many elements they have.</summary>
    public static int Compare(EnbOwnDesk desk, EnbOwnWindow[] windows, string what)
    {
        NextFixed.Window(what, windows);
        if (windows.FirstOrDefault(static w => w.Hover.Part != EnbOwnWindow.Nothing) is { } over)
        {
            Assert.Same(over, desk.Hovered);
            Assert.Same(over.CardNow, over.CardNow);
        }

        return windows.Sum(static w => w.Elements.Count());
    }
}
