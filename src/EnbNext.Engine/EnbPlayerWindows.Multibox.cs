using EnbNext.Presentation;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The menu of multibox as its button in the original row of small buttons needs it.</summary>
internal interface IEnbOwnMultibox
{
    /// <summary>The player has several clients.</summary>
    bool HasButton { get; }
    bool IsShown { get; }
    /// <summary>It opens over that button, or closes. Where the button is, on a screen of 640 x 480; without a width while it is not there.</summary>
    void Toggle(Func<EnbUiRect> button);
}

/// <summary>The menu of multibox behind that button: its places are in units of the desk.</summary>
internal sealed class EnbOwnMultiboxButton(EnbOwnMultiboxMenu menu) : IEnbOwnMultibox
{
    private Func<EnbUiRect>? _button, _onDesk;

    public bool HasButton => menu.HasButton;
    public bool IsShown => menu.IsOpen;

    public void Toggle(Func<EnbUiRect> button)
    {
        _button = button;
        menu.Toggle(_onDesk ??= () =>
        {
            var (r, across, down) = (_button!(), menu.Desk.Size.Width / 640, menu.Desk.Size.Height / 480);
            return new(r.X * across, r.Y * down, r.Width * across, r.Height * down);
        });
    }
}

/// <summary>Not in the original client: a fifth button right of retail's four, for the menu of multibox, made of the last of them and of the person of the second one, who stands on it twice; the bars of the experience and what is behind them reach under it. It
/// is made when the player has several clients for the first time; until then the window is retail's.</summary>
public sealed unsafe partial class EnbPlayerWindows
{
    internal const int MultiboxButton = 0x20;
    private static readonly string[] s_multiboxBars = ["BARS_BOTTOM", "COMBAT_BAR", "EXPLORE_BAR", "TRADE_BAR"];

    /// <summary>Null: there is none.</summary>
    internal IEnbOwnMultibox? OwnMultibox { get; set; }
    internal EnbUiButtonGadget? Multibox { get; private set; }
    private readonly EnbRenderObjClass?[] _persons = new EnbRenderObjClass?[2];
    private float _multiboxStep;
    private bool _multiboxThere, _multiboxOpen;
    private Func<EnbUiRect>? _multiboxPlace;

    // Once a frame.
    private void StepMultibox()
    {
        bool there = OwnMultibox is { HasButton: true };
        if (there && Multibox is null) MakeMultibox();
        if (Multibox is not { } button) return;
        if (there != _multiboxThere)
        {
            _multiboxThere = there;
            button.SetEnabled(there);
            button.SetHidden(!there);
            foreach (var person in _persons) person!.SetHidden(!there);
            foreach (string bar in s_multiboxBars) EnbOwnParts.Widen(Model94!, bar, there ? _multiboxStep : 0f);
        }

        bool open = there && OwnMultibox!.IsShown;
        // In each frame: the button makes itself plain when the mouse is let go, and the menu opened at the press.
        if (open) button.Dim();
        else if (_multiboxOpen) button.Undim();
        _multiboxOpen = open;
    }

    private void MakeMultibox()
    {
        if (Model94 is not { } model || Scene44 is not { } scene || View48 is not { } view) return;
        // Only what a window has when it opens is in the scene and finds the mouse.
        bool open = Open7C;
        if (open) Close();
        // The one on the right is copied; the way from one to the next is that between the first and the last.
        float first = float.MaxValue, last = float.MinValue;
        string like = "";
        foreach (string name in (ReadOnlySpan<string>)["MAP_BUT", "CHARACTER_BUT", "SHIP_BUT", "OPTIONS_BUT"])
        {
            float left = EnbOwnParts.Left(EnbOwnParts.BoxOf(model, name));
            first = Math.Min(first, left);
            if (left <= last) continue;
            (last, like) = (left, name);
        }

        _multiboxStep = (last - first) / 3f;
        var part = EnbOwnParts.Copy(model, like, _multiboxStep, 0f);
        var face = part.GetBoundingBox();
        Objects58.Add(part, scene);
        var button = Multibox = new EnbUiButtonGadget(part, 0x55, 3);
        part.ReleaseRef();
        // Two persons, one behind the other and up to its left; both a little smaller, so that they fit the button.
        // They lie on the button as the person lies on his own.
        var (person, his) = (EnbOwnParts.BoxOf(model, "ICON05"), EnbOwnParts.BoxOf(model, "CHARACTER_BUT"));
        float wide = 2f * his.Extent.X, high = 2f * his.Extent.Y, shift = wide * 0.14f;
        const float size = 0.84f;
        for (int i = 0; i < _persons.Length; i++)
        {
            var one = EnbOwnParts.Copy(model, "ICON05", 0f, 0f);
            one.Scale(size);
            var box = one.GetBoundingBox();
            var (x, y) = i == 0 ? (-shift, shift * 0.6f) : (shift * 0.5f, -shift * 0.4f);
            float left = EnbOwnParts.Left(face) + wide * (1f - size) / 2f + x + (EnbOwnParts.Left(person) - EnbOwnParts.Left(his)) * size;
            float top = EnbOwnParts.Top(his) - high * (1f - size) / 2f + y - (EnbOwnParts.Top(his) - EnbOwnParts.Top(person)) * size;
            var place = one.Transform;
            place.M14 += left - EnbOwnParts.Left(box);
            place.M24 += top - EnbOwnParts.Top(box);
            one.SetTransform(in place);
            Objects58.Add(one, scene);
            _persons[i] = one;
            one.ReleaseRef();
        }

        // It comes after the window was put into its view: without the view's camera nothing finds it.
        var layer = new EnbRenderLayer();
        layer.SetScene(view.GetScene());
        layer.SetCamera(view.GetUiCamera());
        button.SetView(in layer);
        layer.Release();
        Gadgets64.Add(button, MultiboxButton, view);
        button.SetEnabled(false);
        button.SetHidden(true);
        foreach (var one in _persons) one!.SetHidden(true);
        if (open) Open();
    }

    private EnbUiRect PlaceOfMultibox()
    {
        if (!_multiboxThere || !Open7C || Multibox?.Object30 is not { } part) return default;
        var box = part.GetBoundingBox();
        return new(320 + EnbOwnParts.Left(box), 240 - EnbOwnParts.Top(box), 2 * box.Extent.X, 2 * box.Extent.Y);
    }

    private void PressMultibox() => OwnMultibox?.Toggle(_multiboxPlace ??= PlaceOfMultibox);
}
