using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The radar in the gutter (gutter_radar.cpp 00B9EDD4, 0x24 bytes; +0x84 of the main view, made and freed by it): where each object is in the picture, or at which place of its edge when it is outside,
/// with the corners round the target and round what is under the mouse. The radar system goes through the objects and gives it each one. 007B7000 is reached by nothing.</summary>
public sealed class EnbGutterRadar
{
    private const uint File = 0x00B9EDD4;

    /// <summary>00B06158 and 00B06154: how far the picture goes from its middle.</summary>
    private const float HalfWidth = 0.4906249940395355f, HalfHeight = 0.48750001192092896f;

    /// <summary>+0: the client.</summary>
    private readonly EnbSClient _client00;
    /// <summary>+4, counted: the scene of the interface.</summary>
    private readonly IEnbSceneClass _scene04;
    /// <summary>+8: round the target. +0xC: round what is under the mouse, with the distance.</summary>
    internal readonly EnbTargetReticle Target08, Mouse0C;

    /// <summary>+0x10..+0x18: where the object is that was asked for last, 0..1 of the picture, and how far behind the camera's plane.</summary>
    internal Vector3 Place10 { get; private set; }
    /// <summary>+0x1C: how large it is there.</summary>
    internal float Size1C { get; private set; }

    /// <summary>+0x20: what looks for the object under the mouse in this frame, or none.</summary>
    private EnbStarMapHoverResolver? _mouse20;

    /// <summary>g_OptionsManager (00BE8B38), of which three numbers are asked; none: an icon is never smaller.</summary>
    public IEnbMainViewOptions? Options;

    /// <summary>007B6BD0(client, scene) (RET 8; raw).</summary>
    public EnbGutterRadar(EnbSClient client, IEnbSceneClass scene)
    {
        _client00 = client;
        _scene04 = scene;
        scene.AddRef();
        Target08 = new EnbTargetReticle(client, scene, 0x1C, false);
        Mouse0C = new EnbTargetReticle(client, scene, 0x1A, true);
    }

    /// <summary>007B6D80.</summary>
    public void Destroy()
    {
        Target08.Destroy();
        Mouse0C.Destroy();
        _scene04.ReleaseRef();
    }

