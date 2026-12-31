using EnbNext.Presentation;

namespace EnbNext.App;

/// <summary>Which events of the window are a page's and which are the game's. A button belongs to the side it was pressed on until it is let go, wherever the pointer is by then, and the keys belong to the page from a press on it until a press beside it.</summary>
/// <param name="taken">The page takes the keys: whatever is held in the game must be let go there, for its release comes to the page.</param>
/// <param name="text">Starts and stops the text of the keys with the page. Null: it is not the page's, for the game has it as long as the window is there.</param>
internal sealed class BrowserPageInput(Action? taken, Action<bool>? text = null)
{
    /// <summary>The page's buttons that are down, as the browser counts them: 16 left, 32 middle, 64 right.</summary>
    internal int Buttons { get; private set; }

    internal bool Focused { get; private set; }

    internal static int FlagOf(int button) => button == 1 ? 16 : button == 2 ? 32 : 64;

    /// <summary>The pointer moves or the wheel turns. <paramref name="held"/>: every button that is down; without one of its own the page has nothing of a drag of the game that comes over it.</summary>
    internal bool Moves(bool inside, uint held) => Buttons != 0 || inside && held == 0;

    /// <summary>A button is pressed: the page's when it is on it, or while it has another one.</summary>
    internal bool Press(int button, bool inside)
    {
        if (!inside && Buttons == 0) return false;
        Focus(true);
        Buttons |= FlagOf(button);
        return true;
    }

    /// <summary>A button is let go: the page's when it was pressed there.</summary>
    internal bool Release(int button)
    {
        int flag = FlagOf(button);
        if ((Buttons & flag) == 0) return false;
        Buttons &= ~flag;
        return true;
    }

    internal void Focus(bool on)
    {
        bool takes = on && !Focused;
        Focused = on;
        if (!on) Buttons = 0;
        if (takes) taken?.Invoke();
        text?.Invoke(on);
    }
}

/// <summary>What of a page is seen: its place without the windows of the game that lie over it. The mouse finds it there and nowhere else.</summary>
internal sealed class BrowserPageView
{
    private readonly List<EnbUiRect> _covered = [], _pieces = [];

    internal EnbUiRect Bounds
    {
        get;
        set
        {
            field = value;
            Cut();
        }
    }

    internal IReadOnlyList<EnbUiRect> Covered
    {
        get => _covered;
        set
        {
            _covered.Clear();
            _covered.AddRange(value);
            Cut();
        }
    }

    /// <summary>What is seen, in rectangles beside each other.</summary>
    internal List<EnbUiRect> Pieces => _pieces;

    internal bool Contains(double x, double y)
    {
        foreach (var piece in _pieces) if (x >= piece.X && y >= piece.Y && x < piece.Right && y < piece.Bottom) return true;
        return false;
    }

    private void Cut()
    {
        _pieces.Clear();
        if (Bounds.Width <= 0 || Bounds.Height <= 0) return;
        _pieces.Add(Bounds);
        foreach (var over in _covered)
            for (int i = _pieces.Count - 1; i >= 0; i--)
            {
                var p = _pieces[i];
                double left = Math.Max(p.X, over.X), top = Math.Max(p.Y, over.Y), right = Math.Min(p.Right, over.Right), bottom = Math.Min(p.Bottom, over.Bottom);
                if (left >= right || top >= bottom) continue;
                _pieces.RemoveAt(i);
                if (top > p.Y) _pieces.Add(new(p.X, p.Y, p.Width, top - p.Y));
                if (bottom < p.Bottom) _pieces.Add(new(p.X, bottom, p.Width, p.Bottom - bottom));
                if (left > p.X) _pieces.Add(new(p.X, top, left - p.X, bottom - top));
                if (right < p.Right) _pieces.Add(new(right, top, p.Right - right, bottom - top));
            }
    }
}
