using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Not in the original client: the button that lets the player follow the mission he reads, in the client's own window: a copy of the one that gives it up, at the lower left of what is beside the list, clear of the title, with "Track" or "Untrack" in green on it.</summary>
public sealed unsafe partial class EnbMissionWindow
{
    /// <summary>Its id; no part of retail's has it.</summary>
    internal const int ActionOwnTrack = 8;

    // So far from the two edges.
    private const float OwnEdge = 10f;

    private EnbRenderObjClass? _ownPart;
    private EnbInterfaceTextElementRenderObj? _ownWord;
    private bool? _ownTracked;

    /// <summary>None until the window opens for the first time with Next's own beside the client.</summary>
    internal EnbUiButtonGadget? OwnTrack { get; private set; }
    internal EnbInterfaceTextElementRenderObj? OwnWord => _ownWord;

    private EnbNextMissions? OwnMissions => (Client40?.GetSClient() as EnbSClient)?.OwnMissions;

    // Before the window opens: what is in its lists then comes with it.
    private void MakeOwnTrack()
    {
        if (OwnTrack is not null || OwnMissions is null || GiveUpE8?.Object30 is not { } like || PanelAC is not { } panel || View48 is not { } view) return;
        if (EnbTextStyleManager.Instance?.FindStyle(GiveUpText) is not { } itsStyle || panel.GetSubObjectByName("NEW_FRAME01") is not { } frame) return;
        var style = new EnbTextStyle();
        style.CopyFrom(itsStyle);
        style.ColourNames[0].AssignCString("FA_GREEN\0"u8);
        style.String08.AssignCString("Track\0"u8);
        _ownWord = new EnbInterfaceTextElementRenderObj(style, null, null);
        _ownPart = like.Clone();
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(_ownPart, false);
        like.ValidateTransform();
        frame.ValidateTransform();
        var place = like.Transform;
        _ownPart.SetTransform(in place);
        var (its, pane) = (_ownPart.GetBoundingBox(), frame.GetBoundingBox());
        place.M14 += pane.Center.X - pane.Extent.X + OwnEdge - (its.Center.X - its.Extent.X);
        place.M24 += pane.Center.Y - pane.Extent.Y + OwnEdge - (its.Center.Y - its.Extent.Y);
        _ownPart.SetTransform(in place);
        frame.ReleaseRef();
        OwnTrack = new EnbUiButtonGadget(_ownPart, 0x55, 5);
        OwnTrack.SetEnabled(false); // as the one it is a copy of, which is hidden now
        _ownWord.SetHidden(true);
        var layer = new EnbRenderLayer();
        layer.SetScene(view.GetScene());
        layer.SetCamera(view.GetUiCamera());
        OwnTrack.SetView(in layer);
        layer.Release();
        _ownWord.SetStaticSortLevel(Math.Max(1, like.GetStaticSortLevel() - 1));
        Objects58.Add(_ownWord, Scene44);
        Objects58.Add(_ownPart, Scene44);
        Gadgets64.Add(OwnTrack, ActionOwnTrack, view);
        _ownTracked = null;
    }

    // Once a frame: for a mission that is read and not over.
    private void StepOwnTrack()
    {
        if (OwnTrack is not { } button || _ownWord is not { } word) return;
        var own = OwnMissions;
        var mission = ChosenC8 == None ? null : _shownCC[ChosenC8];
        bool on = own is { Shows: true } && mission != null && !IsOver(mission);
        if (on != button.IsEnabled()) button.SetEnabled(on);
        if (word.IsHidden() == on) word.SetHidden(!on);
        if (!on) return;
        bool tracked = own!.IsTracked(mission->ID.Value);
        if (tracked == _ownTracked) return;
        _ownTracked = tracked;
        word.SetTextWidgetText(tracked ? "Untrack\0"u8 : "Track\0"u8, 0);
        var box = default(EnbAABoxClass);
        word.GetObjectBox(ref box);
        var face = _ownPart!.GetBoundingBox();
        float x = face.Center.X - box.Center.X, y = face.Center.Y - box.Center.Y;
        EnbPixelGrid.Snap(ref x, ref y);
        word.SetPosition(new(x, y, 0f));
    }

    private bool PressOwnTrack()
    {
        if (ChosenC8 == None || OwnMissions is not { Shows: true } own || _shownCC[ChosenC8] is var mission && mission == null) return false;
        EnbBridgeInterfaceMesh.PlaySound("TextClick03.wav"u8);
        own.Toggle(mission->ID.Value);
        return true;
    }

    // The lists of the window let go of the rest.
    private void DropOwnTrack()
    {
        OwnTrack = null;
        _ownPart?.ReleaseRef();
        _ownWord?.ReleaseRef();
        (_ownPart, _ownWord) = (null, null);
    }
}
