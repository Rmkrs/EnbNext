using System.Buffers.Binary;
using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

// The models, the lights and the people of the front end.
public sealed unsafe partial class EnbCharacterView
{
    // ---- the models ----

    /// <summary>0067AB20(model, its name) (RET 8; raw): in the place of the one before; one the files do not have is asserted (line 0x2B5). Models 1 and 2 show their finest parts; with 4 come its
    /// lights.</summary>
    public void SetModel(int model, string name)
    {
        DropModel(model);
        if (model == 2) EnbMeshModelClass.PriGradientFix = true;
        var made = EnbW3DAssetManager.Instance!.CreateRenderObj(name);
        Models1B8[model] = made;
        if (made is null) EnbRetailReport.ReportAssertionFailure(0x00B8DA40, File, 0x2B5);
        else
        {
            SceneOf(model).AddRenderObject(made);
            if (model is 1 or 2)
            {
                for (int i = 0; i < made.GetNumSubObjects(); i++)
                {
                    var part = made.GetSubObject(i)!;
                    part.SetLodLevel(part.GetLodCount() - 1);
                    part.ReleaseRef();
                }
            }
            else if (model == 4) SetNarratorLights();
        }
        EnbMeshModelClass.PriGradientFix = false;
    }

    private EnbSimpleSceneClass SceneOf(int model) => model switch
    {
        0 => View1C!.Scene,
        1 or 2 => Scene6C!,
        3 => Scene7C!,
        _ => Scene84!,
    };

    /// <summary>0067A9B0(model) (RET 4; raw): with its lights and its animation.</summary>
    public void DropModel(int model)
    {
        if (Models1B8[model] is not { } old) return;
        if (model is 1 or 2) DropLights(RoomLights3A8);
        else if (model == 4) DropLights(NarratorLights3B0);
        SceneOf(model).RemoveRenderObject(old);
        old.ReleaseRef();
        Models1B8[model] = null;
        StopPlay(model);
    }

    /// <summary>0067A250: the models that go with the screen.</summary>
    public void DropMarkedModels()
    {
        for (int i = 0; i < ModelCount; i++)
        {
            if (Marked1CC[i]) DropModel(i);
            Marked1CC[i] = false;
        }
    }

    /// <summary>0067ACE0(model) (RET 4): its animation is let go; the model stays as it stands.</summary>
    public void StopPlay(int model) => Let(ref Plays1D4[model].Animation);

    /// <summary>0067AD30(model, the animation's name) (RET 8; raw): it does not play yet; false when the files do not have it, and the one before stays.</summary>
    public bool SetPlay(int model, string name)
    {
        ref var play = ref Plays1D4[model];
        var found = EnbW3DAssetManager.Instance!.GetHAnim(name);
        if (found is not null)
        {
            play.Animation?.ReleaseRef();
            play.Animation = found;
        }
        play.Frame = -1f;
        play.Ended = false;
        return found is not null;
    }

    /// <summary>0067ADD0(model) (RET 4): round and round, counted by the model.</summary>
    public void PlayLooped(int model)
    {
        ref var play = ref Plays1D4[model];
        if (play.Animation is null) return;
        play.State = 1;
        Models1B8[model]?.SetAnimation(play.Animation, 0f, 1); // retail does not ask
    }

    /// <summary>0067AE20(model) and 0067AE60(model) (RET 4): once, from the start to the end or the other way.</summary>
    public void PlayOnce(int model, bool backwards)
    {
        ref var play = ref Plays1D4[model];
        if (play.Animation is null) return;
        play.State = 0;
        play.Backwards = backwards;
        play.Frame = 0f;
    }

    /// <summary>0067AEA0(model) (RET 4): it has come to its end since this was asked last.</summary>
    public bool TakeEnded(int model)
    {
        bool ended = Plays1D4[model].Ended;
        Plays1D4[model].Ended = false;
        return ended;
    }

    /// <summary>Next's own (<see cref="EnbNextLoginInterface"/>): called when the models have moved for a picture.</summary>
    public Action? AfterPlays { get; set; }

    /// <summary>0067AF70(seconds) (RET 4; raw): the second frame at once, then by the animation's rate to the last one.</summary>
    private void StepPlays(float time)
    {
        for (int i = 0; i < ModelCount; i++)
        {
            ref var play = ref Plays1D4[i];
            if (play.Animation is not { } animation || play.State != 0 || !(play.Frame >= 0f)) continue;
            float rate = animation.GetFrameRate();
            float last = animation.GetNumFrames() - 1;
            if (last > play.Frame)
            {
                play.Frame = play.Frame == 0f ? 1f : rate * time + play.Frame;
                if (!(last > play.Frame))
                {
                    play.Frame = last;
                    play.Ended = true;
                }
            }
            Models1B8[i]?.SetAnimation(animation, play.Backwards ? last - play.Frame : play.Frame, 0); // retail does not ask
        }
    }

