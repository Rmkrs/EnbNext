using System.Numerics;
using EnbNext.Rendering;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>State 11: the ship is lost and waits for its rescue (camctrl_rescue.cpp, 0x10 bytes, vtable 00B04F5C, 007953B0). The camera stands before it on one side and turns slowly.</summary>
public sealed class EnbCameraRescue(EnbCameraManager manager) : EnbCameraController(manager)
{
    private const float Beside = 1.75f, Before = 0.5f, Rate = 0.000004999999873689376f;      // 00B04F3C, 00B04F40, 00B04F84 (00B04F80 with a minus)

    private readonly EnbCameraSpin _spin = new(manager.Client);     // +0xC

    /// <summary>vt+4 00795570</summary>
    public override void Start()
    {
        if (Client.GetPlayerObject() is not { } ship)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B91268, 0x00B9E440, 0x4B);
            return;
        }

        var m = ship.GetTransform28(true);
        float side = Manager.Random.Next(0, 1) != 0 ? -1f : 1f;
        float x = m.M11 * Before + m.M12 * Beside * side;
        float y = m.M21 * Before + m.M22 * Beside * side;
        float z = m.M31 * Before + m.M32 * Beside * side;
        var at = new Vector3(m.M14, m.M24, m.M34);
        _spin.Transform = EnbRetailViewCamera.BetweenPoints(new Vector3(x * ShipRadius + at.X, y * ShipRadius + at.Y, z * ShipRadius + at.Z), at);
        _spin.Rate = Manager.Random.Next(0, 1) != 0 ? Rate : -Rate;
        _spin.Axis = Manager.Random.Next(0, 2);
        _spin.Start();
    }

    /// <summary>vt+8 00795520</summary>
    public override void Update(ref Vector3 place, ref Quaternion turn, ref int mode, ref uint seen)
    {
        _spin.Compute(ref place, ref turn);
        mode = 1;
    }

    /// <summary>vt+0xC 00795550</summary>
    public override void Stop() => _spin.Stop();
}
