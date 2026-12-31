using EnbNext.RetailRender;

namespace EnbNext.Engine;

public unsafe partial class EnbSClient
{
    /// <summary>Not in the original client: the player wants to move and resize the panels ("Edit mode"). Null: there is nothing that does it, and no button for it.</summary>
    internal Action? EditLayout { get; set; }
}

/// <summary>Not in the original client: "Edit mode" in the original way out of the game, below the three ways out. "Cancel" and the note go down by one button, and the frame is so much longer. Its place in the layout is that of a fourth way.</summary>
public sealed unsafe partial class EnbQuitWindow
{
    internal const int Edit = 0x20;

    private EnbRenderObjClass? _ownPart, _ownWord;
    internal EnbUiButtonGadget? OwnEdit { get; private set; }

    protected override void Destruct()
    {
        base.Destruct();
        _ownPart?.ReleaseRef();
        _ownWord?.ReleaseRef();
        (_ownPart, _ownWord, OwnEdit) = (null, null, null);
    }

    private void LoadOwn()
    {
        if (Sclient.EditLayout is null || Model84 is not { } model) return;
        var above = EnbOwnParts.BoxOf(model, "bttn01");
        var last = EnbOwnParts.BoxOf(model, "bttn02");
        float down = above.Center.Y - last.Center.Y;
        var part = _ownPart = EnbOwnParts.Copy(model, "bttn02", 0f, -down);
        var texts = EnbAttachedTexts.Instance!;
        var word = EnbOwnParts.Word(model, "Login_opt02a\0"u8, default, "Edit mode");
        _ownWord = word;
        word.SetStaticSortLevel(texts.Get("Login_opt02a\0"u8, model).GetStaticSortLevel());
        EnbOwnParts.Put(word, last.Center.X, last.Center.Y - down, true);
        Objects58.Add(part, null);
        Objects58.Add(word, null);
        var button = OwnEdit = new EnbUiButtonGadget(part, 0x55, 3);
        Gadgets64.Add(button, Edit, View48);
        button.SetTextElement(word);
        button.SetTooltip("Move and resize interface panels. Create or choose a layout profile.\0"u8);

        EnbOwnParts.Move(model, "bttn03", 0f, -down);
        EnbOwnParts.Lengthen(model, "frame", down);
        var note = texts.Get("Note_opt02a\0"u8, model);
        var place = note.Transform;
        place.M24 -= down;
        note.SetTransform(in place);
    }

    private bool PressOwn()
    {
        if (Sclient.EditLayout is not { } edit) return false;
        Finish(); // first, so that it is not among what can be moved
        edit();
        return true;
    }
}
