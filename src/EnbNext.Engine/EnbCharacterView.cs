using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What the character view has of the login task that made it (tsk_login.cpp, retail's +0x14 with vt+8).</summary>
public interface IEnbCharacterViewTask
{
    /// <summary>+0x18: the mouse.</summary>
    IEnbInterfaceMouse? Mouse18 { get; }
    /// <summary>vt+0x6C: the player wants to leave.</summary>
    void Quit();
    /// <summary>The window of a screen that is made for this mode; none while it is not ported.</summary>
    EnbInterfaceWindow? MakeScreen(EnbCharacterView view, IEnbSceneClass scene, int mode, int modeBefore) => null;
}

/// <summary>The question of a view (+0x34, 005875C0) as this one asks it (<see cref="EnbQuestionWindow"/>).</summary>
public interface IEnbViewQuestion
{
    /// <summary>00588A70(kind in dialogbox.ini, 0, text, width, 0, 0).</summary>
    void Ask(ReadOnlySpan<byte> kind, ReadOnlySpan<byte> text, int width);
    /// <summary>DialogConsumeResultIfTypeMatches(kind): 0 no answer yet, 1 yes, more: no.</summary>
    int TakeAnswer(ReadOnlySpan<byte> kind);
    /// <summary>vt+0x5C.</summary>
    void Close();
    /// <summary>+0x7C: it is on the screen.</summary>
    bool Open7C => false;
    /// <summary>005896C0(kind) (RET 4): closed when it is that one.</summary>
    void Cancel(ReadOnlySpan<byte> kind) { }
}

/// <summary>What is behind every screen of the front end (0x514 bytes, vtable 00AFBD5C; charview.cpp 00678450..0067DF50): the login, the characters, the choice of a class, the person, the ship. It has
/// five models in four scenes with cameras of their own, the person that is shown, the narrator, the two people of a class, the music, the speech that waits, and the window of the screen (<see
/// cref="Screen1B4"/>). Type: base +0x4C, +0x514. <para>Not ported, for nothing calls them: 0067A960, 0067AED0, 0067B090, 0067B120, 0067B1A0, 0067B220, 0067B5C0, 0067B750,
/// 0067BB90, 0067C1E0, 0067C4C0, 0067CD40, 0067D590; and +0x510, a sound that only the destructor looks at.</para></summary>
public sealed unsafe partial class EnbCharacterView : EnbUiView
{
    /// <summary>00B8D9C4: charview.cpp.</summary>
    private const uint File = 0x00B8D9C4;
    /// <summary>00AFBDD0: a degree.</summary>
    private const double Degree = 0.017453293005625408;
    /// <summary>The models: 0 lies in the interface's scene, 1 and 2 in +0x6C, 3 in +0x7C, 4 (with the platform and the narrator) in +0x84.</summary>
    public const int ModelCount = 5;
    /// <summary>The last mode less one (0067A370).</summary>
    public const int ModeCount = 0xF;

    /// <summary>A model's animation (0x10 bytes, +0x1D4).</summary>
    public struct Play
    {
        /// <summary>+0, counted.</summary>
        public EnbHAnimClass? Animation;
        /// <summary>+4: the frame; below 0 nothing plays.</summary>
        public float Frame;
        /// <summary>+8: 0 this view counts the frames, 1 the model does.</summary>
        public int State;
        /// <summary>+0xC: it has come to its end.</summary>
        public bool Ended;
        /// <summary>+0xD: from the end to the start.</summary>
        public bool Backwards;
    }

    /// <summary>+0x14: the task it belongs to.</summary>
    public readonly IEnbCharacterViewTask? Task14;
    /// <summary>+0x4C, +0x50, +0x54: how far the camera stands from the marker CAMERA of model 1.</summary>
    public Vector3 CameraOffset4C;
    /// <summary>+0x58, +0x5C, +0x60: how it is turned there, in degrees.</summary>
    public Vector3 CameraAngles58;
    /// <summary>+0x64: its field of view in degrees.</summary>
    public float FieldOfView64 = 45f;
    /// <summary>+0x68, +0x6C: the room.</summary>
    public EnbCameraClass? Camera68;
    public EnbSimpleSceneClass? Scene6C;
    /// <summary>+0x78, +0x7C: what lies behind all.</summary>
    public EnbCameraClass? Camera78;
    public EnbSimpleSceneClass? Scene7C;
    /// <summary>+0x80, +0x84: the narrator's.</summary>
    public EnbCameraClass? Camera80;
    public EnbSimpleSceneClass? Scene84;
    /// <summary>+0x88: the looks the player makes.</summary>
    public readonly EnbClientAvatarData Looks88 = EnbClientAvatarData.Create(0, null);
    /// <summary>+0x194: the person that is shown.</summary>
    public EnbClientAvatarObject? Person194;
    /// <summary>+0x198: the narrator.</summary>
    public EnbClientAvatarObject? Narrator198;
    /// <summary>+0x19C, +0x19D: the narrator is away, and shall be.</summary>
    public bool NarratorAway19C, NarratorLeaves19D;
    /// <summary>+0x19E: it comes, says something and goes again.</summary>
    public bool NarratorVisits19E;
    /// <summary>+0x1A0: how far the platform is turned.</summary>
    public float PlatformAngle1A0;
    /// <summary>+0x1A4: the man and the woman of the class.</summary>
    public readonly EnbClientAvatarObject?[] Pair1A4 = new EnbClientAvatarObject?[2];
    /// <summary>+0x1AC, +0x1B0: the mode, and the one before.</summary>
    public int Mode1AC, ModeBefore1B0;
    /// <summary>+0x1B4: the window of the screen.</summary>
    public EnbInterfaceWindow? Screen1B4;
    /// <summary>+0x1B8.</summary>
    public readonly EnbRenderObjClass?[] Models1B8 = new EnbRenderObjClass?[ModelCount];
    /// <summary>+0x1CC: a model that goes with the screen (<see cref="DropMarkedModels"/>).</summary>
    public readonly bool[] Marked1CC = new bool[ModelCount];
    /// <summary>+0x1D4.</summary>
    public readonly Play[] Plays1D4 = new Play[ModelCount];
    /// <summary>+0x224: the music, counted.</summary>
    public EnbAudibleSound* Music224;
    /// <summary>+0x228: whether the player wants to leave is asked.</summary>
    public bool Asks228;
    /// <summary>+0x22C: the frames until the narrator is seen: his first steps have begun by then.</summary>
    public int FramesUntilSeen22C;
    /// <summary>+0x230.</summary>
    public EnbDazzleLayer? Dazzles230;
    /// <summary>+0x244: the looks of the ship the player makes (a block of its own here).</summary>
    public EnbShipData* Ship244;
    /// <summary>+0x3A4: the reflections on the people's metals.</summary>
    public EnbEnvironmentMap? Reflections3A4;
    /// <summary>+0x3A8: the two lights of +0x6C.</summary>
    public readonly EnbLightClass?[] RoomLights3A8 = new EnbLightClass?[2];
    /// <summary>+0x3B0: the two lights of +0x84.</summary>
    public readonly EnbLightClass?[] NarratorLights3B0 = new EnbLightClass?[2];
    /// <summary>+0x3B8: a man and a woman for each of the nine classes, race by race.</summary>
    public readonly EnbClientAvatarObject?[] People3B8 = new EnbClientAvatarObject?[3 * 3 * 2];
    /// <summary>+0x400: where the colours of a new character lie on their palettes, ten for a man and a woman each; seven are used (00553AF0).</summary>
    public readonly Vector2[] Palettes400 = new Vector2[20];
    /// <summary>+0x4A0, +0x4B0: how heavy and tall the man and the woman are, 0 to 1 each, and where the tattoo is, with its size.</summary>
    public readonly Vector2[] BodyPlaces4A0 = new Vector2[2];
    public readonly Vector3[] TattooPlaces4B0 = new Vector3[2];
    /// <summary>+0x4C8: the colour of the room now; +0x4D4 the one it goes to.</summary>
    public Vector3 RoomColour4C8, RoomColour4D4;
    /// <summary>+0x4E0: the speeches that wait, a std::deque of strings.</summary>
    private EnbHeapStdDeque<EnbHeapString> _speeches;

    /// <summary>00BE6018, 00BE6024, 00BE6030 (0067C3C0): the colour of a race's room.</summary>
    public static readonly Vector3[] RaceColours = [new(0.8f, 0.1f, 0.05f), new(0.95f, 0.51f, 0.13f), new(0f, 0.52f, 0.45f)];

    /// <summary>00678450(task, mode) (RET 8; raw), with its scenes (vt+4).</summary>
    public EnbCharacterView(IEnbCharacterViewTask? task, int mode)
    {
        ViewType18 = 2;
        Task14 = task;
        Mode1AC = mode;
        ModeBefore1B0 = mode;
        Ship244 = EnbRetailHeap.AllocateMemory<EnbShipData>();
        EnbShipData.Construct(Ship244);
        Palettes400.AsSpan().Fill(new Vector2(0.5f));
        BodyPlaces4A0.AsSpan().Fill(new Vector2(0.5f));
        TattooPlaces4B0.AsSpan().Fill(new Vector3(0.5f, 0.5f, 1f));
        Initialize();
    }

    /// <summary>vt+0 00678820 -> 00678970: the speeches, the looks, the base.</summary>
    public override void Destroy()
    {
        ForgetSpeeches();
        Looks88.Release();
        EnbRetailHeap.FreeMemory(Ship244);
        Ship244 = null;
        base.Destroy();
    }

    /// <summary>vt+4 00678B70 (raw).</summary>
    private void Initialize()
    {
        InitializeClientViewRenderResources();
        Scene6C = new EnbSimpleSceneClass();
        Scene6C.SetAmbient(Vector3.Zero);
        var room = new EnbCameraClass { DepthMin = 0.5f, DepthMax = 1f };
        Camera68 = room;
        room.SetFieldOfView(0.7853982f, -1f);
        room.SetClipPlanes(1f, 1000f);
        View1C!.Scene.SetAmbient(Vector3.One);
        Scene7C = new EnbSimpleSceneClass();
        Scene7C.SetAmbient(Vector3.One);
        Camera78 = new EnbCameraClass();
        Camera78.SetPosition(new Vector3(0f, 0f, 640f));
        Camera78.SetFieldOfView(0.7853982f, -1f);
        Camera78.SetClipPlanes(1f, 10000f);
        Scene84 = new EnbSimpleSceneClass();
        Scene84.SetAmbient(Vector3.Zero);
        Camera80 = new EnbCameraClass();
        Camera80.SetPosition(new Vector3(0f, 0f, 640f));
        Camera80.SetFieldOfView(0.7853982f, -1f);
        Camera80.SetClipPlanes(1f, 1000f);
        Camera80.DepthMin = 0.25f;
        Camera80.DepthMax = 0.5f;
        Dazzles230 = new EnbDazzleLayer();
        EnbDazzleVisibilityClass.SetGlobalProviderOrDefault(null);
        StopMusic();
        Music224 = EnbSoundLibrary.Load("fe_music.mp3"u8, 1);
        if (Music224 != null) Music224->Vt->SetLoopCount(Music224, 0);
        var assets = EnbW3DAssetManager.Instance!;
        Reflections3A4 = new EnbEnvironmentMap();
        Reflections3A4.LoadConfig(assets.FileFactory!, assets.Dx8!, "envmaps.ini");
        Reflections3A4.BuildReflectionTextures(assets.Dx8!, assets, 100000, 1);
        MakePeople();
        RoomColour4D4 = RaceColours[0];
        RoomColour4C8 = RaceColours[0];
    }

    /// <summary>vt+8 00679160 (raw): the window of the mode (its table 00679418), loaded, put into the view; the mouse as it was, with picture 2. Modes 7 and 8 leave the window and the mouse
    /// alone, 13 and 14 load the one that is there again.</summary>
    private void MakeScreen()
    {
        if (Mode1AC is 7 or 8) return;
        if (Mode1AC <= 12) Screen1B4 = Task14?.MakeScreen(this, View1C!.Scene, Mode1AC, ModeBefore1B0);
        if (Screen1B4 is { } screen)
        {
            screen.Load();
            Attach(screen);
        }
        if (Task14?.Mouse18 is not { } mouse) return;
        mouse.Restore00515400();
        mouse.SetPicture00515120(2);
    }

    /// <summary>vt+0x10 00679510 (raw): the models and their animations, the speech, the reflections, the people, the music, the window, then the base's and the scenes with their cameras.</summary>
    public override void ReleaseClientViewRenderResources()
    {
        for (int i = 0; i < ModelCount; i++)
        {
            StopPlay(i);
            DropModel(i);
        }
        EnbSoundLibrary.StopDialog();
        ForgetSpeeches();
        Reflections3A4?.Destroy();
        Reflections3A4 = null;
        foreach (ref var one in People3B8.AsSpan()) Let(ref one);
        StopMusic();
        DropPerson();
        DropNarrator();
        DropPair();
        DropScreen();
        base.ReleaseClientViewRenderResources();
        Let(ref Scene6C);
        Let(ref Camera68);
        Let(ref Scene7C);
        Let(ref Camera78);
        Let(ref Scene84);
        Let(ref Camera80);
        EnbDazzleLayer.SetActive(null); // retail leaves the pointer to the layer it frees
        Dazzles230 = null;
    }

    private static void Let<T>(ref T? field) where T : EnbRefCountClass
    {
        field?.ReleaseRef();
        field = null;
    }

    private void StopMusic()
    {
        if (Music224 == null) return;
        Music224->Vt->Stop(Music224, true);
        EnbHeapRefCountClass.ReleaseRef(&Music224->Base.Counted);
        Music224 = null;
    }

    // ---- the frame ----

    /// <summary>vt+0xC 00679930(clear the screen) (RET 4; raw): the speech, the listener where the room's camera is, the platform's turn, the animations, the colour of the room, the people, the
    /// narrator's coming and going, the camera at its marker; then the five scenes: +0x7C, +0x6C with its dazzles, +0x84, the interface, and what lies over it.</summary>
    public override int Render(bool flag)
    {
        StepSpeech();
        var room = Camera68!;
        room.ValidateTransform();
        var ear = room.Transform;
        EnbMatrix3D.ApplyRotationA(ref ear, -1.5707964f);
        EnbMatrix3D.ApplyRotationB(ref ear, 1.5707964f);
        if (EnbWWAudio.Engine != null)
        {
            EnbSoundLibrary.SetListenerTransform(&ear);
            EnbWWAudioClass.OnFrameUpdate(EnbWWAudio.Engine, 0);
        }
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        float time = (dx8.TextureClock - dx8.PreviousTextureClock) * 0.001f;
        PlatformAngle1A0 = time * 0.2f + PlatformAngle1A0;
        if (Models1B8[4] is { } stage)
        {
            var turn = EnbMatrix3D.Identity;
            int platform = stage.GetBoneIndex("platform");
            EnbMatrix3D.ApplyRotationB(ref turn, PlatformAngle1A0);
            stage.CaptureBone(platform);
            stage.ControlBone(platform, turn, false);
        }
        StepPlays(time);
        AfterPlays?.Invoke();
        StepRoomColour();
        Person194?.AnimateFrame();
        StepNarrator();
        Pair1A4[0]?.AnimateFrame();
        Pair1A4[1]?.AnimateFrame();
        PlaceCamera();

        EnbWW3D.BeginRender(flag, true, Vector3.Zero, null);
        EnbPredictiveLodOptimizer.Clear();
        Scene7C!.CheckVisibility(Camera78!);
        Scene6C!.CheckVisibility(room);
        Scene84!.CheckVisibility(Camera80!);
        View1C!.Scene.CheckVisibility(Camera20!);
        Scene24!.CheckVisibility(Camera28!);
        EnbDazzleLayer.SetActive(Dazzles230);
        EnbWW3D.RenderScene(Scene7C, Camera78!, false, false, Vector3.Zero);
        EnbWW3D.RenderScene(Scene6C, room, false, false, Vector3.Zero);
        EnbDazzleRender.RenderLayer(Dazzles230!, room);
        EnbWW3D.RenderScene(Scene84, Camera80!, false, false, Vector3.Zero);
        EnbOwnInterface.Begin(this);
        EnbMainView.UpdateSceneCameraBinding(View1C, Camera20);
        EnbOwnInterface.Draw(this);
        EnbWW3D.RenderScene(Scene24, Camera28!, false, false, Vector3.Zero);
        EnbWW3D.EndRender(true);
        return 0;
    }

    /// <summary>00679C00..00679CC0: he goes when his way out has begun and comes three frames after his way in; a visit ends when he is through.</summary>
    private void StepNarrator()
    {
        if (Narrator198 is not { } narrator) return;
        narrator.AnimateFrame();
        if (NarratorAway19C != NarratorLeaves19D)
        {
            if (NarratorLeaves19D)
            {
                if (narrator.F220 != 0)
                {
                    narrator.SetBodyHidden(true);
                    NarratorAway19C = true;
                }
            }
            else if (FramesUntilSeen22C != 0) FramesUntilSeen22C--;
            else
            {
                narrator.SetBodyHidden(false);
                NarratorAway19C = false;
            }
        }
        if (!NarratorVisits19E) return;
        if (narrator.IsBodyHidden())
        {
            if (FramesUntilSeen22C != 0) FramesUntilSeen22C--;
            else narrator.SetBodyHidden(false);
        }
        else if (narrator.F220 != 0)
        {
            narrator.SetBodyHidden(true);
            NarratorVisits19E = false;
        }
    }

    /// <summary>00679CE0..00679E93 (raw), with 0067A1D0: the marker of model 1, turned by the three angles, then moved along its own axes.</summary>
    private void PlaceCamera()
    {
        if (Models1B8[1] is not { } model) return;
        var m = model.GetBoneTransform("CAMERA");
        float angle = EnbX87.MulToFloat(CameraAngles58.X, Degree);
        float sin = (float)Math.Sin(angle);
        double cos = Math.Cos(angle);
        Tilt(ref m.M12, ref m.M13, sin, cos);
        Tilt(ref m.M22, ref m.M23, sin, cos);
        Tilt(ref m.M32, ref m.M33, sin, cos);
        EnbMatrix3D.ApplyRotationC(ref m, EnbX87.MulToFloat(CameraAngles58.Y, Degree));
        EnbMatrix3D.ApplyRotationB(ref m, EnbX87.MulToFloat(CameraAngles58.Z, Degree));
        float x = CameraOffset4C.X, y = CameraOffset4C.Y, z = CameraOffset4C.Z;
        m.M14 = x * m.M11 + m.M14;
        m.M24 = m.M21 * x + m.M24;
        m.M34 = x * m.M31 + m.M34;
        m.M14 = m.M12 * y + m.M14;
        m.M24 = m.M22 * y + m.M24;
        m.M34 = m.M32 * y + m.M34;
        m.M14 = z * m.M13 + m.M14;
        m.M24 = z * m.M23 + m.M24;
        m.M34 = z * m.M33 + m.M34;
        Camera68!.SetTransform(m);
    }

    // As EnbMatrix3D.ApplyRotationA, but the sine went through a float.
    private static void Tilt(ref float b, ref float c, float sin, double cos)
    {
        float was = b;
        b = c * sin + EnbX87.MulToFloat(was, cos);
        c = EnbX87.MulToFloat(c, cos) - was * sin;
    }

    /// <summary>0067A290(offset, angles in degrees, field of view in degrees) (RET 0xC; raw).</summary>
    public void SetCamera(Vector3 offset, Vector3 angles, float fieldOfView)
    {
        CameraOffset4C = offset;
        CameraAngles58 = angles;
        FieldOfView64 = fieldOfView;
        Camera68!.SetFieldOfView(EnbX87.MulToFloat(fieldOfView, Degree), -1f);
    }

    /// <summary>0067C530 (raw): with model 3 its box02 glows in the colour of the room, which goes a twentieth of the way each frame; the second light of the narrator has it too, but no part of it
    /// below a quarter. (Not as in retail: a box without a material is left alone.)</summary>
    private void StepRoomColour()
    {
        if (Models1B8[3] is not { } model) return;
        var now = RoomColour4C8;
        var to = RoomColour4D4;
        float z = to.Z * 0.05f + now.Z * 0.95f;
        float y = to.Y * 0.05f + now.Y * 0.95f;
        float x = to.X * 0.05f + now.X * 0.95f;
        RoomColour4C8 = new Vector3(x, y, z);
        if (model.GetSubObjectByName("box02") is not { } box) return;
        var info = box.GetMaterialInfo();
        if (!info.IsNull && info.VertexMaterials.Count > 0) info.VertexMaterials[0]?.SetEmissive(RoomColour4C8);
        if (Models1B8[4] is not null && NarratorLights3B0[1] is { } light) light.Diffuse = new Vector3(Raise(x), Raise(y), Raise(z));
        if (!info.IsNull) info.ReleaseRef();
        box.ReleaseRef();
    }

    private static float Raise(float part) => part < 0.5f ? (part + 0.5f) * 0.5f : part;

    // ---- the mode ----

    /// <summary>0067A370(mode) (RET 4; raw): another screen; one that is none is reported.</summary>
    public void SetMode(int mode)
    {
        if ((uint)mode >= ModeCount)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8D974, File, 0x1F9);
            return;
        }
        ModeBefore1B0 = Mode1AC;
        Mode1AC = mode;
        MakeScreen();
        SetPresented(true);
    }

    /// <summary>vt+0x18 0067A210(on) (RET 4): the window opens or closes.</summary>
    public override void SetPresented(bool presented)
    {
        if (Screen1B4 is not { } screen) return;
        if (presented) screen.Open();
        else screen.Close();
    }

    /// <summary>0067A300: the window closes, leaves the view and is let go.</summary>
    public void DropScreen()
    {
        if (Screen1B4 is not { } screen) return;
        SetPresented(false);
        screen.SetView(null, false);
        screen.Release();
        Screen1B4 = null;
    }

    /// <summary>0067B270: whether the player wants to leave.</summary>
    public void AskToQuit()
    {
        if (Object34 is EnbQuestionWindow { Nexts: not null } own) own.Close(); // Not in the original client: who closes the window of the program is asked at once; it comes again behind a no
        (Object34 as IEnbViewQuestion)?.Ask("YES_NO\0"u8, "Are you sure you want to quit?\0"u8, 0x140);
        Asks228 = true;
    }

    /// <summary>0067B2B0, asked by the windows once a frame: yes ends the client; true in the frame of a no.</summary>
    public bool StepQuitQuestion()
    {
        if (!Asks228 || Object34 is not IEnbViewQuestion question) return false;
        int answer = question.TakeAnswer("YES_NO\0"u8);
        if (answer < 1) return false;
        question.Close();
        if (answer == 1)
        {
            Task14?.Quit();
            return false;
        }
        Asks228 = false;
        return true;
    }

    // ---- the speech ----

    /// <summary>0067C920(name) (a string by value, RET 0x10): it is spoken when those before it are through; an empty one is not.</summary>
    public void Say(ReadOnlySpan<byte> name)
    {
        int end = name.IndexOf((byte)0);
        if (end >= 0) name = name[..end];
        if (name.IsEmpty) return;
        EnbHeapString text = default;
        text.Construct();
        fixed (byte* p = name) text.Assign(p, (uint)name.Length);
        _speeches.PushBack(text);
    }

    /// <summary>How many speeches wait (+0x50C).</summary>
    public int WaitingSpeeches => _speeches.Count;

    /// <summary>0067C7B0: silence.</summary>
    public void StopSpeech()
    {
        EnbSoundLibrary.StopDialog();
        ForgetSpeeches();
    }

    private void ForgetSpeeches()
    {
        while (_speeches.Count != 0)
        {
            _speeches.Front.Destruct();
            _speeches.PopFront();
        }
    }

    /// <summary>0067CBD0 (raw), first in the frame: when no speech plays the next one does. (Retail forgets the count that 0043F2A0 gives it, so each speech stays in memory there.)</summary>
    private void StepSpeech()
    {
        EnbSoundLibrary.UpdateDialog();
        if (EnbSoundLibrary.IsDialogPlaying || _speeches.Count == 0) return;
        var next = _speeches.Front;
        _speeches.PopFront();
        if (next.Length != 0)
        {
            var sound = EnbSoundLibrary.PlayDialog(null, 1, next.Span);
            if (sound != null) EnbHeapRefCountClass.ReleaseRef(&sound->Base.Counted);
        }
        next.Destruct();
    }
}
