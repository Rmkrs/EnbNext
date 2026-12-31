using System.Text;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Not in the original client: the button for a new marker in the client's own window of the maps, one place right of its last one, whose copy it is; on it is the pointing hand of the map's own pictures. While the next click places the marker it stays bright.</summary>
public sealed unsafe partial class EnbStarMapWindow
{
    /// <summary>Its id; no part of retail's has it.</summary>
    internal const int ActionOwnMarker = 8;

    /// <summary>As far as the others are from each other.</summary>
    internal const float OwnPitch = 15f;

    // The hand in if_main01.tga, 256 wide and high.
    private const float Sheet = 256, HandLeft = 102, HandTop = 119, HandRight = 122, HandBottom = 131;

    private EnbRenderObjClass? _ownPart;
    private EnbOwnMapPicture? _ownHand;
    private EnbTextureClass? _ownTexture;
    private EnbMatrix3D _ownPlace;

    /// <summary>None until the window opens for the first time with Next's own beside the client.</summary>
    internal EnbUiButtonGadget? OwnButton { get; private set; }
    internal EnbOwnMapPicture? OwnHand => _ownHand;

    // Before the window opens: what is in its lists then comes with it.
    private void MakeOwnButton()
    {
        if (OwnButton is not null || _client40.OwnMarks is null || ButtonsE0[^1]?.Object30 is not { } last || View48 is not { } view) return;
        _ownPart = last.Clone();
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(_ownPart, false);
        _ownHand = new();
        _ownHand.SetStaticSortLevel(Math.Max(1, last.GetStaticSortLevel() - 1));
        _ownTexture = EnbW3DAssetManager.Instance!.GetTexture("if_main01.tga", 1, 0, true);
        // It is read when it is first drawn, and has no size before.
        if (_ownTexture is { } sheet) _ownHand.Show(sheet, HandLeft / Sheet, HandTop / Sheet, HandRight / Sheet, HandBottom / Sheet);
        OwnButton = new EnbUiButtonGadget(_ownPart, 0x55, 5);
        OwnButton.SetTooltip(Encoding.Latin1.GetBytes(EnbNextMapMarks.AddTip + "\0"));
        var layer = new EnbRenderLayer();
        layer.SetScene(view.GetScene());
        layer.SetCamera(view.GetUiCamera());
        OwnButton.SetView(in layer);
        layer.Release();
        // The list gives the last one to the scene first, and on one level what came later lies over the rest.
        Objects58.Add(_ownHand, Scene44);
        Objects58.Add(_ownPart, Scene44);
        Gadgets64.Add(OwnButton, ActionOwnMarker, view);
        _ownPlace = default;
    }

    // Once a frame: where the last button is now, and whether it is there at all.
    private void StepOwnButton()
    {
        if (OwnButton is not { } button || ButtonsE0[^1]?.Object30 is not { } last) return;
        var marks = _client40.OwnMarks;
        bool on = marks is { CanAdd: true } && Shows(0);
        if (on != button.IsEnabled())
        {
            button.SetEnabled(on);
            _ownHand!.SetHidden(!on);
        }

        if (!on)
        {
            if (button.Flash20.Present) button.StopFlash();
            return;
        }

        last.ValidateTransform();
        var place = last.Transform;
        place.M14 += OwnPitch;
        if (place.M14 != _ownPlace.M14 || place.M24 != _ownPlace.M24 || place.M34 != _ownPlace.M34 || place.M11 != _ownPlace.M11)
        {
            _ownPlace = place;
            _ownPart!.SetTransform(in place);
            var box = _ownPart.GetBoundingBox();
            float wide = box.Extent.X * 2f * .66f;
            _ownHand!.Place(box.Center.X, box.Center.Y, wide, wide * (HandBottom - HandTop) / (HandRight - HandLeft));
        }

        if (marks!.IsAdding)
        {
            if (!button.Flash20.Present) button.StartFlash(false, null);
            if (button.Flash20.Object4 is { } bright) EnbEffectMaterials.SetEmissiveRecursive(bright, 1f, 1f, 1f);
        }
        else if (button.Flash20.Present && (button.Flags2C & 4) == 0) button.StopFlash();
    }

    // The lists of the window let go of the rest.
    private void DropOwnButton()
    {
        OwnButton = null;
        _ownPart?.ReleaseRef();
        _ownHand?.ReleaseRef();
        _ownTexture?.ReleaseRef();
        (_ownPart, _ownHand, _ownTexture) = (null, null, null);
    }
}
