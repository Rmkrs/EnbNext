using System.Runtime.InteropServices;
using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The login window (ui_login.cpp 005ACB80) on the character view, with the installed model and texts. The names and passwords are made up.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbLoginInterfaceTests : IDisposable
{
    private readonly EnbCharacterViewTests _globals = new(); // puts back the people, the tutorial and the sound
    private readonly IEnbInputHost? _host = EnbInputHandlers.Host;
    private readonly Func<long> _seconds = EnbLoginInterface.Seconds;

    public EnbLoginInterfaceTests()
    {
        EnbInputHandlers.Host = new EnbInputGadgetTests.Window();
        EnbInputGadget.ActiveUI = null;
    }

    public void Dispose()
    {
        EnbInputHandlers.Host = _host;
        EnbInputGadget.ActiveUI = null;
        EnbLoginInterface.Seconds = _seconds;
        _globals.Dispose();
    }

    private sealed class Question : IEnbViewQuestion
    {
        public readonly List<string> Asked = [];
        public int Answer;
        public bool Open7C { get; set; }
        public void Ask(ReadOnlySpan<byte> kind, ReadOnlySpan<byte> text, int width)
        {
            Asked.Add(Of(kind) + "|" + Of(text) + "|" + width);
            Open7C = true;
        }
        public int TakeAnswer(ReadOnlySpan<byte> kind) => kind.SequenceEqual("YES_NO\0"u8) ? Answer : 0;
        public void Close() => Open7C = false;
    }

    private static string Of(ReadOnlySpan<byte> text) => Encoding.Latin1.GetString(text[..text.IndexOf((byte)0)]);
    private static string Of(byte* text) => Encoding.Latin1.GetString(MemoryMarshal.CreateReadOnlySpanFromNullTerminated(text));

    private sealed class Login : IEnbLoginTask
    {
        public readonly List<string> Said = [];
        public byte[]? Name;
        public string? SentName, SentPassword;
        public bool Refuses;
        public int Characters;
        public byte[] Ends = [0];
        public EnbLoginInterface? Window;

        public IEnbInterfaceMouse? Mouse18 => null;
        public void Quit() => Said.Add("quit");
        public EnbInterfaceWindow? MakeScreen(EnbCharacterView view, IEnbSceneClass scene, int mode, int modeBefore)
            => Window = mode == 1 ? new EnbLoginInterface(view, scene, this) : null;
        public void Disconnect() => Said.Add("disconnect");
        public void Connect() => Said.Add("connect");
        public byte* UserName1084 => Name is null ? null : (byte*)System.Runtime.CompilerServices.Unsafe.AsPointer(ref MemoryMarshal.GetArrayDataReference(Name)); // pinned
        /// <summary>Where the copies of name and password have been.</summary>
        public readonly HashSet<nint> NamePlaces = [], PasswordPlaces = [];
        public void SetUserName(byte* name)
        {
            NamePlaces.Add((nint)name);
            SentName = Of(name);
        }
        public void SetPassword(byte* password)
        {
            PasswordPlaces.Add((nint)password);
            SentPassword = Of(password);
        }
        public bool? LogIn()
        {
            Said.Add("log in");
            return Refuses;
        }
        public void GoNext() => Said.Add("next");
        public void SetMode(int mode) => Said.Add("mode " + mode);
        public bool Answered1D { get; set; }
        public bool HasCharacter(int slot) => (Characters >> slot & 1) != 0;
        public int ServerTime1130 { get; set; }
        public ReadOnlySpan<byte> EndsOn1100 => Ends;
        public void OpenAccountPage() => Said.Add("page");
    }

    private sealed class Stage : IDisposable
    {
        public readonly Rig Rig;
        public readonly Login Task = new();
        public readonly Question Question = new();
        public readonly List<string> Sounds = [];
        public readonly EnbCharacterView View;
        public EnbLoginInterface Window => Task.Window!;
        public EnbRenderObjClass Model => View.Models1B8[0]!;

        public Stage(Rig rig, int modeBefore = 0, string? name = null)
        {
            Rig = rig;
            EnbRslSoundSystem.LoadAudioResource = (sound, priority) =>
            {
                int end = sound.IndexOf((byte)0);
                Sounds.Add(Encoding.Latin1.GetString(end < 0 ? sound : sound[..end]) + " " + priority);
                return null;
            };
            if (name is not null)
            {
                Task.Name = GC.AllocateArray<byte>(name.Length + 1, pinned: true);
                Encoding.Latin1.GetBytes(name, Task.Name);
            }
            View = new EnbCharacterView(Task, modeBefore) { Object34 = Question };
            View.SetMode(1);
        }

        public void Dispose() => EnbCharacterViewTests.Drop(View);

        public void Frame(uint time = 50)
        {
            Rig.Pass(time);
            View.UpdateView();
            View.Render(true);
        }

        public void Until(Func<bool> done)
        {
            for (int i = 0; i < 2000; i++)
            {
                if (done()) return;
                Frame();
            }
            Assert.Fail("it never comes");
        }

        public void ComeIn() => Until(() => !Window.ComesCA);

        public bool Press(EnbGadget? gadget) => Key((int)gadget!.GetNumber());
        public bool Key(int key)
        {
            var e = new EnbInputEvent { Key = (ushort)key };
            return View.Dispatcher04.Dispatch(in e);
        }

        public static void Type(EnbTextGadget? box, string text)
        {
            foreach (char c in text) Type(box, char.ToUpperInvariant(c));
        }
        public static void Type(EnbTextGadget? box, int key)
        {
            var e = new EnbInputEvent { Key = (ushort)key };
            Assert.True(box!.OnEvent(ref e, 0f, 0f, 0x100));
        }

        public (bool Enabled, float Seen)[] Buttons() => [.. Window.ButtonsB4.Select((b, i) => (b!.IsEnabled(), Text(TextNames[i]).Field2FC))];
        public EnbInterfaceTextElementRenderObj Text(string name) => EnbAttachedTexts.Instance!.Get(Encoding.ASCII.GetBytes(name + "\0"), Model);
        /// <summary>What was reported, but for the line 0x87A: now and then the avatar picks a movement at random that the installed files do not have, and says so, as in retail.</summary>
        public IEnumerable<string> Told => Rig.Said.Where(x => x != "2170");
        public string Cue => View.Narrator198!.F2EC ?? "";
    }

    private static readonly string[] TextNames = ["Name_fe01a", "Password_fe01a", "New_fe01a", "Register_fe01a", "Quit_fe01a"];

    private static void With(Action<Stage> body, int modeBefore = 0, string? name = null) => EnbCharacterViewTests.With(rig =>
    {
        using var stage = new Stage(rig, modeBefore, name);
        body(stage);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void Every_part_and_every_text_is_in_the_installed_model() => With(s =>
    {
        Assert.Equal(["disconnect", "connect"], s.Task.Said);
        Assert.Equal(("FE01A", null, null, "COMP00A", "FE_NAR_AGG"), (Name(0), Name(1), Name(2), Name(3), Name(4)));
        string? Name(int i) => s.View.Models1B8[i]?.GetName()!.ToUpperInvariant();
        Assert.Equal((1f, 1000f), (s.View.Camera68!.ZNear, s.View.Camera68.ZFar));
        Assert.Equal((EnbCharacterView.RaceColours[0], EnbCharacterView.RaceColours[0]), (s.View.RoomColour4C8, s.View.RoomColour4D4));
        Assert.NotNull(s.View.Narrator198);
        var platform = s.View.Models1B8[4]!.GetSubObjectByName("platform")!;
        Assert.True(platform.IsHidden());
        platform.ReleaseRef();
        string[] parts = ["BUTTON_NAME", "BUTTON_PASSWORD", "BUTTON_NEW", "BUTTON_REGISTRA", "EXIT"];
        for (int i = 0; i < 5; i++)
        {
            var part = s.Model.GetSubObjectByName(parts[i])!;
            Assert.Same(part, s.Window.ButtonsB4[i]!.Object30);
            part.ReleaseRef();
            Assert.NotSame(EnbAttachedTexts.Instance!.None18, s.Text(TextNames[i]));
            Assert.Equal((0x55u, 3u), (s.Window.ButtonsB4[i]!.EventMask10, s.Window.ButtonsB4[i]!.Looks60));
        }
        Assert.Equal((false, true), (s.Text("Banner_fe01a").IsHidden(), s.Text("DemoBanner_fe01a").IsHidden()));
        Assert.Equal((64, 64, false, true), (s.Window.NameA4!.Text30->MaxLength08, s.Window.PasswordA8!.Text30->MaxLength08, s.Window.NameA4.AsStars5C, s.Window.PasswordA8.AsStars5C));
        Assert.Equal("somebody", Of(s.Window.NameA4.Text30->Text00));
        Assert.True(s.Window.Open7C);
        Assert.Empty(s.Told);
    }, name: "somebody");

    [InstalledRetailFact(windowsOnly: true)]
    public void It_slides_in_and_takes_nothing_before_the_narrator_has_come() => With(s =>
    {
        Assert.All(s.Buttons(), b => Assert.Equal((false, 0.33f), b));
        Assert.Equal((0.33f, 0.33f), (s.Window.NameA4!.Text44!.Field2FC, s.Window.PasswordA8!.Text44!.Field2FC));
        foreach (int key in (int[])[0x1B, 0xD, 9]) Assert.False(s.Key(key));
        Assert.True(s.View.Plays1D4[0] is { Frame: 0f, Backwards: false });
        bool stood = false, there = false;
        s.Until(() =>
        {
            stood |= s.View.Narrator198!.F220 != 0;
            there |= s.View.Plays1D4[0].Ended;
            if (!s.Window.ComesCA) return true;
            Assert.False(stood && there && s.Window.WaitsC9);
            return false;
        });
        Assert.True(stood && there);
        Assert.All(s.Buttons(), b => Assert.Equal((true, 1f), b));
        Assert.Equal((1f, 1f), (s.Window.NameA4.Text44.Field2FC, s.Window.PasswordA8.Text44.Field2FC));
        Assert.Equal("Welcome", s.Cue);
        Assert.Equal((-1, false, false), (s.Window.BoxD0, s.Window.NameA4.Active3C, s.Window.PasswordA8.Active3C));
        Assert.DoesNotContain("log in", s.Task.Said);
        Assert.True(EnbTutorialManager.Current!.HasBeenPlayed("WelcomeReg\0"u8)); // the other greeting is not said later either
        Assert.Empty(s.Told);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void Who_comes_again_hears_less_and_can_type_the_password_at_once()
    {
        With(s =>
        {
            s.ComeIn();
            Assert.Equal("WelcomeReg", s.Cue);
            var tutorial = EnbTutorialManager.Current!;
            Assert.True(tutorial.HasBeenPlayed("Welcome"u8) && tutorial.HasBeenPlayed("WelcomeReg\0 and more"u8));
            Assert.False(tutorial.HasBeenPlayed("welcome"u8) || tutorial.HasBeenPlayed("Welcom"u8));

            string Again(long seconds)
            {
                EnbLoginInterface.Seconds = () => seconds;
                s.View.DropScreen();
                s.View.DropNarrator();
                // What a screen before it has left: a model that goes with it, another race's colour.
                s.View.SetModel(1, "FE_ROOM");
                s.View.Marked1CC[1] = true;
                s.View.SetRace(2, true);
                s.View.SetMode(1);
                Assert.Null(s.View.Models1B8[1]);
                Assert.Equal((EnbCharacterView.RaceColours[0], EnbCharacterView.RaceColours[0]), (s.View.RoomColour4C8, s.View.RoomColour4D4));
                s.ComeIn();
                Assert.Equal((1, false, true, true), (s.Window.BoxD0, s.Window.NameA4!.Active3C, s.Window.PasswordA8!.Active3C, s.Window.LogsInAC));
                return s.Cue;
            }
            Assert.Equal("ReturningUser1", Again(1_000_000_000));
            Assert.Equal("", Again(1_000_000_000));
            Assert.Equal("", Again(999_999_999));
            Assert.Equal("ReturningUser2", Again(1_000_000_001)); // is not noted down, so it comes again
            Assert.Equal("ReturningUser2", Again(1_000_000_004));
            Assert.Empty(s.Told);
        }, modeBefore: 9);
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void Each_button_and_each_key_does_its_own() => With(s =>
    {
        s.ComeIn();
        s.Sounds.Clear();
        s.Task.Said.Clear();
        var w = s.Window;
        (int, bool, bool, bool) Boxes() => (w.BoxD0, w.NameA4!.Active3C, w.PasswordA8!.Active3C, w.LogsInAC);
        Assert.True(s.Press(w.ButtonsB4[0]));
        Assert.Equal((0, true, false, false), Boxes());
        Assert.True(s.Press(w.ButtonsB4[1]));
        Assert.Equal((1, false, true, true), Boxes());
        s.Frame();
        Assert.Empty(s.Task.Said); // the box is still active
        Assert.True(s.Press(w.ButtonsB4[0]));
        Assert.Equal((0, true, false, false), Boxes());
        // The page of the emulator's accounts, as in Next's login; the window stays.
        Assert.True(s.Press(w.ButtonsB4[3]));
        Assert.Equal(["page"], s.Task.Said);
        Assert.Equal((0, true, false, false), Boxes());
        Assert.All(s.Buttons(), b => Assert.Equal((true, 1f), b));
        Assert.Empty(s.Question.Asked);

        // Tab without a box: from none to the name, to the password, to none.
        w.BoxD0 = -1;
        w.NameA4!.SetActive(false);
        Assert.True(s.Key(9));
        Assert.Equal((0, true, false, false), Boxes());
        Assert.True(s.Key(9));
        Assert.Equal((1, false, true, true), Boxes());
        Assert.True(s.Key(9));
        Assert.Equal((-1, false, true, true), Boxes());
        Assert.Equal(7, s.Sounds.Count(x => x == "Login_Mouse_Click 2"));
        Assert.False(w.OnAction(6) || w.OnAction(7) || w.OnAction(8) || w.OnAction(0) || w.OnAction(10));
        Assert.Equal(7, s.Sounds.Count(x => x == "Login_Mouse_Click 2"));

        // Whether to leave: the window waits for the answer.
        foreach (bool key in (bool[])[false, true])
        {
            s.Question.Asked.Clear();
            Assert.True(key ? s.Key(0x1B) : s.Press(w.ButtonsB4[4]));
            Assert.Equal(["YES_NO|Are you sure you want to quit?|320"], s.Question.Asked);
            Assert.All(s.Buttons(), b => Assert.Equal((false, 0.33f), b));
            s.Frame();
            Assert.True(w.WaitsC9);
            Assert.False(s.Press(w.ButtonsB4[1]));
            s.Question.Answer = 2;
            s.Frame();
            s.Question.Answer = 0;
            Assert.All(s.Buttons(), b => Assert.Equal((true, 1f), b));
            Assert.Equal((false, false), (w.WaitsC9, s.Question.Open7C));
        }
        Assert.Equal(["page"], s.Task.Said);
        s.Key(0x1B);
        s.Question.Answer = 1;
        s.Frame();
        Assert.Equal(["page", "quit"], s.Task.Said);

        // A sound when the mouse comes onto one of them.
        s.Sounds.Clear();
        s.Question.Answer = 0;
        var gadget = w.ButtonsB4[2]!;
        gadget.StartFlash(false, null);
        Assert.Empty(s.Sounds);
        gadget.StopFlash();
        gadget.Flags2C |= 4;
        gadget.StartFlash(false, null);
        Assert.Equal(["Login_Mouse_Over_Buttons 2"], s.Sounds);
        gadget.StopFlash();
        Assert.Single(s.Sounds);
        Assert.Empty(s.Told);
        var nobody = new EnbFlashingGadgetEvent();
        EnbSignalMap.Interface.Emit(0, null, ref nobody);
        Assert.Equal(["866"], s.Told);
        s.Rig.Said.Clear();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void Name_and_password_go_to_the_task() => With(s =>
    {
        s.ComeIn();
        var w = s.Window;
        s.Press(w.ButtonsB4[0]);
        Stage.Type(w.NameA4, "madeup");
        Stage.Type(w.NameA4, 9); // Tab
        Assert.False(w.PasswordA8!.Active3C);
        s.Frame();
        Assert.Equal((1, true, true), (w.BoxD0, w.PasswordA8.Active3C, w.LogsInAC));
        Stage.Type(w.PasswordA8, "notreal1");
        s.Frame();
        Assert.Equal(("madeup", "********"), (Rig.TextOf(w.NameA4!.Text44!), Rig.TextOf(w.PasswordA8.Text44!)));
        Assert.Null(s.Task.SentPassword);
        Stage.Type(w.PasswordA8, 0xD);
        s.Frame();
        Assert.Equal(("madeup", "notreal1"), (s.Task.SentName, s.Task.SentPassword));
        Assert.Equal((true, true, false, false), (w.WaitsC9, w.LoggingInD9, w.LogsInAC, w.NameA4.Active3C));
        Assert.All(s.Buttons(), b => Assert.Equal((false, 0.33f), b));
        for (int i = 0; i < 3; i++) s.Frame();
        Assert.True(w.WaitsC9); // until the answer
        Assert.Single(s.Task.Said, "log in");
        Assert.Equal("", s.Cue);

        // A question of the task on the way, "Connecting to server...": it still waits; when that is gone the player can try again.
        s.Question.Open7C = true;
        s.Frame();
        Assert.Equal((true, false), (w.WaitsC9, w.LoggingInD9));
        s.Question.Open7C = false;
        s.Frame();
        Assert.False(w.WaitsC9);
        Assert.All(s.Buttons(), b => Assert.Equal((true, 1f), b));

        // Escape and Tab in the password box do not log in.
        foreach (int key in (int[])[0x1B, 9])
        {
            s.Press(w.ButtonsB4[1]);
            Stage.Type(w.PasswordA8, key);
            s.Frame();
            s.Frame();
            Assert.Equal((false, false, false), (w.LogsInAC, w.PasswordA8.Tab39, w.PasswordA8.Escape3A));
        }
        Assert.Equal(-1, w.BoxD0);
        Assert.Single(s.Task.Said, "log in");

        // Refused at once: the narrator says so, with other words from the second time on.
        s.Task.Refuses = true;
        foreach (string words in (string[])["RejectedOnce", "RejectedTwice", "RejectedTwice"])
        {
            Assert.True(s.Key(0xD));
            Assert.Equal((words, false, false), (s.Cue, w.WaitsC9, w.LoggingInD9));
            Assert.All(s.Buttons(), b => Assert.Equal((true, 1f), b));
        }
        Assert.Equal((3, 4), (w.RefusedB0, s.Task.Said.Count(x => x == "log in")));
        Assert.Empty(s.Told);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_answer_leads_to_the_characters_or_to_the_first_one()
    {
        foreach (int characters in (int[])[0, 0b10000, 0b00001])
            With(s =>
            {
                s.ComeIn();
                s.Task.Said.Clear();
                s.Task.Characters = characters;
                s.Task.Answered1D = true;
                s.Frame();
                Assert.Equal((false, true, true, characters == 0 ? 10 : 0xD), (s.Task.Answered1D, s.Window.GoesCB, s.Window.NarratorGoesCE, s.Window.WayOutA0));
                Assert.Equal(2, s.Text("Banner_fe01a").Field440);
                Assert.Equal("FE01A.FE01A-2", s.View.Plays1D4[0].Animation!.GetName(), ignoreCase: true);
                Assert.False(s.View.Plays1D4[0].Backwards);
                Assert.True(s.View.NarratorLeaves19D);
                Assert.False(s.Press(s.Window.ButtonsB4[2]));
                bool hidden = false;
                s.Until(() =>
                {
                    if (s.View.Narrator198 is null) return true;
                    Assert.Empty(s.Task.Said);
                    hidden |= s.View.Narrator198.IsBodyHidden();
                    return false;
                });
                Assert.True(hidden);
                Assert.Equal([characters == 0 ? "mode 3" : "next"], s.Task.Said);
                Assert.Equal((characters != 0, characters != 0, false), (s.View.Marked1CC[3], s.View.Marked1CC[4], s.View.Marked1CC[0]));
                Assert.Null(s.View.Plays1D4[4].Animation);
                for (int i = 0; i < 5; i++) s.Frame();
                Assert.Single(s.Task.Said);
                Assert.Empty(s.Told);
            });
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void It_is_told_when_the_account_ends_within_a_week() => With(s =>
    {
        s.ComeIn();
        const int day = 86400, now = 20_000 * day + 80_000; // 4 October 2024, 22:13:20
        void Expect(string ends, bool told, int time = now)
        {
            s.Question.Asked.Clear();
            s.Task.Ends = Encoding.ASCII.GetBytes(ends + "\0");
            s.Task.ServerTime1130 = time;
            s.Window.EndLookedAtDA = false;
            s.Task.Answered1D = true;
            s.Frame();
            Assert.True(s.Window.EndLookedAtDA);
            Assert.Equal((told, !told), (s.Task.Answered1D, s.Window.GoesCB)); // what is told is read first
            s.Question.Close();
            s.Window.GoesCB = false;
            s.Window.WayOutA0 = 0;
            Assert.Equal(told ? ["OK_SMALL|It appears your Earth & Beyond account will expire on " + ends + ". Please use the \"Account Management\" menu to update your billing information or add a Game Time code.|320"] : [],
                s.Question.Asked);
        }
        Expect("10/11/2024", true);
        Expect("10/12/2024", false);
        Expect("10/4/2024", true);
        Expect("1/1/2001", true);
        Expect(" 10/ 5/2024 or so", true);
        Expect("10/5/2024", false, -5);
        Expect("1/3/1970", false, -5);
        Expect("1/3/1970", true, 5);
        foreach (string none in (string[])["", "never", "10/5", "10-5-2024", "13/5/2024", "10/5/1969", "10/5/2038", "99999999999/1/2024"]) Expect(none, false);
        Assert.Empty(s.Told);
    });

    /// <summary>Whether a text is anywhere in the pages of the retail heap, in use or given back.</summary>
    private static bool IsInTheHeap(ReadOnlySpan<byte> text)
    {
        var buckets = (byte*)EnbRetailHeap.GetGlobalMemoryAllocator();
        for (int i = 0; i < 0x80; i++)
            for (byte* page = *(byte**)(buckets + i * 32); page != null; page = *(byte**)page)
                if (new ReadOnlySpan<byte>(page + 12, 0x1FF0).IndexOf(text) >= 0) return true;
        return false;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void The_password_is_nowhere_when_the_window_is_gone() => EnbCharacterViewTests.With(rig =>
    {
        var s = new Stage(rig);
        s.ComeIn();
        var w = s.Window;
        // Made up for this run, so that no other test can have it in its blocks.
        string password = string.Concat(Guid.NewGuid().ToString("N").Where(char.IsLetterOrDigit).Take(24));
        byte[] whole = Encoding.ASCII.GetBytes(password);
        // A free block's link covers the first eight bytes, so the parts are looked for too.
        byte[][] parts = [whole, whole[..8], whole[8..16], whole[16..]];
        s.Press(w.ButtonsB4[1]);
        Stage.Type(w.PasswordA8, password + "xx");
        Stage.Type(w.PasswordA8, 8); // backspace
        Stage.Type(w.PasswordA8, 0x25); // left
        Stage.Type(w.PasswordA8, 0x2E); // delete
        Assert.Equal(password, Of(w.PasswordA8!.Text30->Text00));
        Assert.All(parts, p => Assert.True(IsInTheHeap(p)));
        s.Frame();
        Stage.Type(w.PasswordA8, 0xD);
        s.Frame();
        Assert.Equal(password, s.Task.SentPassword);
        // What shows it, and what has been told: only stars.
        List<string> seen = [Rig.TextOf(w.PasswordA8.Text44!), Rig.TextOf(w.NameA4!.Text44!), .. TextNames.Select(n => Rig.TextOf(s.Text(n))), .. rig.Said, .. s.Sounds, .. s.Question.Asked];
        Assert.Equal(new string('*', 24), seen[0]);
        Assert.DoesNotContain(seen, t => t.Contains(password[..8], StringComparison.OrdinalIgnoreCase));
        // The box still has it, for another try; the copy for the task has gone.
        Assert.Equal(password, Of(w.PasswordA8.Text30->Text00));
        w.PasswordA8.SetText(null, false);
        Assert.All(parts, p => Assert.False(IsInTheHeap(p)));

        // And with a box that is full at the end.
        fixed (byte* p = (byte[])[.. whole, 0]) w.PasswordA8.SetText(p, false);
        Assert.True(IsInTheHeap(whole));
        s.View.DropScreen();
        Assert.All(parts, p => Assert.False(IsInTheHeap(p)));
        s.Dispose();
        Assert.Empty(s.Told);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_step_is_said_once_or_again() => With(s =>
    {
        s.ComeIn();
        var narrator = s.View.Narrator198!;
        var tutorial = EnbTutorialManager.Current!;
        narrator.StopTalking();
        Assert.False(tutorial.HasBeenPlayed("ChooseShard\0"u8));
        var size = tutorial.ListSize;
        narrator.F2F0 = 1f;
        narrator.Narrate("ChooseShard\0"u8, false);
        Assert.Equal(("ChooseShard", 60f, true), (s.Cue, narrator.F2F0, tutorial.HasBeenPlayed("ChooseShard\0"u8)));
        Assert.NotNull(tutorial.Step);
        Assert.Equal(size + 1, tutorial.ListSize);
        narrator.StopTalking();
        narrator.Narrate("ChooseShard\0"u8, false);
        Assert.Equal("", s.Cue);
        Assert.Null(tutorial.Step);
        narrator.Narrate("ChooseShard\0"u8, true);
        Assert.Equal("ChooseShard", s.Cue);
        Assert.NotNull(tutorial.Step);
        Assert.Equal(size + 1, tutorial.ListSize);
        Assert.Empty(s.Told);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_box_that_is_come_to_is_empty_and_the_copies_are_given_back() => With(s =>
    {
        s.ComeIn();
        var w = s.Window;
        s.Press(w.ButtonsB4[0]);
        Stage.Type(w.NameA4, "madeup");
        s.Press(w.ButtonsB4[0]);
        Assert.Equal("", Of(w.NameA4!.Text30->Text00));
        Stage.Type(w.NameA4, "other");
        s.Press(w.ButtonsB4[1]);
        Assert.Equal("other", Of(w.NameA4.Text30->Text00));
        Stage.Type(w.PasswordA8, "notreal2");
        // A copy that is not given back has a place of its own each time.
        s.Task.Refuses = true;
        for (int i = 0; i < 200; i++) Assert.True(s.Key(0xD));
        Assert.Equal(200, s.Window.RefusedB0);
        Assert.Equal(("other", "notreal2"), (s.Task.SentName, s.Task.SentPassword));
        Assert.InRange(s.Task.NamePlaces.Count, 1, 199);
        Assert.InRange(s.Task.PasswordPlaces.Count, 1, 199);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_narrator_falls_silent_with_it_and_each_gadget_goes_once() => With(s =>
    {
        s.ComeIn();
        Assert.Equal("Welcome", s.Cue);
        Assert.Equal(1, EnbInterfaceLayoutMap.Instance!.Files.Find("fa_fe01a.ini")!.UseCount);
        var gone = new List<EnbGadget?>();
        EnbSignalHandler<EnbDestroyGadgetEvent> note = (object target, ref EnbDestroyGadgetEvent e, nuint key, object? sender) => gone.Add(e.Gadget);
        EnbGadget[] all = [.. s.Window.ButtonsB4.Select(b => b!), s.Window.NameA4!, s.Window.PasswordA8!];
        foreach (var gadget in all) EnbSignalMap.Interface.Connect(gadget.SignalKey, this, note);
        s.View.DropScreen();
        Assert.Equal(all, gone);
        Assert.Equal("", s.Cue);
        Assert.Null(EnbInterfaceLayoutMap.Instance.Files.Find("fa_fe01a.ini"));
        foreach (var gadget in all) EnbSignalMap.Interface.Disconnect(gadget.SignalKey, this, note);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_hundred_windows_leave_nothing_behind_and_a_frame_makes_nothing() => With(s =>
    {
        s.ComeIn();
        s.Press(s.Window.ButtonsB4[1]);
        Stage.Type(s.Window.PasswordA8, "abc");
        s.Frame();
        EnbAllocations.None(500, () =>
        {
            s.Rig.Now += 16;
            s.View.UpdateView();
        });
        // With a letter typed in each frame, and one taken away.
        EnbRslSoundSystem.LoadAudioResource = (_, _) => null;
        bool typed = false;
        EnbAllocations.None(100, () =>
        {
            s.Rig.Now += 16;
            var e = new EnbInputEvent { Key = (typed = !typed) ? (ushort)'D' : (ushort)8 };
            s.Window.PasswordA8!.OnEvent(ref e, 0f, 0f, 0x100);
            s.View.UpdateView();
        });

        (int, int, int, int, int, uint, int, int) before = default;
        (int, int, int, int, int, uint, int, int) Now() => (EnbMaterialBlocks.LiveOfThread, EnbManagedHandles.Live, EnbSurfaceClass.LiveOfThread, EnbRuntimeHeap.LiveOfThread, EnbBridgeMeshPoolNode.TotalCount,
            EnbSignalMap.Interface.Count, EnbAttachedTexts.Instance!.Count, s.View.Dispatcher04.Count);
        for (int i = 0; i < 100; i++)
        {
            s.View.DropScreen();
            s.View.DropNarrator();
            Assert.Null(s.View.Models1B8[0]);
            Assert.Equal((0, 0), (s.View.Dispatcher04.Count, EnbAttachedTexts.Instance!.Count));
            s.View.SetMode(1);
            s.Press(s.Window.ButtonsB4[2]);
            var button = s.Window.ButtonsB4[0]!.Object30!;
            button.AddRef();
            s.View.UpdateView();
            s.View.DropScreen();
            Assert.Equal(1, button.RefCount);
            button.ReleaseRef();
            s.View.DropNarrator();
            if (i == 9) before = Now();
            if (i > 9) Assert.Equal(before, Now());
            s.View.SetMode(1);
        }
        Assert.Empty(s.Told);
        Assert.Null(EnbInputGadget.ActiveUI);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void Without_the_model_the_animation_or_the_narrator_nothing_hangs() => With(s =>
    {
        // No narrator: nobody greets, and the player can log in.
        s.View.DropNarrator();
        s.Frame();
        Assert.True(s.Window.ComesCA); // the model is on its way
        s.ComeIn();
        Assert.All(s.Buttons(), b => Assert.Equal((true, 1f), b));
        s.Task.Refuses = true;
        s.Key(0xD);
        Assert.Equal(1, s.Window.RefusedB0);
        // No animation: it is there, and gone, at once.
        s.View.StopPlay(0);
        s.Window.ComesCA = true;
        s.Frame();
        Assert.False(s.Window.ComesCA);
        s.Task.Said.Clear();
        s.View.SetPlay(4, "FE01A.FE01A-1");
        s.Task.Answered1D = true;
        s.Frame();
        s.Until(() => s.Task.Said.Count > 0);
        s.View.StopPlay(0); // a model without a movement counts as through in each frame
        for (int i = 0; i < 3; i++) s.Frame();
        Assert.Equal(["mode 3"], s.Task.Said); // once
        Assert.Null(s.View.Plays1D4[4].Animation);

        // A window without its model takes nothing and gives nothing.
        s.View.DropScreen();
        var empty = new EnbLoginInterface(s.View, s.View.View1C!.Scene, s.Task);
        Assert.NotNull(empty.NameA4);
        empty.SetView(null, false);
        empty.Release();
        Assert.Empty(s.Told);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_mirrors_are_those_of_the_room_and_a_text_that_dims_is_drawn_again() => With(s =>
    {
        s.ComeIn();
        s.View.DropScreen();
        s.View.Reflections3A4!.Axis = 77; // which is read anew with the room
        s.View.SetMode(1);
        Assert.Equal(1, s.View.Reflections3A4.Axis); // BACK-100000 of envmaps.ini: Y
        s.ComeIn();
        foreach (bool on in (bool[])[false, true])
        {
            foreach (string name in TextNames) s.Text(name).Byte4C5 = 1;
            s.Window.SetReady(on);
            Assert.All(TextNames, name => Assert.Equal(0, s.Text(name).Byte4C5));
        }
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_question_while_it_comes_does_not_make_it_ready_and_what_is_told_at_the_end_does_not_stop_it() => With(s =>
    {
        s.Question.Open7C = true;
        s.Frame();
        s.Question.Open7C = false;
        s.Frame();
        Assert.Equal((true, true), (s.Window.ComesCA, s.Window.WaitsC9));
        Assert.All(s.Buttons(), b => Assert.Equal((false, 0.33f), b));
        s.ComeIn();
        Assert.False(s.Window.WaitsC9);

        s.Task.Ends = Encoding.ASCII.GetBytes("1/1/2001\0");
        s.Task.ServerTime1130 = 1_700_000_000;
        s.Task.Answered1D = true;
        s.Frame();
        s.Frame();
        Assert.Equal((true, false), (s.Question.Open7C, s.Window.WaitsC9));
        Assert.All(s.Buttons(), b => Assert.Equal((true, 1f), b));
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void One_box_is_left_for_the_other_and_both_for_the_login() => With(s =>
    {
        s.ComeIn();
        var w = s.Window;
        s.Press(w.ButtonsB4[0]);
        EnbInputGadget.ActiveUI = null; // so that nobody but the window makes it inactive
        s.Press(w.ButtonsB4[1]);
        Assert.Equal((false, true), (w.NameA4!.Active3C, w.PasswordA8!.Active3C));
        EnbInputGadget.ActiveUI = null;
        s.Press(w.ButtonsB4[0]);
        Assert.Equal((true, false), (w.NameA4.Active3C, w.PasswordA8.Active3C));

        // From the password to none and round to the name: Enter is still what logs in.
        s.Press(w.ButtonsB4[1]);
        s.Key(9);
        s.Key(9);
        Assert.Equal((0, true), (w.BoxD0, w.LogsInAC));

        w.LogsInAC = false;
        w.PasswordA8.SetActive(true);
        EnbInputGadget.ActiveUI = null;
        w.NameA4.SetActive(true);
        Assert.True(w.NameA4.Active3C && w.PasswordA8.Active3C);
        s.Task.Refuses = true;
        Assert.True(s.Key(0xD));
        Assert.Equal((false, false), (w.NameA4.Active3C, w.PasswordA8.Active3C));
    });
}
