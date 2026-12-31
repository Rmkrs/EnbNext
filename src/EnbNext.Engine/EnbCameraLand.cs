using System.Numerics;
using EnbNext.Rendering;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>State 5: the ship flies down to a planet (camctrl_land.cpp, 0x18 bytes, vtable 00B04D4C, 00793920). In 4 seconds the ship goes in a bow round it, out of a camera that turns slowly; then the
/// server is asked.</summary>
public sealed unsafe class EnbCameraLand(EnbCameraManager manager) : EnbCameraController(manager)
{
    private const uint File = 0x00B9E374, NoTargetText = 0x00B98A00, NoShipText = 0x00B91268;
    private const uint Duration = 4000;
    private const int Effect = 0x16A;
    private const float Rate = 0.000019999999494757503f;      // 00B04D30

    private readonly EnbCameraSpin _spin = new(manager.Client);     // +0xC
    private uint _start;                // +0x10
    private uint _effect;               // +0x14

    /// <summary>vt+4 00793A90</summary>
    public override void Start()
    {
        Place();
        _start = Client.FrameTime;
        _effect = StartEffect(Effect, Duration, File, 0x44, 0x4A);
    }

    /// <summary>vt+0x14 007939C0</summary>
    public override bool RunsEngine => true;

    /// <summary>vt+8 00793BC0</summary>
    public override void Update(ref Vector3 place, ref Quaternion turn, ref int mode, ref uint seen)
    {
        _spin.Compute(ref place, ref turn);
        if (Since(_start) > Duration) Manager.QueueEvent(9);
        mode = 2;
    }

    /// <summary>vt+0xC 00793C40</summary>
    public override void Stop()
    {
        _spin.Stop();
        if (Client.GetPlayerObject() is not { } ship)
        {
            EnbRetailReport.ReportFailIfTriggered(NoShipText, File, 0x61);
            return;
        }

        TakeBackState(ship);
        Client.FindLiveEffectById(_effect)?.MarkTreeForRemoval();
    }

    // 00793CE0
    private void Place()
    {
        if (Client.FindClientObjectByObjectId(Client.LandingTargetId13B8) is not { } planet)
        {
            EnbRetailReport.ReportFailIfTriggered(NoTargetText, File, 0x74);
            return;
        }

        if (Client.GetPlayerObject() is not { } ship)
        {
            EnbRetailReport.ReportFailIfTriggered(NoShipText, File, 0x78);
            return;
        }

        var way = EnbRetailSpaceLandingConstruction.Evaluate(ship.GetPosition(), planet.GetPosition(), planet.Radius, Manager.Random.Next(0, 1) != 0);
        _spin.Transform = EnbRetailViewCamera.BetweenPoints(way.Camera, way.CameraTarget);
        _spin.Rate = Manager.Random.Next(0, 1) != 0 ? Rate : -Rate;
        _spin.Axis = 2;
        _spin.Start();

        uint now = Client.FrameTime;
        var state = EnbSplinePositionState.New(now, unchecked(now + Duration), Vector3.UnitZ, way.Direction, ship.PositionState);
        var (first, last) = EnbRetailSpaceLandingConstruction.Tangents(way.Direction, way.Turn);
        state->Spline->AddKey(way.Start, 0f);
        state->Spline->SetTangents(0, first, first);
        state->Spline->AddKey(way.End, 1f);
        state->Spline->SetTangents(1, last, last);
        ship.PositionState = &state->Base;
    }
}

/// <summary>State 7: the ship comes down on land (camctrl_pland.cpp, 0x18 bytes, vtable 00B04EA8, 007946D0), the way that landingpattern.ini says, to where the server has put it.</summary>
public sealed unsafe class EnbCameraPlanetLand(EnbCameraManager manager) : EnbCameraController(manager)
{
    private const uint File = 0x00B9E3B8, NoShipText = 0x00B91268, NoLandText = 0x00B9E434, NoFieldText = 0x00B9E430;
    private const uint Duration = 4000;
    private const int Effect = 0x16A;
    private const float Around = 500f, AboveGround = 100f;      // 00B04E8C, 00AEA214

