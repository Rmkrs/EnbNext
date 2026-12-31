using System.Numerics;
using EnbNext.Assets;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What the screen of the class has of the login task (tsk_login.cpp).</summary>
public interface IEnbClassTask : IEnbLooksTask
{
    /// <summary>vt+0x60(mode, 0): another screen.</summary>
    void SetMode(int mode);
}

/// <summary>The class of a new character (0x154 bytes, vtable 00AF084C; ui_class.cpp 005746C0..00577F90), a window on <see cref="EnbCharacterView"/> with the model fe_class00: nine buttons, or two that go from one to
/// the next; the planet (model 1, fe_class01) turns to the place of the class, and its man and woman are beamed onto the platform when it is there. Beside them the class's ratings and its skills, of which eight are
/// seen, with a tooltip each. Type: base +0x84, +0x154. <para>The functions are single precision, as the client's FPU is.</para> <para>Next's own: retail had the Terran scout, the Progen privateer and the Jenquai
/// seeker barred (00B7DC98, 00B7DC8C) and their buttons without a name in 00B7DBCC; here all nine can be chosen, those three with Next's ratings (<see cref="EnbNextCharacterCreationAttributes"/>) and speeches (<see
/// cref="EnbNextSounds"/>).</para> <para>An oddity that is kept: while the player is asked whether to leave, the buttons are dark for one frame only (<see cref="StepPlanet"/> lights them again); they do nothing all
/// the same.</para> <para>Not as in retail (00576BBB): a planet of whose way nothing is left to the bit has arrived. In retail it never does: it is back where it came from, and nobody stands there until another class
/// is chosen.</para> <para>Not called: 00575CD0, 005761D0, 00577D30, 00577EE0, 00577F20 (each written out in <see cref="Step"/>).</para></summary>
public sealed unsafe class EnbClassInterface : EnbInterfaceWindow
{
    /// <summary>00B7E2D8: ui_class.cpp.</summary>
    private const uint File = 0x00B7E2D8;
    /// <summary>What a button does; the classes are 6 to 14, the skills 0x11 to 0x18.</summary>
    public const int ActionContinue = 1, ActionBack = 2, ActionPrevious = 3, ActionNext = 4, ActionDetail = 5, ActionClass = 6, ActionQuit = 0x10, ActionSkill = 0x11;
    private const int ActionSlider = 0x1A;
    // The places of some buttons in Buttons90.
    private const int Detail = 4, FirstClass = 5;
    /// <summary>The classes, the skills that are seen, the ratings.</summary>
    public const int ClassCount = 9, SkillRows = 8, StatCount = 7;
    /// <summary>00AEFBE0: how fast the marks on the planet turn; 00AEA65C: once round.</summary>
    private const float MarkSpeed = 0.33f, Round = 360f;
    /// <summary>3EA8F5C3: a text whose button is off.</summary>
    private const float Dimmed = 0.33f;

    private static ReadOnlySpan<byte> LayoutFile => "fa_fe_class00.ini\0"u8;

