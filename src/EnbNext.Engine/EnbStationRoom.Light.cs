using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

// Where the player stands when he comes in, his ship, and the lights of the room.
public sealed unsafe partial class EnbStationRoom
{
    /// <summary>+0xD0: what the server hears of the player (0063E2B0): 0x40 he is put somewhere, 0 he came in.</summary>
    public int DoingD0 { get; private set; }

    /// <summary>+0x1B4: so many seconds until the server hears again where he is, while he moves (0063FF80).</summary>
    public float Seconds1B4 { get; internal set; } = -1f;

    /// <summary>+0x1EC: where he was put.</summary>
    public Vector3 Placed1EC { get; private set; }

    /// <summary>+0x214 to +0x21A: the keys that he holds; the first four and +0x1B3 come with him through a door.</summary>
    public bool Key214, Key215, Key216, Key217, Key218, Key219, Key21A;

    /// <summary>+0x204: the lights of the room, each with the reference it was made with. (A managed list as every one of render objects; it is filled when the room opens.)</summary>
    private readonly List<EnbLightClass> _lights204 = [];
    public IReadOnlyList<EnbLightClass> Lights204 => _lights204;

    // EnbStationRoom.Doors.cs, EnbStationRoom.Names.cs.
    partial void TellWhere();
    partial void PutOnFloor(EnbClientAvatarObject person);

    // 006367D9..00636814.
    partial void ComeIn(string camera)
    {
        PutPlayer(camera, true, true);
        if (PlayerCC?.Person04 is { } person) ViewB0.PutCamera(person.GetCameraPlace());
    }

    // 0063C0AF..0063C182 and 00643666..00643716: another person for the player, as the client has him now. One it does not have is none; retail goes on without looking.
    private EnbClientAvatarObject? TakePlayerAnew()
    {
        var player = PlayerCC!;
        player.Person04!.RemoveFromScene();
        player.Person04.ReleaseRef();
        player.Person04 = null;
        var sclient = Client40!.GetSClient()!;
        return player.Person04 = sclient.TakeAvatar(sclient.PlayerId112C);
    }

    /// <summary>0063C080(camera bone, at once, comes in) (RET 0xC): the player comes through a door: he stands at its camera, relative when he comes in, and the camera goes to him, at once or within a second. The server hears of it, but not while a window is open.</summary>
    public void PutPlayer(string bone, bool atOnce, bool comesIn)
    {
        if (PlayerCC?.Person04 is null || TakePlayerAnew() is not { } person) return;
        AddToScene(person);
        ViewB0.PlaceAtBone(person, bone, comesIn);
        if (atOnce) ViewB0.PutCamera(person.GetCameraPlace());
        else ViewB0.MoveCamera(person.GetCameraPlace(), 1, true);
        BeginToWalk(person);
        if (!comesIn) Tell(0x40);
        else if (!ViewB0.HasWindow) Tell(0);
        Seconds1B4 = 0f;
    }

    /// <summary>0063BDB0(place) (RET 4): the player stands at a place, and the camera goes to him within a second.</summary>
    public void PutPlayer(in EnbMatrix3D place)
    {
        if (PlayerCC?.Person04 is not { } person) return;
        person.RemoveFromScene();
        AddToScene(person);
        ViewB0.PlaceAt(person, in place, false);
        ViewB0.MoveCamera(person.GetCameraPlace(), 1, true);
        BeginToWalk(person);
        Tell(0x40);
        Seconds1B4 = 0f;
    }

    private void Tell(int doing)
    {
        DoingD0 = doing;
        TellWhere();
    }

    // 0063C215..0063C374 and 0063BE6B..0063BFC5, the same: he can walk, and goes on as he came.
    private void BeginToWalk(EnbClientAvatarObject person)
    {
        person.SetF204(1);
        (person.F230, person.F36C) = (0, 1);
        person.SetShadow(true);
        person.F2BC?.SetLodBias(100f);
        person.StopAll();
        PutOnFloor(person);
        person.StopAll();
        Key214 = Key215 = Key216 = Key217 = Key218 = Key219 = Key21A = Byte1B3 = false;
        OwnWalk?.TakeKeys();
        if (EnbInputHandlers.KeyboardQuery(2, 0)) Key21A = true;
        (Key214, Key215, Key216, Key217, Byte1B3) = ViewB0.Walk1EC;
        if (Byte1B3) person.WalkForward(false);
        Placed1EC = new Vector3(person.F330[3], person.F330[7], person.F330[11]);
    }