    private readonly EnbCameraLook _look = new(manager.Client);     // +0xC
    private uint _start;                // +0x10
    private uint _effect;               // +0x14

    /// <summary>vt+4 00794840</summary>
    public override void Start()
    {
        Place();
        _start = Client.FrameTime;
        _effect = StartEffect(Effect, Duration, File, 0x47, 0x4D);
    }

    /// <summary>vt+0x14 00794770</summary>
    public override bool RunsEngine => true;

    /// <summary>vt+8 00794970</summary>
    public override void Update(ref Vector3 place, ref Quaternion turn, ref int mode, ref uint seen)
    {
        _look.Compute(ref place, ref turn);
        if (Since(_start) > Duration) Manager.QueueEvent(14);
        mode = 2;
    }

    /// <summary>vt+0xC 007949F0</summary>
    public override void Stop()
    {
        _look.Stop();
        if (Client.GetPlayerObject() is not { } ship)
        {
            EnbRetailReport.ReportFailIfTriggered(NoShipText, File, 0x64);
            return;
        }

        TakeBackState(ship);
        Client.FindLiveEffectById(_effect)?.MarkTreeForRemoval();
    }

    // 00794A90. The number of the pattern (00B9E3B0) is -1 and nobody writes it, so it is the section "-1", and without one "Default".
    private void Place()
    {
        if (Client.GetPlayerObject() is not { } ship)
        {
            EnbRetailReport.ReportFailIfTriggered(NoShipText, File, 0x77);
            return;
        }

        if (Client.MainView1354?.Land is not { } land)
        {
            EnbRetailReport.ReportFailIfTriggered(NoLandText, File, 0x7A);
            return;
        }

        if (land.HeightField is not { } field)
        {
            EnbRetailReport.ReportFailIfTriggered(NoFieldText, File, 0x7D);
            return;
        }

        using var ini = new EnbIniClass();
        ini.LoadFile(EnbClientGameObject.Files!, "landingpattern.ini");
        ReadOnlySpan<byte> name = ini.FindSection("-1"u8) is null ? "Default"u8 : "-1"u8;
        var from = new Vector3(ini.GetFloat(name, "SX"u8, -1000f), ini.GetFloat(name, "SY"u8, -1000f), ini.GetFloat(name, "SZ"u8, 5000f));
        var up = new Vector3(ini.GetFloat(name, "UX"u8, 0f), ini.GetFloat(name, "UY"u8, 0f), ini.GetFloat(name, "UZ"u8, 1f));
        float forward = ini.GetFloat(name, "SpeedForward"u8, 100f), down = ini.GetFloat(name, "SpeedDown"u8, 100f);
        var way = EnbRetailLandingConstruction.Evaluate(EnbCameraModule.Numeric(ship.GetTransform28(false)), from, forward, down);

        var place = new Vector3(Manager.Random.Centered(Around, way.End.X), Manager.Random.Centered(Around, way.End.Y), Manager.Random.Centered(Around, way.End.Z));
        float least = field.HeightAt(place.X, place.Y) + AboveGround;
        if (place.Z < least) place.Z = least;
        _look.Place = place;
        _look.ObjectId = Client.PlayerObjectId;
        _look.Start();

        uint now = Client.FrameTime;
        var state = EnbSplinePositionState.New(now, unchecked(now + Duration), up, way.FinalUp, ship.PositionState);
        state->Spline->AddKey(way.Start, 0f);
        state->Spline->SetTangents(0, way.StartTangent, way.StartTangent);
        state->Spline->AddKey(way.End, 1f);
        state->Spline->SetTangents(1, way.EndTangent, way.EndTangent);
        ship.PositionState = &state->Base;
    }
}