    /// <summary>00B7DB60: the race, the profession and the place on the planet of each class.</summary>
    private static readonly (int Race, int Profession, int Angle)[] s_classes = [(0, 0, 20), (0, 2, 0), (0, 1, 340), (2, 2, 260), (2, 1, 240), (2, 0, 220), (1, 0, 140), (1, 1, 120), (1, 2, 100)];
    /// <summary>00BE5B6C and 00BE5B70: the class's name and what stands below it.</summary>
    private static readonly (byte[] Title, byte[] Subtitle)[] s_titles =
    [
        (T("Enforcer"), T("Terran Warrior")), (T("Scout"), T("Terran Explorer")), (T("Tradesman"), T("Terran Tradesman")), (T("Sentinel"), T("Progen Explorer")), (T("Privateer"), T("Progen Tradesman")),
        (T("Warrior"), T("Progen Warrior")), (T("Defender"), T("Jenquai Warrior")), (T("Seeker"), T("Jenquai Tradesman")), (T("Explorer"), T("Jenquai Explorer")),
    ];
    /// <summary>00BA8A08 (GetClassTemplateNameByIndex): the marks on the planet, each a bone; behind the name "03" the bone with what is seen of it.</summary>
    private static readonly string[] s_marks = ["Enforcer", "Tradesman", "Scout", "Defender", "Seeker", "Explorer", "Warrior", "Privateer", "Sentinel"];
    /// <summary>00B7DBCC; scout, privateer and seeker have no name there.</summary>
    private static readonly string[] s_buttons = ["confirm", "exit", "shirt_style_lef", "shirt_style_rig", "detail", "enforcer", "scout", "tradesman", "sentinel", "privateer", "warrior", "defender", "seeker", "explorer"];
    private static readonly byte[]?[] s_texts = [T("confirm_fe_class00"), T("back_fe_class00"), null, null, T("skill_fe_class00"), T("enforcer_fe_class00"), T("scout_fe_class00"), T("tradesman_fe_class00"),
        T("sentinel_fe_class00"), T("privateer_fe_class00"), T("warrior_fe_class00"), T("defender_fe_class00"), T("seeker_fe_class00"), T("explorer_fe_class00")];
    /// <summary>00B7DC44.</summary>
    private static readonly string[] s_skills = ["skill00", "skill01", "skill02", "skill03", "skill04", "skill05", "skill06", "skill07"];
    /// <summary>What is said when the planet has turned to a class (00576C57), three for each.</summary>
    private static readonly byte[][] s_speeches =
    [
        Retail(344), Retail(345), Retail(346), Own("terran-scout", 1), Own("terran-scout", 2), Own("terran-scout", 3), Retail(335), Retail(336), Retail(337),
        Retail(338), Retail(339), Retail(340), Own("progen-privateer", 1), Own("progen-privateer", 2), Own("progen-privateer", 3), Retail(329), Retail(330), Retail(331),
        Retail(341), Retail(342), Retail(343), Own("jenquai-seeker", 1), Own("jenquai-seeker", 2), Own("jenquai-seeker", 3), Retail(332), Retail(333), Retail(334),
    ];

    private static byte[] T(string name) => System.Text.Encoding.ASCII.GetBytes(name + "\0");
    private static byte[] Retail(int number) => T($"1492_00_{number}se.mp3");
    private static byte[] Own(string who, int part) => T(EnbNextSounds.Name(who, part));

    private static readonly EnbSignalHandler<EnbFlashingGadgetEvent> s_onFlash =
        static (object target, ref EnbFlashingGadgetEvent e, nuint key, object? sender) => ((EnbClassInterface)target).OnFlash(ref e);
    private static readonly delegate*<EnbHeapString*, EnbHeapString*, void> s_copy = &Copy;
    private static readonly delegate*<EnbHeapString*, void> s_destruct = &Destruct;

    private static void Copy(EnbHeapString* to, EnbHeapString* from) => to->ConstructCopy(in *from);
    private static void Destruct(EnbHeapString* text) => text->Destruct();

    /// <summary>+0x84.</summary>
    public readonly EnbCharacterView View84;
    /// <summary>+0x88.</summary>
    public readonly IEnbClassTask Task88;
    /// <summary>+0x8C: the class.</summary>
    public int Class8C { get; private set; }
    /// <summary>+0x90, +0xF4: the buttons and the rows of the skills.</summary>
    public readonly EnbUiButtonGadget?[] Buttons90 = new EnbUiButtonGadget?[14], SkillsF4 = new EnbUiButtonGadget?[SkillRows];
    /// <summary>+0xC8: what shows the ratings.</summary>
    public readonly EnbRenderObjClass?[] StatsC8 = new EnbRenderObjClass?[StatCount];
    /// <summary>+0xE4, +0xE8: the place the planet comes from and the one it turns to, in degrees; +0xEC: how much of the way is left, 1 to 0.</summary>
    public float AngleE4 = s_classes[0].Angle, TargetE8 = s_classes[0].Angle, LeftEC;
    /// <summary>+0xF0: how far the marks have turned.</summary>
    public float MarksF0;
    /// <summary>+0x114, +0x124: the class's skills and the tooltip of each.</summary>
    private EnbHeapVector<EnbHeapString> _names114, _tips124;
    /// <summary>+0x134.</summary>
    public EnbSliderGadget? Slider134;
    /// <summary>+0x138: the first skill that is seen.</summary>
    public int First138;
    /// <summary>+0x13D: the player is asked whether to leave. (+0x13C and +0x13E to +0x141, which would stop the buttons too, are never set.)</summary>
    public bool Asks13D;
    /// <summary>+0x144.</summary>
    private readonly EnbIniClass _ini144 = new();