    /// <summary>InitializeGutterRadar 007B6E40(target, under the mouse, mouse) (RET 0xC; raw), before the objects of a frame: whom the corners are round; <paramref name="mouse"/> looks for the next one under
    /// the mouse, within 6 points of 640 x 480 round an icon, or none is looked for. Reported: no main view ("!_Client-&gt;MainView" 00B9E60C, line 0x65), no mouse (0x66); that the last frame did not end is asserted
    /// (00B9EDB0, line 0x68).</summary>
    public void Begin(EnbClientGameObject? target, EnbClientGameObject? underMouse, EnbStarMapHoverResolver? mouse)
    {
        if (_client00.MainView1354 is not { } view)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9E60C, File, 0x65);
            return;
        }
        if (_client00.Mouse is not { } pointer)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9EDC0, File, 0x66);
            return;
        }
        if (_mouse20 is not null) EnbRetailReport.ReportAssertionFailure(0x00B9EDB0, File, 0x68);
        _mouse20 = mouse;
        mouse?.Begin(pointer.Place14, 0.01875f, 0.025f, view.GetCamera());
        Target08.SetObject(target);
        Mouse0C.SetObject(underMouse);
    }

    /// <summary>GutterRadarViewUpdateObjectPresentation 007B7040(cache) (RET 4; raw): the object of the cache shown in the gutter; its corners when it has any; and whether the mouse is on it. No object is
    /// reported (by the cache, and "!gdata" 00B9676C, line 0x89).</summary>
    public void Show(in EnbRadarSystemDataCache cache)
    {
        if (cache.GetGutterData(true) is not { } gutter)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9676C, File, 0x89);
            return;
        }
        var obj = gutter.GetGameObject()!;
        var world = obj.GetPosition();
        float radius = obj.GetDistanceRadius();
        bool inPicture = Find(world, radius);
        if (!inPicture && _client00.OwnLabels is { IsStripHidden: true })
        {
            Hide(obj);
            return;
        }
        float scale = GetScale(world, radius);
        var place = new Vector2(Place10.X, Place10.Y);
        float away = gutter.Place(place, Size1C, inPicture, _scene04, scale);
        if (obj == Target08.Object40) Target08.Place(place, Size1C);
        else if (obj == Mouse0C.Object40) Mouse0C.Place(place, Size1C);
        _mouse20?.ConsiderMarker(gutter, Place10, Size1C, away);
        gutter.StepArrows(place, Size1C);
    }

    /// <summary>Not in the original client: nothing of that object is shown in this frame, nor found by the mouse.</summary>
    internal void Hide(EnbClientGameObject obj)
    {
        EnbGutterData.FindOrCreate(obj, false)?.RemoveFromScene();
        if (obj == Target08.Object40) Target08.Hide();
        if (obj == Mouse0C.Object40) Mouse0C.Hide();
    }

    /// <summary>RadarViewFinalizeObjectRefresh 007B71B0: the frame ends.</summary>
    public void End() => _mouse20 = null;

    /// <summary>007B71D0(place, radius) (RET 8; raw): <see cref="Place10"/> and <see cref="Size1C"/>; whether it is in the picture, which ends a little before the screen does. What is outside goes to the edge,
    /// on the way from the middle to it; what is behind the camera too. As far as it lies outside it counts as smaller, by its size less 0.0125 at most; retail measures that from 0 and 1 though its
    /// middle is 0, so whatever is to the left of the middle or above it counts by its distance from there.</summary>
    internal bool Find(Vector3 place, float radius)
    {
        var camera = _client00.MainView1354!.GetCamera()!;
        camera.GetProjectionBounds(out var least, out var most);
        float width = most.X - least.X, height = most.Y - least.Y;
        float across = 1f / width, down = 1f / height;
        var seen = camera.TransformToViewSpace(place);
        float far = MathF.Abs(seen.Z) > 0.0001f ? seen.Z : 0.0001f;
        float inverse = 1f / far;
        float x = -(float)(seen.X * inverse) * across, y = (float)(seen.Y * inverse) * down;
        bool inside = MathF.Abs(x) < HalfWidth && MathF.Abs(y) < HalfHeight && far < 0f;
        float edgeX = x, edgeY = y;
        if (!inside)
        {
            if (MathF.Abs(x) > MathF.Abs(y))
            {
                edgeY = (float)((float)((float)((float)((float)(far * -HalfWidth) * width) * seen.Y) / MathF.Abs(seen.X)) * inverse) * down;
                edgeX = seen.X > 0f ? HalfWidth : -HalfWidth;
            }
            else
            {
                edgeX = -(float)((float)((float)((float)(-(float)(far * HalfHeight) * height) * seen.X) / MathF.Abs(seen.Y)) * inverse) * across;
                edgeY = seen.Y > 0f ? -HalfHeight : HalfHeight;
            }
        }
        Place10 = new Vector3(edgeX + 0.5f, edgeY + 0.5f, far);
        float size = MathF.Abs((float)(-(float)((float)(seen.X + radius) * inverse) * across) - x);
        Size1C = size;
        if (inside) return true;
        float outX = !(x >= 0f) ? -x : x > 1f ? x - 1f : 0f, outY = !(y >= 0f) ? -y : y > 1f ? y - 1f : 0f;
        float outside = outY > outX ? outY : outX, all = size - 0.0125f;
        if (!(outside < all)) outside = all;
        if (outside > 0f) Size1C = size - outside;
        return false;
    }

    /// <summary>007B75E0(place, radius) (RET 8): how large the icon is by its distance from the camera, 1 up to "Gutter_Icon_Min_Distance", "Gutter_Icon_Min_Scale" from "Gutter_Icon_Max_Distance" on. 1 when the three
    /// options make no sense.</summary>
    private float GetScale(Vector3 place, float radius)
    {
        if (Options is not { } options) return 1f;
        float near = options.GetFloat("Gutter_Icon_Min_Distance"), far = options.GetFloat("Gutter_Icon_Max_Distance"), least = options.GetFloat("Gutter_Icon_Min_Scale");
        if (!(least >= 0f) || !(near > 0f) || !(far > 0f) || !(far > near) || _client00.MainView1354?.GetCamera() is not { } camera) return 1f;
        camera.ValidateTransform();
        float distance = EnbClientDistance.BetweenSurfaces(new Vector3(camera.Transform.M14, camera.Transform.M24, camera.Transform.M34), 1f, place, radius);
        if (distance < near) return 1f;
        if (distance > far) return least;
        return 1f - (float)((float)(1f - least) * (float)((float)(distance - near) / (float)(far - near)));
    }
}