    // 006435E0 (RET): he looks otherwise now, and stands where he stood. Without a person there is nobody to change; retail does not ask.
    partial void ShowPlayerAnewHere()
    {
        if (PlayerCC?.Person04 is not { } before) return;
        before.ValidateTransform();
        var place = before.Transform;
        TakePlayerAnew();
        PutPlayer(in place);
    }

    /// <summary>00640360, for the frame of the room (20f): the player's ship stands where the room has its bone "ship"; when it has another model (<see cref="Byte18C"/>), the new one takes the place of the old one, the list being closed meanwhile.</summary>
    public void StepShip()
    {
        if (!Byte18C)
        {
            Ship184?.SetTransform(Mesh84.Model1C!.GetBoneTransform("ship"));        // 00B7EFA4
            return;
        }

        CloseMesh();
        if (Ship180 is { } old)
        {
            Gadgets64.Remove(old);
            EnbGadget.Destroy(old);
            Ship180 = null;
        }

        LetGo(Ship184);
        Ship184 = null;
        if (Client40!.GetPlayerObject()?.RenderObject is { } ship)
        {
            ship.AddRef();
            Ship184 = ship;
            EnbClientAvatarObject.SetLowestLod(ship);       // 00496DB0; only this, where LoadShip makes its materials its own as well
            ship.SetLodBias(100f);
            var place = Mesh84.Model1C!.GetBoneTransform("ship");
            AddToScene(ship);
            ship.SetTransform(in place);
            EnbShipUtils.PlayAnimation(ship, 1, 1f);
            AddShipGadget(ship, 0xDAA, false);
        }

        OpenMesh();
        Byte18C = false;
    }

    // 00640810, in its order: a light for each bone "D_LIGHT%02d" (00B8B6F4) of the model. A room without any has one of its own over the middle, and keeps the light of all of the room before.
    partial void LightPeople()
    {
        var info = InfoB4;
        int look = Has(info, 7) ? 3 : Has(info, 6) ? 2 : 1;
        ForgetLights();
        var scene = ViewB0.Scene70!;
        var model = Mesh84.Model1C!;
        for (int i = 0; ; i++)
        {
            string bone = $"D_LIGHT{i:00}";
            if (model.GetBoneIndex(bone) == 0) break;
            var place = model.GetBoneTransform(bone);
            var light = EnbStarbaseLights.MakeLight(Whose, RoomAC, look, i);
            light.SetTransform(in place);
            scene.AddRenderObject(light);
            _lights204.Add(light);
        }

        if (_lights204.Count != 0)
        {
            scene.SetObjectAmbient(EnbStarbaseLights.GetAmbient(Whose, RoomAC, look));
            scene.SetFillIntensity(EnbStarbaseLights.GetFill(Whose, RoomAC, look));
            return;
        }

        // Not as in retail: that one is counted once more there (00640B8B) and never freed.
        var own = new EnbLightClass(0) { Intensity = 1f, AttenuationStart = 0f, AttenuationEnd = 500f, Ambient = Vector3.Zero, Specular = Vector3.Zero, Diffuse = new Vector3(0.8f, 0.6f, 0.4f) };
        own.SetForceVisible(true);
        var over = EnbMatrix3D.Identity;
        (over.M14, over.M24, over.M34) = (100f, 50f, 10f);
        own.SetTransform(in over);
        scene.AddRenderObject(own);
        _lights204.Add(own);
        scene.SetFillIntensity(0.7f);
    }

    // 00640890..006408CE, and what Close does with +0x204.
    private void ForgetLights()
    {
        foreach (var light in _lights204) LetGo(light);
        _lights204.Clear();
    }
}
