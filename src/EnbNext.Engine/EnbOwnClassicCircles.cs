using EnbNext.Presentation;

namespace EnbNext.Engine;

/// <summary>Not in the original client: the shortcuts of the player's other characters beside their rows in the original window of the group (EnbInventoryUi.RemoteShortcuts). Only the leader has them, and only in space. With the
/// Modern UI they stand beside its own frames (<see cref="EnbOwnGroup"/>), and this one is closed.</summary>
internal sealed class EnbOwnClassicCircles(EnbOwnDesk desk, EnbSClient client) : EnbOwnHud(desk)
{
    private static readonly string[] s_bones = ["GROUP00", "GROUP01", "GROUP02", "GROUP03", "GROUP04"];

    /// <summary>Null: the player has no other clients.</summary>
    public Func<IEnbNextCircles?>? Circles { get; set; }

    /// <summary>The client's window of the group in space.</summary>
    internal EnbGroupWindow? Window => client.MainView1354?.Interface1D8 as EnbGroupWindow;

    private readonly EnbOwnCircleChoice _choice = new(desk);
    private readonly EnbOwnCircleIcons _icons = new();
    private readonly EnbOwnAway _away = new();
    private readonly uint[] _ids = new uint[EnbGroupWindow.Most];
    private readonly EnbUiRect[] _rows = new EnbUiRect[EnbGroupWindow.Most];
    private EnbRemoteShortcutMember[] _others = [];
    private int _count, _circles;

    internal EnbOwnCircleChoice Choice => _choice;
    public override string Name => "ClassicCircles";
    protected override EnbUiGroup Part => EnbUiGroup.None;

    protected override bool Read()
    {
        var circles = Circles?.Invoke();
        var window = Window;
        int count = circles is null || window is not { Open7C: true, WithoutButtonsF1: false } || client.IsInAvatarPresentation || !client.IsInGroup() || !client.IsGroupLeader() ? 0 : Math.Clamp(circles.Count, 0, EnbOwnGroup.Most);
        var others = count == 0 ? [] : circles!.Members;
        bool changed = Keep(ref _circles, count) | Keep(ref _count, count == 0 ? 0 : window!.Count) | !ReferenceEquals(others, _others) && (others.Length | _others.Length) != 0;
        _others = others;
        for (int i = 0; i < _count; i++) changed |= Keep(ref _ids[i], window!.Member(i).Id14) | Keep(ref _rows[i], RowOf(window, i));
        if (count == 0 && _choice.IsOpen) _choice.Close();
        return changed;
    }

    // Where the frame of the row stands on a screen of 640 x 480: on its bone, and nearer than the plane the interface is made for.
    private EnbUiRect RowOf(EnbGroupWindow window, int i)
    {
        if (window.Mesh84?.Model1C is not { } model || Desk.Models["tsi03a_frame", "GROUP"] is not { } art) return default;
        var bone = model.GetBoneTransform(s_bones[i]);
        double near = 320 / (320 - (bone.M34 + art.Model.Transform.M34));
        return new(320 + (art.Design.X + bone.M14) * near, 240 + (art.Design.Y - bone.M24) * near, art.Design.Width * near, art.Design.Height * near);
    }

    protected override void Put()
    {
        if (_circles == 0 || Desk.Models["tsi01a_short", "BTTN_0_00"] is not { } button) return;
        for (int i = 0; i < _count; i++)
        {
            if (_ids[i] == 0 || _rows[i].Width <= 0 || EnbOwnGroup.OtherOf(_others, _ids[i]) is not { } other) continue;
            for (int c = 0; c < _circles; c++)
            {
                var r = EnbOwnGroup.CircleAt(_rows[i], _circles, c, false, Desk.Size);
                var one = EnbOwnGroup.Bound(other, c);
                int index = i * EnbOwnGroup.Most + c;
                EnbOwnGroup.PutCircle(this, Desk, _icons, button, r, one, other.Here, other.Here && Hover == (EnbOwnGroup.Circle, index), false);
                Place(EnbOwnGroup.Circle, index, r, !other.Here ? _away.Of(other) : one is null ? "Right-click to choose a shortcut slot." : one.Tooltip);
            }
        }
    }

    protected override void Click(int part, int index, bool right)
    {
        var (i, c) = (index / EnbOwnGroup.Most, index % EnbOwnGroup.Most);
        if (i >= _count || c >= _circles || Circles?.Invoke() is not { } circles || EnbOwnGroup.OtherOf(_others, _ids[i]) is not { } other) return;
        if (right) _choice.Ask(circles, other, c, PressPoint);
        else if (other.Here && EnbOwnGroup.Bound(other, c) is { Usable: true } one) circles.Ask(other.Avatar, one.Slot);
    }

    protected override void Closed()
    {
        _icons.Release();
        _choice.Close();
        base.Closed();
    }
}
