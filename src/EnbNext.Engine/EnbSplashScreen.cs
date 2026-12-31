using System.Globalization;
using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The picture while the client starts, and behind a new session (0x10 bytes, 006A9B60, 006A9DB0, 006A9E40): one model in a scene of its own, drawn twice, for both pictures of the screen. A managed object, for it holds counted ones; it is made and gone within one step. Left out: the picture
/// of the trial version (2, "demo_esrb01" over the first).</summary>
public sealed class EnbSplashScreen
{
    /// <summary>+0, +4, +8.</summary>
    private EnbCameraClass? _camera00;
    private EnbSimpleSceneClass? _scene04;
    private EnbRenderObjClass? _model08;
    internal EnbRenderObjClass? Model08 => _model08;

    /// <summary>The model for the day, one of seven (00B91808), and the one behind a session (00B91818).</summary>
    public static string ModelAt(long epochSeconds) => string.Create(CultureInfo.InvariantCulture, $"install{(int)epochSeconds % 7:00}a");
    private const string SessionModel = "starmap00a";

    /// <summary>006A9B60(kind) (RET 4), in its order: 0 the start, 1 a session.</summary>
    public EnbSplashScreen(bool session, long epochSeconds)
    {
        string name = session ? SessionModel : ModelAt(epochSeconds);
        _scene04 = new EnbSimpleSceneClass();
        _scene04.SetAmbient(new Vector3(0.33f));
        _camera00 = new EnbCameraClass();
        _camera00.SetProjectionBounds(new Vector2(-0.5f, -0.375f), new Vector2(0.5f, 0.375f));
        _camera00.SetPosition(new Vector3(0f, 0f, 640f));
        _camera00.SetClipPlanes(0.1f, 5000f);
        EnbW3DAssetManager.Instance!.AutoLoad = true;
        _model08 = EnbW3DAssetManager.Instance.CreateRenderObj(name);
        if (_model08 is not null) _scene04.AddRenderObject(_model08);
    }

    /// <summary>006A9E40.</summary>
    public void Render()
    {
        if (_model08 is null) return;
        for (int i = 0; i < 2; i++)
        {
            EnbWW3D.BeginRender(true, true, Vector3.Zero, null);
            _scene04!.CheckVisibility(_camera00!);
            EnbWW3D.RenderScene(_scene04, _camera00!, false, false, Vector3.Zero);
            EnbWW3D.EndRender(true);
        }
    }

    /// <summary>006A9DB0: the scene lets go of the model with its list.</summary>
    public void Release()
    {
        _scene04?.ReleaseRef();
        _scene04 = null;
        _camera00?.ReleaseRef();
        _camera00 = null;
        _model08?.ReleaseRef();
        _model08 = null;
    }

    /// <summary>Made, drawn, gone, as RunClient (00527285..005272A3) and the login (0076A137..0076A15F) do.</summary>
    public static void Show(bool session)
    {
        var splash = new EnbSplashScreen(session, DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        splash.Render();
        splash.Release();
    }
}
