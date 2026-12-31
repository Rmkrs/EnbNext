using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

public sealed unsafe partial class EnbGalaxyMapPip
{
    /// <summary>Not in the original client: what a left click on a sector does in the place of the camera's way there; null: as in retail.</summary>
    internal Action<uint>? ChoosesSector;

    /// <summary>Not in the original client: open in a window of the Modern UI, without one of the client's: that window draws the scene and has the mouse, and <see cref="EnbMapPip.PlaceOwn"/> says where it lies.</summary>
    internal void OpenOwn()
    {
        if (Active40) return;
        Gadget38 ??= MakeGadget();
        Camera0C!.SetClipPlanes(0.01f, 1000f);
        MakeBackground();
        Active40 = true;
        Gadget38.SetEnabled(true);
        Map54!.NamesSystems = true;
        Map54.Step(false);
        Map54.Open(Scene08, Camera0C);
        GoToSystem(true);
    }

    /// <summary>Closed again; the galaxy stays made for the next time.</summary>
    internal void CloseOwn()
    {
        if (!Active40 || Window3C is not null) return;
        Gadget38!.SetEnabled(false);
        Map54!.Close();
        Active40 = false;
    }

    /// <summary>Not in the original client: the camera goes to that place, and stays as far away and looks the same way.</summary>
    internal void GlideTo(Vector3 place)
    {
        FromD0 = To94 = Focus58;
        (To94.Place00.M14, To94.Place00.M24, To94.Place00.M34) = (place.X, place.Y, place.Z);
        Gone10C = 0f;
        Pace110 = Pace;
    }

    /// <summary>Not in the original client: where a system (its middle) or a sector is in the galaxy; null: it is not on the map.</summary>
    internal Vector3? FindPlace(uint id, bool isSystem)
    {
        if (isSystem) return EnbGalaxyMapSectorPart.Find(Map54!.Systems2C, id, out var system) && system!.RenderObject is { } element ? element.GetBoundingSphere().Center : null;
        return EnbGalaxyMapSectorPart.Find(Map54!.Sectors44, id, out var sector) && sector!.RenderObject is { } icon ? EnbGalaxyLineRenderObj.PlaceOf(icon) : null;
    }

    /// <summary>Not in the original client: where that is in the picture, 0 to 1 from its top left; null: behind the camera.</summary>
    internal Vector2? PlaceInPicture(Vector3 place) => Camera0C!.ProjectWorld(out var at, place) == 2 ? null : new((at.X + 1f) * 0.5f, (1f - at.Y) * 0.5f);
}