    // ---- the lights ----

    private static void DropLights(EnbLightClass?[] lights)
    {
        foreach (ref var light in lights.AsSpan())
        {
            if (light is null) continue;
            light.RemoveFromScene();
            light.ReleaseRef();
            light = null;
        }
    }

    private static EnbLightClass MakeLight(float intensity, float ambient, Vector3 diffuse, Vector3 direction)
    {
        var light = new EnbLightClass(1) { Intensity = intensity };
        light.SetForceVisible(true);
        light.AttenuationStart = 1000000f;
        light.AttenuationEnd = 1000000f;
        light.Ambient = new Vector3(ambient);
        light.Specular = Vector3.Zero;
        light.Diffuse = diffuse;
        light.SetTransform(EnbMatrix3D.Identity);
        light.Direction = direction;
        return light;
    }

    /// <summary>0067B7A0(0 or 1) (RET 4; raw): the lights of the room: 0 one of three times the strength from above, its opposite black; 1 a white one from the side, its opposite red. (Another number
    /// reads behind the tables in retail; here it is nothing.)</summary>
    public void SetRoomLights(int which)
    {
        if (Scene6C is not { } scene || (uint)which > 1) return;
        DropLights(RoomLights3A8);
        var direction = which == 0 ? new Vector3(-0.66f, -1f, 1f) : new Vector3(-1f, -0.4f, 0f);
        RoomLights3A8[0] = MakeLight(which == 0 ? 3f : 1f, 0f, Vector3.One, direction);
        RoomLights3A8[1] = MakeLight(1f, 0f, which == 0 ? Vector3.Zero : new Vector3(0.8f, 0.3f, 0.3f), -direction);
        RoomLights3A8[0]!.AddToScene(scene);
        RoomLights3A8[1]!.AddToScene(scene);
    }

    /// <summary>0067BBE0 (raw): a white light, and a red one from the other side, which <see cref="StepRoomColour"/> gives the room's colour.</summary>
    private void SetNarratorLights()
    {
        if (Scene84 is not { } scene) return;
        DropLights(NarratorLights3B0);
        NarratorLights3B0[0] = MakeLight(1f, 0.03f, Vector3.One, new Vector3(1f, 0f, -0.75f));
        NarratorLights3B0[1] = MakeLight(1f, 0f, new Vector3(0.8f, 0.3f, 0.3f), new Vector3(-1f, 0f, 0.75f));
        NarratorLights3B0[0]!.AddToScene(scene);
        NarratorLights3B0[1]!.AddToScene(scene);
    }

    /// <summary>0067C440(race, at once) (RET 8): the room takes the race's colour.</summary>
    public void SetRace(int race, bool atOnce)
    {
        if ((uint)race >= (uint)RaceColours.Length) return; // retail reads on
        RoomColour4D4 = RaceColours[race];
        if (atOnce) RoomColour4C8 = RaceColours[race];
    }

    // ---- the places on the palettes ----

    /// <summary>0067C200(places, second of each pair) (RET 0xC): more than ten are reported (line 0x4FA).</summary>
    public void GetPalettes(Span<Vector2> places, int second)
    {
        if (!Fits(places.Length, 0x4FA)) return;
        for (int i = 0; i < places.Length; i++) places[i] = Palettes400[i * 2 + second];
    }

    /// <summary>0067C270 (RET 0xC; line 0x505).</summary>
    public void SetPalettes(ReadOnlySpan<Vector2> places, int second)
    {
        if (!Fits(places.Length, 0x505)) return;
        for (int i = 0; i < places.Length; i++) Palettes400[i * 2 + second] = places[i];
    }

    private static bool Fits(int count, int line)
    {
        if (count <= 10) return true;
        EnbRetailReport.ReportFailIfTriggered(0x00B8DA8C, File, line);
        return false;
    }

    // 0067C2E0, 0067C310, 0067C340 and 0067C380 read and write BodyPlaces4A0 and TattooPlaces4B0.

    // ---- the people ----

    /// <summary>0067A440(looks, as the class begins) (RET 8; raw): the person that is shown, when there is none; with <paramref name="fresh"/> one of the looks' race, profession and gender as avatardef.ini
    /// has them. It stands still and minds its place.</summary>
    public void ShowPerson(EnbClientAvatarData looks, bool fresh)
    {
        if (Person194 is not null) return;
        if (fresh) looks = EnbClientAvatarData.CreateDefault(looks.ReadInt32(0x10), looks.ReadInt32(0x14), looks.ReadInt32(0x18));
        var made = new EnbClientAvatarObject(looks, 1, 1, Reflections3A4);
        Person194 = made;
        Pose(made);
        EnbWW3D.MeshRenderer!.Invalidate();
    }

