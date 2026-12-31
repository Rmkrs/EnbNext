using System.Numerics;
using EnbNext.Rendering;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>State 10: the ship shows an emote (camctrl_emote.cpp, 0x10 bytes, vtable 00B04BEC, 007930E0). The camera stays where it is, at least four sizes of a ship away, and looks at it.</summary>
public sealed class EnbCameraEmote(EnbCameraManager manager) : EnbCameraController(manager)
{
    private const float Least = 300f;       // 75 * 4

    private readonly EnbCameraLook _look = new(manager.Client);     // +0xC

    /// <summary>vt+4 007932A0</summary>
    public override void Start()
    {
        if (Client.GetPlayerObject() is not { } ship)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B91268, 0x00B9E2D8, 0x3E);
            return;
        }

        _look.Place = Away(Manager.Place, ship.GetPosition());
        _look.ObjectId = Client.PlayerObjectId;
        _look.Start();
    }

    /// <summary>vt+8 00793250</summary>
    public override void Update(ref Vector3 place, ref Quaternion turn, ref int mode, ref uint seen)
    {
        _look.Compute(ref place, ref turn);
        mode = 1;
    }

    /// <summary>vt+0xC 00793280</summary>
    public override void Stop() => _look.Stop();

    // 007932A0: nearer than 300 it is moved away to 300.
    private static Vector3 Away(Vector3 camera, Vector3 ship)
    {
        float x = ship.X - camera.X, y = ship.Y - camera.Y, z = ship.Z - camera.Z, square = (z * z + y * y) + x * x;
        if (!(square < Least * Least)) return camera;
        EnbCameraModule.Normalize(ref x, ref y, ref z, square);
        return new Vector3(ship.X - x * Least, ship.Y - y * Least, ship.Z - z * Least);
    }
}
