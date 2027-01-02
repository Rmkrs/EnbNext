using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

// The bridge in each frame, and how it turns to a window (bridge_int.cpp). Products and sums are single, as the x87 of the client is set; a sine or cosine that stays on its stack is a double here.
public sealed partial class EnbClientBridge
{
    private const int TurnsLeft = 0x40000, TurnsRight = 0x40001, Rests = 0x60000;
    // The first two are shares for each picture in the original client. Here they are those of a picture at 60 a second, whatever there are.
    private const float Picture = 1000f / 60;
    private const float Fades = 0.85f, Follows = 0.2f, TurnRateScale = 50f;                                                 // 00AEEA98, 00AEEA94, 00AEEA40

    /// <summary>+0x58: where the eye stands beside the bone of the camera (<see cref="Shake"/>).</summary>
    public Vector3 EyeOffset58;

    /// <summary>0053B670(offset) (thunk 0040CD88, RET 4; raw), by the shake of the interface (<see cref="EnbCameraEffects.Step"/>): while the bridge is shown its eye is moved with it, four times as far (00B78D68), and the person is hit.</summary>
    public void Shake(Vector3 offset)
    {
        if (Held14 is null) return;
        EyeOffset58 = new Vector3(4f * offset.X, 4f * offset.Y, 0f);
        if (offset.X != 0f || offset.Y != 0f) PlayGesture(0x30000, 1f, 0, -1);
    }
    // So long ago the head was turned last, in milliseconds.
    private float _still;

    /// <summary>+0x64: how the ship turns, smoothed: the bridge leans with +0x68 and +0x6C.</summary>
    public Vector3 Turn64;

    /// <summary>00B78CE8: the animation from a place of the camera (the row) to another (the column) behind the name of the bridge, and whether it runs backwards.</summary>
    private static readonly (string? Name, byte Back)[] s_ways =
    [
        (null, 0), ("-ml", 1), ("-mr", 1), ("-mf", 1),
        ("-ml", 0), (null, 0), ("-rl", 0), ("-lf", 1),
        ("-mr", 0), ("-rl", 1), (null, 0), ("-rf", 1),
        ("-mf", 0), ("-lf", 0), ("-rf", 0), (null, 0),
    ];

