using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Not in the original client: the buttons to the pages of Next's options below retail's in its menu, copies of those above them: Camera and Control, Interface and Fonts, Sound and Credits, Graphics, then Next's; "Quick Setup" is above them all. Without Next's own beside the client the
/// menu is retail's.</summary>
public sealed unsafe partial class EnbOptionsMenuWindow
{
    /// <summary>The first of the ids of Next's buttons.</summary>
    internal const int FirstOwn = 0x20;

    /// <summary>The page that is there only with a window to change.</summary>
    internal const int Advanced = 5;

    /// <summary>No page: "Quick Setup" (<see cref="EnbNextQuickSetup"/>), for which the menu closes.</summary>
    internal const int Setup = 6;

    // The place each page's button has in the two columns below; Quick Setup stands in the middle above them.
    private static readonly (int Column, int Row)[] s_places = [(0, 4), (1, 4), (0, 5), (1, 5), (0, 6), (1, 3), (0, 0)];

    private readonly List<EnbRenderObjClass> _parts = [];
    private readonly EnbUiButtonGadget?[] _own = new EnbUiButtonGadget?[s_places.Length];
    internal EnbUiButtonGadget? Own(int page) => _own[page];

    protected override void Destruct()
    {
        base.Destruct();
        foreach (var part in _parts) part.ReleaseRef();
        _parts.Clear();
    }

    private void LoadOwn()
    {
        if (Sclient.OwnOptions is null || Model84 is not { } model) return;
        var (camera, control, look, picture) = (EnbOwnParts.BoxOf(model, "bttn00"), EnbOwnParts.BoxOf(model, "bttn01"), EnbOwnParts.BoxOf(model, "bttn02"), EnbOwnParts.BoxOf(model, "bttn03"));
        var (sound, credits, fonts) = (EnbOwnParts.BoxOf(model, "bttn04"), EnbOwnParts.BoxOf(model, "bttn05"), EnbOwnParts.BoxOf(model, "bttn06"));
        float left = EnbOwnParts.Left(camera), right = EnbOwnParts.Left(control), down = EnbOwnParts.Top(camera) - EnbOwnParts.Top(look);
        float Row(int row) => row < 3 ? EnbOwnParts.Top(camera) - row * down : EnbOwnParts.Top(fonts) - (row - 3) * down;
        float lower = Sclient.AskSetup is null ? 0f : down; // all others give it the first row
        for (int i = 0; i < s_places.Length; i++)
        {
            if (i == Advanced && Sclient.OwnDisplay is null || i == Setup && Sclient.AskSetup is null) continue;
            var (column, row) = s_places[i];
            var like = column == 0 ? sound : credits;
            float x = (i == Setup ? (left + right) / 2 : column == 0 ? left : right) - EnbOwnParts.Left(like), y = Row(row) - (i == Setup ? 0f : lower) - EnbOwnParts.Top(like);
            var part = EnbOwnParts.Copy(model, column == 0 ? "bttn04" : "bttn05", x, y);
            var word = EnbOwnParts.Word(model, column == 0 ? "Sound_opt01a\0"u8 : "Credits_opt01a\0"u8, default, i switch { Advanced => "Advanced Graphics", Setup => EnbNextQuickSetup.Title, _ => EnbOptionNextWindow.Pages[i].Button });
            word.SetStaticSortLevel(EnbAttachedTexts.Instance!.Get("Sound_opt01a\0"u8, model).GetStaticSortLevel());
            EnbOwnParts.Put(word, like.Center.X + x, like.Center.Y + y, true);
            _parts.AddRange([part, word]);
            Objects58.Add(part, null);
            Objects58.Add(word, null);
            var button = _own[i] = new EnbUiButtonGadget(part, 0x55, 3);
            Gadgets64.Add(button, FirstOwn + i, View48);
            button.SetTextElement(word);
        }

        EnbOwnParts.Move(model, "bttn03", left - EnbOwnParts.Left(picture), Row(3) - lower - EnbOwnParts.Top(picture));
        EnbOwnParts.Move(model, "bttn06", right - EnbOwnParts.Left(fonts), Row(1) - lower - EnbOwnParts.Top(fonts));
        if (lower != 0f)
            foreach (string its in (ReadOnlySpan<string>)["bttn00", "bttn01", "bttn02", "bttn04", "bttn05"]) EnbOwnParts.Move(model, its, 0f, -lower);
        EnbOwnParts.Lengthen(model, "frame", Row(3) - Row(6) + lower);
    }
}
