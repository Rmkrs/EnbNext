using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The login task (tsk_login.cpp 007675D0) from the start of the client to a session, with the real windows, the real connection and packets this test makes. The test is the kernel (00443820: input, step, picture), the
/// player at the keyboard and the mouse, and the global server. Names, passwords and tickets are made up.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbLoginTaskTests : IDisposable
{
    private readonly EnbLoginInterfaceTests _globals = new(); // puts back the people, the tutorial, the sound, the host
    private readonly delegate*<byte*, EnbPacket*> _factory = EnbStreamConnection.PacketFromFrame;
    private readonly EnbInputState? _state = EnbInputHandlers.State;
    private readonly IEnbFileFactory? _writing = EnbIniClass.WritingFiles;
    private readonly byte[]?[] _arguments = EnbCommandLineIterator.Arguments;
    private readonly int _argumentCount = EnbCommandLineIterator.ArgumentCount;
    private readonly EnbTutorialManager? _tutorial = EnbTutorialManager.Current;

    public EnbLoginTaskTests()
    {
        EnbPacketFactory.Install();
        EnbInputHandlers.State = new EnbInputState();
        EnbCommandLineIterator.Arguments = [];
        EnbCommandLineIterator.ArgumentCount = 0;
    }

    public void Dispose()
    {
        EnbStreamConnection.PacketFromFrame = _factory;
        EnbInputHandlers.State = _state;
        EnbIniClass.WritingFiles = _writing;
        EnbCommandLineIterator.Arguments = _arguments;
        EnbCommandLineIterator.ArgumentCount = _argumentCount;
        _globals.Dispose();
    }

    private static void Arguments(params string[] all)
    {
        EnbCommandLineIterator.Arguments = [.. all.Select(a => Encoding.Latin1.GetBytes(a + "\0"))];
        EnbCommandLineIterator.ArgumentCount = all.Length;
    }

    private static string Of(ReadOnlySpan<byte> text)
    {
        int end = text.IndexOf((byte)0);
        return Encoding.Latin1.GetString(end < 0 ? text : text[..end]);
    }

    private static string Of(byte* text) => Encoding.Latin1.GetString(MemoryMarshal.CreateReadOnlySpanFromNullTerminated(text));

    /// <summary>A connection that is not there at once: what its slots answer is written here.</summary>
    private static class Slow
    {
        public static bool IsConnected, Answers, Connects, Lost, FailsAtOnce;
        public static int Deleted;
        /// <summary>The opcodes of what the task has sent.</summary>
        public static readonly List<int> Sent = [];
        private static readonly EnbConnectionVt* s_table = Make();

        private static EnbConnectionVt* Make()
        {
            var table = (EnbConnectionVt*)NativeMemory.Alloc((nuint)sizeof(EnbConnectionVt));
            *table = *EnbConnection.NothingTable;
            table->IsConnected = &Here;
            table->SendPacket = &Take;
            table->Connect = &Try;
            table->IsLost = &Gone;
            table->ScalarDeletingDestructor = &Delete;
            return table;
        }

        public static EnbConnection* Create()
        {
            IsConnected = Connects = Lost = false;
            Answers = FailsAtOnce;
            Deleted = 0;
            Sent.Clear();
            var made = EnbConnection.CreateNothing();
            made->Vt = s_table;
            return made;
        }

        private static bool Here(EnbConnection* self) => IsConnected;
        private static bool Take(EnbConnection* self, EnbPacket* packet)
        {
            var envelope = packet->Vt->MakeEnvelope(packet);
            Sent.Add(envelope->Opcode);
            EnbPacketEnvelope.Delete(envelope);
            return true;
        }
        private static bool Gone(EnbConnection* self) => Lost;
        private static bool Try(EnbConnection* self, bool wait)
        {
            Assert.False(wait);
            if (Connects) IsConnected = true;
            return Answers;
        }

        private static void* Delete(EnbConnection* self, byte flags)
        {
            Deleted++;
            EnbRetailHeap.FreeMemory(self);
            return self;
        }
    }

    internal sealed class Pointer : EnbMouseHandler
    {
        public float X = 0.5f, Y = 0.99f;
        public override void GetPosition(out float x, out float y) => (x, y) = (X, Y);
    }

    /// <summary>The kernel, the server's end of the line, what AuthLogin.dll answers, and Next's own.</summary>
    internal sealed class World : IEnbLoginWorld, IEnbTicketSource, IDisposable
    {
        /// <summary>What Next has of its own on the login screen.</summary>
        public IEnbNextLogin? Own;
        IEnbNextLogin? IEnbLoginWorld.NextLogin => Own;

        public bool ConnectsMeanwhile { get; init; }
        public ReadOnlySpan<byte> WhyNotConnected => default;
        private readonly List<string> _did = [];
        /// <summary>What was asked of the world, and between it what went out on the line.</summary>
        public List<string> Did
        {
            get
            {
                Read();
                if (Kernel is { Ends0C: true })
                {
                    Kernel.Ends0C = false;
                    if (!_did.Contains("end")) _did.Add("end");
                }
                return _did;
            }
        }
        public bool Reachable = true, IsSlow, Refuses, SessionBegins;
        public string Ticket = "madeup-ticket", Why = "";
        public string? Session;
        public EnbClientLine* Line;
        /// <summary>What a password has to be, letter by letter: it is compared where it lies, and no copy is made.</summary>
        public Func<nint, bool>? Knows;

        /// <summary>The kernel of the task; what it says of the end is told as "end".</summary>
        public EnbKernel? Kernel;
        public void TakeScreenshot() => Did.Add("picture");
        public EnbKernelTask MakeSession(byte* name, byte* password, EnbSectorJoinData* join, EnbHeapString* text10D0, int sector)
        {
            SessionBegins = true;
            Session = $"{Of(name)} {EnbStringEditor.StrLen(password)} {Of(text10D0->Span)} {join->Sector} {sector}";
            return Next = new After();
        }

        public EnbKernelTask? Next;

        public sealed class After : EnbKernelTask
        {
            public override int Interval => 0;
            public override bool IsKernels => false;
            public override bool ComeToFront() => true;
        }

        public EnbConnection* CreateConnection(ReadOnlySpan<byte> name, bool waits)
        {
            Assert.Equal(0, name[^1]);
            Did.Add($"connect {Of(name)} {waits}");
            if (IsSlow) return Slow.Create();
            if (!Reachable) return null;
            Release();
            Line = EnbClientLine.Create(0x7F000001);
            return EnbTcpConnection.Create(Line);
        }

        public void Release()
        {
            Read();
            if (Line != null) EnbClientLine.Release(Line);
            Line = null;
        }

        public void Dispose() => Release();

        /// <summary>The frames the task has written: their size, the opcode, the body.</summary>
        private void Read()
        {
            foreach (int opcode in Slow.Sent) _did.Add(opcode == 0 ? "version" : "opcode " + opcode);
            Slow.Sent.Clear();
            if (Line == null) return;
            var wire = new byte[0x1000];
            int size;
            fixed (byte* to = wire) size = Line->TakeWritten(to, wire.Length);
            for (int at = 0; at < size;)
            {
                int length = BitConverter.ToUInt16(wire, at);
                Assert.InRange(length, 4, size - at);
                _did.Add(Words(BitConverter.ToUInt16(wire, at + 2), wire.AsSpan(at + 4, length - 4)));
                at += length;
            }
        }

        // The numbers are in network order, what lies in the looks and the ship is not, nor the lengths of the texts.
        private static string Words(int opcode, ReadOnlySpan<byte> body)
        {
            switch (opcode)
            {
                case 0:
                    Assert.Equal((8, 42, 0), (body.Length, Net(body), Net(body[4..])));
                    return "version";
                case 0x6D:
                    int length = BitConverter.ToInt32(body);
                    Assert.Equal((0, body.Length), (body[3 + length], 8 + length + BitConverter.ToInt32(body[(4 + length)..])));
                    return $"ticket {length - 1} {Of(body[(8 + length)..])}";
                case 0x6E:
                    return $"enter {Net(body)}";
                case 0x71:
                    return $"delete {Net(body)}";
                case 0x72:
                    var looks = body[0x4D..];
                    var ship = looks[(0xF1 + looks[0xC8..].IndexOf((byte)0))..];
                    return $"create {Net(body)} {Net(body[4..])} {Of(body[0xC..0x4D])} {Of(looks[..0x14])} {BitConverter.ToInt32(looks[0x2E..])} {BitConverter.ToInt32(looks[0x32..])} {BitConverter.ToInt32(ship)} {BitConverter.ToInt32(ship[4..])} {Net(body[8..]) != 0}";
                default:
                    return $"opcode {opcode:X}";
            }

            static int Net(ReadOnlySpan<byte> at) => System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(at);
        }

        public IEnbTicketSource Tickets => this;
        /// <summary>The answer has not come yet; what was asked and not taken.</summary>
        public bool TicketWaits, TicketAsked;

        public void Ask(byte* name, byte* password)
        {
            Did.Add($"fetch {Of(name)} {EnbStringEditor.StrLen(password)}");
            if (Knows is { } knows) Assert.True(knows((nint)password));
            Assert.False(TicketAsked);
            TicketAsked = true;
        }

        public EnbTicketState Take(Span<byte> ticket, Span<byte> why)
        {
            Assert.True(TicketAsked);
            if (TicketWaits) return EnbTicketState.Waits;
            Assert.Equal((0x101, true), (ticket.Length, ticket.IndexOfAnyExcept((byte)0) < 0));
            TicketAsked = false;
            if (Refuses)
            {
                Encoding.Latin1.GetBytes(Why, why);
                return EnbTicketState.Refused;
            }
            Encoding.Latin1.GetBytes(Ticket, ticket);
            return EnbTicketState.Given;
        }

        public void Forget()
        {
            Assert.True(TicketAsked);
            TicketAsked = false;
            Did.Add("forget");
        }

        public bool TutorialCompleted { get; set; }
        public void OpenAccountPage() => Did.Add("page");

        /// <summary>A packet of the global server, as the bytes of its frame.</summary>
        public void Send(short opcode, EnbPacketTestFrame body)
        {
            byte* frame = body.Frame(opcode);
            Assert.True(Line->Append(frame, *(ushort*)frame));
            EnbRetailHeap.FreeMemory(frame);
        }

        public string Took()
        {
            string did = string.Join("; ", Did);
            Did.Clear();
            return did;
        }
    }

    /// <summary>The client from its start: nothing here makes, attaches or steps a window; the task does it.</summary>
    internal sealed class Stage : IDisposable, IEnbKernelSystem
    {
        public readonly EnbKernel Kernel;
        private int _now = 1000;
        bool IEnbKernelSystem.DealWithMessages() => false;
        int IEnbKernelSystem.Milliseconds => _now;
        void IEnbKernelSystem.Sleep(int milliseconds) => _now += milliseconds;

        public readonly Rig Rig;
        public readonly World World;
        public readonly EnbLoginTask Task;
        public readonly Pointer Mouse = new();
        public EnbCharacterView View => Task.View10!;
        public EnbQuestionWindow Question => (EnbQuestionWindow)View.Object34!;
        private bool _over;

        public Stage(Rig rig, int mode, World? world = null)
        {
            Rig = rig;
            EnbInputHandlers.Mouse = Mouse;
            EnbInputHandlers.Flush();
            World = world ?? new World();
            EnbWWAudio.Engine->IsRenderGateSet = true; // as the picture of the loading leaves it
            Task = new EnbLoginTask(World, mode);
            World.Kernel = Kernel = new EnbKernel(this) { Draws0D = true };
            Assert.True(Kernel.Add(Task));
            Assert.Same(Task, Kernel.Front04);
        }

        public void Dispose()
        {
            if (!_over)
            {
                Task.Destroy();
                Kernel.Destroy();
            }

            _over = true;
            World.Dispose();
        }

        /// <summary>A frame of the kernel (00443820).</summary>
        public void Frame(uint time = 50)
        {
            Rig.Now += time; // the clock of the pictures is set by the task
            Hear(time);
            _now += (int)time;
            Kernel.Tick();
        }

        private readonly short[] _mix = new short[44100];

        private void Hear(uint time)
        {
            Assert.InRange(time, 0u, 500u); // more has no room in the mix, and Miles writes on
            fixed (short* p = _mix) s_miles!.Mix(p, (int)(time * 441 / 10));
            s_audio!.Time += time;
        }

        /// <summary>The first letter of an answer, with Alt (dialogbox.ini).</summary>
        public void Answer(char letter) => Key(letter, 0x400);

        public void Until(Func<bool> done, string what)
        {
            for (int i = 0; i < 4000; i++)
            {
                if (done()) return;
                Frame();
            }
            Assert.Fail($"it never comes: {what}; mode {Task.Mode24}, question {Of(Question.Name18C)} {Question.Open7C}, did {string.Join(", ", World.Did)}, said {string.Join(", ", Rig.Said.Distinct())}");
        }

        /// <summary>A key, or a button of the mouse, is pressed and let go: each goes into the queue of the window, and a frame takes it.</summary>
        public void Key(int key, ushort flags = 0)
        {
            foreach (ushort released in (ushort[])[0, 0x1000])
            {
                var e = new EnbInputEvent { Key = (ushort)key, Flags = (ushort)(flags | released), X = Mouse.X, Y = Mouse.Y };
                EnbInputHandlers.PutEvent(ref e);
                Frame();
            }
        }

        public void Type(string text)
        {
            foreach (char c in text) Key(char.ToUpperInvariant(c));
        }

        /// <summary>The mouse goes onto the gadget, where no other one is, and the left button is pressed and let go.</summary>
        public void Click(EnbGadget gadget)
        {
            for (int y = 1; y < 200; y++)
                for (int x = 1; x < 200; x++)
                {
                    if (!gadget.HitTest(x / 200f, y / 200f)) continue;
                    (Mouse.X, Mouse.Y) = (x / 200f, y / 200f);
                    Frame();
                    if ((gadget.Flags2C & 8) == 0) continue;
                    Key(1);
                    (Mouse.X, Mouse.Y) = (0.5f, 0.99f);
                    return;
                }
            Assert.Fail("nowhere on the screen");
        }

        public T Screen<T>() where T : EnbInterfaceWindow
        {
            Until(() => View.Screen1B4 is T, typeof(T).Name);
            return (T)View.Screen1B4!;
        }

        public string Asked => Question.Open7C ? Of(Question.Name18C) + "|" + string.Join(" ", Enumerable.Range(0, 16).Select(i => Question.Line(i)?.RenderObject08 as EnbInterfaceTextElementRenderObj).Where(t => t is not null).Select(t => Rig.TextOf(t!).Trim())) : "";

        /// <summary>What was reported, but for the line 0x87A: an avatar picks now and then a movement at random that the installed files do not have, and says so, as in retail.</summary>
        public IEnumerable<string> Told => Rig.Said.Where(x => x != "2170");

        /// <summary>From the start to the login window that can be used.</summary>
        public EnbLoginInterface ComeIn()
        {
            var login = Screen<EnbLoginInterface>();
            Assert.False(EnbWWAudio.Engine->IsRenderGateSet);
            Until(() => !login.ComesCA, "the login");
            return login;
        }

        public void LogIn(string name, string password)
        {
            var login = ComeIn();
            if (login is { BoxD0: -1, PasswordA8.Active3C: false }) Key(9);
            else Click(login.ButtonsB4[0]!);
            Assert.True(login.NameA4!.Active3C);
            Type(name);
            Key(9);
            Until(() => login.PasswordA8!.Active3C, "the box of the password");
            Type(password);
            Key(0xD);
        }
    }

    private static EnbWWAudioRig? s_audio;
    private static EnbMilesSoftwareDevice? s_miles;

    /// <summary>What the start of the client makes before the first task: files, texts, people, the tutorial, the sound library (on a device nobody hears).</summary>
    internal static void With(Action<Rig> body, bool silent = false) => EnbCharacterViewTests.With(rig =>
    {
        var assets = EnbW3DAssetManager.Instance;
        s_miles = new EnbMilesSoftwareDevice();
        using var audio = new EnbWWAudioRig(s_miles);
        s_audio = audio;
        EnbW3DAssetManager.Instance = assets;
        var files = new Over(EnbGameFiles.Factory, audio, rig.Files);
        EnbGameFiles.StartOver();
        EnbGameFiles.Start(files);
        audio.Files["sounds.ini"] = "[fe_music.mp3]\r\nSoundFilename=hum.wav\r\nSoundType=0\r\n"u8.ToArray();
        EnbSoundLibrary.Startup();
        if (silent) EnbWWAudioClass.SetDisabled(true); // as -NOAUDIO
        EnbRslSoundSystem.LoadAudioResource = static (_, _) => null;
        rig.Said.Clear();
        bool done = false;
        try
        {
            body(rig);
            done = true;
        }
        finally
        {
            EnbSoundLibrary.Shutdown();
            while (!done && EnbMousePictures.Users > 0) EnbMousePictures.Release(); // so that the next test does not pay for it
        }
    });

    internal static void With(Action<Stage> body, int mode = EnbLoginTask.ModeLogin, World? world = null) => With((Rig rig) =>
    {
        using var stage = new Stage(rig, mode, world);
        body(stage);
    });

    // ---- what the server says ----

    /// <summary>The list (0x70): who is in which slot, and two galaxies, 11 and 12, that lie in the sectors 1011 and 1012.</summary>
    internal static EnbPacketTestFrame List(params (int Slot, int Galaxy, string Name, int Race, int Profession, int Gender)[] people)
    {
        var body = new EnbPacketTestFrame();
        for (int i = 0; i < 5; i++)
        {
            var one = people.FirstOrDefault(p => p.Slot == i && p.Name is not null);
            bool there = one.Name is not null;
            body.Net(i, 0, there ? one.Galaxy : 0, 0).Int(there ? 700 + i : 0, 0, 0, 0).Net(1, 2, there ? 3 : 0, there ? 4 : 0, there ? 5 : 0).Chars((there ? "Earth Station" : "").PadRight(0x51, '\0'));
            var looks = EnbClientAvatarData.CreateDefault(one.Race, one.Profession, one.Gender);
            var bytes = looks.Bytes;
            bytes.AsSpan(0xD4, 0x28).Clear();
            if (there) Encoding.Latin1.GetBytes(one.Name!, bytes.AsSpan(0xD4, 0x14));
            body.Byte(bytes[0xD4..0xFC]).Byte(bytes[8..0xE]).Byte(bytes[0x10..0x2E]).Byte(bytes[0x30..0xAC]).Text("").Byte(bytes[0xAC..0xD4]);
        }
        body.Net(2);
        foreach (int galaxy in (int[])[11, 12]) body.Chars(("Galaxy " + galaxy).PadRight(0x40, '\0')).Int(galaxy, 1000 + galaxy).Short(0).Int(galaxy, 100).Short(1);
        return body;
    }

    internal static EnbPacketTestFrame Ticket(int number, int sector = 77) => new EnbPacketTestFrame().Net(number, 10, 11, 12, 13, 14, sector, 20, 21, 22, 23, 24).Int(1, 2, 3, 4, 5);
    private static EnbPacketTestFrame Error(int number, string text) => new EnbPacketTestFrame().Net(77, number).Text(text);

    // ---- the whole way ----

    [InstalledRetailFact(windowsOnly: true)]
    public void An_old_character_goes_from_the_login_into_a_sector() => With(s =>
    {
        Assert.Equal("connect GlobalServer_Client True; version", s.World.Took());
        s.World.Send(0x01, new EnbPacketTestFrame().Int(0));
        s.World.Send(0x76, EnbLoginPacketDecodeTests.Login());
        s.LogIn("madeup", "notreal1");
        Assert.Equal("fetch madeup 8; ticket 13 123456", s.World.Took());
        for (int i = 0; i < 20; i++) s.Frame();
        Assert.Equal(EnbLoginTask.ModeLogin, s.Task.Mode24);
        s.World.Send(0x70, List((0, 11, "Aaa", 0, 0, 0), (3, 12, "Bbb", 2, 1, 1)));
        var room = s.Screen<EnbAvatarInterface>();
        Assert.Equal((EnbLoginTask.ModeCharacters, EnbLoginTask.ModeLogin), (s.Task.Mode24, s.Task.ModeBefore28));
        s.Until(() => !room.ComesFC, "the room");
        Assert.Equal([true, false, false, true, false], room.ThereE4);
        s.Click(room.Buttons9C[3]!);
        s.Until(() => room.Close96, "the camera at the fourth");
        s.Key(0xD);
        Assert.Equal(("enter 3", EnbLoginTask.ModeEnters, 3), (s.World.Took(), s.Task.Mode24, s.Task.Slot1080));
        for (int i = 0; i < 5; i++) s.Frame();
        Assert.False(s.World.SessionBegins || s.Task.LeaveFront());
        s.Kernel.Add(new World.After());        // another one behind the login: the session comes to the front all the same
        s.World.Send(0x6F, Ticket(5));
        s.Frame();
        s.Frame();
        Assert.Equal("madeup 8 t4 77 1012", s.World.Session);
        Assert.True(s.Task.LeaveFront());
        Assert.Same(s.World.Next, s.Kernel.Front04);
        Assert.Equal(10, EnbClientDateWindow.Instance().Time);
        Assert.Empty(s.Told);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_new_character_goes_through_all_the_screens_into_a_sector() => With(s =>
    {
        s.LogIn("madeup", "notreal1");
        s.World.Took();
        s.World.Send(0x70, List());
        var kind = s.Screen<EnbClassInterface>();
        s.Until(() => Leave<EnbClassInterface>(s, 0xD), "the way out of the class");
        s.Screen<EnbAvatarCustomiseInterface>();
        s.Until(() => Leave<EnbAvatarCustomiseInterface>(s, 0xD), "the way out of the looks");
        s.Screen<EnbShipCreationInterface>();
        s.Until(() => Leave<EnbShipCreationInterface>(s, 0xD), "the way out of the ship");
        var name = s.Screen<EnbShardInterface>();
        Assert.Equal((EnbLoginTask.ModeName, EnbLoginTask.ModeShip, 0), (s.Task.Mode24, s.Task.ModeBefore28, s.Task.Slot1080));
        s.Until(() => !name.ComesD2, "the name");
        s.Click(name.ButtonsA0[7]!);
        s.Type("newone");
        s.Key(0xD); // the box is left with it
        Assert.False(name.Name98!.Active3C);
        s.Click(name.ButtonsA0[1]!);
        s.Key(0xD);
        Assert.Equal("create 12 0 madeup Newone 0 0 0 0 False", s.World.Took());

        // The first name is taken; then the character is made.
        s.World.Send(0x75, Error(8, "Taken."));
        s.Frame();
        s.Frame();
        Assert.Equal("OK|Taken.", s.Asked);
        s.Answer('O');
        s.Until(() => !s.Question.Open7C && !name.WaitsE8, "another try");
        s.Click(name.ButtonsA0[7]!);
        s.Type("other");
        s.Key(0xD);
        s.Key(0xD);
        Assert.Equal("create 12 0 madeup Other 0 0 0 0 False", s.World.Took());
        s.World.Send(0x70, List((0, 12, "Other", 0, 0, 0)));
        s.Until(() => s.Task.Mode24 == EnbLoginTask.ModeEnters, "into the game");
        Assert.Equal("enter 0", s.World.Took());
        Assert.True(s.World.TutorialCompleted);
        Assert.Null(s.View.Screen1B4 is EnbShardInterface ? null : s.View.Screen1B4);
        s.World.Send(0x6F, Ticket(0));
        s.Until(() => s.World.SessionBegins, "the session");
        Assert.Equal("madeup 8  77 1012", s.World.Session);
        Assert.True(s.Task.View10 is null && s.Task.Kernel04 is null);        // the task has gone with its turn
        Assert.Empty(s.Told);
    });

    internal static bool Leave<T>(Stage s, int key) where T : EnbInterfaceWindow
    {
        if (s.View.Screen1B4 is not T) return true;
        s.Key(key);
        return false;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void It_begins_in_silence_with_the_arrow_in_the_scene_of_its_view() => With((Rig rig) =>
    {
        var before = EnbSoundLibrary.Load("fe_music.mp3"u8, 1);
        Assert.Equal(1, before->State);
        using var world = new World();
        var task = new EnbLoginTask(world, EnbLoginTask.ModeLogsIn);
        Assert.NotEqual(1, before->State);
        EnbHeapRefCountClass.ReleaseRef(&before->Base.Counted);
        Assert.Equal((EnbLoginTask.ModeLogsIn, EnbLoginTask.ModeLogsIn), (task.Mode24, task.ModeBefore28));
        var mouse = (EnbInterfaceMouse)task.Mouse18!;
        Assert.Equal(EnbMousePictures.Arrow, mouse.Picture0C);
        Assert.NotNull(mouse.Scene08);
        Assert.Same(task.View10!.GetBoundSceneObject(), mouse.Scene08);

        // A screen that changes takes the mouse with it.
        mouse.SetScene(null);
        task.SetMode(EnbLoginTask.ModeWaits);
        task.Run();
        Assert.Same(task.View10.GetBoundSceneObject(), mouse.Scene08);

        // Once the player goes into the game the picture stays, and the keys are left for who comes after it.
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        int pictures = dx8.PresentedFrames;
        task.Render();
        Assert.NotEqual(pictures, dx8.PresentedFrames);
        pictures = dx8.PresentedFrames;
        EnbInputHandlers.Flush();
        task.Mode24 = EnbLoginTask.ModeEnters;
        task.Render();
        Assert.Equal(pictures, dx8.PresentedFrames);
        var key = new EnbInputEvent { Key = 'A' };
        EnbInputHandlers.PutEvent(ref key);
        task.BeforeRun();
        Assert.True(EnbInputHandlers.PeekEvent(out _));
        EnbInputHandlers.Flush();
        task.Destroy();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_list_is_taken_once_and_a_question_gives_the_screen_a_second_step() => With(s =>
    {
        s.World.Send(0x70, List((1, 11, "Aaa", 0, 0, 0)));
        s.Frame();
        s.Task.SetMode(EnbLoginTask.ModeWaits);
        s.Task.Answered1D = true;
        s.Frame();
        Assert.Equal((EnbLoginTask.ModeCharacters, false), (s.Task.Mode24, s.Task.Answered1D));
        var room = s.Screen<EnbAvatarInterface>();
        s.Until(() => !room.ComesFC, "the room");
        s.Frame(100); // a step counts the time of the frame before it
        room.RestsF0 = 10f;
        s.Frame(100);
        Assert.Equal(9.9f, room.RestsF0, 3);
        s.Question.Ask("OK\0"u8, false, "a word\0"u8, 0x140, false, false);
        s.Frame(100);
        Assert.Equal(9.7f, room.RestsF0, 3);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_ship_stays_as_it_is_when_the_player_comes_back_from_the_name() => With(s =>
    {
        s.ComeIn();
        s.View.Looks88.Bytes[0x10] = 2;
        s.View.Ship244->SetRace(1);
        foreach (int before in (int[])[EnbLoginTask.ModeName, EnbLoginTask.ModeLogin])
        {
            s.Task.SetMode(before);
            s.Frame();
            s.Task.SetMode(EnbLoginTask.ModeShip);
            Assert.Equal(before == EnbLoginTask.ModeName ? 1 : 2, s.Screen<EnbShipCreationInterface>().Ship84.Data->Race);
        }
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void Back_from_the_login_is_the_last_screen_and_from_there_on_or_out()
    {
        With(s =>
        {
            s.ComeIn();
            s.World.Took();
            s.Task.GoBack();
            var last = s.Screen<EnbEndScreen>();
            Assert.Equal((EnbLoginTask.ModeEndScreen, EnbLoginTask.ModeLogin), (s.Task.Mode24, s.Task.ModeBefore28));
            Assert.Same(s.View.View1C!.Scene, last.ButtonsB8[EnbEndScreen.SiteCount]!.Layer38.Scene1C);
            Assert.Same(s.View.GetUiCamera(), last.ButtonsB8[EnbEndScreen.SiteCount]!.Layer38.Camera20);
            s.Task.GoNext();
            s.ComeIn();
            Assert.Equal("connect GlobalServer_Client True; version", s.World.Took());
            s.Task.GoBack();
            s.Screen<EnbEndScreen>();
            s.Frame();
            s.Key(0x1B);
            s.Frame();
            Assert.Equal((EnbLoginTask.ModeEnd, true, "end"), (s.Task.Mode24, s.Task.LeaveFront(), s.World.Took()));
            Assert.Empty(s.Told);
        });
        // And by itself.
        With(s =>
        {
            s.Task.SetMode(EnbLoginTask.ModeEndScreen);
            for (int i = 0; i < 58; i++) s.Frame(500);
            Assert.Equal(EnbLoginTask.ModeEndScreen, s.Task.Mode24);
            for (int i = 0; i < 6; i++) s.Frame(500);
            Assert.Equal(EnbLoginTask.ModeEnd, s.Task.Mode24);
        });
    }

    // ---- the connection ----

    [InstalledRetailFact(windowsOnly: true)]
    public void A_server_that_cannot_be_reached_ends_the_client() => With(s =>
    {
        Assert.Equal("connect GlobalServer_Client True", s.World.Took());
        Assert.Equal((EnbLoginTask.ModeError, false), (s.Task.Mode24, s.Task.Connected30));
        s.Frame();
        Assert.Equal("OK|Couldn't connect to the server, try again later.", s.Asked);
        for (int i = 0; i < 5; i++) s.Frame();
        Assert.Empty(s.World.Took());
        Assert.False(s.Task.LeaveFront());
        s.Answer('O'); // the frame that takes the key gives the answer, and the client ends in it
        Assert.Equal((EnbLoginTask.ModeEnd, true, false), (s.Task.Mode24, s.Task.LeaveFront(), s.Question.Open7C));
        Assert.Equal("end", s.World.Took());
        Assert.Equal(["894"], s.Told); // GlobalConnection, line 0x37E
        s.Rig.Said.Clear();
    }, world: new World { Reachable = false });

    [InstalledRetailFact(windowsOnly: true)]
    public void With_a_protocol_the_player_can_give_up_waiting()
    {
        foreach (string protocol in (string[])["UDP", "tcp"])
        {
            Arguments("client.exe", "-protocol", protocol);
            With(s =>
            {
                Assert.Equal("connect GlobalServer_Client False", s.World.Took());
                s.Frame();
                Assert.Equal("CANCEL|Connecting to server...", s.Asked);
                for (int i = 0; i < 3; i++) s.Frame();
                Assert.Equal((false, true), (s.Task.Connected30, s.Question.Open7C));
                s.Answer('C');
                Assert.Equal((EnbLoginTask.ModeEnd, false), (s.Task.Mode24, s.Question.Open7C));
                Assert.Equal("end", s.World.Took());
                Assert.Empty(s.Told);
            }, world: new World { IsSlow = true });
            Assert.Equal(1, Slow.Deleted);
        }
    }

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)] // by the arguments, as in retail
    [InlineData(true)]  // by the host of the client, with none
    public void A_connection_that_comes_later_gets_the_version_and_one_that_fails_ends_the_client(bool meanwhile)
    {
        if (meanwhile) Arguments("client.exe");
        else Arguments("client.exe", "-PROTOCOL TCP");
        With(s =>
        {
            s.Frame();
            Slow.Answers = Slow.Connects = true;
            s.World.Took();
            s.Frame();
            Assert.Equal((true, false, EnbLoginTask.ModeLogin), (s.Task.Connected30, s.Question.Open7C, s.Task.Mode24));
            Assert.Equal("version", s.World.Took());
            s.Frame();
            Assert.Empty(s.World.Took());
            // Not lost yet, for something is left to read, but not connected: that is enough.
            Slow.IsConnected = false;
            s.Frame();
            if (!meanwhile) Assert.Equal((EnbLoginTask.ModeError, "OK|Lost connection to the global server."), (s.Task.Mode24, s.Asked));
            else
            {
                // By the host: nothing is said, and the next one is made in the next frame.
                Assert.Equal((EnbLoginTask.ModeLogin, false, false, 1), (s.Task.Mode24, s.Question.Open7C, s.Task.Connected30, Slow.Deleted));
                Assert.Empty(s.World.Took());
                s.Frame();
                Assert.Equal("connect GlobalServer_Client False", s.World.Took());
            }

            Assert.Empty(s.Told);
        }, world: new World { ConnectsMeanwhile = meanwhile, IsSlow = true });
        With(s =>
        {
            s.Frame();
            Slow.Answers = true;
            s.Frame();
            // By the host: he only looks at the login window, so nothing is said, and the next one is made.
            if (meanwhile) Assert.Equal((EnbLoginTask.ModeLogin, false, false), (s.Task.Mode24, s.Task.Connected30, s.Question.Open7C));
            else Assert.Equal((EnbLoginTask.ModeError, false, "OK|Connection to the global server failed."), (s.Task.Mode24, s.Task.Connected30, s.Asked));
            Assert.Empty(s.Told);
        }, world: new World { ConnectsMeanwhile = meanwhile, IsSlow = true });
        With(s =>
        {
            // It is there without having been asked: asserted, and no version is sent.
            Slow.IsConnected = true;
            s.World.Took();
            s.Frame();
            Assert.Equal((true, false), (s.Task.Connected30, s.Question.Open7C));
            Assert.Empty(s.World.Took());
            Assert.Equal(["873"], s.Told);
            s.Rig.Said.Clear();
        }, world: new World { ConnectsMeanwhile = meanwhile, IsSlow = true });
        With(s =>
        {
            Assert.Equal(["841"], s.Told);
            s.Rig.Said.Clear();
            Assert.Equal(EnbLoginTask.ModeError, s.Task.Mode24);
        }, world: new World { ConnectsMeanwhile = meanwhile, Reachable = false });
        // The game that is over logs in anew, and the connection has failed before anybody looks: it is a login all the same, which is told why.
        if (meanwhile)
            With(s =>
            {
                Slow.FailsAtOnce = true;
                fixed (byte* name = "somebody\0"u8, password = "made up\0"u8)
                {
                    var again = EnbLoginTask.MakeAgain(s.World, name, password, true);
                    Assert.Equal(EnbLoginTask.ModeLogsIn, again.Mode24);
                    again.Destroy();
                }

                Slow.FailsAtOnce = false;
            }, world: new World { ConnectsMeanwhile = true, IsSlow = true });
        // Any other protocol is none.
        Arguments("client.exe", "-PROTOCOL", "IPX");
        With(s => Assert.Equal("connect GlobalServer_Client True; version", s.World.Took()));
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void A_connection_that_is_lost_is_told_once_and_ends_the_client() => With(s =>
    {
        s.ComeIn();
        s.World.Took();
        // It is told at once, though a whole frame still lies in the line; that one is read in the same frame.
        s.World.Send(0x76, EnbLoginPacketDecodeTests.Login());
        s.World.Release();
        Assert.False(s.Task.Connection2C->Vt->IsConnected(s.Task.Connection2C) || s.Task.Connection2C->Vt->IsLost(s.Task.Connection2C));
        s.Frame();
        Assert.Equal(10, s.Task.ServerTime1130);
        Assert.Equal((EnbLoginTask.ModeError, "OK|Lost connection to the global server."), (s.Task.Mode24, s.Asked));
        s.Frame();
        Assert.Equal(0, s.Question.WaitingCount);
        s.Answer('O');
        Assert.Equal("end", s.World.Took());
        Assert.Empty(s.Told);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_server_that_goes_before_it_lets_the_player_in_is_told()
    {
        const string gone = "OK|Lost connection to the global server.";
        foreach (bool isNew in (bool[])[false, true])
            With(s =>
            {
                s.World.Send(0x70, List((0, 11, "Aaa", 0, 0, 0)));
                s.Frame();
                s.Task.Answered1D = false;
                s.Task.SetMode(isNew ? EnbLoginTask.ModeName : EnbLoginTask.ModeCharacters);
                s.Frame();
                s.Frame();
                s.World.Took();
                s.Task.Slot1080 = 0;
                if (isNew) s.Task.GoNext(); // the screen goes with it
                else s.Task.Enter();
                for (int i = 0; i < 3; i++) s.Frame();
                Assert.Equal((EnbLoginTask.ModeEnters, "enter 0", isNew), (s.Task.Mode24, s.World.Took(), s.View.Screen1B4 is null));
                s.World.Release();
                s.Frame();
                Assert.Equal((EnbLoginTask.ModeError, gone), (s.Task.Mode24, s.Asked));
                s.Frame();
                Assert.Equal(0, s.Question.WaitingCount);
                s.Answer('O');
                Assert.Equal((EnbLoginTask.ModeEnd, "end", false), (s.Task.Mode24, s.World.Took(), s.World.SessionBegins));
            });
        // The ticket lies in the line when it breaks: the client goes in.
        With(s =>
        {
            s.World.Send(0x70, List((0, 11, "Aaa", 0, 0, 0)));
            s.Frame();
            s.Task.Slot1080 = 0;
            s.Task.Enter();
            s.Frame();
            s.World.Send(0x6F, Ticket(5));
            s.World.Release();
            s.Frame();
            Assert.Equal((EnbLoginTask.ModeEnters, false), (s.Task.Mode24, s.Question.Open7C));
            s.Frame();
            s.Frame();
            Assert.Equal((true, EnbLoginTask.ModeEnters, true), (s.World.SessionBegins, s.Task.Mode24, s.Task.View10 is null));
        });
        // And in each other mode in which the client asks the server or waits for it.
        foreach (int mode in (int[])[EnbLoginTask.ModeLogin, EnbLoginTask.ModeCharacters, EnbLoginTask.ModeClass, EnbLoginTask.ModeLooks, EnbLoginTask.ModeName, EnbLoginTask.ModeShip, EnbLoginTask.ModeWaits])
            With(s =>
            {
                s.Task.SetMode(mode);
                s.Frame();
                s.Frame();
                Assert.Equal((mode, false), (s.Task.Mode24, s.Question.Open7C));
                s.World.Release();
                s.Frame();
                Assert.Equal((EnbLoginTask.ModeError, gone), (s.Task.Mode24, s.Asked));
                s.Answer('O');
                Assert.Equal(EnbLoginTask.ModeEnd, s.Task.Mode24);
            });
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void On_the_way_out_a_lost_connection_is_not_told()
    {
        foreach (int mode in (int[])[9, 10, 11, EnbLoginTask.ModeError, EnbLoginTask.ModeEnd])
            With(s =>
            {
                s.World.Release();
                s.Task.SetMode(mode, true);
                s.Frame();
                s.Frame();
                Assert.Equal((mode, false), (s.Task.Mode24, s.Question.Open7C));
                Assert.Null(s.View.Screen1B4);
            });
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void Nobody_logs_in_before_the_connection_is_there()
    {
        Arguments("client.exe", "-PROTOCOL", "UDP");
        With(s =>
        {
            for (int i = 0; i < 3; i++) s.Frame();
            Assert.Equal((EnbLoginTask.ModeLogsIn, "connect GlobalServer_Client False"), (s.Task.Mode24, s.World.Took()));
            Slow.Answers = Slow.Connects = true;
            s.Frame();
            Assert.Equal((EnbLoginTask.ModeWaits, "version; fetch Click to enter name 0; opcode 109"), (s.Task.Mode24, s.World.Took()));
        }, EnbLoginTask.ModeLogsIn, new World { IsSlow = true });
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void The_login_that_is_made_again_connects_anew() => With(s =>
    {
        s.World.Took();
        var before = s.Task.Connection2C;
        s.Task.SetMode(EnbLoginTask.ModeClass);
        s.Screen<EnbClassInterface>();
        Assert.True(before == s.Task.Connection2C);
        s.Task.SetMode(EnbLoginTask.ModeLogin);
        s.Screen<EnbLoginInterface>();
        s.Frame();
        Assert.Equal("connect GlobalServer_Client True; version", s.World.Took());
        Assert.True(s.Task.Connected30);
        // Without -PROTOCOL one that is lost before it was there is made anew.
        s.Task.Disconnect();
        Assert.True(s.Task.Connection2C == null && !s.Task.Connected30);
        s.Task.Disconnect();
        s.Frame();
        Assert.Equal("connect GlobalServer_Client True; version", s.World.Took());
        Assert.Empty(s.Told);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_connection_that_was_lost_before_it_came_is_made_anew_and_the_last_screen_needs_none()
    {
        With(s =>
        {
            Assert.Equal("connect GlobalServer_Client True", s.World.Took());
            Assert.Equal(EnbLoginTask.ModeError, s.Task.Mode24);
            s.Task.Mode24 = EnbLoginTask.ModeLogin;
            Assert.True(s.Task.Connect());
            Assert.Empty(s.World.Took());
            Slow.Lost = true;
            Assert.False(s.Task.Connect());
            Assert.Equal("connect GlobalServer_Client True", s.World.Took());
        }, world: new World { IsSlow = true });
        With(s =>
        {
            s.World.Took();
            s.Task.Disconnect();
            s.Task.Mode24 = EnbLoginTask.ModeEndScreen;
            Assert.False(s.Task.Connect() || s.Task.Connected30);
            Assert.Empty(s.World.Took());

            // Back is another screen, too.
            s.Task.Mode24 = EnbLoginTask.ModeClass;
            Assert.False(s.Task.Changes14);
            s.Task.GoBack();
            Assert.True(s.Task.Changes14);
        });
    }

    // ---- the name and the password ----

    [InstalledRetailFact(windowsOnly: true)]
    public void Who_is_refused_is_told_why_and_can_try_again() => With(s =>
    {
        s.World.Took();
        s.LogIn("madeup", "wrong");
        Assert.Equal("fetch madeup 5", s.World.Took());
        Assert.Equal((EnbLoginTask.ModeLogin, "OK_SMALL|Not this one."), (s.Task.Mode24, s.Asked));
        s.Answer('O');
        Assert.Equal((EnbLoginTask.ModeLogin, false), (s.Task.Mode24, s.Question.Open7C));
        s.Frame();
        s.World.Why = ""; // nothing to say: no question
        s.LogIn("madeup", "wrong2");
        Assert.Equal(("fetch madeup 6", false), (s.World.Took(), s.Question.Open7C));
        s.Question.Ask("OK\0"u8, false, "a word\0"u8, 0x140, false, false); // what was asked before goes
        Assert.True(s.Task.LogIn());
        Assert.False(s.Question.Open7C);
        s.World.Took();
        int texts = EnbRuntimeHeap.LiveOfThread;
        for (int i = 0; i < 5; i++) s.Task.SetUserName((byte*)System.Runtime.CompilerServices.Unsafe.AsPointer(ref MemoryMarshal.GetReference("other\0"u8)));
        Assert.Equal(("other", texts), (Of(s.Task.UserName1084), EnbRuntimeHeap.LiveOfThread));
        s.World.Refuses = false;
        s.LogIn("madeup", "right");
        Assert.Equal("fetch madeup 5; ticket 13 123456", s.World.Took());
        s.World.Send(0x70, List((1, 11, "Aaa", 0, 0, 0)));
        s.Screen<EnbAvatarInterface>();
        Assert.Empty(s.Told);
    }, world: new World { Refuses = true, Why = "Not this one." });

    [InstalledRetailFact(windowsOnly: true)]
    public void While_the_ticket_is_on_its_way_the_picture_goes_on_and_who_leaves_forgets_it() => With(s =>
    {
        s.World.TicketWaits = true;
        s.LogIn("madeup", "wrong");
        var login = (EnbLoginInterface)s.View.Screen1B4!;
        for (int i = 0; i < 5; i++) s.Frame();
        Assert.Equal((EnbLoginTask.ModeLogin, true, true), (s.Task.Mode24, s.World.TicketAsked, login.WaitsC9));
        Assert.Contains("fetch madeup 5", s.World.Took());
        Assert.False(login.OnAction(EnbLoginInterface.ActionLogIn)); // asked once
        EnbAllocations.None(100, () =>
        {
            s.Rig.Now += 16;
            s.Task.BeforeRun();
            s.Task.Run();
        });
        // A question that comes and goes meanwhile does not give the window back.
        s.Question.Ask("OK\0"u8, false, "asked\0"u8, 0x140, false, false);
        s.Frame();
        s.Answer('O');
        for (int i = 0; i < 3; i++) s.Frame();
        Assert.Equal((false, true, ""), (s.Question.Open7C, login.WaitsC9, s.World.Took()));
        s.World.TicketWaits = false;
        s.Frame();
        Assert.Equal((true, true, "ticket 13 123456"), (login.WaitsC9, login.LoggingInD9, s.World.Took()));

        // Refused after a while: the window can be used again.
        (s.World.Refuses, s.World.Why, s.World.TicketWaits) = (true, "Not this one.", true);
        s.Task.SetMode(EnbLoginTask.ModeLogin);
        s.Frame();
        s.LogIn("madeup", "wrong");
        for (int i = 0; i < 3; i++) s.Frame();
        login = (EnbLoginInterface)s.View.Screen1B4!;
        Assert.Equal((0, ""), (login.RefusedB0, s.Asked));
        s.World.TicketWaits = false;
        s.Frame();
        Assert.Equal((1, "OK_SMALL|Not this one."), (login.RefusedB0, s.Asked));
        s.Answer('O');
        for (int i = 0; i < 3; i++) s.Frame();
        Assert.False(login.WaitsC9);
        (s.World.Refuses, s.World.TicketWaits) = (false, true);

        // The window goes while it waits.
        s.LogIn("madeup", "wrong");
        s.World.Did.Clear();
        s.Task.SetMode(EnbLoginTask.ModeCharacters);
        s.Frame();
        Assert.Equal((false, "forget"), (s.World.TicketAsked, s.World.Took()));

        s.World.TicketWaits = true;
        s.Task.SetMode(EnbLoginTask.ModeLogsIn);
        s.Frame();
        Assert.Contains("fetch madeup 5", s.World.Took());
        s.Task.SetMode(EnbLoginTask.ModeLogin);
        s.Frame();
        Assert.Equal((false, true), (s.World.TicketAsked, s.World.Took().Contains("forget")));
        s.Task.SetMode(EnbLoginTask.ModeLogsIn);
        s.Until(() => s.World.TicketAsked, "the next ticket");
        s.World.Did.Clear();
        s.Task.Destroy(); // the client ends meanwhile
        Assert.Equal((false, "forget"), (s.World.TicketAsked, s.World.Took()));
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_name_of_the_last_login_is_kept_and_the_command_line_goes_before_it()
    {
        var disk = new EnbControlKeysTests.Disk();
        With((Rig rig) =>
        {
            var installed = (Over)EnbGameFiles.Factory;
            EnbIniClass.WritingFiles = disk;
            using (var s = new Stage(rig, EnbLoginTask.ModeLogin))
            {
                Assert.Equal("Click to enter name", Of(s.Task.UserName1084));
                s.LogIn("somebody", "notreal1");
                Assert.Equal("[LOGIN_DATA]\r\nName=somebody\r\n\r\n", Encoding.Latin1.GetString(disk.Files["login.ini"]));
            }
            installed.Login = "[OTHER]\r\nKept=1\r\n\r\n[LOGIN_DATA]\r\nName=before\r\n\r\n"u8.ToArray();
            using (var s = new Stage(rig, EnbLoginTask.ModeLogin))
            {
                Assert.Equal("before", Of(s.Task.UserName1084));
                Assert.Equal("before", Of(((EnbLoginInterface)s.View.Screen1B4!).NameA4!.Text30->Text00));
                s.World.Refuses = true; // a name that is refused is not kept
                disk.Files.Clear();
                s.LogIn("nobody", "notreal1");
                Assert.Empty(disk.Files);
                s.World.Refuses = false;
                s.LogIn("else", "notreal1");
                Assert.Equal("[OTHER]\r\nKept=1\r\n\r\n[LOGIN_DATA]\r\nName=else\r\n\r\n", Encoding.Latin1.GetString(disk.Files["login.ini"]));
            }
            // The kernel begins with mode 7 when both are in the command line.
            Arguments("client.exe", "-LOGIN", "fromline", "-PASSWORDsecret7");
            using (var s = new Stage(rig, EnbLoginTask.ModeLogsIn))
            {
                Assert.Equal("fromline", Of(s.Task.UserName1084));
                Assert.Null(s.View.Screen1B4);
                s.Frame();
                Assert.Equal("connect GlobalServer_Client True; version; fetch fromline 7; ticket 13 123456", s.World.Took());
                Assert.Equal(EnbLoginTask.ModeWaits, s.Task.Mode24);
                for (int i = 0; i < 5; i++) s.Frame();
                Assert.Empty(s.World.Took());
                s.World.Send(0x70, List((1, 11, "Aaa", 0, 0, 0)));
                s.Screen<EnbAvatarInterface>();
                Assert.False(s.Task.Answered1D);
                Assert.Equal(EnbLoginTask.ModeCharacters, s.Task.Mode24);
            }
            using (var s = new Stage(rig, EnbLoginTask.ModeLogsIn, new World { Refuses = true, Why = "No." }))
            {
                s.Frame();
                Assert.Equal((EnbLoginTask.ModeLogin, "OK_SMALL|No."), (s.Task.Mode24, s.Asked));
                s.Screen<EnbLoginInterface>();
            }
        });
    }

    /// <summary>The installed files, but for login.ini, which is the test's (never the name in the installed one), and the sounds, which are all one short tone.</summary>
    private sealed class Over(IEnbFileFactory sounds, EnbWWAudioRig audio, IEnbFileFactory files) : IEnbFileFactory
    {
        private readonly EnbControlKeysTests.Disk _own = new();
        private readonly byte[] _tone = EnbWWAudioPlaylistTests.Tone(1, 4410);
        private readonly HashSet<IEnbFileClass> _mine = [];
        public byte[]? Login;

        public IEnbFileClass? GetFile(string name)
        {
            if (name == "login.ini")
            {
                _own.Files.Clear();
                if (Login is not null) _own.Files[name] = Login;
                return _own.GetFile(name);
            }
            lock (_mine) // the threads of the sounds ask too
            {
                if (name.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase)) audio.Files.TryAdd(name, _tone);
                if (!audio.Files.ContainsKey(name)) return files.GetFile(name);
                var file = sounds.GetFile(name)!;
                _mine.Add(file);
                return file;
            }
        }

        public void ReturnFile(IEnbFileClass file)
        {
            if (file.FileName() == "login.ini") return;
            bool mine;
            lock (_mine) mine = _mine.Remove(file);
            (mine ? sounds : files).ReturnFile(file);
        }
    }

    [Fact]
    public void What_stands_behind_an_argument_is_found_in_it_or_in_the_next()
    {
        string Value(string pattern)
        {
            var at = new EnbCommandLineIterator();
            at.Reset(0, 0);
            return Encoding.Latin1.GetString(at.FindValue(Encoding.Latin1.GetBytes(pattern + "\0")));
        }
        Arguments("client.exe", "-login", " \t some one", "-PASSWORD  x", "-PROTOCOL", "   ", "-LAST");
        Assert.Equal(("some one", "x", "", "", "", "", "client.exe"), (Value("-LOGIN"), Value("-password"), Value("-PROTOCOL"), Value("-LAST"), Value("-OTHER"), Value(""), Value("client.exe") is "" ? "none" : "client.exe"));
    }

    [Fact]
    public void An_argument_is_looked_for_from_the_first_one_each_time()
    {
        Arguments("client.exe", "-login", "one", "-PASSWORD", "two");
        var iterator = new EnbCommandLineIterator();
        iterator.Reset(0, 0);
        Assert.Equal("two", Of(iterator.FindValue("-PASSWORD\0"u8.ToArray())));
        Assert.Equal("one", Of(iterator.FindValue("-LOGIN\0"u8.ToArray())));
    }

    [Fact]
    public void The_day_of_the_server_decides_anew()
    {
        var day = new EnbClientDateWindow();
        Assert.False(day.Decide());
        day.SetTime((int)new DateTimeOffset(2001, 11, 1, 0, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds());
        Assert.True(day.Decide());
        day.SetTime(-5);
        Assert.Equal((0, false), (day.Time, day.Decide()));
    }

    // ---- the modes ----

    [InstalledRetailFact(windowsOnly: true)]
    public void Each_screen_has_the_one_after_it_and_the_one_before_it() => With(s =>
    {
        var t = s.Task;
        s.World.Send(0x70, List((1, 11, "Aaa", 0, 0, 0), (2, -1, "Bbb", 0, 0, 0)));
        s.Frame();
        (int, int) Next(int mode, int slot = 0)
        {
            (t.Mode24, t.Slot1080) = (mode, slot);
            t.GoNext();
            return (t.Mode24, t.ModeBefore28);
        }
        (int, int) Back(int mode)
        {
            t.Mode24 = mode;
            t.GoBack();
            return (t.Mode24, t.ModeBefore28);
        }
        s.Rig.Said.Clear();
        foreach (int mode in (int[])[0, 7, 8, 9, 10, 11]) Assert.Equal((1, mode), Next(mode));
        Assert.Equal([(2, 1), (3, 2), (4, 3), (6, 4), (5, 6)], [Next(1), Next(2), Next(3), Next(4), Next(6)]);
        Assert.Equal((5, 2), Next(2, 2)); // no galaxy yet: only the name
        Assert.Empty(s.Told);
        Assert.Equal((5, 2), Next(2, 1));
        Assert.Equal(["669"], s.Told); // 0x29D
        s.World.Took();
        Assert.Equal((0x10, 5), Next(5, 1));
        Assert.Equal(("enter 1", 1011), (s.World.Took(), t.SectorF78));
        s.Rig.Said.Clear();
        foreach (int mode in (int[])[12, 13, 14, 15]) Assert.Equal((mode, mode), Next(mode));
        Assert.Equal(["704", "704", "704", "704"], s.Told); // 0x2C0
        Assert.Equal((0x10, 15), Next(0x10));
        Assert.Equal((0x11, 15), Next(0x11));

        s.Rig.Said.Clear();
        Assert.Equal([(0x11, 0), (0, 1), (1, 2), (2, 3), (3, 4), (6, 5), (4, 6), (1, 7), (1, 8)], Enumerable.Range(0, 9).Select(Back));
        foreach (int mode in (int[])[9, 10, 11, 0x10, 0x11]) Assert.Equal((mode, 8), Back(mode));
        Assert.Empty(s.Told);
        Assert.Equal((15, 15), Back(15));
        Assert.Equal(["762"], s.Told); // 0x2FA
        s.Rig.Said.Clear();

        t.Mode24 = 0x10;
        t.SetMode(2);
        Assert.Equal(0x10, t.Mode24);
        t.SetMode(2, true);
        Assert.Equal(2, t.Mode24);
        t.End();
        Assert.Equal(0x11, t.Mode24);
        t.Mode24 = 3;
        t.Quit();
        Assert.Equal(0x11, t.Mode24);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_player_can_leave_from_the_keyboard() => With(s =>
    {
        s.ComeIn();
        s.World.Took();
        Assert.Equal((1, 2), (s.View.GetBoundSceneObject() is IEnbSceneClass scene && scene == ((EnbInterfaceMouse)s.Task.Mouse18!).Scene08 ? 1 : 0, ((EnbInterfaceMouse)s.Task.Mouse18!).Picture0C));
        s.Key(0x91);
        Assert.Equal("picture", s.World.Took());
        var pressed = new EnbInputEvent { Key = 0x91 };
        EnbInputHandlers.PutEvent(ref pressed);
        s.Frame();
        Assert.Empty(s.World.Did); // only when it is let go
        s.Key(0x1B);
        s.Frame();
        Assert.StartsWith("YES_NO|Are you sure", s.Asked);
        s.Answer('N');
        s.Frame();
        Assert.Equal(EnbLoginTask.ModeLogin, s.Task.Mode24);
        s.Key(0x1B);
        s.Frame();
        s.Answer('Y');
        s.Frame();
        Assert.Equal((EnbLoginTask.ModeEnd, true), (s.Task.Mode24, s.Task.LeaveFront()));
        Assert.Contains("end", s.World.Took());
        Assert.True(s.Task.ComeToFront());
        Assert.False(s.Task.LeaveFront());
        Assert.Empty(s.Told);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void It_waits_half_a_second_without_the_players_attention() => With(s =>
    {
        s.Frame();
        Assert.Equal(0, s.Task.Interval);
        s.Kernel.Draws0D = false;
        Assert.Equal(500, s.Task.Interval);
        (s.Kernel.Draws0D, s.Kernel.DeviceReady0E) = (true, false);
        Assert.Equal(500, s.Task.Interval);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_page_of_the_browser_hides_the_mouse_until_it_is_answered() => With(s =>
    {
        s.ComeIn();
        var mouse = (EnbInterfaceMouse)s.Task.Mouse18!;
        (s.Mouse.X, s.Mouse.Y) = (0.25f, 0.75f);
        s.Frame();
        Assert.Equal(new System.Numerics.Vector2(0.25f, 0.75f), mouse.Place14);
        // Any other question leaves it.
        s.Question.Ask("OK\0"u8, false, "a word\0"u8, 0x140, false, false);
        s.Frame();
        Assert.Equal((true, false), (s.Question.Open7C, mouse.Hidden24));
        s.Answer('O');
        Assert.False(s.Question.Open7C);
        foreach (int mode in (int[])[EnbLoginTask.ModeLogin, EnbLoginTask.ModeError])
        {
            s.Task.Mode24 = mode;
            s.Question.Ask("html\0"u8, false, "a page\0"u8, 0x140, false, false);
            if (!s.Question.Open7C) s.Question.Ask("HTML\0"u8, false, "a page\0"u8, 0x140, false, false);
            Assert.True(s.Question.Open7C);
            s.Frame();
            Assert.True(mouse.Hidden24);
            Assert.Null(mouse.Sprite04);
            s.Question.OnAction(1);
            s.Frame();
            Assert.Equal((false, false, mode == EnbLoginTask.ModeError ? EnbLoginTask.ModeEnd : mode), (s.Question.Open7C, mouse.Hidden24, s.Task.Mode24));
            Assert.NotNull(mouse.Sprite04);
        }
    });

    // ---- the packets, each from its frame to the task ----

    [InstalledRetailFact(windowsOnly: true)]
    public void Another_version_is_told_and_ends_the_client() => With(s =>
    {
        s.ComeIn();
        s.World.Took();
        s.World.Send(0x01, new EnbPacketTestFrame().Int(1));
        s.Frame();
        Assert.Equal((EnbLoginTask.ModeError, "OK|Error: Your client is out of date. Please run the patch utility."), (s.Task.Mode24, s.Asked.Replace("  ", " ")));
        s.Frame();
        s.Answer('O');
        Assert.Equal("end", s.World.Took());
        Assert.Empty(s.Told);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_full_galaxy_leads_back_to_the_characters_and_a_character_that_may_not_be_played_out() => With(s =>
    {
        s.World.Send(0x70, List((1, 11, "Aaa", 0, 0, 0)));
        s.Frame();
        s.Task.Answered1D = false;
        s.Task.SetMode(EnbLoginTask.ModeCharacters);
        var room = s.Screen<EnbAvatarInterface>();
        s.Task.Slot1080 = 1;
        s.Task.Enter();
        s.Frame();
        Assert.Equal((EnbLoginTask.ModeEnters, room), (s.Task.Mode24, s.View.Screen1B4));
        s.World.Send(0x6F, Ticket(1002));
        s.Frame();
        Assert.Equal((EnbLoginTask.ModeCharacters, true, 0ul), (s.Task.Mode24, s.Asked.StartsWith("OK|Error: This galaxy is full"), s.Task.Join38->Id));
        s.Frame();
        Assert.True(s.View.Screen1B4 is EnbAvatarInterface again && again != room);
        s.Answer('O');
        Assert.False(s.Question.Open7C);
        s.Task.Enter();
        s.World.Send(0x6F, Ticket(1000));
        s.Frame();
        Assert.Equal((EnbLoginTask.ModeError, true), (s.Task.Mode24, s.Asked.StartsWith("OK|Error: You have not been authorized")));
        s.World.Took();
        s.Frame();
        s.Answer('O');
        Assert.Equal(("end", false), (s.World.Took(), s.World.SessionBegins));
        Assert.Empty(s.Told);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void What_the_server_refuses_is_told_or_the_ship_takes_it() => With(s =>
    {
        // While it waits for the characters: back to the login.
        s.Task.SetMode(EnbLoginTask.ModeWaits);
        s.Frame();
        s.World.Send(0x75, Error(5, "Later."));
        s.Frame();
        Assert.Equal((EnbLoginTask.ModeLogin, "OK|Later.", 2, 5), (s.Task.Mode24, s.Asked, s.Task.Answer20, s.Task.Error1090));
        s.Screen<EnbLoginInterface>();
        s.Frame();
        s.Answer('O');
        Assert.False(s.Question.Open7C);
        // The ship of a new character takes each of them.
        s.Task.Answer20 = 0;
        s.Task.SetMode(EnbLoginTask.ModeShip);
        s.Screen<EnbShipCreationInterface>();
        s.World.Send(0x75, Error(17, "A bad name."));
        s.World.Send(0x75, Error(4, "The end."));
        s.Frame();
        Assert.Equal((0, EnbLoginTask.ModeShip, false), (s.Task.Answer20, s.Task.Mode24, s.Question.Open7C));
        // Any other screen does not, and what cannot be mended ends the client.
        s.Task.SetMode(EnbLoginTask.ModeClass);
        s.Screen<EnbClassInterface>();
        s.World.Send(0x75, Error(4, "The end."));
        s.Frame();
        Assert.Equal((EnbLoginTask.ModeError, "OK|The end."), (s.Task.Mode24, s.Asked));
        Assert.Empty(s.Told);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void What_is_said_of_the_account_reaches_the_task() => With(s =>
    {
        s.World.Send(0x76, EnbLoginPacketDecodeTests.Login());
        s.World.Send(0x70, List((1, 11, "Aaa", 0, 0, 0)));
        s.Frame();
        Assert.Equal((10, "t7", true), (s.Task.ServerTime1130, Of(s.Task.EndsOn1100), s.Task.Account1098->CanRefer1138));
        Assert.Equal((false, true, 11, 12, "Earth Station", 2), (s.Task.HasCharacter(0), s.Task.HasCharacter(1), s.Task.GalaxyOf(1), s.Task.LevelOf(1), Of(s.Task.LocationOf(1)), s.Task.ServersF6C->Count));
        Assert.Equal("Aaa", Of(s.Task.LooksOf(1).Bytes.AsSpan(0xD4)));
        s.World.Send(0x78, new EnbPacketTestFrame().NetShort(2));
        s.Frame();
        Assert.Equal((2, false), (s.Task.Account1098->ReferrerAnswer1140, s.Task.Account1098->CanRefer1138));
        Assert.Empty(s.Told);
    });

    // ---- the characters ----

    [InstalledRetailFact(windowsOnly: true)]
    public void A_character_is_deleted_from_its_room() => With(s =>
    {
        s.LogIn("madeup", "notreal1");
        s.World.Send(0x70, List((0, 11, "Aaa", 0, 0, 0), (3, 12, "Bbb", 2, 1, 1)));
        var room = s.Screen<EnbAvatarInterface>();
        s.Until(() => !room.ComesFC, "the room");
        s.Click(room.Buttons9C[3]!);
        s.Until(() => room.Close96, "the camera at the fourth");
        s.World.Took();
        s.Click(room.Buttons9C[5]!);
        s.Frame();
        Assert.StartsWith("YES_NO|Confirm deletion", s.Asked);
        s.Answer('Y');
        s.Task.ShipOf(3)->Hull = 77;
        s.Until(() => s.World.Did.Count > 0, "the packet");
        Assert.Equal("delete 3", s.World.Took());
        Assert.Equal((false, 0, 0, 1), (s.Task.HasCharacter(3), s.Task.GalaxyOf(3), s.Task.LooksOf(3).ReadInt32(0x10), s.Task.ShipOf(3)->Hull));
        Assert.Equal((0, "", "player", true), (s.Task.LevelOf(3), Of(s.Task.LocationOf(3)), Of(s.Task.LooksOf(3).Bytes.AsSpan(0xD4)), s.Task.InfoOf(3)->Vt == EnbAvatarInfo.Table));
        Assert.True(s.Task.HasCharacter(0));
        s.World.Send(0x70, List((0, 11, "Aaa", 0, 0, 0)));
        s.Until(() => !room.ThereE4[3] && !s.Task.Answered1D && room.PeopleBC[3] is null, "the new list");
        // Nobody there: nothing is sent. Nobody of the server's: gone at once.
        s.Task.Slot1080 = 4;
        s.Task.Delete();
        Assert.Empty(s.World.Took());
        Assert.False(s.Task.Answered1D);
        s.Task.InfoOf(4)->Field18 = 1;
        s.Task.InfoOf(4)->Field10 = unchecked((uint)-1);
        s.Task.Delete();
        Assert.Empty(s.World.Took());
        Assert.Equal((true, false), (s.Task.Answered1D, s.Task.HasCharacter(4)));
        Assert.Empty(s.Told);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void Without_its_galaxy_nobody_enters_and_nobody_is_made() => With(s =>
    {
        s.World.Took();
        var looks = EnbClientAvatarData.CreateDefault(1, 2, 0);
        s.Task.Create(looks, s.Task.ShipOf(0), 12, true);
        Assert.Empty(s.World.Took());
        Assert.Equal(["481"], s.Told); // 0x1E1
        s.Rig.Said.Clear();
        s.World.Send(0x70, List((2, 13, "Aaa", 0, 0, 0)));
        s.Frame();
        s.Task.Slot1080 = 2;
        s.Task.Create(looks, s.Task.ShipOf(0), -1, true);
        s.Task.Create(looks, s.Task.ShipOf(0), 12, false);
        Assert.Equal("create 11 2 Click to enter name player 1 2 0 0 True; create 12 2 Click to enter name player 1 2 0 0 False", s.World.Took());
        s.Task.Mode24 = EnbLoginTask.ModeCharacters;
        s.Task.Enter();
        Assert.Equal((EnbLoginTask.ModeCharacters, 0), (s.Task.Mode24, s.Task.SectorF78));
        Assert.Empty(s.World.Took());
        Assert.StartsWith("OK|The galaxy this character resides on is currently unavailable.", s.Asked);
        s.Task.Disconnect();
        s.Task.Create(looks, s.Task.ShipOf(0), 12, false);
        Assert.Empty(s.World.Took());
        Assert.Empty(s.Told);
    });

    // ---- the password ----

    [StructLayout(LayoutKind.Sequential)]
    private struct Region
    {
        public nuint Base, AllocationBase;
        public uint AllocationProtect;
        public ushort Partition;
        public nuint Size;
        public uint State, Protect, Type;
    }

    [DllImport("kernel32")] private static extern nuint VirtualQuery(nuint address, Region* region, nuint size);
    [DllImport("kernel32")] private static extern int ReadProcessMemory(nint process, nuint address, byte* to, nuint size, nuint* read);
    [DllImport("kernel32")] private static extern nint GetCurrentProcess();

    internal const byte Mask = 0xA5;
    private const int Letters = 24, Buffer = 1 << 20;
    private static readonly byte* s_buffer = (byte*)NativeMemory.Alloc(Buffer);

    /// <summary>Where eight letters in a row of the password stand in the memory of the process, as bytes or as UTF-16. This test has them only masked.</summary>
    internal static List<string> Find(byte[] masked)
    {
        var found = new List<string>();
        var starts = new bool[0x100]; // most of the memory is no letter of it
        for (int piece = 0; piece + 8 <= masked.Length; piece += 8) starts[masked[piece] ^ Mask] = true;
        Region r;
        for (nuint at = 0; VirtualQuery(at, &r, (nuint)sizeof(Region)) != 0; at = r.Base + r.Size)
        {
            if (r.State != 0x1000 || (r.Protect & 0x101) != 0 || r.Type == 0x1000000) continue; // committed, readable, no image
            for (nuint o = 0; o < r.Size; o += Buffer - 32)
            {
                nuint n = Math.Min(r.Size - o, Buffer), read = 0;
                nuint from = r.Base + o;
                if (from < (nuint)s_buffer + Buffer && (nuint)s_buffer < from + n) continue;
                if (ReadProcessMemory(GetCurrentProcess(), from, s_buffer, n, &read) == 0) continue;
                for (int i = 0; i + 8 <= (int)read; i++)
                    if (starts[s_buffer[i]]) for (int piece = 0; piece + 8 <= masked.Length; piece += 8)
                    {
                        if ((s_buffer[i] ^ Mask) != masked[piece]) continue;
                        for (int step = 1; step < 3; step++)
                        {
                            if (i + 7 * step >= (int)read) continue;
                            int k = 1;
                            while (k < 8 && (s_buffer[i + k * step] ^ Mask) == masked[piece + k]) k++;
                            if (k == 8) found.Add($"{from + (nuint)i:X} step {step} piece {piece / 8}");
                        }
                    }
                NativeMemory.Clear(s_buffer, read);
            }
        }
        return found;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void The_password_and_the_ticket_stand_nowhere_they_need_not() => With((Rig rig) =>
    {
        var s = new Stage(rig, EnbLoginTask.ModeLogin);
        var masked = new byte[Letters];
        s.World.Knows = at => masked.Select((m, i) => (((byte*)at)[i] ^ Mask) == m).All(x => x) && ((byte*)at)[Letters] == 0;
        void LogIn(string name)
        {
            var login = s.ComeIn();
            s.Click(login.ButtonsB4[0]!);
            s.Type(name);
            s.Key(9);
            s.Until(() => login.PasswordA8!.Active3C, "the box of the password");
            for (int i = 0; i < Letters; i++)
            {
                int letter = RandomNumberGenerator.GetInt32(26);
                masked[i] = (byte)((byte)('a' + letter) ^ Mask);
                s.Key('A' + letter);
            }
            Assert.NotEmpty(Find(masked)); // the search sees the box
            s.Key(0xD);
        }

        // A wrong one: only the box and the task have it, each once.
        s.World.Refuses = true;
        s.World.Why = "Not this one.";
        LogIn("madeup");
        Assert.Contains($"fetch madeup {Letters}", s.World.Took());
        Assert.Equal(6, Find(masked).Count);
        s.Answer('O');
        s.Frame();
        // The next one takes its place, in the box and in the task.
        byte[] first = [.. masked];
        s.World.Refuses = false;
        LogIn("madeup");
        Assert.Empty(Find(first));
        Assert.Contains("ticket 13 123456", s.World.Took());
        Assert.Equal(6, Find(masked).Count);
        // In the game only the task has it, until it goes.
        s.World.Send(0x70, List((0, 11, "Aaa", 0, 0, 0)));
        s.Screen<EnbAvatarInterface>();
        Assert.Equal(3, Find(masked).Count);
        s.Task.Slot1080 = 0;
        s.Task.Enter();
        s.World.Send(0x6F, Ticket(5));
        s.Until(() => s.World.SessionBegins, "the session");
        s.Dispose();
        Assert.Empty(Find(masked));
        Assert.Empty(s.Told);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_ticket_is_gone_when_it_is_sent() => With((Rig rig) =>
    {
        // The world writes it letter by letter, unmasked only where the task wants it.
        var masked = new byte[Letters];
        for (int i = 0; i < Letters; i++) masked[i] = (byte)((byte)('a' + RandomNumberGenerator.GetInt32(26)) ^ Mask);
        foreach (bool refused in (bool[])[false, true])
        {
            var world = new TicketWorld(masked) { Refuses = refused };
            (Looks.Masked, Looks.Seen) = (masked, false);
            var task = new EnbLoginTask(world, EnbLoginTask.ModeLogin);
            Assert.Equal(refused, task.LogIn());
            Assert.Equal(!refused, Looks.Seen);
            Assert.Empty(Find(masked));
            task.Destroy();
        }
    });

    /// <summary>The old text is freed before the new one is made. When that fails (here the new one lies where nothing can be read), the field has nothing, and the end of the task does not free the old one again.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void A_name_or_a_password_that_cannot_be_kept_leaves_nothing_behind() => With((Rig _) =>
    {
        new EnbLoginTask(new TicketWorld(new byte[Letters]), EnbLoginTask.ModeLogin).Destroy(); // what stays of the first one
        int before = EnbRuntimeHeap.LiveOfThread;
        var task = new EnbLoginTask(new TicketWorld(new byte[Letters]), EnbLoginTask.ModeLogin);
        fixed (byte* text = "madeup\0"u8)
        {
            task.SetUserName(text);
            task.SetPassword(text);
            Assert.True(EnbGadget.TextOf(task.UserName1084).SequenceEqual("madeup"u8));
        }
        Assert.Throws<NullReferenceException>(() => task.SetUserName((byte*)16));
        Assert.True(task.UserName1084 == null);
        Assert.Throws<NullReferenceException>(() => task.SetPassword((byte*)16));
        task.Destroy();
        Assert.Equal(before, EnbRuntimeHeap.LiveOfThread);
    });

    /// <summary>A connection that looks at the ticket where the packet has it.</summary>
    private static class Looks
    {
        public static byte[] Masked = [];
        public static bool Seen;
        private static readonly EnbConnectionVt* s_table = Make();

        private static EnbConnectionVt* Make()
        {
            var table = (EnbConnectionVt*)NativeMemory.Alloc((nuint)sizeof(EnbConnectionVt));
            *table = *EnbConnection.NothingTable;
            table->SendPacket = &Take;
            return table;
        }

        public static EnbConnection* Create()
        {
            var made = EnbConnection.CreateNothing();
            made->Vt = s_table;
            return made;
        }

        private static bool Take(EnbConnection* self, EnbPacket* packet)
        {
            if (packet->Vt != EnbGlobalConnectPacket.Table) return true;
            byte* ticket = ((EnbGlobalConnectPacket*)packet)->Ticket;
            Seen = EnbStringEditor.StrLen(ticket) == Masked.Length;
            for (int i = 0; i < Masked.Length; i++) Seen &= (ticket[i] ^ Mask) == Masked[i];
            return true;
        }
    }

    private sealed class TicketWorld(byte[] masked) : IEnbLoginWorld, IEnbTicketSource
    {
        IEnbNextLogin? IEnbLoginWorld.NextLogin => null;
        public bool ConnectsMeanwhile => false;
        public ReadOnlySpan<byte> WhyNotConnected => default;
        public bool Refuses;
        public void TakeScreenshot() { }
        public EnbKernelTask MakeSession(byte* name, byte* password, EnbSectorJoinData* join, EnbHeapString* text10D0, int sector) => throw new InvalidOperationException("no session here");
        public EnbConnection* CreateConnection(ReadOnlySpan<byte> name, bool waits) => Looks.Create();
        public IEnbTicketSource Tickets => this;
        public void Ask(byte* name, byte* password) { }
        public void Forget() { }
        public EnbTicketState Take(Span<byte> ticket, Span<byte> why)
        {
            for (int i = 0; i < masked.Length; i++) ticket[i] = (byte)(masked[i] ^ Mask);
            return Refuses ? EnbTicketState.Refused : EnbTicketState.Given;
        }
        public bool TutorialCompleted { get; set; }
        public void OpenAccountPage() { }
    }

    // ---- what is left behind ----

    [InstalledRetailFact(windowsOnly: true)]
    public void Many_clients_that_end_in_the_middle_of_a_screen_leave_nothing() => With((Rig rig) =>
    {
        void Round(int round)
        {
            using var s = new Stage(rig, EnbLoginTask.ModeLogin);
            s.World.Send(0x76, EnbLoginPacketDecodeTests.Login());
            s.World.Send(0x70, List((0, 11, "Aaa", 0, 0, 0), (3, 12, "Bbb", 2, 1, 1)));
            for (int i = 0; i < 3; i++) s.Frame();
            Assert.IsType<EnbLoginInterface>(s.View.Screen1B4);
            Assert.True(s.Task.HasCharacter(3));
            foreach (int mode in (int[])[EnbLoginTask.ModeEndScreen, EnbLoginTask.ModeCharacters, EnbLoginTask.ModeClass, EnbLoginTask.ModeLooks, EnbLoginTask.ModeShip, EnbLoginTask.ModeName, EnbLoginTask.ModeLogin])
            {
                s.Task.SetMode(mode);
                for (int i = 0; i < 4; i++) s.Frame();
                Assert.NotNull(s.View.Screen1B4);
                if (mode == round % 7) break; // each of them is the last one now and then, and stands when the client ends
            }
            if (round % 2 == 0) s.Question.Ask("OK\0"u8, false, "asked\0"u8, 0x140, false, false);
        }

        (uint, int, int, int, int, uint, int) Now()
        {
            EnbTextureLoader.FlushPendingLoadTasks();
            GC.Collect();
            GC.WaitForPendingFinalizers();
            return (EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks(), EnbMaterialBlocks.LiveOfThread, EnbManagedHandles.Live, EnbSurfaceClass.LiveOfThread, EnbRuntimeHeap.LiveOfThread, EnbSignalMap.Interface.Count, EnbMousePictures.Users);
        }

        // A turn: each of the seven screens is the last one with a question on it and without. What a screen or a question left would be left in every turn; the movements that the people pick at random are loaded when they
        // are picked for the first time, and stay (98 blocks in one turn, 0 in the next).
        var before = Now();
        var now = before;
        for (int turn = 0; turn < 8; turn++)
        {
            before = now;
            for (int i = 0; i < 14; i++) Round(i);
            now = Now();
            if (turn > 0 && now == before) break;
        }
        Assert.Equal(before, now);
        Assert.Equal(0, EnbMousePictures.Users);
        Assert.DoesNotContain(rig.Said, x => x != "2170");
    }, silent: true);

    [InstalledRetailFact(windowsOnly: true)]
    public void A_quiet_frame_makes_nothing() => With(s =>
    {
        void Quiet()
        {
            s.Rig.Now += 16;
            s.Task.BeforeRun();
            s.Task.Run();
        }
        s.ComeIn();
        for (int i = 0; i < 50; i++) Quiet();
        EnbAllocations.None(300, Quiet);
        // And while it waits for a connection.
        Arguments("client.exe", "-PROTOCOL", "TCP");
        s.World.IsSlow = true;
        s.Task.Disconnect();
        for (int i = 0; i < 5; i++) Quiet();
        Assert.True(s.Question.Open7C);
        EnbAllocations.None(100, Quiet);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void What_is_still_to_be_spoken_goes_with_the_login_window() => With(s =>
    {
        s.LogIn("madeup", "notreal1");
        var login = (EnbLoginInterface)s.View.Screen1B4!;
        s.World.Send(0x70, List((0, 11, "Aaa", 0, 0, 0)));
        s.Until(() => login.GoesCB, "the way out");
        s.Until(() =>
        {
            if (login.WayOutA0 == 0) return true;
            s.View.Say("a"u8);
            s.View.Say("b"u8);
            return false;
        }, "the next screen");
        Assert.Equal(0, s.View.WaitingSpeeches);
        s.Rig.Said.Clear();
    });
}