    private static void Pose(EnbClientAvatarObject who)
    {
        who.SetF204(1);
        who.F231 = 0;
        who.F214 = 1;
        who.F232 = 1;
    }

    /// <summary>0067A3F0.</summary>
    public void DropPerson()
    {
        Person194?.RemoveFromScene();
        Let(ref Person194);
    }

    /// <summary>0067A6C0 (raw): the narrator on the marker of model 4, when there is none; he walks on, seen three frames later.</summary>
    public void ShowNarrator()
    {
        if (Narrator198 is not null || Models1B8[4] is not { } stage) return;
        var narrator = new EnbClientAvatarObject(EnbClientAvatarData.Create(1, null), 1, 0, null);
        Narrator198 = narrator;
        stage.AddSubObjectToBone(narrator, "NARRATOR");
        narrator.SetF204(1);
        NarratorAway19C = true;
        NarratorLeaves19D = true;
        narrator.SetBodyHidden(true);
        SetNarratorAway(false);
    }

    /// <summary>0067A8D0(away) (RET 4; raw): he walks off or on; nothing while he does either.</summary>
    public void SetNarratorAway(bool away)
    {
        if (Narrator198 is not { } narrator || NarratorAway19C == away || NarratorAway19C != NarratorLeaves19D) return;
        NarratorLeaves19D = away;
        if (away)
        {
            narrator.Say(s_walkOff, true, false);
            return;
        }
        narrator.Say(s_walkOn, true, true);
        FramesUntilSeen22C = 3;
    }

    private static readonly byte[] s_walkOn = "/walk_on\0"u8.ToArray(), s_walkOff = "/walk_off\0"u8.ToArray();

    /// <summary>0067A670.</summary>
    public void DropNarrator()
    {
        if (Narrator198 is null) return;
        Narrator198.StopTalking();
        Narrator198.RemoveFromScene();
        Let(ref Narrator198);
    }

    /// <summary>0067BF20 (raw): the man and the woman of all nine classes, with a face a little of their own: a shape and a head that weigh 1.25 together, which the avatar makes 1 again.</summary>
    private void MakePeople()
    {
        for (int race = 0; race < 3; race++)
        {
            for (int profession = 0; profession < 3; profession++)
            {
                var man = EnbClientAvatarData.CreateDefault(race, profession, 0);
                var woman = EnbClientAvatarData.CreateDefault(race, profession, 1);
                Weigh(man, 0xAC, 0.5f);
                Weigh(man, 0xBC, 0.25f);
                Weigh(man, 0xB8, 0.25f);
                Weigh(woman, 0xAC, 0.5f);
                Weigh(man, 0xB4, 0.25f);
                Weigh(woman, 0xB0, 0.25f);
                int at = (race * 3 + profession) * 2;
                People3B8[at] = new EnbClientAvatarObject(man, 1, 0, Reflections3A4);
                People3B8[at + 1] = new EnbClientAvatarObject(woman, 1, 0, Reflections3A4);
            }
        }
    }

    private static void Weigh(EnbClientAvatarData looks, int offset, float weight) => BinaryPrimitives.WriteSingleLittleEndian(looks.Bytes.AsSpan(offset), weight);

    /// <summary>0067B390(race, profession) (RET 8; raw): the man and the woman of a class are beamed onto model 4, in the place of the two before. All nine classes have theirs. (A class that is none
    /// reads other fields in retail; here nobody comes.)</summary>
    public void ShowPair(int race, int profession)
    {
        if (Models1B8[4] is not { } stage) return;
        DropPair();
        if ((uint)race > 2 || (uint)profession > 2) return;
        for (int i = 0; i < 2; i++)
        {
            if (People3B8[(race * 3 + profession) * 2 + i] is not { } who) continue;
            who.AddRef();
            Pair1A4[i] = who;
            stage.AddSubObjectToBone(who, i == 0 ? "male" : "female");
            who.SetF204(1);
            who.Beam(4);
            who.F231 = 0;
            who.F214 = 1;
            who.F232 = 1;
        }
    }

    /// <summary>0067B320.</summary>
    public void DropPair()
    {
        foreach (ref var who in Pair1A4.AsSpan())
        {
            if (who is null) continue;
            Models1B8[4]?.RemoveSubObject(who);
            who.EndBeam();
            Let(ref who);
        }
    }

    /// <summary>0067B4F0(on) (RET 4): the platform of model 4.</summary>
    public void ShowPlatform(bool on)
    {
        if (Models1B8[4]?.GetSubObjectByName("platform") is not { } platform) return;
        platform.SetHidden(!on);
        platform.ReleaseRef();
    }
}
