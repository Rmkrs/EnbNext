using System.Numerics;
using System.Reflection;
using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using Xunit.Abstractions;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;
using W = EnbNext.Engine.EnbClassInterface;

namespace EnbNext.Net7.Tests;

/// <summary>The class of a new character (ui_class.cpp 00574710) on the character view, with the installed models, texts, people and fa_fe_class00.ini. All nine classes can be made; the three that
/// retail bars have Next's own ratings and speeches.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbClassInterfaceTests(ITestOutputHelper output) : IDisposable
{
    private readonly EnbCharacterViewTests _globals = new(); // puts back the people, the tutorial and the sound

    public void Dispose()
    {
        EnbGadget.StickyLeft = EnbGadget.StickyRight = null;
        _globals.Dispose();
    }

    private sealed class Pointer : EnbMouseHandler
    {
        private float _x, _y;
        public override void GetPosition(out float x, out float y) => (x, y) = (_x, _y);
        public override void SetPosition(float x, float y) => (_x, _y) = (x, y);
    }

    private sealed class Question : IEnbViewQuestion
    {
        public readonly List<string> Asked = [];
        public int Answer;
        public bool Open7C { get; set; }
        public void Ask(ReadOnlySpan<byte> kind, ReadOnlySpan<byte> text, int width)
        {
            Asked.Add(Encoding.Latin1.GetString(kind[..^1]) + "|" + Encoding.Latin1.GetString(text[..^1]));
            Open7C = true;
        }
        public int TakeAnswer(ReadOnlySpan<byte> kind) => Answer;
        public void Close() => (Open7C, Answer) = (false, 0);
    }

    private sealed class Login : IEnbClassTask
    {
        public readonly List<string> Said = [];
        public W? Window;
        public IEnbInterfaceMouse? Mouse18 => null;
        public void Quit() => Said.Add("quit");
        public EnbInterfaceWindow? MakeScreen(EnbCharacterView view, IEnbSceneClass scene, int mode, int modeBefore) => Window = mode == 3 ? new W(view, scene, this) : null;
        public int ModeBefore28 { get; set; } = 2;
        public void GoNext() => Said.Add("next");
        public void GoBack() => Said.Add("back");
        public void SetMode(int mode) => Said.Add("mode " + mode);
    }

    private sealed class Stage : IDisposable
    {
        public readonly Rig Rig;
        public readonly Login Task;
        public readonly Question Question = new();
        public readonly List<string> Sounds = [];
        public readonly EnbCharacterView View;
        public W Window => Task.Window!;
        public EnbRenderObjClass Model => View.Models1B8[0]!;
        public EnbRenderObjClass Planet => View.Models1B8[1]!;

        public Stage(Rig rig, int race, int profession, int gender, int before)
        {
            Rig = rig;
            Task = new Login { ModeBefore28 = before };
            EnbInputHandlers.Mouse = new Pointer(); // the rig puts the old one back
            EnbInputHandlers.Mouse.SetPosition(0.001f, 0.001f);
            EnbRslSoundSystem.LoadAudioResource = (sound, priority) =>
            {
                int end = sound.IndexOf((byte)0);
                Sounds.Add(Encoding.Latin1.GetString(end < 0 ? sound : sound[..end]) + " " + priority);
                return null;
            };
            // As the login task does it (007675D0): it makes the view and tells it the mode; the view makes the window and steps it.
            View = new EnbCharacterView(Task, 2) { Object34 = Question };
            EnbClientAvatarData.CopyInto(EnbClientAvatarData.CreateDefault(race, profession, gender), View.Looks88);
            View.SetMode(3);
        }

        public void Dispose() => EnbCharacterViewTests.Drop(View);

        /// <summary>The window's step, then what waits to be said, then the picture without it: there is no sound here.</summary>
        public string[] Frame(uint time = 50)
        {
            Rig.Pass(time);
            View.UpdateView();
            string[] said = View.WaitingSpeeches == 0 ? [] : Speeches();
            View.StopSpeech();
            View.Render(true);
            return said;
        }

        public string[] Arrive()
        {
            for (int i = 0; i < 40; i++)
            {
                var said = Frame();
                if (Window.LeftEC == 0f) return said;
            }
            throw new InvalidOperationException("the planet still turns");
        }

        public void Do(int action, params string[] more)
        {
            Sounds.Clear();
            Assert.True(Window.OnAction(action));
            Assert.Equal(["Login_Mouse_Click 2", .. more], Sounds);
        }

        public string[] Speeches()
        {
            var all = (EnbHeapStdDeque<EnbHeapString>)typeof(EnbCharacterView).GetField("_speeches", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(View)!;
            var said = new string[all.Count];
            long from = all.Begin.Next - all.Begin.First;
            for (int i = 0; i < said.Length; i++)
            {
                long at = from + i;
                said[i] = Encoding.Latin1.GetString(all.Begin.Map[at / EnbHeapStdDeque<EnbHeapString>.BlockSize][at % EnbHeapStdDeque<EnbHeapString>.BlockSize].Span);
            }
            return said;
        }

        public EnbInterfaceTextElementRenderObj Element(string name) => EnbAttachedTexts.Instance!.Get(Encoding.ASCII.GetBytes(name + "_fe_class00\0"), Model);
        public string Words(string name) => Rig.TextOf(Element(name)).TrimEnd();
        public string[] Rows => [.. Window.SkillsF4.Select(r => Rig.TextOf(r!.Text34!))];

        /// <summary>The ratings as they are on the model; 0: none.</summary>
        private const int _empty = 1; // the model has a part of its own there
        public int[] Ratings => [.. Window.StatsC8.Select((m, i) =>
        {
            Assert.Equal(m is null ? 0 : 1, Model.GetNumSubObjectsOnBone(Model.GetBoneIndex($"stats{i + 1:00}")) - _empty);
            if (m is null) return 0;
            Assert.Equal(Model.GetBoneIndex($"stats{i + 1:00}"), Model.GetSubObjectBoneIndex(m));
            return int.Parse(m.GetName()![^2..]);
        })];

        public Vector3 AxisOf(string bone)
        {
            var at = Planet.GetBoneTransform(bone);
            return new Vector3(at.M11, at.M21, at.M31);
        }
    }

    private static void With(Action<Stage> body, int race = 0, int profession = 0, int gender = 0, int before = 2) => EnbCharacterViewTests.With(rig =>
    {
        using var stage = new Stage(rig, race, profession, gender, before);
        body(stage);
    });

    private static float Degrees(Vector3 a, Vector3 b) => MathF.Acos(Math.Clamp(Vector3.Dot(Vector3.Normalize(a), Vector3.Normalize(b)), -1f, 1f)) * (180f / MathF.PI);

    // The nine, in the order of the buttons (00B7DB60, 00BE5B6C); the three of Next with the ratings and speeches EnbNext made for them.
    private static readonly (int Race, int Profession, int Angle, string Button, string Title, string Subtitle, string Speech, int[]? Own)[] Classes =
    [
        (0, 0, 20, "enforcer", "Enforcer", "Terran Warrior", "344", null),
        (0, 2, 0, "scout", "Scout", "Terran Explorer", "terran-scout", [2, 2, 3, 5, 4, 5, 2]),
        (0, 1, 340, "tradesman", "Tradesman", "Terran Tradesman", "335", null),
        (2, 2, 260, "sentinel", "Sentinel", "Progen Explorer", "338", null),
        (2, 1, 240, "privateer", "Privateer", "Progen Tradesman", "progen-privateer", [4, 4, 4, 1, 3, 3, 2]),
        (2, 0, 220, "warrior", "Warrior", "Progen Warrior", "329", null),
        (1, 0, 140, "defender", "Defender", "Jenquai Warrior", "341", null),
        (1, 1, 120, "seeker", "Seeker", "Jenquai Tradesman", "jenquai-seeker", [2, 2, 5, 3, 3, 3, 4]),
        (1, 2, 100, "explorer", "Explorer", "Jenquai Explorer", "332", null),
    ];

    private const string Movement = "FE12A.FE12A-1";

    private static string[] SpeechOf(int which) => int.TryParse(Classes[which].Speech, out int first)
        ? [.. Enumerable.Range(first, 3).Select(n => $"1492_00_{n}se.mp3")]
        : [.. Enumerable.Range(1, 3).Select(n => $"enbnext:audio/character-creation/{Classes[which].Speech}-{n}.mp3")];

    private static EnbIniClass Document()
    {
        var ini = new EnbIniClass();
        Assert.True(ini.LoadFile(EnbGameFiles.Factory, "fa_fe_class00.ini"));
        return ini;
    }

    private static string? Entry(EnbIniClass ini, string section, string name) =>
        ini.FindEntry(Encoding.ASCII.GetBytes(section), Encoding.Latin1.GetBytes(name)) is { } e ? Encoding.Latin1.GetString(e.Value).TrimEnd('\0') : null;

    [InstalledRetailFact(windowsOnly: true)]
    public void Every_part_and_every_text_is_in_the_installed_models() => With(s =>
    {
        var w = s.Window;
        Assert.Equal(["FE_CLASS00", "FE_CLASS01", null, "COMP00A", "FE_NAR_AGG"], s.View.Models1B8.Select(m => m?.GetName()!.ToUpperInvariant()));
        string[] names = ["confirm", "exit", "shirt_style_lef", "shirt_style_rig", "detail", .. Classes.Select(c => c.Button)];
        for (int i = 0; i < names.Length + W.SkillRows; i++)
        {
            var gadget = i < names.Length ? w.Buttons90[i]! : w.SkillsF4[i - names.Length]!;
            var part = s.Model.GetSubObjectByName(i < names.Length ? names[i] : $"skill{i - names.Length:00}")!;
            Assert.Same(part, gadget.Object30);
            part.ReleaseRef();
            Assert.Equal((0x55u, 3u), (gadget.EventMask10, gadget.Looks60));
        }
        var set = EnbAttachedTexts.Instance!.Peek(s.Model)!;
        foreach (string text in Classes.Select(c => c.Button).Concat(["confirm", "back", "skill", "title", "subtitle", .. Enumerable.Range(0, 8).Select(i => $"skill{i:00}")]))
            Assert.NotNull(set.Find(Encoding.ASCII.GetBytes(text + "_fe_class00\0")));
        for (int i = 0; i < W.SkillRows; i++) Assert.Same(s.Element($"skill{i:00}"), w.SkillsF4[i]!.Text34);
        for (int i = 1; i <= W.StatCount; i++) Assert.True(s.Model.GetBoneIndex($"stats{i:00}") > 0);
        for (int i = 1; i <= 5; i++)
        {
            var stat = s.Rig.Assets.CreateRenderObj($"fe_stats{i:00}");
            Assert.NotNull(stat);
            stat.ReleaseRef();
        }
        // The planet with a mark for each class, all nine seen.
        HashSet<int> bones = [s.Planet.GetBoneIndex("planet")];
        int forms = 0;
        foreach (var c in Classes)
        {
            bones.Add(s.Planet.GetBoneIndex(c.Title));
            int seen = s.Planet.GetBoneIndex(c.Title + "03");
            bones.Add(seen);
            int count = s.Planet.GetNumSubObjectsOnBone(seen);
            Assert.True(count > 0, c.Title);
            for (int i = 0; i < count; i++)
            {
                var part = s.Planet.GetSubObjectOnBone(i, seen)!;
                Assert.False(part.IsHidden());
                Assert.Equal(2, part.RefCount); // the planet's and this one
                Assert.Equal(part.GetLodCount() - 1, part.GetLodLevel());
                forms = Math.Max(forms, part.GetLodCount());
                part.ReleaseRef();
            }
        }
        output.WriteLine($"a mark has {forms} forms");
        Assert.Equal(19, bones.Count);
        Assert.DoesNotContain(0, bones);
        // "detail" is never seen, and its text neither.
        Assert.True(w.Buttons90[4]!.Object30!.IsHidden() && !w.Buttons90[4]!.IsEnabled() && s.Element("skill").IsHidden());
        Assert.True(w.Slider134!.MinBone78 > 0 && w.Slider134.MaxBone7C > 0 && !w.Slider134.Horizontal84);
        Assert.InRange(w.Slider134.WayLength_BC, 60f, 480f);
        Assert.Equal((new Vector3(0f, -90f, -90f), Vector3.Zero, 90f), (s.View.CameraAngles58, s.View.CameraOffset4C, s.View.FieldOfView64));
        Assert.Equal((10f, 10000f), (s.View.Camera68!.ZNear, s.View.Camera68.ZFar));
        Assert.True(s.View.Tooltip30!.NoOption0F);
        var platform = s.View.Models1B8[4]!.GetSubObjectByName("platform")!;
        Assert.False(platform.IsHidden());
        platform.ReleaseRef();
        Assert.NotNull(s.View.RoomLights3A8[0]);
        Assert.Equal(["1492_00_328se.mp3", .. SpeechOf(0)], s.Speeches());
        Assert.Equal((20f, 20f, 0f), (w.AngleE4, w.TargetE8, w.LeftEC));
        Assert.NotNull(s.View.Pair1A4[0]);
        Assert.Empty(s.Rig.Said);
        // The keys.
        bool Key(int key)
        {
            var e = new EnbInputEvent { Key = (ushort)key };
            return s.View.Dispatcher04.Dispatch(in e);
        }
        Assert.True(Key((int)w.Buttons90[7]!.GetNumber()));
        Assert.Equal(2, w.Class8C);
        Assert.True(Key((int)w.SkillsF4[3]!.GetNumber()));
        Assert.Equal(0x40u, w.SkillsF4[3]!.Flags2C & 0x40);
        Assert.True(Key(0xD));
        Assert.Equal(["next"], s.Task.Said);
        Assert.True(Key(0x1B));
        Assert.True(w.Asks13D);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void All_nine_classes_can_be_made() => With(s =>
    {
        var w = s.Window;
        var ini = Document();
        s.View.StopSpeech();
        int before = 0;
        foreach (int i in (int[])[1, 2, 3, 4, 5, 6, 7, 8, 0])
        {
            var c = Classes[i];
            s.View.Say("a.mp3"u8);
            s.Do(W.ActionClass + i, "planet_spin.wav 2");
            Assert.Empty(s.Speeches());
            Assert.Null(s.View.Pair1A4[0]);
            Assert.Equal((i, c.Title, c.Subtitle, 1f), (w.Class8C, s.Words("title"), s.Words("subtitle"), w.LeftEC));
            // Its ratings.
            string section = $"CLASS-{c.Race}{c.Profession}";
            int[] ratings = c.Own ?? [.. Enumerable.Range(0, 7).Select(n => int.Parse(Entry(ini, section, "Stat" + n)!))];
            Assert.Equal(ratings, s.Ratings);
            Assert.All(ratings, r => Assert.InRange(r, 1, 5));
            // Its skills.
            List<(string, string)> skills = [];
            for (int n = 0; Entry(ini, section, "Info" + n) is { } name; n++)
                if (name.Length != 0) skills.Add((name, Entry(ini, "SKILL_TOOL_TIPS", name + " " + c.Title) ?? Entry(ini, "SKILL_TOOL_TIPS", name) ?? " "));
            Assert.True(skills.Count > 1);
            Assert.Equal(skills, Enumerable.Range(0, w.SkillCount).Select(w.SkillOf));
            Assert.Equal(Enumerable.Range(0, 8).Select(n => n < skills.Count ? skills[n].Item1 : ""), s.Rows);
            Assert.Equal((skills.Count, 8f), (w.Slider134!.Count_C0, w.Slider134.Seen_C8));
            // The planet goes there; the two come, and it is said what they are.
            s.View.Say("a.mp3"u8);
            Assert.Equal(SpeechOf(i), s.Frame(1100));
            Assert.Equal((float)c.Angle, w.AngleE4);
            int at = (c.Race * 3 + c.Profession) * 2;
            Assert.Equal((s.View.People3B8[at], s.View.People3B8[at + 1]), (s.View.Pair1A4[0], s.View.Pair1A4[1]));
            Assert.NotNull(s.View.Pair1A4[0]);
            s.Frame();
            for (int n = 0; n < 9; n++)
            {
                var button = w.Buttons90[5 + n]!;
                Assert.Equal((n == i, n == i), ((button.Flags2C & 0x800) != 0, button.Flash20.Present));
            }
            // It is made: the view's person is one of this class.
            s.View.Say("a.mp3"u8);
            s.Do(W.ActionContinue);
            Assert.Empty(s.Speeches());
            var looks = s.View.Looks88;
            Assert.Equal((c.Race, c.Profession, 1), (looks.ReadInt32(0x10), looks.ReadInt32(0x14), looks.ReadInt32(0x18)));
            Assert.Equal(EnbClientAvatarData.CreateDefault(c.Race, c.Profession, 1).Bytes, looks.Bytes);
            output.WriteLine($"{c.Title}: {string.Join(' ', ratings)}, {skills.Count} skills, from {Classes[before].Title}");
            before = i;
        }
        Assert.Equal(Enumerable.Repeat("next", 9), s.Task.Said);
        Assert.True(s.View.Marked1CC[1]);
        Assert.Empty(s.Rig.Said);
    }, gender: 1);

    [InstalledRetailFact(windowsOnly: true)]
    public void One_goes_from_one_class_to_the_next_and_the_planet_takes_the_shorter_way() => With(s =>
    {
        var w = s.Window;
        s.Frame();
        var start = s.AxisOf("planet");
        var marks = s.AxisOf("Warrior");
        // Backwards over the first: from 20 to 100 degrees.
        s.Do(W.ActionPrevious, "planet_spin.wav 2");
        Assert.Equal((8, 20f, 100f), (w.Class8C, w.AngleE4, w.TargetE8));
        s.Frame(250);
        Assert.Equal(0.75f, w.LeftEC);
        // 0.75: (sin(pi / 4) + 1) / 2 of the way is still to go.
        Assert.InRange(Degrees(start, s.AxisOf("planet")), 80f * 0.14645f - 0.05f, 80f * 0.14645f + 0.05f);
        Assert.All(w.Buttons90, b => Assert.False(b!.IsEnabled()));
        Assert.Equal((0.33f, (byte)1), (s.Element("confirm").Field2FC, s.Element("confirm").Byte4C5)); // drawn
        s.Frame(500);
        Assert.InRange(Degrees(start, s.AxisOf("planet")), 80f * 0.85355f - 0.05f, 80f * 0.85355f + 0.05f);
        Assert.Null(s.View.Pair1A4[0]);
        s.Frame(240);
        Assert.Null(s.View.Pair1A4[0]);
        s.Frame();
        Assert.InRange(Degrees(start, s.AxisOf("planet")), 79.95f, 80.05f);
        Assert.NotNull(s.View.Pair1A4[0]);
        s.Frame();
        Assert.All(w.Buttons90.Where((_, i) => i != 4), b => Assert.True(b!.IsEnabled()));
        w.Step();
        Assert.Equal((1f, (byte)0), (s.Element("confirm").Field2FC, s.Element("confirm").Byte4C5)); // to be drawn again
        // The marks turn by themselves: a third of a radian in a second.
        Assert.InRange(Degrees(marks, s.AxisOf("Warrior")), 101.5f, 101.6f); // and with the planet
        // Forwards over the last.
        s.Do(W.ActionNext, "planet_spin.wav 2");
        Assert.Equal((0, 20f), (w.Class8C, w.TargetE8));
        s.Arrive();
        // Over the top: 20 to 340 goes back 40 degrees, and forth again.
        s.Do(W.ActionClass + 2, "planet_spin.wav 2");
        Assert.Equal(-20f, w.TargetE8);
        s.Arrive();
        Assert.Equal((340f, 340f), (w.AngleE4, w.AngleE4));
        s.Do(W.ActionClass, "planet_spin.wav 2");
        Assert.Equal(380f, w.TargetE8);
        s.Arrive();
        Assert.Equal(20f, w.AngleE4);
        // The same once more: nothing.
        s.Do(W.ActionClass);
        Assert.NotNull(s.View.Pair1A4[0]);
        s.Sounds.Clear();
        Assert.True(w.OnAction(W.ActionDetail));
        Assert.False(w.OnAction(0xF) || w.OnAction(0x19) || w.OnAction(0) || w.OnAction(0x1A));
        Assert.Empty(s.Sounds);
        Assert.Equal((0, 0f), (w.Class8C, w.LeftEC));
        // Away and back before the planet has moved: it stays, and nobody comes, as in retail.
        s.Do(W.ActionNext, "planet_spin.wav 2");
        s.Do(W.ActionPrevious);
        Assert.Equal((0, 1f, 0f), (w.Class8C, w.LeftEC, w.TargetE8));
    });

    /// <summary>Repaired: in retail (00576BBB) a planet of whose way nothing is left to the bit never arrives; it turns back at once and nobody comes, until another class is chosen.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1000)]
    [InlineData(500)]
    [InlineData(250)]
    [InlineData(125)]
    public void After_a_second_to_the_bit_the_planet_is_there(int step) => With(s =>
    {
        var w = s.Window;
        s.Frame();
        var start = s.AxisOf("planet");
        s.Do(W.ActionPrevious, "planet_spin.wav 2");
        for (int i = step; i < 1000; i += step) Assert.Empty(s.Frame((uint)step));
        Assert.Equal((step == 1000 ? 1f : step / 1000f, true), (w.LeftEC, s.View.Pair1A4[0] is null));
        Assert.Equal(SpeechOf(8), s.Frame((uint)step));
        Assert.Equal((0f, 100f, 100f), (w.LeftEC, w.AngleE4, w.TargetE8));
        Assert.NotNull(s.View.Pair1A4[0]);
        for (int i = 0; i < 3; i++)
        {
            Assert.InRange(Degrees(start, s.AxisOf("planet")), 79.95f, 80.05f);
            Assert.Empty(s.Frame());
        }
        Assert.True(w.Buttons90[0]!.IsEnabled());
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_marks_turn_a_third_of_a_radian_in_a_second() => With(s =>
    {
        s.Frame();
        foreach (var c in Classes)
        {
            var first = s.AxisOf(c.Title);
            s.Frame(1000);
            Assert.InRange(Degrees(first, s.AxisOf(c.Title)), 18.85f, 18.97f);
        }
    });

    [Fact]
    public void The_way_is_slow_at_both_ends()
    {
        Assert.Equal((0f, 0f, 0.5f, 1f, 1f), (W.Ease(-1f), W.Ease(0f), W.Ease(0.5f), W.Ease(1f), W.Ease(3f)));
        Assert.Equal(0.14644662f, W.Ease(0.25f), 1e-7f);
        Assert.Equal(0.8535534f, W.Ease(0.75f), 1e-7f);
        for (float x = 0.01f; x <= 1f; x += 0.01f) Assert.True(W.Ease(x) > W.Ease(x - 0.01f));
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void The_skills_are_scrolled_and_each_says_what_it_is() => With(s =>
    {
        var w = s.Window;
        var ini = Document();
        // The class with the most skills.
        int most = 0;
        for (int i = 1; i < 9; i++)
        {
            s.Do(W.ActionClass + i, "planet_spin.wav 2");
            s.Arrive();
            if (w.SkillCount > 8) most = i;
        }
        Assert.True(most != 0);
        if (w.Class8C != most)
        {
            s.Do(W.ActionClass + most, "planet_spin.wav 2");
            s.Arrive();
        }
        int over = w.SkillCount - 8;
        w.Slider134!.SetValue(over, true);
        Assert.Equal(0, w.First138);
        s.Frame();
        Assert.Equal(over, w.First138);
        Assert.Equal(Enumerable.Range(over, 8).Select(n => w.SkillOf(n).Name), s.Rows);
        for (int i = 0; i < 8; i++)
        {
            var row = w.SkillsF4[i]!;
            Assert.Equal(w.SkillOf(over + i).Tip, Encoding.Latin1.GetString(System.Runtime.InteropServices.MemoryMarshal.CreateReadOnlySpanFromNullTerminated(row.GetTooltip())));
            // A click brings the tooltip at once, as long as the mouse stays.
            row.GetBox(out var box);
            EnbInputHandlers.Mouse!.SetPosition((box.Center.X + 320f) / 640f, (240f - box.Center.Y) / 480f);
            s.Do(W.ActionSkill + i);
            s.Frame();
            Assert.Equal(0x40u, row.Flags2C & 0x40);
            EnbInputHandlers.Mouse.SetPosition(0.001f, 0.001f);
            s.Frame();
            Assert.Equal(0u, row.Flags2C & 0x40);
        }
        // Another class: the slider stays as far down as the new list goes, as in retail.
        w.SkillsF4[7]!.Flags2C |= 0x40;
        s.Do(W.ActionClass, "slider_bar_1.wav 2", "planet_spin.wav 2"); // the slider goes up
        int kept = Math.Min(over, w.SkillCount - 8);
        Assert.True(kept > 0);
        Assert.Equal((kept, w.SkillOf(kept).Name, 0u), (w.First138, s.Rows[0], w.SkillsF4[7]!.Flags2C & 0x40));
        // The wheel turns them wherever the mouse stands.
        foreach (var (key, at, first) in new[] { ((ushort)0x101, 0.02f, kept - 1), ((ushort)0x102, 0.98f, kept) })
        {
            EnbInputHandlers.Mouse!.SetPosition(at, at);
            s.Frame();
            var wheel = new EnbInputEvent { Key = key, X = at, Y = at };
            EnbInputHandlers.PutEvent(ref wheel);
            _ = EnbGadget.RunInput(s.View.Gadgets2C!);
            s.Frame();
            Assert.Equal(first, w.First138);
        }
        Assert.NotNull(Entry(ini, "SKILL_TOOL_TIPS", w.SkillOf(0).Name) ?? Entry(ini, "SKILL_TOOL_TIPS", w.SkillOf(0).Name + " Enforcer"));
        output.WriteLine($"{over + 8} skills of {Classes[most].Title}; " + w.SkillOf(0));
    });

    /// <summary>A tooltip's time here is the client's own, whatever the option says: 1.2 seconds, and 30 milliseconds for a skill that was clicked.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void A_tooltip_does_not_ask_the_option() => With(s =>
    {
        var due = typeof(EnbInterfaceTooltip).GetField("_due08", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var tooltip = s.View.Tooltip30!;
        var row = s.Window.SkillsF4[0]!;
        uint After()
        {
            tooltip.SetGadget(null);
            tooltip.SetGadget(row);
            if (tooltip.Gadget04 is null) tooltip.SetGadget(row); // the mouse came
            return (uint)due.GetValue(tooltip)! - EnbTimerOrigin.GetMilliseconds();
        }
        Assert.Equal(1200u, After());
        row.Flags2C |= 0x40;
        Assert.Equal(30u, After());
        tooltip.NoOption0F = false;
        Assert.Equal(15u, After()); // that of the option without a choice
        tooltip.SetGadget(null);
    });

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1, "mode 1")]
    [InlineData(2, "back")]
    public void The_way_back(int before, string goes) => With(s =>
    {
        Assert.True(s.View.SetPlay(1, Movement));
        s.Do(W.ActionBack);
        Assert.Null(s.View.Plays1D4[1].Animation);
        Assert.Equal([goes], s.Task.Said);
        Assert.Equal([false, true, false, true, true], s.View.Marked1CC);
        Assert.Empty(s.Speeches());
    }, before: before);

    [InstalledRetailFact(windowsOnly: true)]
    public void It_opens_with_the_class_of_the_view() => With(s =>
    {
        Assert.Equal((5, 220f, 220f, 0f), (s.Window.Class8C, s.Window.AngleE4, s.Window.TargetE8, s.Window.LeftEC));
        Assert.Equal(["1492_00_328se.mp3"], s.Speeches()); // only the first class is spoken of at once
        Assert.Equal(s.View.RoomColour4D4, s.View.RoomColour4C8);
        // Opened again with the models that are there, back from the looks: nothing is said twice.
        EnbClientAvatarData.CopyInto(EnbClientAvatarData.CreateDefault(0, 0, 0), s.View.Looks88);
        var planet = s.Planet;
        s.Task.ModeBefore28 = 4;
        s.View.StopSpeech();
        int Uses() => EnbInterfaceLayoutMap.Instance!.Files.Find("fa_fe_class00.ini") is { } entry ? entry.UseCount : 0;
        var (uses, texts) = (Uses(), EnbAttachedTexts.Instance!.Count);
        Assert.True(uses > 0);
        s.View.DropScreen();
        Assert.Equal((uses - 1, texts - 1), (Uses(), EnbAttachedTexts.Instance.Count));
        Assert.Null(s.View.Models1B8[0]);
        Assert.True(s.View.Pair1A4[0] is null);
        // Somebody of the screen before still speaks, and the metals mirrored another picture.
        s.View.Say("a.mp3"u8);
        s.View.Reflections3A4!.Ini = EnbNext.Assets.EnbRetailIniDocument.Parse("[BACK-100000]\nTexture=fa_avatar_color.tga\nAxis=Y\n");
        s.View.Reflections3A4.Axis = 0;
        s.View.SetMode(3);
        Assert.Equal(1, s.View.Reflections3A4.Axis);
        Assert.Same(planet, s.Planet);
        Assert.Empty(s.Speeches());
        s.View.DropScreen();
        s.Task.ModeBefore28 = 2;
        s.View.SetMode(3);
        Assert.Equal(SpeechOf(0), s.Speeches());
        // The planet and the stage stay for as long as nobody marks them, and what plays on the two models ends.
        var stage = (s.View.Models1B8[3], s.View.Models1B8[4]);
        s.View.DropScreen();
        Assert.True(s.View.SetPlay(0, Movement) && s.View.SetPlay(1, Movement));
        s.View.SetMode(3);
        Assert.Equal(stage, (s.View.Models1B8[3], s.View.Models1B8[4]));
        Assert.True(s.View.Plays1D4[0].Animation is null && s.View.Plays1D4[1].Animation is null);
        s.Do(W.ActionBack);
        s.View.DropScreen();
        s.View.SetMode(3);
        Assert.NotSame(planet, s.Planet);
        Assert.False(stage.Item1 == s.View.Models1B8[3] || stage.Item2 == s.View.Models1B8[4]);
        s.View.StopSpeech();
        // The colour of the room follows the race.
        var terran = s.View.RoomColour4C8;
        s.Do(W.ActionClass + 8, "planet_spin.wav 2");
        Assert.Equal(terran, s.View.RoomColour4C8);
        Assert.NotEqual(terran, s.View.RoomColour4D4);
    }, race: 2);

    [InstalledRetailFact(windowsOnly: true)]
    public void Whether_to_leave_is_asked_first() => With(s =>
    {
        var w = s.Window;
        s.Do(W.ActionQuit);
        Assert.Equal(["YES_NO|Are you sure you want to quit?"], s.Question.Asked);
        Assert.Empty(s.Speeches());
        s.Frame();
        Assert.False(w.OnAction(W.ActionNext) || w.OnAction(W.ActionQuit));
        s.Question.Answer = 2;
        s.Frame();
        Assert.False(w.Asks13D);
        s.Do(W.ActionSkill);
        // A question of somebody else: dark for a frame, then lit again, but nothing is done.
        s.Question.Open7C = true;
        s.Frame();
        Assert.True(w.Asks13D && !w.Buttons90[0]!.IsEnabled());
        Assert.Equal(0.33f, s.Element("confirm").Field2FC);
        s.Frame();
        Assert.True(w.Asks13D && w.Buttons90[0]!.IsEnabled() && !w.OnAction(W.ActionNext));
        s.Question.Open7C = false;
        s.Frame();
        Assert.False(w.Asks13D);
        s.Do(W.ActionQuit);
        s.Question.Answer = 1;
        s.Frame();
        Assert.Equal(["quit"], s.Task.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_sound_when_the_mouse_comes_onto_a_button() => With(s =>
    {
        var w = s.Window;
        for (int i = 0; i < 22; i++)
        {
            var gadget = i < 14 ? w.Buttons90[i]! : w.SkillsF4[i - 14]!;
            gadget.StopFlash();
            s.Sounds.Clear();
            gadget.Flags2C |= 4;
            gadget.StartFlash(false, null);
            Assert.Equal(i < 5 && gadget.Flash20.Present ? ["Login_Mouse_Over_Buttons 2"] : [], s.Sounds);
            if (i < 4) Assert.True(gadget.Flash20.Present);
            s.Sounds.Clear();
            gadget.StopFlash(); // which is told too
            Assert.Empty(s.Sounds);
            gadget.Flags2C &= ~4u;
        }
        s.Sounds.Clear();
        w.Buttons90[0]!.StartFlash(false, null);
        Assert.Empty(s.Sounds); // the mouse is not on it
        var e = new EnbFlashingGadgetEvent();
        EnbSignalMap.Interface.Emit(0, null, ref e);
        Assert.Equal([$"{0x3CD}"], s.Rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_two_move_and_nothing_is_made_for_it() => With(s =>
    {
        for (int i = 0; i < 1000; i++) s.Frame(); // each movement of the two is read once
        HashSet<Vector3>[] heads = [[], []];
        long most = 0, quiet = 0;
        int zero = 0;
        for (int i = 0; i < 300; i++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            s.Frame();
            long made = GC.GetAllocatedBytesForCurrentThread() - before;
            most = Math.Max(most, made);
            if (made == 0) zero++;
            else quiet += made;
            for (int who = 0; who < 2; who++)
            {
                var at = s.View.Pair1A4[who]!.F2BC!.GetBoneTransform("K_HEAD");
                heads[who].Add(new Vector3(at.M14, at.M24, at.M34));
            }
        }
        output.WriteLine($"{zero} of 300 frames make nothing, the others {quiet} bytes, the most {most}; the heads were at {heads[0].Count} and {heads[1].Count} places");
        Assert.All(heads, h => Assert.True(h.Count > 30, h.Count + " places"));
        Assert.True(zero >= 270, zero + " frames without a byte"); // the others begin a movement of the two's own
        static long Of(Action a)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            a();
            return GC.GetAllocatedBytesForCurrentThread() - before;
        }
        output.WriteLine($"another class {Of(() => s.Window.OnAction(W.ActionNext))}, back {Of(() => s.Window.OnAction(W.ActionPrevious))}, a turning frame {Of(() => s.Frame())}, a skill {Of(() => s.Window.OnAction(W.ActionSkill))}");
        s.View.DropScreen();
        output.WriteLine($"opened {Of(() => s.View.SetMode(3))}");
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void Opened_and_closed_a_hundred_times_it_leaves_nothing_behind() => With(s =>
    {
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        void Round(int i)
        {
            s.View.DropScreen();
            s.View.SetMode(3);
            s.Window.OnAction(W.ActionClass + i % 9);
            s.Window.OnAction(i % 2 == 0 ? W.ActionContinue : W.ActionBack);
            if (i % 10 != 0) return;
            s.Window.OnAction(W.ActionQuit);
            s.Frame();
            s.Question.Answer = 2;
            s.Arrive();
        }
        void Empty()
        {
            s.View.DropScreen();
            s.View.StopSpeech();
        }
        // A movement or a texture that is met for the first time stays (a movement: 47 blocks), and what the two do is chance. What a round leaves behind it leaves in every hundred: one of them has to leave nothing.
        List<(long Blocks, int Handles)> left = [];
        for (int hundred = 0; hundred < 6 && !left.Contains((0, 0)); hundred++)
        {
            uint blocks = heap->GetUsedBlocks();
            int handles = EnbManagedHandles.Live;
            for (int i = 0; i < 100; i++) Round(i);
            Empty();
            left.Add(((long)heap->GetUsedBlocks() - blocks, EnbManagedHandles.Live - handles));
        }
        output.WriteLine("a hundred left " + string.Join(", ", left));
        Assert.Contains((0L, 0), left);
        Assert.Empty(s.Rig.Said);
    });
}