    /// <summary>How many skills the class has.</summary>
    public int SkillCount => _names114.Count;

    private EnbRenderObjClass? Model => View84.Models1B8[0];

    /// <summary>ClassSelectionControllerCtor 00574710(view, layer) (RET 8; raw).</summary>
    public EnbClassInterface(EnbCharacterView view, IEnbSceneClass? scene, IEnbClassTask task) : base(view, scene, 0x154)
    {
        View84 = view;
        Task88 = task;
        _names114.Construct();
        _tips124.Construct();
        var layer = new EnbRenderLayer();
        layer.SetScene(scene);
        layer.SetCamera(view.GetUiCamera());
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            Make(in layer);
            EnbSignalMap.Interface.Connect(0, this, s_onFlash);
            if (view.Tooltip30 is { } tooltip) tooltip.NoOption0F = true;
        }
        finally
        {
            sort.Close();
            layer.Release();
        }
    }

    private void Make(in EnbRenderLayer layer)
    {
        var view = View84;
        view.DropMarkedModels();
        view.StopPlay(0);
        view.StopPlay(1);
        view.SetModel(0, "fe_class00");
        view.Camera68!.SetClipPlanes(10f, 10000f);
        if (view.Models1B8[1] is null)
        {
            view.SetModel(1, "fe_class01");
            view.SetCamera(Vector3.Zero, new Vector3(0f, -90f, -90f), 90f);
            view.SetRoomLights(0);
            ShowMarks();
        }
        if (view.Models1B8[3] is null)
        {
            view.SetModel(3, "comp00a");
            view.SetModel(4, "FE_NAR_AGG");
        }
        view.ShowPlatform(true);
        _ini144.LoadFile(EnbGameFiles.Factory, "fa_fe_class00.ini");
        EnbInterfaceLayoutMap.Instance!.Load(EnbGameFiles.Factory, LayoutFile);
        // Not as in retail, which goes on without the model and ends: the window stays empty.
        if (Model is not { } model) return;
        var texts = EnbAttachedTexts.Instance!;
        texts.Add(model);
        MakeButtons(model, in layer, s_buttons, Buttons90, ActionContinue);
        MakeButtons(model, in layer, s_skills, SkillsF4, ActionSkill);
        Span<byte> name = stackalloc byte[0x40];
        for (int i = 0; i < SkillRows; i++)
        {
            name.Clear();
            var line = new EnbCrtSnprintf(name, "skill%02d_fe_class00"u8); // 00B7DC48
            line.Int(i);
            line.End();
            SkillsF4[i]?.SetTextElement(texts.Get(name, model));
        }
        Slider134 = new EnbSliderGadget(false, in layer);
        Slider134.Attach(model, false, 0);
        Gadgets64.Add(Slider134, ActionSlider, View48);
        AddKey(0x1B, ActionQuit);
        AddKey(0xD, ActionContinue);
        LightButtons(true);
        int race = view.Looks88.ReadInt32(0x10), profession = view.Looks88.ReadInt32(0x14);
        for (int i = 0; i < ClassCount; i++)
        {
            if (s_classes[i].Race != race || s_classes[i].Profession != profession) continue;
            Class8C = i;
            break;
        }
        var chosen = s_classes[Class8C];
        AngleE4 = TargetE8 = chosen.Angle;
        view.SetRace(chosen.Race, true);
        ShowClass();
        view.ShowPair(chosen.Race, chosen.Profession);
        var assets = EnbW3DAssetManager.Instance!;
        view.Reflections3A4?.BuildReflectionTextures(assets.Dx8!, assets, 100000, 1);
        view.StopSpeech();
        var tutorial = EnbTutorialManager.Current!;
        if (!tutorial.HasBeenPlayed("ClassSelectionIntro\0"u8))
        {
            view.Say("1492_00_328se.mp3\0"u8);
            tutorial.MarkPlayed("ClassSelectionIntro\0"u8);
        }
        if (Task88.ModeBefore28 != 4 && Class8C == 0) SayClass(); // not back from the looks
    }

    private void MakeButtons(EnbRenderObjClass model, in EnbRenderLayer layer, string[] names, EnbUiButtonGadget?[] to, int action)
    {
        for (int i = 0; i < names.Length; i++)
        {
            if (model.GetSubObjectByName(names[i]) is not { } part) continue; // retail does not ask
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(part, false);
            to[i] = new EnbUiButtonGadget(part, in layer, 0x55, EnbButtonGadget.DimsHeld | EnbButtonGadget.DimsOff);
            Gadgets64.Add(to[i], action + i, View48);
            part.ReleaseRef();
        }
    }

    private void AddKey(ushort key, int action)
    {
        var e = new EnbInputEvent { Key = key };
        Keys4C.Add(in e, action);
    }

    /// <summary>00577B80 (raw): the marks on the planet, the nearest form of each. (Retail hides those of the three classes it bars.)</summary>
    private void ShowMarks()
    {
        if (View84.Models1B8[1] is not { } planet) return;
        Span<char> name = stackalloc char[0x40];
        foreach (string mark in s_marks)
        {
            mark.CopyTo(name);
            "03".CopyTo(name[mark.Length..]);
            int bone = planet.GetBoneIndex(name[..(mark.Length + 2)]);
            for (int i = 0; i < planet.GetNumSubObjectsOnBone(bone); i++)
            {
                if (planet.GetSubObjectOnBone(i, bone) is not { } part) continue;
                part.SetHidden(false);
                EnbClientAvatarObject.SetLowestLod(part);
                part.ReleaseRef();
            }
        }
    }

    /// <summary>vt+0 005751F0 -> 00575220. The planet, the narrator and the platform stay for the next screen.</summary>
    protected override void Destruct()
    {
        View84.DropPair();
        CloseBase();
        _names114.Clear(s_destruct);
        _tips124.Clear(s_destruct);
        EnbAttachedTexts.Instance!.Remove(Model);
        EnbInterfaceLayoutMap.Instance!.Release(EnbGameFiles.Factory, LayoutFile);
        View84.DropModel(0);
        EnbSignalMap.Interface.Disconnect(0, this, s_onFlash);
        _ini144.Dispose();
        _tips124.Destruct(s_destruct);
        _names114.Destruct(s_destruct);
        foreach (ref var stat in StatsC8.AsSpan())
        {
            stat?.ReleaseRef();
            stat = null;
        }
        base.Destruct();
    }

    // ---- the class ----

    /// <summary>005779D0 (raw): the class that is chosen: its names, skills and ratings, and the planet sets out for it, the shorter way.</summary>
    private void ShowClass()
    {
        var view = View84;
        view.DropPair();
        var texts = EnbAttachedTexts.Instance!;
        texts.Get("title_fe_class00\0"u8, Model).SetTextWidgetText(s_titles[Class8C].Title, 0);
        texts.Get("subtitle_fe_class00\0"u8, Model).SetTextWidgetText(s_titles[Class8C].Subtitle, 0);
        ReadSkills();
        ShowStats();
        var (race, _, angle) = s_classes[Class8C];
        view.SetRace(race, false);
        if (angle != AngleE4)
        {
            int way = unchecked((int)EnbX87.Ftol(angle - AngleE4));
            if (way > 180) way -= 360;
            else if (way < -180) way += 360;
            LeftEC = 1f;
            TargetE8 = way + AngleE4;
            EnbRslSoundSystem.LoadAudioResource("planet_spin.wav"u8, 2);
        }
        view.StopSpeech();
    }

    private void SetClass(int to)
    {
        Class8C = to;
        ShowClass();
    }

    private void SayClass()
    {
        for (int i = 0; i < 3; i++) View84.Say(s_speeches[Class8C * 3 + i]);
    }

    /// <summary>"CLASS-%d%d" (00B7E118).</summary>
    private void NameSection(Span<byte> to)
    {
        to.Clear();
        var line = new EnbCrtSnprintf(to, "CLASS-%d%d"u8);
        line.Int(s_classes[Class8C].Race);
        line.Int(s_classes[Class8C].Profession);
        line.End();
    }

    private static void NameEntry(Span<byte> to, ReadOnlySpan<byte> format, int number)
    {
        to.Clear();
        var line = new EnbCrtSnprintf(to, format);
        line.Int(number);
        line.End();
    }

    /// <summary>00576360 (raw): the skills Info0, Info1 ... of the class, and the tooltip of each: "skill class" of [SKILL_TOOL_TIPS] when it is there, else "skill".</summary>
    private void ReadSkills()
    {
        Span<byte> section = stackalloc byte[0x40], entry = stackalloc byte[0x40];
        NameSection(section);
        _names114.Clear(s_destruct);
        _tips124.Clear(s_destruct);
        for (int i = 0; ; i++)
        {
            NameEntry(entry, "Info%d"u8, i);
            if (_ini144.FindEntry(section, entry) is null) break;
            var name = new EnbStringClass();
            var tip = new EnbStringClass();
            _ini144.GetStringClass(ref name, section, entry, " "u8);
            if (name.Text.Length != 0)
            {
                EnbHeapString text = default, whose = default;
                text.Construct();
                Assign(ref text, name.Text);
                _names114.Append(&text, s_copy, s_destruct);
                whose.ConstructCopy(in text);
                Append(ref whose, " "u8);
                Append(ref whose, s_titles[Class8C].Title.AsSpan(..^1));
                ReadOnlySpan<byte> tips = "SKILL_TOOL_TIPS"u8;
                _ini144.GetStringClass(ref tip, tips, _ini144.FindEntry(tips, whose.Span) is null ? text.Span : whose.Span, " "u8);
                Assign(ref text, tip.Text);
                _tips124.Append(&text, s_copy, s_destruct);
                whose.Destruct();
                text.Destruct();
            }
            tip.Free();
            name.Free();
        }
        Slider134?.SetRange(SkillCount, SkillRows, true);
        First138 = SliderNotch();
        ShowSkills();

        static void Assign(ref EnbHeapString to, ReadOnlySpan<byte> text)
        {
            fixed (byte* p = text) to.Assign(p, (uint)text.Length);
        }

        static void Append(ref EnbHeapString to, ReadOnlySpan<byte> text)
        {
            fixed (byte* p = text) to.Append(p, (uint)text.Length);
        }
    }

    private int SliderNotch() => Slider134 is { } slider ? unchecked((int)EnbX87.Ftol(slider.Value_D4)) : 0;

    /// <summary>00576270 (raw): the rows from <see cref="First138"/> on; one without a skill is empty.</summary>
    private void ShowSkills()
    {
        for (int i = 0; i < SkillRows; i++)
        {
            if (SkillsF4[i] is not { } row) continue;
            int skill = First138 + i;
            bool there = (uint)skill < (uint)SkillCount;
            Text(there ? _names114[skill].CStr() : null, out var name);
            Text(there ? _tips124[skill].CStr() : null, out var tip);
            row.Text34?.SetTextWidgetText(name, 0);
            row.SetTooltip(tip);
            row.Flags2C &= ~0x40u;
        }

        static void Text(byte* text, out ReadOnlySpan<byte> to) =>
            to = text == null ? "\0"u8 : new ReadOnlySpan<byte>(text, EnbStringEditor.StrLen(text) + 1);
    }

    /// <summary>The skill in a row, and its tooltip.</summary>
    public (string Name, string Tip) SkillOf(int skill) => (System.Text.Encoding.Latin1.GetString(_names114[skill].Span), System.Text.Encoding.Latin1.GetString(_tips124[skill].Span));

    /// <summary>005767F0 (raw): each rating is a model fe_stats01 to fe_stats05 on the bone stats01 to stats07. The three classes retail bars have Next's own ratings, whatever the file says.</summary>
    private void ShowStats()
    {
        if (Model is not { } model) return;
        Span<byte> section = stackalloc byte[0x40], entry = stackalloc byte[0x40];
        NameSection(section);
        var (race, profession, _) = s_classes[Class8C];
        bool own = EnbNextCharacterCreationAttributes.TryGetRatings((uint)race, (uint)profession, out var ratings);
        Span<char> name = stackalloc char[10];
        for (int i = 0; i < StatCount; i++)
        {
            ref var stat = ref StatsC8[i];
            if (stat is not null)
            {
                model.RemoveSubObject(stat);
                stat.ReleaseRef();
                stat = null;
            }
            NameEntry(entry, "Stat%d"u8, i);
            if (!own && _ini144.FindEntry(section, entry) is null) continue;
            int rating = own ? ratings.Span[i] : _ini144.GetInt(section, entry, 0);
            if ((uint)rating > 99) continue; // no such model
            name.TryWrite($"fe_stats{rating:00}", out _);
            stat = EnbW3DAssetManager.Instance!.CreateRenderObj(name);
            if (stat is null) continue;
            name.TryWrite($"stats{i + 1:00}", out int length);
            model.AddSubObjectToBone(stat, name[..length]);
        }
    }

    // ---- the frame ----

    /// <summary>vt+0x60 005754E0 (raw).</summary>
    public override void Step()
    {
        if (Model is null)
        {
            View84.StepQuitQuestion();
            return;
        }
        StepPlanet();
        for (int i = 0; i < ClassCount; i++)
        {
            if (Buttons90[FirstClass + i] is not { } button) continue;
            if (Class8C == i)
            {
                button.Flags2C |= 0x800;
                button.StartFlash(false, null);
            }
            else
            {
                button.Flags2C &= ~0x800u;
                button.StopFlash();
            }
        }
        int first = SliderNotch();
        if (First138 != first)
        {
            First138 = first;
            ShowSkills();
        }
        float x = 0f, y = 0f;
        EnbInputHandlers.Mouse?.GetPosition(out x, out y);
        foreach (var row in SkillsF4)
            if (row is not null && !row.HitTest(x, y)) row.Flags2C &= ~0x40u;
        if (View84.StepQuitQuestion()) Asks13D = false;
        bool asked = (View84.Object34 as IEnbViewQuestion)?.Open7C ?? false;
        if (asked == Asks13D) return;
        Asks13D = asked;
        LightButtons(!asked);
    }

    /// <summary>00576AC0 (raw): the planet on its way, a second long, and the buttons off for that time; when it is there the two come and the class is spoken of. The nine marks turn all the time.</summary>
    private void StepPlanet()
    {
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        float time = EnbX87.MulU32(dx8.TextureClock - dx8.PreviousTextureClock, 0.001f);
        LightButtons(true);
        float angle = AngleE4;
        if (LeftEC > 0f)
        {
            LightButtons(false);
            LeftEC -= time;
            if (LeftEC <= 0f) // retail: below 0
            {
                AngleE4 = TargetE8;
                LeftEC = 0f;
                if (AngleE4 > Round) AngleE4 -= Round;
                else if (AngleE4 < 0f) AngleE4 += Round;
                angle = AngleE4;
                View84.ShowPair(s_classes[Class8C].Race, s_classes[Class8C].Profession);
                View84.StopSpeech();
                SayClass();
            }
            else
            {
                float ease = Ease(LeftEC);
                angle = (float)(ease * AngleE4) + (float)((float)(1f - ease) * TargetE8);
            }
        }
        if (View84.Models1B8[1] is not { } planet) return; // retail does not ask
        Turn(planet, "planet", (float)(angle * (1f / 180f)) * MathF.PI);
        MarksF0 = (float)(time * MarkSpeed) + MarksF0;
        foreach (string mark in s_marks) Turn(planet, mark, MarksF0);

        static void Turn(EnbRenderObjClass planet, string name, float by)
        {
            int bone = planet.GetBoneIndex(name);
            var at = EnbMatrix3D.Identity;
            EnbMatrix3D.ApplyRotationB(ref at, by);
            planet.CaptureBone(bone);
            planet.ControlBone(bone, in at, false);
        }
    }

    /// <summary>0077B7D0(x) (raw): 0 to 1, slow at both ends; x beyond them is taken as the end.</summary>
    internal static float Ease(float x)
    {
        if (x >= 1f) x = 1f;
        else if (x <= 0f) x = 0f;
        return x >= 0.5f ? (float)(Math.Sin((float)((float)(x - 0.5f) * MathF.PI)) + 1.0) * 0.5f : (float)(1.0 - Math.Cos((float)(x * MathF.PI))) * 0.5f;
    }

    /// <summary>005760C0(on) (RET 4; raw): the buttons with their texts, on or off; "detail" is never seen.</summary>
    private void LightButtons(bool on)
    {
        var texts = EnbAttachedTexts.Instance!;
        for (int i = 0; i < Buttons90.Length; i++)
        {
            if (Buttons90[i] is not { } button) continue;
            button.SetEnabled(on);
            if (s_texts[i] is not { } name) continue;
            var text = texts.Get(name, Model);
            text.Field2FC = on ? 1f : Dimmed;
            text.Byte4C5 = 0;
        }
        Buttons90[Detail]?.SetEnabled(false);
        Buttons90[Detail]?.SetHidden(true);
        texts.Get(s_texts[Detail], Model).SetHidden(true);
    }

    // ---- what the player does ----

    /// <summary>vt+0x68 00575660(action) (RET 4; raw): nothing while the player is asked whether to leave.</summary>
    public override bool OnAction(int action)
    {
        if (Asks13D || Model is null) return false;
        switch (action)
        {
            case ActionContinue:
                Click();
                View84.Marked1CC[1] = true;
                KeepClass();
                Task88.GoNext();
                View84.StopSpeech();
                return true;
            case ActionBack:
                Click();
                if (Task88.ModeBefore28 == 1) Task88.SetMode(1);
                else Task88.GoBack();
                View84.StopPlay(1);
                View84.Marked1CC[1] = true;
                View84.Marked1CC[3] = true;
                View84.Marked1CC[4] = true;
                View84.StopSpeech();
                return true;
            case ActionPrevious: // 005746C0 goes on over a class that is barred; none is
                Click();
                SetClass(Class8C - 1 < 0 ? ClassCount - 1 : Class8C - 1);
                return true;
            case ActionNext:
                Click();
                SetClass((Class8C + 1) % ClassCount);
                return true;
            case ActionDetail:
                return true;
            case >= ActionClass and < ActionClass + ClassCount:
                Click();
                if (Class8C != action - ActionClass) SetClass(action - ActionClass);
                return true;
            case ActionQuit:
                Click();
                View84.AskToQuit();
                Asks13D = true;
                View84.StopSpeech();
                return true;
            case >= ActionSkill and < ActionSkill + SkillRows:
                Click();
                if (SkillsF4[action - ActionSkill] is { } row) row.Flags2C |= 0x40; // its tooltip comes at once
                return true;
        }
        return false;
    }

    private static void Click() => EnbRslSoundSystem.LoadAudioResource("Login_Mouse_Click"u8, 2);

    /// <summary>00575D50 (raw): the view's person is one of this class, as avatardef.ini has it, still a man or a woman.</summary>
    private void KeepClass()
    {
        var looks = View84.Looks88;
        var made = EnbClientAvatarData.CreateDefault(s_classes[Class8C].Race, s_classes[Class8C].Profession, looks.ReadInt32(0x18));
        EnbClientAvatarData.CopyInto(made, looks);
        made.Release();
    }

    /// <summary>00577DA0(event, gadget) (RET 8), on the interface's map with the key 0: a sound when the mouse comes onto one of the first five buttons. (No gadget: reported, 00B76BEC, line 0x3CD.)</summary>
    private void OnFlash(ref EnbFlashingGadgetEvent e)
    {
        if (e.Gadget is not { } gadget)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B76BEC, File, 0x3CD);
            return;
        }
        if (!gadget.Flash20.Present || (gadget.Flags2C & 4) == 0) return;
        if (Array.IndexOf(Buttons90, gadget as EnbUiButtonGadget) is >= 0 and < FirstClass) EnbRslSoundSystem.LoadAudioResource("Login_Mouse_Over_Buttons"u8, 2);
    }
}