    /// <summary>0053BD40(camera) (RET 4; raw), once a frame while the bridge is shown: its model at the chair, one step of its animations and of the person; the eye is the bone of the camera, turned by where the player looks
    /// (only from the main place), and the view's camera is moved by it; then the model leans with the ship. Reported: no camera (line 0x13B), no model (0x13E), no ship (0x14C). (No client, line 0x194, cannot be.)</summary>
    public unsafe void Step(EnbCameraClass? camera)
    {
        if (camera is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B78CB0, BridgeFile, 0x13B);
            return;
        }
        if (Mesh8?.Model1C is not { } model)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B78DE4, BridgeFile, 0x13E);
            return;
        }
        model.SetTransform(in ChairTransform);
        model.Bits |= EnbRenderObjBits.ForceVisible;
        Mesh8.Step();
        StepPerson();
        if ((Owner4 as IEnbInterfaceClient)?.GetObject1130() is not { } ship)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B78E78, BridgeFile, 0x14C);
            return;
        }

        ref var eye = ref Transform28;
        eye = model.GetBoneTransform(CameraBone24);
        if (CameraIndex18 == 0)
        {
            double sin = Math.Sin(Heading74);
            float cos = (float)Math.Cos(Heading74);
            TurnY(ref eye.M11, ref eye.M31, sin, cos);
            TurnY(ref eye.M12, ref eye.M32, sin, cos);
            TurnY(ref eye.M13, ref eye.M33, sin, cos);
            TurnY(ref eye.M14, ref eye.M34, sin, cos);
            sin = Math.Sin(Tilt70);
            cos = (float)Math.Cos(Tilt70);
            TurnX(ref eye.M21, ref eye.M31, sin, cos);
            TurnX(ref eye.M22, ref eye.M32, sin, cos);
            TurnX(ref eye.M23, ref eye.M33, sin, cos);
            TurnX(ref eye.M24, ref eye.M34, sin, cos);
        }
        var off = EyeOffset58;
        eye.M14 = ((float)(eye.M12 * off.Y) + (float)(eye.M13 * off.Z)) + (float)(off.X * eye.M11) + eye.M14;
        eye.M24 = ((float)(eye.M22 * off.Y) + (float)(eye.M21 * off.X)) + (float)(eye.M23 * off.Z) + eye.M24;
        eye.M34 = ((float)(eye.M32 * off.Y) + (float)(eye.M31 * off.X)) + (float)(eye.M33 * off.Z) + eye.M34;
        // Nobody has turned the head for longer than such a picture: it goes back. A slow hand does not move the mouse in every one of many pictures.
        float time = MathF.Min(EnbCameraModule.Elapsed, 3 * Picture); // behind a picture that took long it goes on and does not jump
        if (Byte78 != 0) (Byte78, _still) = (0, 0f);
        else if (_still + time is var still && still > Picture)
        {
            float part = MathF.Pow(Fades, (still - MathF.Max(_still, Picture)) / Picture);
            Heading74 *= part;
            Tilt70 *= part;
            _still = still;
        }
        else _still = still;

        camera.ValidateTransform();
        var seen = EnbMatrix3D.MultiplyTransform(in camera.Transform, in eye);
        camera.SetTransform(in seen);

        Vector3 rate;
        ship.PositionState->Vt->GetTurnRate(ship.PositionState, &rate, Owner4.Time10BC);
        rate = CameraIndex18 == 0 ? new Vector3(rate.X * TurnRateScale, rate.Y * TurnRateScale, rate.Z * TurnRateScale) : default;
        float share = 1f - MathF.Pow(1f - Follows, time / Picture);
        Turn64 = new Vector3(Follow(Turn64.X, rate.X, share), Follow(Turn64.Y, rate.Y, share), Follow(Turn64.Z, rate.Z, share));
        var lean = LeanOf(Turn64);
        model.SetTransform(in lean);
        Ambient80.Update((int)Owner4.Time10BC);
    }

    private static float Follow(float now, float to, float share) => (float)((float)(to - now) * share) + now;

    // Two rows of a matrix turned before it: a = a cos + b sin, b = b cos - a sin; and the other way round.
    private static void TurnY(ref float a, ref float b, double sin, float cos) => (a, b) = ((float)(a * cos) + (float)(b * sin), (float)(b * cos) - (float)(a * sin));
    private static void TurnX(ref float a, ref float b, double sin, float cos) => (a, b) = ((float)(a * cos) - (float)(b * sin), (float)(a * sin) + (float)(b * cos));

    /// <summary>0053C153..0053C437 of it: about x by +0x68, about y by -(+0x6C), about z by +0x6C; then turned as the chair is (-90 degrees about its x, 90 about its z). At no place of its own.</summary>
    private static EnbMatrix3D LeanOf(Vector3 turn)
    {
        float c = (float)Math.Cos(turn.Y), s = (float)Math.Sin(turn.Y);
        var m = EnbMatrix3D.Identity;
        (m.M22, m.M23, m.M32, m.M33) = (c, 0f - s, s, c);
        c = (float)Math.Cos(-turn.Z);
        s = (float)Math.Sin(-turn.Z);
        (m.M11, m.M31) = (c, 0f - s);
        (m.M12, m.M32) = ((float)(s * m.M32), (float)(c * m.M32));
        (m.M13, m.M33) = ((float)(s * m.M33), (float)(c * m.M33));
        c = (float)Math.Cos(turn.Z);
        s = (float)Math.Sin(turn.Z);
        TurnX(ref m.M11, ref m.M21, s, c);
        TurnX(ref m.M12, ref m.M22, s, c);
        TurnX(ref m.M13, ref m.M23, s, c);
        double sin = Math.Sin(BitConverter.UInt64BitsToDouble(0xBFF921FB60000000)), cos = Math.Cos(BitConverter.UInt64BitsToDouble(0xBFF921FB60000000)); // 00AEEA70
        TurnColumns(ref m.M12, ref m.M13, sin, cos);
        TurnColumns(ref m.M22, ref m.M23, sin, cos);
        TurnColumns(ref m.M32, ref m.M33, sin, cos);
        sin = Math.Sin(BitConverter.UInt64BitsToDouble(0x3FF921FB60000000));                                                // 00AEEA60
        cos = Math.Cos(BitConverter.UInt64BitsToDouble(0x3FF921FB60000000));
        TurnColumns(ref m.M11, ref m.M12, sin, cos);
        TurnColumns(ref m.M21, ref m.M22, sin, cos);
        TurnColumns(ref m.M31, ref m.M32, sin, cos);
        return m;
    }

    private static void TurnColumns(ref float a, ref float b, double sin, double cos) => (a, b) = ((float)(b * sin) + (float)(a * cos), (float)(b * cos) - (float)(a * sin));

    /// <summary>0053CB40 (raw): the person moves (vt+0x1C4), and steers: with the ship's turn (+0x6C beyond 0.0001) the hands go to the left or the right, as far as it turns and pitches; without it they go back. A gesture that is over is none.
    /// (Without a person retail reads through a null.)</summary>
    private void StepPerson()
    {
        if (Avatar10 is not { } person) return;
        person.AnimateFrame();
        if (Field7C != Rests && !person.HasAnimationTime()) Field7C = Rests;
        int turns = Turn64.Z > 0.0001f ? TurnsLeft : Turn64.Z < -0.0001f || float.IsNaN(Turn64.Z) ? TurnsRight : 0;        // 00AE7840, 00AE785C
        if (turns == 0)
        {
            if (Field7C is TurnsLeft or TurnsRight) person.SetAnimationFrame(0f, 0);
            return;
        }
        if (Field7C != turns)
        {
            PlayGesture(turns, 0f, 2, -1);
            return;
        }
        float far = MathF.Abs(Turn64.Z) + (float)(Turn64.Y * 0.5f);                                                         // 00AE7930
        if (far < 0f) far = 0f;
        far *= 5.729577541351318f;                                                                                          // 00AEEAA4
        person.SetAnimationFrame(!(far >= 0f) ? 0f : far > 1f ? 1f : far, 2);
    }

    /// <summary>0053C670(place) (thunk, RET 4; raw): the camera goes to that place of the bridge (0 main, 1 left, 2 right, 3 front): with the animation between the two while the bridge is shown and the option \"Camera_Bridge\" is on, and is on its way
    /// (<see cref="CameraIndex1C"/>) until that is over (0053B500); else at once. False: it is there, or on its way to somewhere. No animation for it is reported (line 0x1A0), false. Without its model retail reads a list that is not there (005B8EE0); here it is reported as in the other way (line 0x1CE), and the camera is there at once.</summary>
    public bool TurnTo(int place)
    {
        if (CameraIndex1C != CameraIndex18 || CameraIndex18 == place) return false;
        if (Held14 is not null && Mesh8!.Model1C is not null && Options.GetBoolean("Camera_Bridge"))
        {
            var (way, back) = s_ways[CameraIndex18 + place * 4];
            if (way is null)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00B78E80, BridgeFile, 0x1A0);
                return false;
            }
            Mesh8.Field70 |= 1;
            Mesh8.QueueAnimation(0, place, $"{Name0C}.{Name0C}{way}", 0, 1, back, 0, -1);
            CameraIndex18 = place;
            return true;
        }
        CameraIndex18 = CameraIndex1C = place;
        if (Mesh8!.Model1C is not { } model) EnbRetailReport.ReportFailIfTriggered(0x00B78DE4, BridgeFile, 0x1CE);
        else CameraBone24 = model.GetBoneIndex(!Options.GetBoolean("Camera_Bridge") || Byte20 != 0 ? "cam_main" : CameraNames[place]!);
        return true;
    }
}
