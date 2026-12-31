using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Who has cut or placed something by the size of the letters.</summary>
internal interface IEnbFontUser
{
    /// <summary>The window has another size, and with it the letters: every text has its new ones already.</summary>
    void FontsChosenAgain();
}

// Next's own. client.exe knows one size for its whole run: the constructor chooses the fonts for it, and a text keeps the size of the display that it was made for. Next's window can have another size at any moment, and then everything is as if it had
// been started with that one.
public sealed unsafe partial class EnbTextStyleManager
{
    private int _chosenWidth, _chosenHeight;

    // All that live, the newest first, linked through themselves: they come and go in play, and that makes nothing.
    internal EnbInterfaceTextElementRenderObj? Texts;
    internal EnbDynamicWindow? Windows;
    /// <summary>The others: the lines of the chats.</summary>
    internal readonly List<IEnbFontUser> FontUsers = [];

    /// <summary>Behind another size of the window. False: it is the same.</summary>
    public bool TakeSize()
    {
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        if (dx8.DisplayWidth == _chosenWidth && dx8.DisplayHeight == _chosenHeight) return false;
        SelectFonts();
        // What the player has chosen is kept for each set; this one has not heard of it yet.
        if (Options is not null && Resolutions.Count != 0 && Resolutions[0]!.Width <= dx8.DisplayWidth && Resolutions[0]!.Height <= dx8.DisplayHeight) ReadFontOptions();
        for (var text = Texts; text is not null; text = text.LivingNext) text.TakeDisplay();
        // Whoever cuts his text anew makes other elements and lets the old ones go: from the first one again.
        for (var text = Texts; text is not null;)
        {
            if (!text.FontUserWaits)
            {
                text = text.LivingNext;
                continue;
            }

            text.FontUserWaits = false;
            text.FontUser?.FontsChosenAgain();
            text = Texts;
        }

        EnbAttachedTexts.Instance?.FontsChosenAgain();
        // Each window that is as large as what is in it: about the middle it had.
        for (var window = Windows; window is not null; window = window.LivingNext)
        {
            if (window.HasParent || !window.IsChanged() || !(window.GetGivenSize().X > 0f)) continue;
            Vector2 middle = window.GetMiddle();
            window.CentreOn(ref middle);
        }

        foreach (var user in FontUsers) user.FontsChosenAgain();
        return true;
    }
}
