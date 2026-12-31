using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The base of the two map scenes (0x50 bytes, vtable 00AFD078 over the pip scene's; map_pip.cpp 00B909E0, 006927C0..00693020): a map that lies in a place of a window, with a gadget on it
/// for the mouse. The window <see cref="Attach"/>es it once, shows and hides it with <see cref="SetActive"/>, and must <see cref="Detach"/> it before it goes: the map counts its window.
/// <para>Managed: made with its window. Type: +0x50.</para></summary>
public abstract class EnbMapPip : EnbPipScene
{
    /// <summary>What the view may draw of it, in polygons.</summary>
    internal const int Polygons = 100;

    /// <summary>00B909E0: map_pip.cpp.</summary>
    private const uint MapFile = 0x00B909E0;

    /// <summary>+0x38: the gadget, owned by the map; the window's list has it borrowed.</summary>
    public EnbPipSceneGadget? Gadget38;
    /// <summary>+0x3C: the window, counted.</summary>
    public EnbInterfaceWindow? Window3C;
    /// <summary>+0x40: it is shown.</summary>
    public bool Active40;
    /// <summary>+0x44: the level it is drawn on, one behind its place.</summary>
    public int Level44;
    /// <summary>+0x48 and +0x4C: the bars below and beside it that show which part of the map is seen, counted; the star map alone has them.</summary>
    protected EnbStarMapLineRenderObj? Across48, Down4C;

    /// <summary>ConstructStarMapRenderViewBase 006927C0(client, with bars) (thunk 0041069A, RET 8; raw): its scene has white light all round.</summary>
    protected EnbMapPip(IEnbInterfaceClient? client, bool hasBars) : base(client)
    {
        Scene08!.SetAmbient(Vector3.One);
        if (!hasBars) return;
        Across48 = new EnbStarMapLineRenderObj();
        Down4C = new EnbStarMapLineRenderObj();
    }

    /// <summary>vt+0 00692A30 -&gt; 00692A60. Retail leaves a gadget of a map that was never detached; it goes here.</summary>
    public override void Destroy()
    {
        DropGadget();
        Down4C?.ReleaseRef();
        Down4C = null;
        Across48?.ReleaseRef();
        Across48 = null;
        Window3C?.Release();
        Window3C = null;
        base.Destroy();
    }

    private void DropGadget()
    {
        var gadget = Gadget38;
        Gadget38 = null;
        if (gadget is not null) EnbGadget.Destroy(gadget);
    }

    /// <summary>MapPresentationAttachToInterface vt+4 00692B30(window, place, id) (RET 0xC; raw): it lies at that place of the window from now on, still hidden, and its gadget is the window's, with this
    /// id. Refused and reported: one that has a window ("Interface" 00B7CA9C, line 0x69), no window (00B909D0, 0x6A), one that is open (00B909B4, 0x6B), no place ("!vp" 00B7D8BC, 0x6C), a
    /// window in no view ("!view" 00B8A79C, 0x73), no gadget (00B909A0, 0x79), and a place without a size. Retail forgets the gadget then.</summary>
    public virtual bool Attach(EnbInterfaceWindow? window, EnbRenderObjClass? place, int id)
    {
        if (Window3C is not null) return Refuse(0x00B7CA9C, 0x69);
        if (window is null) return Refuse(0x00B909D0, 0x6A);
        if (window.Open7C) return Refuse(0x00B909B4, 0x6B);
        if (place is null) return Refuse(0x00B7D8BC, 0x6C);
        if (window.View48 is not { } view) return Refuse(0x00B8A79C, 0x73);
        DropGadget();
        Gadget38 = MakeGadget();
        if (Gadget38 is null) return Refuse(0x00B909A0, 0x79);
        Level44 = place.GetStaticSortLevel() - 1;
        if (!ConfigureAt(place)) return false;
        window.Gadgets64.Add(Gadget38, id, view, true, true);
        Gadget38.SetEnabled(false);
        window.Count3C++;
        Window3C = window;
        if (Across48 is not null)
        {
            EnbRenderObjFunctions.AdjustSortLevel(Across48, -1, place.GetContainer());
            Down4C!.SetStaticSortLevel(Across48.GetStaticSortLevel());
        }
        return true;
    }

    /// <summary>MapPresentationDetachFromInterface vt+8 00692D40 (raw): hidden, its gadget freed, its window let go. False without a window; a gadget there is then is reported
    /// ("ViewportGadget" 00B90A10, line 0xA7) and forgotten in retail.</summary>
    public virtual bool Detach()
    {
        if (Window3C is not { } window)
        {
            if (Gadget38 is null) return false;
            DropGadget();
            return Refuse(0x00B90A10, 0xA7);
        }
        SetActive(false);
        if (Gadget38 is not null)
        {
            window.Gadgets64.Remove(Gadget38);
            DropGadget();
        }
        window.Release();
        Window3C = null;
        return true;
    }

    /// <summary>MapPresentationSetActive vt+0xC 00692E00(on) (RET 4; raw): the window's view draws it, 100 polygons, with its bars, and the mouse finds its gadget; or no more. False when it is so
    /// already, and without a window ("!Interface" 00B90A24, line 0xCD).</summary>
    public virtual bool SetActive(bool on)
    {
        if (Window3C is not { } window) return Refuse(0x00B90A24, 0xCD);
        if (Active40 == on) return false;
        if (on)
        {
            if (!Show(window.View48, Polygons, unchecked((uint)Level44))) return false;
            if (window.Scene44 is { } scene)
            {
                Across48?.AddToScene(scene);
                Down4C?.AddToScene(scene);
            }
        }
        else
        {
            Down4C?.RemoveFromScene();
            Across48?.RemoveFromScene();
            Hide();
        }
        Active40 = on;
        Gadget38?.SetEnabled(on);
        return true;
    }

    /// <summary>MapPresentationConfigureViewport vt+0x10 00692EF0(place) (RET 4; raw): from the bone "tl" to "br" of what the place is a part of; the bars lie at its lower left and upper right
    /// corners.</summary>
    protected virtual bool ConfigureAt(EnbRenderObjClass place)
    {
        if (!(_ownPlace is { } own ? ConfigureTo(in own) : Configure(place.GetContainer(), true))) return false;
        ref readonly var at = ref Place14;
        Across48?.SetRange(new Vector2(at.Left14, at.Bottom18), at.Width24);
        Down4C?.SetRange(new Vector2(at.Right1C, at.Top20), at.Height28);
        return true;
    }

    /// <summary>vt+0x10, for the window when its size changes.</summary>
    internal void PlaceAgain(EnbRenderObjClass place) => ConfigureAt(place);

    // Not in the original client: the place in a window of the Modern UI, whatever the client's window has for it.
    private EnbPipPlace? _ownPlace;

    /// <summary>Not in the original client: it lies here from now on, on the 640 x 480 screen, and not where its window has a part for it.</summary>
    internal bool PlaceOwn(in EnbPipPlace place)
    {
        _ownPlace = place;
        return ConfigureAt(null!);
    }

    /// <summary>Its window says again where it lies, from the next time it is attached on.</summary>
    internal void LeaveOwnPlace() => _ownPlace = null;

    /// <summary>vt+0x18: its gadget (009CCD10 here: none).</summary>
    protected abstract EnbPipSceneGadget? MakeGadget();

    /// <summary>vt+0x1C (RET 4; 006929D0 here: nothing): the grid comes or goes.</summary>
    public virtual void ToggleGrid() { }

    /// <summary>vt+0x20(held) (RET 4; 006929F0 here: nothing): back to where the player is. The window (007C8490) says whether a key of the mask 0x70 of 00BE5F34 is held.</summary>
    public virtual void GoHome(bool held) { }

    /// <summary>vt+0x24 (RET 4; 00692A10 here: nothing): all there is, or what the player knows.</summary>
    public virtual void ToggleShowsAll() { }

    /// <summary>00693020 (thunk 0040A858; raw): the mouse is in the picture.</summary>
    protected bool IsMouseInside => Gadget38 is { Inside49: true };

    private static bool Refuse(uint message, int line)
    {
        EnbRetailReport.ReportFailIfTriggered(message, MapFile, line);
        return false;
    }
}
