using System.Runtime.InteropServices;
using System.Text;
using EnbNext.Engine.Packets;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The name of a new character and its galaxy (ui_shard.cpp 00615A50) on the character view, with the installed model and texts.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbShardInterfaceTests : IDisposable
{
    private readonly EnbCharacterViewTests _globals = new(); // puts back the people, the tutorial and the sound
    private readonly IEnbInputHost? _host = EnbInputHandlers.Host;

    public EnbShardInterfaceTests()
    {
        EnbInputHandlers.Host = new EnbInputGadgetTests.Window();
        EnbInputGadget.ActiveUI = null;
    }

    public void Dispose()
    {
        EnbInputHandlers.Host = _host;
        EnbInputGadget.ActiveUI = null;
        _globals.Dispose();
    }

    private static string Of(byte* text) => Encoding.Latin1.GetString(MemoryMarshal.CreateReadOnlySpanFromNullTerminated(text));

    private sealed class Question : IEnbViewQuestion
    {
        public int Answer;
        public bool Open7C { get; set; }
        public void Ask(ReadOnlySpan<byte> kind, ReadOnlySpan<byte> text, int width) => Open7C = true;
        public int TakeAnswer(ReadOnlySpan<byte> kind) => Answer;
        public void Close() => Open7C = false;
    }

    /// <summary>A server: its name, its number, how many are on it, how many it holds, whether it can be chosen.</summary>
    private readonly record struct Server(string Name, int Id, int Load, int Room, short Open = 1);

    private sealed class Login : IEnbShardTask, IDisposable
    {
        public readonly List<string> Said = [];
        public EnbShardInterface? Window;
        private readonly EnbGlobalServerNode* _head = EnbRetailHeap.AllocateMemory<EnbGlobalServerNode>();

        public Login() => _head->Next = _head->Previous = _head;

        public void Set(params Server[] servers)
        {
            for (var node = _head->Next; node != _head;)
            {
                var next = node->Next;
                EnbRetailHeap.FreeMemory(node);
                node = next;
            }
            _head->Next = _head->Previous = _head;
            foreach (var one in servers)
            {
                var node = EnbRetailHeap.AllocateMemory<EnbGlobalServerNode>();
                EnbGlobalServerInfo.Construct(&node->Server);
                Encoding.Latin1.GetBytes(one.Name, new Span<byte>(node->Server.Name, 0x40));
                (node->Server.Field48, node->Server.Field54, node->Server.Field58, node->Server.Field5C) = (one.Id, one.Load, one.Room, one.Open);
                node->Next = _head;
                node->Previous = _head->Previous;
                _head->Previous->Next = node;
                _head->Previous = node;
            }
        }

        public void Dispose()
        {
            Set();
            EnbRetailHeap.FreeMemory(_head);
        }

        public IEnbInterfaceMouse? Mouse18 => null;
        public void Quit() => Said.Add("quit");
        public EnbInterfaceWindow? MakeScreen(EnbCharacterView view, IEnbSceneClass scene, int mode, int modeBefore) => Window = mode == 5 ? new EnbShardInterface(view, scene, this) : null;
        public int ModeBefore28 { get; set; } = 6;
        public bool Answered1D { get; set; }
        public int Answer20 { get; set; } = 77;
        public int Error1090 { get; set; } = 77;
        public EnbGlobalServerNode* Servers => _head;
        public void Create(EnbClientAvatarData looks, EnbShipData* ship, int server, bool skipsTutorial)
        {
            var name = looks.Bytes.AsSpan(0xD4, 0x14);
            Said.Add($"create {Encoding.Latin1.GetString(name[..name.IndexOf((byte)0)])} on {server} {skipsTutorial} {ship != null}");
        }
        public void GoNext() => Said.Add("next");
        public void GoBack() => Said.Add("back");
        public void SetMode(int mode) => Said.Add("mode " + mode);
        public bool TutorialCompleted { get; set; }
    }

    private sealed class Stage : IDisposable
    {
        public readonly Rig Rig;
        public readonly Login Task;
        public readonly Question Question = new();
        public readonly List<string> Sounds = [];
        public readonly EnbCharacterView View;
        public EnbShardInterface Window => Task.Window!;
        public EnbRenderObjClass Model => View.Models1B8[0]!;

        public Stage(Rig rig, Login task)
        {
            Rig = rig;
            Task = task;
            EnbRslSoundSystem.LoadAudioResource = (sound, priority) =>
            {
                int end = sound.IndexOf((byte)0);
                Sounds.Add(Encoding.Latin1.GetString(end < 0 ? sound : sound[..end]) + " " + priority);
                return null;
            };
            View = new EnbCharacterView(Task, 6) { Object34 = Question };
            if (task.ModeBefore28 != 2)
            {
                View.SetModel(3, "comp00a"); // as the screens before leave them
                View.SetModel(4, "FE_NAR_AGG");
            }
            else View.Looks88.Bytes[0x10] = 2; // a Progen, who has no galaxy yet
            View.SetMode(5);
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

        public bool Press(EnbGadget? gadget) => Key((int)gadget!.GetNumber());
        public bool Key(int key)
        {
            var e = new EnbInputEvent { Key = (ushort)key };
            return View.Dispatcher04.Dispatch(in e);
        }

        public void Type(string text)
        {
            foreach (char c in text)
            {
                var e = new EnbInputEvent { Key = char.ToUpperInvariant(c), Flags = char.IsUpper(c) ? (ushort)0x100 : (ushort)0 };
                Assert.True(Window.Name98!.OnEvent(ref e, 0f, 0f, 0x100));
            }
        }

        public EnbInterfaceTextElementRenderObj Text(string name) => EnbAttachedTexts.Instance!.Get(Encoding.ASCII.GetBytes(name + "\0"), Model);
        public string[] Rows() => [.. Enumerable.Range(0, 6).Select(i => $"{Rig.TextOf(Text($"Galaxy{i:00}_fe02a"))}|{Rig.TextOf(Text($"Pop{i:00}_fe02a"))}|{(Window.ButtonsA0[i]!.IsEnabled() ? "on" : "off")}{(Window.ButtonsA0[i]!.Flash20.Present ? " flashes" : "")}")];
        public (bool Enabled, float Seen) Button(int i) => (Window.ButtonsA0[i]!.IsEnabled(), Text(TextNames[i]).Field2FC);
        public (bool, bool)[] Arrows() => [.. Window.ArrowsC8.Select(a => (a!.IsEnabled(), a.Object30!.IsHidden()))];
        public string NameNow => Of(Window.Name98!.Text30->Text00);
        public string? NameTexture => Window.ButtonsA0[7]!.GetTexture()?.Name.ToLowerInvariant();
        public string Cue => View.Narrator198!.F2EC ?? "";
        /// <summary>What was reported, but for the line 0x87A: now and then the avatar picks a movement at random that the installed files do not have, and says so, as in retail.</summary>
        public IEnumerable<string> Told => Rig.Said.Where(x => x != "2170");
    }

    private static readonly string[] TextNames = ["Galaxy00_fe02a", "Galaxy01_fe02a", "Galaxy02_fe02a", "Galaxy03_fe02a", "Galaxy04_fe02a", "Galaxy05_fe02a", "Skip_fe02a", "Name_fe02a", "Accept_fe02a", "Back_fe02a"];
    private static readonly Server[] Two = [new("Second", 12, 40, 100), new("First", 11, 9, 100)];

    private static void With(Action<Stage> body, Server[]? servers = null, bool tutorial = false, int modeBefore = 6) => EnbCharacterViewTests.With(rig =>
    {
        using var task = new Login { TutorialCompleted = tutorial, ModeBefore28 = modeBefore };
        task.Set(servers ?? Two);
        using var stage = new Stage(rig, task);
        body(stage);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void Every_part_and_every_text_is_in_the_installed_model()
    {
        With(s =>
        {
            Assert.Equal("FE02A", s.Model.GetName(), ignoreCase: true);
            string[] parts = ["button_shard00", "button_shard01", "button_shard02", "button_shard03", "button_shard04", "button_shard05", "skip", "name", "button_cancel", "exit", "button_up", "button_down"];
            var buttons = s.Window.ButtonsA0.Concat(s.Window.ArrowsC8).ToArray();
            for (int i = 0; i < 12; i++)
            {
                var part = s.Model.GetSubObjectByName(parts[i])!;
                Assert.Same(part, buttons[i]!.Object30);
                part.ReleaseRef();
                Assert.Equal((0x55u, 3u), (buttons[i]!.EventMask10, buttons[i]!.Looks60));
            }
            Assert.All(TextNames, n => Assert.NotSame(EnbAttachedTexts.Instance!.None18, s.Text(n)));
            Assert.Equal((0, 0), (s.Task.Answer20, s.Task.Error1090));
            Assert.Equal(("Click to set Name", 0x14, 0x88u), (s.NameNow, s.Window.Name98!.Text30->MaxLength08, s.Window.Name98.Flags7C));
            Assert.Equal(["fontshoosh.wav 2"], s.Sounds);
            Assert.All(Enumerable.Range(0, 10), i => Assert.Equal((false, 0.33f), s.Button(i)));
            Assert.All(Enumerable.Range(0, 6), i => Assert.Equal(0.33f, s.Text($"Pop{i:00}_fe02a").Field2FC));
            Assert.Equal((1f, 1000f), (s.View.Camera68!.ZNear, s.View.Camera68.ZFar));
            Assert.NotEqual(EnbCharacterView.RaceColours[2], s.View.RoomColour4D4);
            Assert.Empty(s.Told);
        });
        // From the screen of the characters: with the narrator's stage and the colour of the race.
        With(s =>
        {
            Assert.Equal(("COMP00A", "FE_NAR_AGG"), (s.View.Models1B8[3]!.GetName()!.ToUpperInvariant(), s.View.Models1B8[4]!.GetName()!.ToUpperInvariant()));
            Assert.Equal(EnbCharacterView.RaceColours[2], s.View.RoomColour4C8);
            var platform = s.View.Models1B8[4]!.GetSubObjectByName("platform")!;
            Assert.True(platform.IsHidden());
            platform.ReleaseRef();
            Assert.NotNull(s.View.Narrator198);
        }, modeBefore: 2);
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void The_galaxies_stand_there_the_emptiest_first()
    {
        // As many on two of them: in the order they came. One that is closed is left out. The first is chosen at the start (Next's own).
        With(s =>
        {
            s.Until(() => !s.Window.ComesD2);
            Assert.Equal(["Empty|0% full|on flashes", "A|10% full|on", "B|11% full|on", "Full|FULL|on", "Over|FULL|on", "||off"], s.Rows());
            Assert.Equal((5, 0, 0), (s.Window.GalaxyCount, s.Window.Chosen90, s.Window.First8C));
            Assert.Equal([(true, true), (true, true)], s.Arrows()); // both on, and none is seen
            Assert.Equal([false, false, false, false, false, true], Enumerable.Range(0, 6).Select(i => s.Text($"Pop{i:00}_fe02a").IsHidden()));
            Assert.True(s.Press(s.Window.ButtonsA0[2]));
            Assert.Equal(["Empty|0% full|on", "A|10% full|on", "B|11% full|on flashes", "Full|FULL|on", "Over|FULL|on", "||off"], s.Rows());
            Assert.Equal(2, s.Window.Chosen90);
            Assert.True((s.Window.ButtonsA0[2]!.Flags2C & 0x800) != 0 && (s.Window.ButtonsA0[0]!.Flags2C & 0x800) == 0);
            Assert.Empty(s.Told);
        }, [new("Full", 1, 90, 100), new("A", 2, 9, 100), new("Closed", 3, 0, 100, 0), new("B", 4, 9, 91), new("Over", 5, 500, 100), new("Empty", 6, 0, 0)]);

        // More than six: the arrows.
        With(s =>
        {
            s.Until(() => !s.Window.ComesD2);
            var w = s.Window;
            string Seen() => string.Concat(s.Rows().Select(r => r[0]));
            Assert.Equal("ABCDEF", Seen());
            w.OnAction(EnbShardInterface.ActionUp);
            Assert.Equal((0, "ABCDEF"), (w.First8C, Seen()));
            Assert.True(s.Press(w.ArrowsC8[1]));
            Assert.Equal((1, "BCDEFG"), (w.First8C, Seen()));
            Assert.Equal([(true, false), (true, false)], s.Arrows());
            Assert.DoesNotContain(s.Rows(), r => r.EndsWith("flashes")); // the chosen one is above
            Assert.True(s.Press(w.ButtonsA0[5]));
            Assert.Equal(6, w.Chosen90);
            s.Press(w.ArrowsC8[1]);
            s.Press(w.ArrowsC8[1]);
            Assert.Equal((2, "CDEFGH"), (w.First8C, Seen()));
            Assert.Equal([(true, false), (false, true)], s.Arrows());
            Assert.EndsWith("flashes", s.Rows()[4]);
            s.Press(w.ArrowsC8[0]);
            Assert.Equal((1, "BCDEFG"), (w.First8C, Seen()));
            Assert.Equal(6, s.Sounds.Count(x => x == "ButtonClick02.wav 2"));
        }, [.. "ABCDEFGH".Select((c, i) => new Server(c.ToString(), i, i, 100))]);

        // None at all.
        With(s =>
        {
            s.Until(() => !s.Window.ComesD2);
            Assert.All(s.Rows(), r => Assert.Equal("||off", r));
            Assert.Equal((-1, 0), (s.Window.Chosen90, s.Window.GalaxyCount));
            s.Press(s.Window.ButtonsA0[7]);
            s.Type("Name");
            s.Frame();
            Assert.False(s.Button(8).Enabled);
            Assert.True(s.Key(0xD));
            Assert.Empty(s.Task.Said);
        }, []);
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void A_name_and_a_galaxy_make_the_character() => With(s =>
    {
        foreach (int key in (int[])[0x1B, 0xD]) Assert.False(s.Key(key));
        s.Until(() => !s.Window.ComesD2);
        var w = s.Window;
        Assert.Equal("ChooseShard", s.Cue);
        Assert.Equal((false, 0.33f), s.Button(8));
        Assert.Equal((false, 0.33f), s.Button(6)); // no tutorial played yet
        Assert.All((int[])[0, 1, 7, 9], i => Assert.Equal((true, 1f), s.Button(i)));
        s.Frame();
        Assert.False(w.Named9C); // the words of the box are no name
        Assert.True(s.Key(0xD));
        Assert.Empty(s.Task.Said);
        Assert.True(s.Press(w.ButtonsA0[7]));
        Assert.Equal(("", true, "co0102nw.tga"), (s.NameNow, w.Name98!.Active3C, s.NameTexture));
        s.Type("mAdeUPname");
        Assert.True(w.Name98.Active3C);
        s.Frame();
        Assert.Equal(("Madeupname", true, "co0102nw_gd.tga"), (s.NameNow, w.Named9C, s.NameTexture));
        Assert.Equal("Madeupname", Rig.TextOf(w.Name98.Text44!));
        Assert.Equal((true, 1f), s.Button(8));
        // Empty again: no name.
        for (int i = 0; i < 10; i++)
        {
            var back = new EnbInputEvent { Key = 8 };
            w.Name98.OnEvent(ref back, 0f, 0f, 0x100);
        }
        s.Frame();
        Assert.Equal((false, "co0102nw.tga", false), (w.Named9C, s.NameTexture, s.Button(8).Enabled));
        s.Type("a1b-c"); // letters only
        s.Frame();
        Assert.Equal("Abc", s.NameNow);
        s.Type("defghijklmnopqrstuvw");
        s.Frame();
        Assert.Equal("Abcdefghijklmnop", s.NameNow); // sixteen
        s.Frame();
        s.Press(w.ButtonsA0[1]);
        Assert.True(s.Key(0xD));
        Assert.Equal(["create Abcdefghijklmnop on 12 False True"], s.Task.Said);
        Assert.Equal((true, false), (w.WaitsE8, w.Name98.Active3C));
        Assert.All(Enumerable.Range(0, 10), i => Assert.Equal((false, 0.33f), s.Button(i)));
        Assert.False(s.Key(0xD) || s.Press(w.ButtonsA0[9]));

        // The answer is no: the narrator says why, the name is gone; after the message of the task the player can try again.
        foreach (var (code, words) in ((int, string)[])[(8, "NameTaken"), (9, "NameWithNumbers"), (10, "NameTooShort"), (11, "NameNoVowels"), (12, "NameRepeatCharacters"), (13, "NameRestricted"), (7, "")])
        {
            s.View.Narrator198!.F2EC = null;
            w.Named9C = true;
            s.Task.Answer20 = 2;
            s.Task.Error1090 = code;
            s.Question.Open7C = true;
            s.Frame();
            Assert.Equal((words, "Click to set Name", false, "co0102nw.tga"), (s.Cue, s.NameNow, w.Named9C, s.NameTexture));
            Assert.Equal((0, 0, true), (s.Task.Answer20, s.Task.Error1090, w.AskedD1));
            s.Question.Open7C = false;
            s.Frame();
            Assert.Equal((false, false), (w.AskedD1, w.WaitsE8));
            Assert.Equal((true, 1f), s.Button(7));
        }

        // The answer is yes, when the characters have come too: the narrator says so, and when he has, the way out.
        s.Press(w.ButtonsA0[7]);
        s.Type("another");
        s.Frame();
        s.Key(0xD);
        Assert.Equal("create Another on 12 False True", s.Task.Said[^1]);
        s.Task.Answer20 = 1;
        s.Frame();
        Assert.Equal(1, s.Task.Answer20);
        s.Task.Answered1D = true;
        s.Frame();
        Assert.Equal((0, "AllGood", false), (s.Task.Answer20, s.Cue, w.GoesD3));
        s.Sounds.Clear();
        s.Until(() => w.GoesD3);
        Assert.Equal(["fontshoosh.wav 2"], s.Sounds.Where(x => x.StartsWith("fontshoosh")));
        Assert.Equal("FE02A.FE02A-2", s.View.Plays1D4[0].Animation!.GetName(), ignoreCase: true);
        Assert.True(s.View.NarratorLeaves19D);
        Assert.False(s.Task.TutorialCompleted);
        Assert.Equal(2, s.Task.Said.Count);
        s.Until(() => !w.GoesD3);
        Assert.Equal(("next", true), (s.Task.Said[^1], s.Task.TutorialCompleted));
        Assert.NotNull(s.View.Narrator198);
        Assert.Empty(s.Told);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void Who_has_played_the_tutorial_can_leave_it_out() => With(s =>
    {
        s.Until(() => !s.Window.ComesD2);
        Assert.Equal((true, 1f), s.Button(6));
        Assert.True(s.Press(s.Window.ButtonsA0[6]));
        Assert.Equal((true, "Skipping Beginner Tutorial"), (s.Window.Skips9D, Rig.TextOf(s.Text("Skip_fe02a"))));
        s.Press(s.Window.ButtonsA0[7]);
        s.Type("some");
        s.Frame();
        s.Press(s.Window.ButtonsA0[8]);
        Assert.Equal(["create Some on 11 True True"], s.Task.Said);
        s.Question.Open7C = true;
        s.Frame();
        s.Question.Open7C = false;
        s.Frame();
        s.Press(s.Window.ButtonsA0[6]);
        Assert.Equal((false, "Playing with Beginner Tutorial"), (s.Window.Skips9D, Rig.TextOf(s.Text("Skip_fe02a"))));
    }, tutorial: true);

    [InstalledRetailFact(windowsOnly: true)]
    public void Back_and_out()
    {
        foreach (int before in (int[])[6, 2])
            With(s =>
            {
                s.Until(() => !s.Window.ComesD2);
                var w = s.Window;
                // Whether to leave; a no: as it was.
                Assert.True(s.Key(0x1B));
                Assert.True(w.AskedD1);
                s.Frame();
                Assert.False(s.Press(w.ButtonsA0[9]));
                s.Question.Answer = 2;
                s.Frame();
                s.Question.Answer = 0;
                s.Frame();
                Assert.False(w.AskedD1);
                Assert.Empty(s.Task.Said);
                Assert.False(w.OnAction(11) || w.OnAction(15) || w.OnAction(0));

                s.Press(w.ButtonsA0[7]);
                Assert.True(s.Press(w.ButtonsA0[9]));
                Assert.Equal((true, false, 10), (w.GoesD3, w.Name98!.Active3C, w.WayOut94));
                Assert.True(s.View.Plays1D4[0].Backwards);
                Assert.Equal("", s.Cue);
                Assert.All(Enumerable.Range(0, 10), i => Assert.Equal((false, 0.33f), s.Button(i)));
                Assert.False(s.Press(w.ButtonsA0[9]));
                s.Until(() => !w.GoesD3);
                Assert.Equal([before == 2 ? "mode 2" : "back"], s.Task.Said);
                Assert.Null(s.View.Narrator198);
                Assert.False(s.Task.TutorialCompleted);
                Assert.Empty(s.Told);
            }, modeBefore: before);
    }

    [Fact]
    public void A_name_has_one_capital_and_at_most_sixteen_letters()
    {
        foreach (var (name, to) in ((string, string)[])[("", ""), ("a", "A"), ("ABC", "Abc"), ("aBcDeFgHiJkLmNoPqR", "Abcdefghijklmnop"), ("\u00e9T", "\u00e9t"), ("ab\0cd", "Ab")])
        {
            var into = new byte[0x11];
            into.AsSpan().Fill(7);
            EnbShardInterface.Normalize(Encoding.Latin1.GetBytes(name), into);
            Assert.Equal(to, Encoding.Latin1.GetString(into[..Array.IndexOf(into, (byte)0)]));
        }
    }

    [Fact]
    public void A_vector_takes_an_entry_at_any_place()
    {
        EnbHeapVector<int> v = default;
        v.Construct();
        int value = 5;
        v.Insert(0, &value);
        foreach (var (at, what) in ((int, int)[])[(0, 1), (2, 9), (1, 3), (3, 7)]) { value = what; v.Insert(at, &value); }
        Assert.Equal([1, 3, 5, 7, 9], v.Entries.ToArray());
        Assert.Equal(8, v.Room);
        value = 4;
        v.Insert(2, &v.First[4]); // one of its own
        Assert.Equal([1, 3, 9, 5, 7, 9], v.Entries.ToArray());
        v.Destruct();
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void A_hundred_windows_leave_nothing_behind_and_a_frame_makes_nothing() => With(s =>
    {
        s.Until(() => !s.Window.ComesD2);
        EnbRslSoundSystem.LoadAudioResource = (_, _) => null;
        void Frames() => EnbAllocations.None(200, () =>
        {
            s.Rig.Now += 16;
            s.View.UpdateView();
        });
        Frames();
        // A name without a galaxy: the button stays off, and the box is looked at in each frame.
        s.Window.Chosen90 = -1;
        s.Press(s.Window.ButtonsA0[7]);
        s.Type("some");
        s.Frame();
        Assert.True(s.Window.Named9C && !s.Button(8).Enabled);
        Frames();
        s.Press(s.Window.ButtonsA0[0]);
        Frames();

        (int, int, int, int, int, uint, int, int, uint) before = default;
        (int, int, int, int, int, uint, int, int, uint) Now() => (EnbMaterialBlocks.LiveOfThread, EnbManagedHandles.Live, EnbSurfaceClass.LiveOfThread, EnbRuntimeHeap.LiveOfThread, EnbBridgeMeshPoolNode.TotalCount,
            EnbSignalMap.Interface.Count, EnbAttachedTexts.Instance!.Count, s.View.Dispatcher04.Count, 0);
        for (int i = 0; i < 100; i++)
        {
            s.View.DropScreen();
            Assert.Null(s.View.Models1B8[0]);
            Assert.Equal((0, 0), (s.View.Dispatcher04.Count, EnbAttachedTexts.Instance!.Count));
            s.View.SetMode(5);
            var button = s.Window.ButtonsA0[0]!.Object30!;
            button.AddRef();
            s.View.UpdateView();
            var window = s.Window;
            Assert.NotEqual(0, window.GalaxyRoom);
            s.View.DropScreen();
            Assert.Equal(0, window.GalaxyRoom);
            Assert.Null(EnbInterfaceLayoutMap.Instance!.Files.Find("fa_fe02a.ini"));
            Assert.Equal(1, button.RefCount);
            button.ReleaseRef();
            if (i == 9) before = Now();
            if (i > 9) Assert.Equal(before, Now());
            s.View.SetMode(5);
        }
        Assert.Empty(s.Told);
        Assert.Null(EnbInputGadget.ActiveUI);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void Without_the_animation_or_the_narrator_nothing_hangs() => With(s =>
    {
        s.View.DropNarrator();
        s.View.StopPlay(0);
        s.Frame();
        Assert.False(s.Window.ComesD2);
        s.Task.Answer20 = 3;
        s.Task.Error1090 = 8;
        s.Frame();
        s.Press(s.Window.ButtonsA0[9]);
        s.Until(() => s.Task.Said.Count > 0);
        Assert.Equal(["back"], s.Task.Said);
        Assert.Empty(s.Told);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_narrator_comes_back_to_it_and_tells_it_once() => With(s =>
    {
        s.Until(() => !s.Window.ComesD2);
        Assert.Equal("ChooseShard", s.Cue);
        s.View.DropScreen();
        s.View.Narrator198!.StopTalking();
        s.Until(() => !s.View.NarratorAway19C);
        s.View.SetNarratorAway(true);
        s.Until(() => s.View.Narrator198.IsBodyHidden());
        s.View.SetMode(5);
        Assert.False(s.View.NarratorLeaves19D);
        s.Until(() => !s.Window.ComesD2);
        Assert.Equal("", s.Cue);

        // Who does not leave after all can go on, whatever the window waited for.
        s.Key(0x1B);
        (s.Window.AskedD1, s.Window.WaitsE8) = (false, true);
        s.Question.Answer = 2;
        s.Frame();
        Assert.False(s.Window.WaitsE8);
        foreach (string name in TextNames) s.Text(name).Byte4C5 = 1;
        s.Question.Answer = 0;
        Assert.True(s.Press(s.Window.ButtonsA0[9]));
        Assert.All(TextNames, name => Assert.Equal(0, s.Text(name).Byte4C5));
    });
}
