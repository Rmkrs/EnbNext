using EnbNext.Assets;
using EnbNext.Presentation;

namespace EnbNext.Engine;

/// <summary>Not in the original client: the way out of the game in the Modern UI, over the client's window of it (<see cref="EnbQuitWindow"/>), with the client's words. The screen behind is darker and waits for it. Next has the way to the options in it too.</summary>
internal sealed class EnbOwnQuit(EnbOwnDesk desk, EnbSClient client) : EnbOwnPage(desk)
{
    /// <summary>Its places: the screen behind; a button of the client's window by its id; the options; the menu itself, which is not moved; Edit mode.</summary>
    internal const int Behind = 1, Press = 2, ToOptions = 3, Ground = 4, ToEdit = 5;

    private const string File = "fa_opt02a.ini", Tips = "UI_OPTION_QUIT";

    private static readonly (int Id, string Bone, string Other)[] s_ways =
        [(EnbQuitWindow.Quit, "bttn00", "Quit to Desktop"), (EnbQuitWindow.Characters, "bttn01", "Quit to Character Selection"), (EnbQuitWindow.Login, "bttn02", "Quit to Login")];

    private readonly List<string> _note = [];
    private (EnbQuitWindow? Page, bool InStation) _state;

    /// <summary>The player wants to move the parts of the interface; the menu has closed. Null: it does not offer that.</summary>
    public Action? Edit { get; set; }

    public override string Name => "Quit";
    protected override bool HasSettings => false;
    protected internal override int Layer => OverAll;

    private EnbQuitWindow? Page => (client.ChatPanel as EnbChatPanel)?.Page104 is EnbQuitWindow { Open7C: true } page ? page : null;
    protected override bool Stands => Page is not null;
    protected override object? About => Page;
    protected override void CloseTheirs() => Page!.OnAction(EnbOptionPage.ExitId);
    public override bool Replaces(nuint window) => Page?.Key == window;

    protected override bool HasChanged()
    {
        var state = (Page, client.IsInAvatarPresentation);
        bool changed = state != _state;
        _state = state;
        return changed;
    }

    protected override void Build()
    {
        double u = Unit, text = Letters, small = 13 * u, pad = Math.Round(16 * u), gap = Math.Round(8 * u), button = Math.Round(30 * u), line = Math.Round(18 * u), title = Math.Round(26 * u), width = Math.Round(380 * u), wide = width - pad * 2;
        var screen = new EnbUiRect(0, 0, Desk.Size.Width, Desk.Size.Height);
        Place(Behind, 0, screen);
        Picture(EnbModernIcons.Fill(new(0, 0, 0), 110), screen);

        // In a station the ship has nothing to do before.
        _note.Clear();
        if (!client.IsInAvatarPresentation) Wrap(EnbOwnWords.Attached(File, "note", "Please Note: Your ship will power down before the game is exited."), wide, small, _note);
        double height = pad + title + gap + s_ways.Length * (button + gap) + (_note.Count > 0 ? _note.Count * line + gap : 0) + button + gap + (Edit is null ? 0 : button + gap) + button + pad;
        Bounds = new(Snap((screen.Width - width) / 2), Snap((screen.Height - height) * .42), width, height);
        Frame(EnbOwnFrameKind.Window, Bounds, Ground);
        double x = Bounds.X + pad, y = Bounds.Y + pad;
        Text(EnbOwnWords.Attached(File, "help text", "Quit Menu"), new(x, y, wide, title), Title, 17 * u, 1);
        y += title + gap;
        foreach (var (id, bone, other) in s_ways)
        {
            Button(Press, id, EnbOwnWords.Attached(File, bone, other), new(x, y, wide, button), text, EnbOwnWords.Tip(Tips, bone));
            y += button + gap;
        }

        foreach (string part in _note)
        {
            Text(part, new(x, y, wide, line), new(.8f, .84f, .92f), small, 1);
            y += line;
        }

        if (_note.Count > 0) y += gap;
        Button(ToOptions, 0, "Options", new(x, y, wide, button), text, "Open the game options.");
        y += button + gap;
        if (Edit is not null)
        {
            Button(ToEdit, 0, "Edit mode", new(x, y, wide, button), text, "Move and resize interface panels. Create or choose a layout profile.");
            y += button + gap;
        }

        Button(Press, EnbQuitWindow.Stay, EnbOwnWords.Attached(File, "bttn03", "Cancel"), new(x, y, wide, button), text, EnbOwnWords.Tip(Tips, "bttn03"));
    }

    protected override void Click(int part, int index, bool right)
    {
        if (right || Page is not { } page) return;
        if (part == Press) page.OnAction(index);
        else if (part == ToOptions) page.GoToOptions();
        else if (part == ToEdit)
        {
            page.OnAction(EnbOptionPage.ExitId);
            Edit?.Invoke();
        }
    }
}
