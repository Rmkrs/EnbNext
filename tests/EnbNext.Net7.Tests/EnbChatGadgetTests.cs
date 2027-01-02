using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The chat gadget (0065BFD0..0065EBF0) and the centre gadget (0050A850..0050ABC0).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbChatGadgetTests : IDisposable
{
    private sealed class Window : IEnbInputHost
    {
        public bool Foreground = true;
        public bool IsForeground() => Foreground;
        public int GetMessageTime() => 0;
        public uint GetMessagePos() => 0;
        public uint GetTickCount() => 0;
        public uint GetCaretBlinkTime() => 500;
        public void GetCursorPos(out int x, out int y) => (x, y) = (0, 0);
        public void SetCursorPos(int x, int y) { }
        public void ScreenToClient(ref int x, ref int y) { }
        public void ClientToScreen(ref int x, ref int y) { }
        public void GetClientRect(out int l, out int t, out int r, out int b) => (l, t, r, b) = (0, 0, 1921, 1081);
        public short GetKeyState(int key) => 0;
        public short GetAsyncKeyState(int key) => 0;
        public int GetSwapButton() => 0;
        public int ToAscii(byte key, ReadOnlySpan<byte> state, out byte character)
        {
            character = key;
            return 1;
        }
        public int ShowCursor(bool show) => 0;
        public void SetCapture() { }
        public void ReleaseCapture() { }
        public void PostQuitMessage() { }
    }

    private sealed class Keyboard : EnbKeyboardHandler
    {
        public bool Alt, Shift, Control;
        public override void Destroy() { }
        public override bool Query(int key, int withModifiers) => key switch { 0x12 => Alt, 0x10 => Shift, 0x11 => Control, _ => throw new InvalidOperationException() };
        public override bool SetRepeat(bool on) => true;
    }

    private sealed class Mouse : EnbMouseHandler
    {
        public readonly List<(float, float)> Set = [];
        public override void Destroy() { }
        public override void GetPosition(out float x, out float y) => (x, y) = Set.Count > 0 ? Set[^1] : (0f, 0f);
        public override void SetPosition(float x, float y) => Set.Add((x, y));
    }

    private sealed class World : IEnbGameObjectClient
    {
        public uint Time10BC => 9;
        public float ZMin10D4 => -9999f;
        public float ZMax10D8 => 9999f;
        public float XMin10DC => -9999f;
        public float YMin10E0 => -9999f;
        public float XMax10E4 => 9999f;
        public float YMax10E8 => 9999f;
        public EnbClientGameObject? FindObject(uint id) => null;
        public void RemoveGameObjectAndNotify(uint id) { }
        public uint Id112C => 0;
        public IEnbMainViewSClient? GetSClient() => null;
        public EnbEffectBase? FindLiveEffectById(uint id) => null;
    }

    private sealed class Client : IEnbInterfaceClient, IEnbChatPanel, IEnbInterfaceMouse, IEnbInterfaceCamera, IEnbControlKeys
    {
        public readonly List<string> Calls = [];
        public readonly List<(string Module, string Name, int Id)> Ids = [];
        public bool HasSClient = true, HasPanel = true, Current = true, Answer = true;
        public int KeyId = -1;
        public EnbClientGameObject? Player, Target;
        public readonly Dictionary<string, nint> Texts = [];
        public EnbClientBridge? Bridge;

        public IEnbInterfaceClient? GetSClient() => HasSClient ? this : null;
        public EnbClientGameObject? GetPlayerObject() => Player;
        public bool IsStateCurrent() => Current;
        public uint FrameTime10BC => 77;
        public bool IsOutside117C { get; set; } = true;
        public IEnbInterfaceMouse Mouse1274 => this;
        public IEnbChatPanel? ChatPanel127C => HasPanel ? this : null;
        public EnbClientBridge? Bridge128C => Bridge;
        public IEnbInterfaceCamera Camera12A8 => this;
        public void SetCameraTurned(uint time12B0, int field12B4) => Calls.Add($"turned {time12B0} {field12B4}");
        public long AvatarId12E8 { get; set; } = 0x1_0000_0002;
        public EnbClientGameObject? GetMainViewTarget() => Target;
        public bool IsHeld1368 { get; set; }
        public void AddChatMessage(int kind, byte* text, bool plain) => Calls.Add($"say {kind} {Marshal.PtrToStringAnsi((nint)text)} {plain}");
        public EnbAuxDataString* FindAuxDataText(EnbClientGameObject obj, ReadOnlySpan<byte> name)
            => (EnbAuxDataString*)Texts.GetValueOrDefault(Encoding.Latin1.GetString(name));

        public void RebuildDestinations() => Calls.Add("rebuild");
        public void NextDestination(bool back) => Calls.Add("next " + back);
        public bool SelectLastChannel() => Say("last");
        public bool SelectChannel(int channel) => Say("channel " + channel);
        public void SelectPlayer(byte* name) => Calls.Add("player " + Marshal.PtrToStringAnsi((nint)name));
        public void OpenReplyMenu(bool on) => Calls.Add("menu " + on);
        public uint Target118 => 0;
        public float? LowerEdge138 => null;
        public void SetTarget(uint id, bool isPlayer) { }
        private bool Say(string what)
        {
            Calls.Add(what);
            return Answer;
        }

        public void Restore00515400() => Calls.Add("mouse back");
        public void Hide005153B0() => Calls.Add("mouse away");
        public int SetPicture00515120(int picture) => 0;
        public System.Numerics.Vector2 Place14 => default;
        public System.Numerics.Vector2 Size1C => default;
        public float Heading08 { get; set; }
        public float Distance0C { get; set; } = 2f;
        public float Tilt10 { get; set; }
        public bool Moved28 { get; set; }

        public bool SetKeyId(ref readonly EnbHeapString module, ref readonly EnbHeapString name, int id)
        {
            Ids.Add((module.ToString(), name.ToString(), id));
            return true;
        }
        public int FindKeyId(IEnbInterfaceClient client, ref readonly EnbHeapString module, ref EnbInputEvent e) => client == this && e.Key == 'K' ? KeyId : -1;
    }

    /// <summary>Files that are kept in memory: read, or written after Open(2).</summary>
    private sealed class Disk : IEnbFileFactory
    {
        public readonly Dictionary<string, byte[]> Files = [];
        public readonly List<string> Calls = [];
        public int Refusals;
        public bool HandsOutOpen;
        public IEnbFileClass? GetFile(string name) => new Item(this, name);
        public void ReturnFile(IEnbFileClass file) => Calls.Add("return");

        private sealed class Item(Disk disk, string name) : IEnbFileClass
        {
            private int _at;
            public bool IsAvailable(int forced) => disk.Files.ContainsKey(name);
            public bool IsOpen { get; private set; } = disk.HandsOutOpen;
            public int Open(int mode)
            {
                disk.Calls.Add("open " + mode);
                if (mode == 2 && disk.Refusals-- > 0) return 0;
                if (mode == 2) disk.Files[name] = [];
                IsOpen = true;
                return 1;
            }
            public int Read(Span<byte> buffer)
            {
                var rest = disk.Files[name].AsSpan(_at);
                int n = Math.Min(rest.Length, buffer.Length);
                rest[..n].CopyTo(buffer);
                _at += n;
                return n;
            }
            public int Write(ReadOnlySpan<byte> buffer)
            {
                if (!IsOpen) return 0;
                disk.Files[name] = [.. disk.Files[name], .. buffer];
                return buffer.Length;
            }
            public void Close()
            {
                IsOpen = false;
                disk.Calls.Add("close");
            }
            public string FileName() => "disk:" + name;
            public int Seek(int offset, int origin) => throw new NotSupportedException();
            public int Tell() => throw new NotSupportedException();
            public int Size() => throw new NotSupportedException();
            public uint GetDateTime() => throw new NotSupportedException();
            public int Create() => throw new NotSupportedException();
            public int Delete() => throw new NotSupportedException();
            public void Error(int error, int canRetry, string? file) => throw new NotSupportedException();
            public bool SetDateTime(uint stamp) => throw new NotSupportedException();
            public void Bias(int start, int length) => throw new NotSupportedException();
        }
    }

    /// <summary>The gadget with the function of 4j replaced: it notes the line.</summary>
    private sealed class Chat(Client client) : EnbChatGadget(client)
    {
        public readonly List<string> Sent = [];
        protected override void Submit() => Sent.Add(Text(this));
    }

    private static readonly FieldInfo s_unset = typeof(EnbChatGadget).GetField("s_keysUnset", BindingFlags.NonPublic | BindingFlags.Static)!;
    private static readonly List<string> s_sounds = [];
    private readonly IEnbInputHost? _hostBefore = EnbInputHandlers.Host;
    private readonly EnbKeyboardHandler? _keyboardBefore = EnbInputHandlers.Keyboard;
    private readonly EnbMouseHandler? _mouseBefore = EnbInputHandlers.Mouse;
    private readonly int _repeatBefore = EnbInputHandlers.KeyRepeatCount;
    private readonly EnbW3DAssetManager? _assetsBefore = EnbW3DAssetManager.Instance;
    private readonly EnbRetailReport.DiagnosticQueue? _reportBefore = EnbRetailReport.DiagnosticManager;
    private readonly IEnbFileFactory? _filesBefore = EnbClientGameObject.Files, _writingBefore = EnbIniClass.WritingFiles;
    private readonly IEnbControlKeys? _keysBefore = EnbChatGadget.Keys;
    private readonly Action _soundsBack;
    private readonly List<int> _lines = [];
    private readonly Window _window = new();
    private readonly Keyboard _keyboard = new();
    private readonly Mouse _mouse = new();
    private readonly Client _client = new();
    private readonly Disk _disk = new();
    private readonly EnbDX8Wrapper _dx8 = new(new EnbNext.RetailRender.Tests.RecordingDX8Device());

    public EnbChatGadgetTests()
    {
        EnbInputHandlers.Host = _window;
        EnbInputHandlers.Keyboard = _keyboard;
        EnbInputHandlers.Mouse = _mouse;
        EnbInputHandlers.KeyRepeatCount = 0;
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = _dx8 };
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        EnbClientGameObject.Files = _disk;
        EnbIniClass.WritingFiles = _disk;
        EnbChatGadget.Keys = _client;
        s_sounds.Clear();
        var sounds = EnbRslSoundSystem.LoadAudioResource;
        _soundsBack = () => EnbRslSoundSystem.LoadAudioResource = sounds;
        EnbRslSoundSystem.LoadAudioResource = static (name, _) =>
        {
            s_sounds.Add(Encoding.Latin1.GetString(name));
            return null;
        };
        s_unset.SetValue(null, false);
        ClearStatics();
    }

    private static void ClearStatics()
    {
        EnbInputGadget.ActiveUI = null;
        EnbGadget.StickyLeft = EnbGadget.StickyRight = EnbGadget.EventGadget = null;
        EnbGadget.EventFlags = 0;
    }

    public void Dispose()
    {
        ClearStatics();
        foreach (nint p in _client.Texts.Values) EnbRetailHeap.FreeMemory((void*)p);
        EnbInputHandlers.Host = _hostBefore;
        EnbInputHandlers.Keyboard = _keyboardBefore;
        EnbInputHandlers.Mouse = _mouseBefore;
        EnbInputHandlers.KeyRepeatCount = _repeatBefore;
        EnbW3DAssetManager.Instance = _assetsBefore;
        EnbRetailReport.DiagnosticManager = _reportBefore;
        EnbClientGameObject.Files = _filesBefore;
        EnbIniClass.WritingFiles = _writingBefore;
        EnbChatGadget.Keys = _keysBefore;
        _soundsBack();
    }

    private static byte* P(ReadOnlySpan<byte> literal) => (byte*)Unsafe.AsPointer(ref MemoryMarshal.GetReference(literal));

    private static string Text(EnbInputGadget a) => Encoding.Latin1.GetString(a.Text30->Text00, EnbStringEditor.StrLen(a.Text30->Text00));

    private static bool Press(EnbGadget a, int key, ushort flags = 0, uint events = 0x100)
    {
        var e = new EnbInputEvent { Key = (ushort)key, Flags = flags };
        return a.OnEvent(ref e, 0.5f, 0.5f, events);
    }

    /// <summary>The key with that id of the chat's; with control, so the text does not take it.</summary>
    private bool ChatKey(Chat a, int id)
    {
        _client.KeyId = id;
        return Press(a, 'K', 0x200);
    }

    private static EnbClientGameObject Object(byte type, float x, float y, float z, bool auxData = true)
    {
        var obj = new EnbClientGameObject { ObjectType = type, Client = new World() };
        if (auxData) EnbTestShipTree.Ship(obj);
        var m = EnbMatrix3D.Identity;
        (m.M14, m.M24, m.M34) = (x, y, z);
        EnbTestPositionState.Give(obj, EnbTestPositionState.New(m));
        return obj;
    }

    private void SetText(string name, string text)
    {
        if (_client.Texts.Remove(name, out nint old)) EnbRetailHeap.FreeMemory((void*)old);
        byte* block = (byte*)EnbRetailHeap.AllocateMemory((uint)(sizeof(EnbAuxDataString) + text.Length + 1));
        *(EnbAuxDataString*)block = default;
        byte* at = block + sizeof(EnbAuxDataString);
        for (int i = 0; i < text.Length; i++) at[i] = (byte)text[i];
        at[text.Length] = 0;
        ((EnbAuxDataString*)block)->Value = at;
        _client.Texts[name] = (nint)block;
    }

    private string[] Take()
    {
        string[] calls = [.. _client.Calls];
        _client.Calls.Clear();
        return calls;
    }

    [Fact]
    public void TheFirstGadgetNamesItsKeysOnce()
    {
        s_unset.SetValue(null, true);
        EnbGadget.Destroy(new Chat(_client));
        EnbGadget.Destroy(new Chat(_client));
        Assert.Equal(30, _client.Ids.Count);
        Assert.All(_client.Ids, k => Assert.Equal("chatgadg", k.Module));
        Assert.Equal(
            [(0, "Channel Message"), (1, "Radio Message"), (2, "Group Message"), (3, "Guild Message"), (4, "Local Message"), (5, "Sector Message"),
             (6, "Command Message"), (7, "Target Message"), (8, "Reply Last Message"), (9, "Reply Menu"), (10, "Target Position"), (11, "Player Position"),
             (12, "Save Quick Message 1"), (21, "Send Quick Message 1"), (13, "Save Quick Message 2"), (22, "Send Quick Message 2")],
            _client.Ids.Take(16).Select(k => (k.Id, k.Name)));
        Assert.Equal([(20, "Save Quick Message 9"), (29, "Send Quick Message 9")], _client.Ids.TakeLast(2).Select(k => (k.Id, k.Name)));
    }

    [Fact]
    public void AKeyGoesToTheTextOrToTheChatOrNowhere()
    {
        var a = new Chat(_client);
        Assert.Equal((0xFF, 0x40u, 0x100u), (a.Text30->MaxLength08, a.Text30->Flags14, a.EventMask10));
        Assert.False(Press(a, 'X'));
        Assert.False(Press(a, 'X', 0, 1));
        _client.IsHeld1368 = true;
        Assert.True(Press(a, 'X') && Press(a, 'X', 0, 1));
        Assert.Null(EnbGadget.EventGadget);
        _client.IsHeld1368 = false;
        a.SetActive(true);
        Assert.True(Press(a, 'X') && Press(a, 'Y') && Press(a, 'Z', 0x1000));
        Assert.Equal("XY", Text(a));
        Assert.Equal(["fontclick.wav", "fontclick.wav"], s_sounds);
        Assert.Same(a, EnbGadget.EventGadget);
        // A key the text does not take can be one of the chat's.
        Assert.True(ChatKey(a, 5));
        Assert.Equal(["channel 0"], Take());
        // Tab, there and back; Enter; Escape.
        Assert.True(Press(a, 9) && Press(a, 9, 0x100));
        Assert.Equal(["rebuild", "next False", "rebuild", "next True"], Take());
        _client.HasPanel = false;
        Assert.True(Press(a, 9) && Press(a, 0xD));
        Assert.Equal(["XY"], a.Sent);
        Assert.True(Press(a, 0x1B));
        Assert.Equal(("", false, 0), (Text(a), a.Active3C, a.Text30->Length0C));
        Assert.Empty(Take());
        EnbGadget.Destroy(a);
    }

    [Fact]
    public void UpAndDownBringTheLinesBack()
    {
        var a = new Chat(_client);
        a.SetActive(true);
        Assert.True(Press(a, 0x26) && Press(a, 0x28));
        Assert.Equal(("", false), (Text(a), a.Recalled7C));
        foreach (var (i, line) in new[] { (0, "zero"), (1, "one"), (9, "nine") })
        {
            byte* copy = (byte*)EnbRetailHeap.AllocateMemory(8);
            for (int c = 0; c <= line.Length; c++) copy[c] = c < line.Length ? (byte)line[c] : (byte)0;
            a.Line48(i) = (nint)copy;
        }
        a.ShownLine74 = 1;
        var shown = new List<string>();
        foreach (int key in new[] { 0x26, 0x26, 0x26, 0x26, 0x28, 0x28, 0x28 })
        {
            a.Changed38 = false;
            Press(a, key);
            Assert.True(a.Changed38);
            shown.Add(Text(a));
        }
        // The first up shows the line itself; the empty places are passed over.
        Assert.Equal(["one", "zero", "nine", "one", "nine", "zero", "one"], shown);
        EnbGadget.Destroy(a);
        Assert.Equal((nint)0, a.Line48(0) | a.Line48(1) | a.Line48(9));
    }

    [Fact]
    public void ADestroyedGadgetGivesAllItsBlocksBack()
    {
        EnbGadget.Destroy(new Chat(_client));
        uint used = EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;
        var a = new Chat(_client);
        for (int i = 0; i < 10; i++) a.Line48(i) = (nint)EnbRetailHeap.AllocateMemory((uint)(0x20 * i + 1));
        EnbGadget.Destroy(a);
        Assert.Equal(used, EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal);
    }

    [Theory]
    [InlineData(0, "last")]
    [InlineData(1, "channel 4")]
    [InlineData(2, "channel 3")]
    [InlineData(3, "channel 2")]
    [InlineData(8, "channel 9")]
    public void AChannelKeyOpensTheLineWhenTheChannelCanBeUsed(int id, string call)
    {
        var a = new Chat(_client);
        _client.Answer = false;
        Assert.True(ChatKey(a, id));
        Assert.Equal((false, false), (a.Active3C, a.Changed38));
        _client.HasPanel = false;
        Assert.True(ChatKey(a, id));
        Assert.False(a.Active3C);
        (_client.Answer, _client.HasPanel) = (true, true);
        Assert.True(ChatKey(a, id));
        Assert.Equal((true, true), (a.Active3C, a.Changed38));
        Assert.Equal([call, call], Take());
        Assert.Equal(["message_1.wav"], s_sounds);
        // While it is active the first one does nothing, the others change the channel only.
        Assert.True(ChatKey(a, id));
        Assert.Equal(id == 0 ? 0 : 1, Take().Length);
        Assert.Single(s_sounds);
        EnbGadget.Destroy(a);
    }

    [Fact]
    public void TheOtherChatKeys()
    {
        var a = new Chat(_client);
        _client.HasPanel = false;
        // Local and sector open the line without a window too.
        Assert.True(ChatKey(a, 4) && a.Active3C);
        a.SetActive(false);
        Assert.True(ChatKey(a, 5) && a.Active3C);
        a.SetActive(false);
        Assert.True(ChatKey(a, 9) && !a.Active3C);
        _client.HasPanel = true;
        Assert.True(ChatKey(a, 9) && !a.Active3C);
        Assert.Equal(["menu True"], Take());
        // A command: the text stays although nobody typed; while active nothing more.
        Assert.True(ChatKey(a, 6));
        Assert.Equal(("/", true), (Text(a), a.Active3C));
        ChatKey(a, 6);
        Assert.Equal("/", Text(a));
        a.SetActive(false);
        Assert.False(ChatKey(a, 30));
        Assert.False(ChatKey(a, -1));
        // Retail reads the sclient's +0x1368 without a look at the pointer.
        _client.HasSClient = false;
        Assert.Throws<NullReferenceException>(() => ChatKey(a, 4));
        Assert.Empty(_lines);
        EnbGadget.Destroy(a);
    }

    [Fact]
    public void APlaceIsWrittenInThousandsAndSent()
    {
        var a = new Chat(_client);
        ChatKey(a, 11);
        ChatKey(a, 10);
        Assert.Equal(["", "No target."], a.Sent);
        a.Sent.Clear();
        a.Text30->Clear();
        _client.Player = Object(0, 12345f, -500f, 6f);
        ChatKey(a, 11);
        a.Text30->Clear();
        _client.Target = Object(0, 1000f, 2000f, 2994f);
        SetText("Name", "Rock");
        ChatKey(a, 10);
        a.Text30->Clear();
        SetText("Name", "");
        ChatKey(a, 10);
        Assert.Equal(["Position (12.35, -0.50, 0.01) ", "Target 'Rock' at (1.00, 2.00, 2.99) ", "Target at (1.00, 2.00, 2.99) "], a.Sent);
        // While active it is only written.
        a.SetActive(true);
        a.Text30->Clear();
        _client.Target = Object(0, 1000f, 2000f, 2994f, false);
        ChatKey(a, 10);
        Assert.Equal(("Target at (1.00, 2.00, 2.99) ", 3), (Text(a), a.Sent.Count));
        // An AuxData without a valid Name: the key does nothing, and says so.
        _client.Target = Object(0, 0f, 0f, 0f);
        _client.Texts.Remove("Name", out nint block);
        EnbRetailHeap.FreeMemory((void*)block);
        Assert.Empty(_lines);
        foreach (bool active in new[] { true, false })
        {
            a.SetActive(active);
            a.Changed38 = false;
            Assert.True(ChatKey(a, 10));
            Assert.Equal(("Target at (1.00, 2.00, 2.99) ", false, active, 3), (Text(a), a.Changed38, a.Active3C, a.Sent.Count));
        }
        Assert.Equal([0, 0], _lines);
        EnbGadget.Destroy(a);
    }

    [Theory]
    [InlineData(100, 132)]
    [InlineData(241, 255)]
    [InlineData(242, 255)]
    [InlineData(243, 255)]
    [InlineData(250, 255)]
    [InlineData(300, 255)]
    public void ALongNameIsCut(int letters, int length)
    {
        var a = new Chat(_client);
        _client.Target = Object(0, 1000f, 2000f, 2994f);
        SetText("Name", new string('n', letters));
        ChatKey(a, 10);
        string whole = "Target '" + new string('n', letters) + "' at (1.00, 2.00, 2.99) ";
        Assert.Equal(whole[..length], Assert.Single(a.Sent));
        // In a buffer with something behind it, which stays: the text has its 0 inside.
        byte* text = stackalloc byte[0x200];
        new Span<byte>(text, 0x200).Fill((byte)'~');
        EnbChatGadget.TargetText(text, ((EnbAuxDataString*)_client.Texts["Name"])->Value, _client.Target);
        Assert.Equal((length, (byte)'~'), (EnbStringEditor.StrLen(text), text[0x100]));
        EnbGadget.Destroy(a);
    }

    [Fact]
    public void APlayerWithoutAnOwnerIsNoTarget()
    {
        var a = new Chat(_client);
        _client.Target = Object(1, 0f, 0f, 0f);
        Assert.True(ChatKey(a, 7));
        a.Open(true);
        Assert.Equal((false, false), (a.Active3C, a.Changed38));
        Assert.Empty(Take());
        Assert.Equal([0, 0], _lines);
        EnbGadget.Destroy(a);
    }

    [Fact]
    public void AMessageIsKeptInTheAvatarsSectionAndSentAgain()
    {
        _disk.Files["chat.ini"] = "[5]\r\nMSG_1=other\r\n"u8.ToArray();
        var a = new Chat(_client);
        a.SetActive(true);
        a.SetText(P("hello there"u8), false);
        _disk.Calls.Clear();
        ChatKey(a, 13);
        Assert.Equal(["say 0 Quick message MSG_2 has been saved in chat.ini. False"], Take());
        Assert.Equal("[5]\r\nMSG_1=other\r\n\r\n[4294967298]\r\nMSG_2=hello there\r\n\r\n", Encoding.Latin1.GetString(_disk.Files["chat.ini"]));
        Assert.Equal(["open 2", "close", "return"], _disk.Calls);
        EnbGadget.Destroy(a);

        a = new Chat(_client);
        ChatKey(a, 22);
        a.Text30->Clear();
        ChatKey(a, 21);
        Assert.Equal(["hello there", ""], a.Sent);
        // Not active, the key that keeps brings it back and opens the line; then sending only puts it in.
        Assert.True(ChatKey(a, 13));
        Assert.Equal(("hello there", true), (Text(a), a.Active3C));
        ChatKey(a, 22);
        Assert.Equal(("hello therehello there", 2), (Text(a), a.Sent.Count));
        Assert.Empty(_lines);
        Assert.False(a.KeepMessage(0) || a.KeepMessage(10) || a.RecallMessage(0) || a.RecallMessage(10));
        _client.HasSClient = false;
        Assert.False(a.KeepMessage(1) || a.RecallMessage(9));
        Assert.Equal([0x265, 0x266, 0x281, 0x282, 0x269, 0x285], _lines);
        EnbGadget.Destroy(a);
    }

    [Fact]
    public void AnIniFileThatDoesNotOpenIsTriedAtEveryPiece()
    {
        var ini = new EnbIniClass();
        ini.PutString("a"u8, "k"u8, "v"u8);
        _disk.Refusals = 2;
        // "[" and "a" are lost.
        Assert.Equal(10, ini.Save(_disk, "x.ini"));
        Assert.Equal("]\r\nk=v\r\n\r\n", Encoding.Latin1.GetString(_disk.Files["x.ini"]));
        Assert.Equal(["open 2", "open 2", "open 2", "close", "return"], _disk.Calls);
        Assert.Equal("x.ini"u8.ToArray(), ini.Name);
        _disk.Calls.Clear();
        Assert.Equal(0, new EnbIniClass().Save(_disk, "y.ini"));
        Assert.Equal(["return"], _disk.Calls);
        // A file that is open already is neither opened nor closed.
        _disk.Calls.Clear();
        _disk.HandsOutOpen = true;
        _disk.Files["z.ini"] = [];
        Assert.Equal(12, ini.Save(_disk, "z.ini"));
        Assert.Equal("[a]\r\nk=v\r\n\r\n", Encoding.Latin1.GetString(_disk.Files["z.ini"]));
        Assert.Equal(["return"], _disk.Calls);
    }

    [Fact]
    public void ALineToTheTargetTakesItsOwnersNameWithoutTheTag()
    {
        var a = new Chat(_client);
        a.Open(true);
        Assert.False(a.Active3C);
        Assert.Equal(["channel 1"], Take());
        _client.Target = Object(1, 0f, 0f, 0f);
        foreach (var (owner, name) in new[] { ("Velda", "Velda"), ("[GM] Velda", "Velda"), ("[x]", ""), ("Ab[c] Def", "Abf"), ("]Ab [c", "]Ab ") })
        {
            SetText("Owner", owner);
            a.Changed38 = false;
            uint used = EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;
            a.Open(true);
            Assert.Equal(used, EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal);
            Assert.Equal(["player " + name], Take());
            Assert.True(a.Active3C && a.Changed38);
            a.Open(true);
            Assert.Empty(Take());
            a.SetActive(false);
        }
        SetText("Owner", "");
        Assert.True(ChatKey(a, 7));
        Assert.Equal(["channel 1", "channel 0"], Take());
        a.SetActive(false);
        SetText("Owner", "X");
        Assert.True(ChatKey(a, 7));
        Assert.Equal(["player X"], Take());
        a.SetActive(false);
        foreach (var target in new[] { Object(0, 0f, 0f, 0f), Object(1, 0f, 0f, 0f, false) })
        {
            _client.Target = target;
            a.Open(true);
            Assert.False(a.Active3C);
            Assert.Equal(["channel 1"], Take());
        }
        _client.HasPanel = false;
        a.Open(true);
        _client.HasSClient = false;
        a.Open(true);
        Assert.Equal([0x2DC, 0x2D9], _lines);
        a.SetText(P("old"u8), false);
        a.Typed3B = true;
        a.Open(false);
        Assert.Equal((true, ""), (a.Active3C, Text(a)));
        EnbGadget.Destroy(a);
    }

    [Fact]
    public void TheTextIsGivenWithItsCursor()
    {
        var a = new Chat(_client);
        a.SetText(P("abcdefghijklm"u8), false);
        byte* to = stackalloc byte[0x20];
        to[0] = (byte)'x';
        int cursor;
        bool insert;
        a.GetText(to, 11, &cursor, &insert);
        Assert.Equal(("abcdefghij", 13, true), (Marshal.PtrToStringAnsi((nint)to), cursor, insert));
        Assert.Empty(_lines);
        a.GetText(to, 10, &cursor, &insert);
        Assert.Equal([0x30F], _lines);
        EnbGadget.Destroy(a);
    }

    private sealed class Quiet(IEnbInterfaceClient client) : EnbChatGadget(client)
    {
        public int Count;
        protected override void Submit()
        {
            Count++;
            // As 0065CCD0 keeps a line: the oldest freed, a copy in its place.
            EnbRetailHeap.FreeMemory((void*)Line48(NextLine70));
            Line48(NextLine70) = (nint)CopyText();
            ShownLine74 = NextLine70;
            NextLine70 = (NextLine70 + 1) % 10;
            Recalled7C = false;
        }
    }

    [Fact]
    public void ALineTypedKeptAndBroughtBackAllocatesNothing()
    {
        EnbRslSoundSystem.LoadAudioResource = static (_, _) => null;
        var a = new Quiet(_client);
        Step();
        EnbAllocations.None(1000, () => Step());
        Assert.Equal(1001, a.Count);
        EnbGadget.Destroy(a);

        void Step()
        {
            a.SetActive(true);
            for (int key = 'A'; key < 'H'; key++) Press(a, key);
            byte* shown = stackalloc byte[0x100];
            int cursor;
            bool insert;
            a.GetText(shown, 0x100, &cursor, &insert);
            Press(a, 0xD);
            Press(a, 0x26);
            Press(a, 0x26);
            Press(a, 0x28);
            Press(a, 0x1B);
            Press(a, 'X');
        }
    }

    // ---- the centre gadget ----

    private EnbCentreGadget Centre() => new(0, 0, 640, 480, _client);

    private void Frame(uint milliseconds)
    {
        _dx8.SetSyncTime(1000);
        _dx8.SetSyncTime(1000 + milliseconds);
    }

    private static bool Move(EnbGadget a, float x, float y, uint events = 0x80, int key = 0)
    {
        var e = new EnbInputEvent { Key = (ushort)key };
        return a.OnEvent(ref e, x, y, events);
    }

    [Fact]
    public void TheCentreGadgetIsHitWithShiftOrControlOnly()
    {
        var a = Centre();
        Assert.Equal((0x1080u, true), (a.EventMask10, a.Idle44));
        Assert.False(a.HitTest(0.5f, 0.5f));
        _keyboard.Shift = true;
        Assert.True(a.HitTest(0.5f, 0.5f));
        Assert.False(a.HitTest(1.5f, 0.5f));
        _keyboard.Alt = true;
        Assert.False(a.HitTest(0.5f, 0.5f));
        (_keyboard.Alt, _keyboard.Shift, _keyboard.Control) = (false, false, true);
        Assert.True(a.HitTest(0.5f, 0.5f));
        (a.Idle44, _keyboard.Control) = (false, false);
        Assert.True(a.HitTest(0.5f, 0.5f));
        EnbGadget.Destroy(a);
    }

    [Fact]
    public void ControlTurnsTheCameraRoundTheShip()
    {
        float steepest = BitConverter.UInt32BitsToSingle(0x3FBDE44F);
        var a = Centre();
        Frame(20);
        _keyboard.Control = true;
        (_client.Heading08, _client.Tilt10) = (1f, 2f);
        EnbGadget.EventFlags = 0x40;
        Assert.True(Move(a, 0.1f, 0.2f));
        // The first step only takes the button; the angles are not limited yet.
        Assert.Equal((1f, 2f, true, false), (_client.Heading08, _client.Tilt10, _client.Moved28, a.Idle44));
        Assert.Same(a, EnbGadget.StickyLeft);
        Assert.Equal(0x40u, EnbGadget.EventFlags);
        Assert.Equal(["turned 77 0", "mouse away"], Take());
        Assert.Equal([(0.5f, 0.5f)], _mouse.Set);
        // Where it was put back to: nothing at all.
        Assert.False(Move(a, 0.5f, 0.5f));
        Assert.Empty(Take());
        // 480 points to the left of 1920, and 135 down of 1080, however long the picture was.
        Assert.True(Move(a, 0.25f, 0.5f));
        float turned = 1f + 480 * EnbCentreGadget.Across;
        Assert.Equal((turned, steepest), (_client.Heading08, _client.Tilt10));
        _client.Tilt10 = 0f;
        Frame(200);
        Assert.True(Move(a, 0.5f, 0.625f));
        Assert.Equal((turned, 135 * EnbCentreGadget.Down), (_client.Heading08, _client.Tilt10));
        Assert.True(Move(a, 0.5f, -1f));
        Assert.Equal((turned, -steepest), (_client.Heading08, _client.Tilt10));
        Take();
        _keyboard.Control = false;
        Assert.False(Move(a, 0.6f, 0.6f));
        Assert.Equal(["mouse back"], Take());
        Assert.Equal((false, true), (_client.Moved28, a.Idle44));
        Assert.Null(EnbGadget.StickyLeft);
        Assert.Empty(_lines);
        EnbGadget.Destroy(a);
    }

    [Fact]
    public void ShiftAndTheWheelMoveTheDistance()
    {
        var a = Centre();
        Frame(20);
        (_keyboard.Shift, _keyboard.Control) = (true, true);
        Assert.True(Move(a, 0.1f, 0.9f));
        Assert.Equal((2f, 0f), (_client.Distance0C, _client.Heading08));
        Assert.True(Move(a, 0.1f, 0.75f));
        Assert.Equal(2 * Math.Exp(270 * (double)EnbCentreGadget.Down), _client.Distance0C, 5);
        Assert.Equal(0f, _client.Heading08);
        Assert.True(Move(a, 0.1f, 5f));
        Assert.Equal(10f, _client.Distance0C);
        Assert.True(Move(a, 0.1f, -5f));
        Assert.Equal(0.5f, _client.Distance0C);
        Assert.Equal(4, _mouse.Set.Count);
        (_keyboard.Shift, _keyboard.Control) = (false, false);
        Take();
        _client.Distance0C = 2f;
        _client.Moved28 = false;
        Assert.True(Move(a, 0.2f, 0.2f, 0x1080, 0x101));
        Assert.Equal((2f * (float)Math.Exp(-0.5), true), (_client.Distance0C, _client.Moved28));
        _client.Distance0C = 2f;
        Assert.True(Move(a, 0.3f, 0.2f, 0x1000, 0x102));
        Assert.Equal(2f * (float)Math.Exp(0.5), _client.Distance0C);
        // The wheel is only the wheel: the mouse stays, and another key with its bit is asserted.
        Assert.Empty(Take());
        Assert.Equal(4, _mouse.Set.Count);
        Assert.False(Move(a, 0.4f, 0.2f, 0x1000, 0x103));
        Assert.Equal([0xA2], _lines);
        EnbGadget.Destroy(a);
    }

    private sealed class Options : IEnbMainViewOptions
    {
        public bool GetBoolean(string name) => false;
        public float GetFloat(string name) => 0f;
    }

    [Fact]
    public void FromTheBridgeControlTurnsTheHead()
    {
        var a = Centre();
        Frame(10);
        _client.IsOutside117C = false;
        _keyboard.Control = true;
        // No bridge, a bridge that holds nothing, shift only: at rest.
        Assert.False(Move(a, 0.1f, 0.1f));
        var bridge = new EnbClientBridge(new EnbTestClient(), new Options(), new EnbIniTestDocs.TextFiles(""));
        _client.Bridge = bridge;
        Assert.False(Move(a, 0.2f, 0.1f));
        bridge.Held14 = new EnbSimpleSceneClass();
        (_keyboard.Control, _keyboard.Shift) = (false, true);
        Assert.False(Move(a, 0.3f, 0.1f));
        (_keyboard.Control, _keyboard.Shift) = (true, false);
        Assert.Equal(0, bridge.Byte78);
        (bridge.Heading74, bridge.Tilt70) = (0.125f, 0.0625f);
        Assert.True(Move(a, 0.4f, 0.1f));
        Assert.Equal((0.125f, 0.0625f, 1), (bridge.Heading74, bridge.Tilt70, bridge.Byte78));
        // Half as fast as from outside.
        Assert.True(Move(a, 0.46875f, 0.53125f));
        Assert.Equal((0.125 + 30 * (double)EnbCentreGadget.Across, 0.0625 + 17 * (double)EnbCentreGadget.Down), (bridge.Heading74, bridge.Tilt70), EqualityComparer<(double, double)>.Create(static (p, q) => Math.Abs(p.Item1 - q.Item1) < 1e-6 && Math.Abs(p.Item2 - q.Item2) < 1e-6));
        Assert.True(Move(a, 0f, 2f));
        Assert.Equal((0.25f, 0.4f), (bridge.Heading74, bridge.Tilt70));
        Assert.True(Move(a, 2f, -1.5f));
        Assert.Equal((-0.25f, -0.2f), (bridge.Heading74, bridge.Tilt70));
        // With another camera of the bridge, or one that is changing, the head stays.
        bridge.CameraIndex18 = bridge.CameraIndex1C = 1;
        bridge.SetHeading(0f);
        bridge.SetTilt(0f);
        bridge.CameraIndex18 = 0;
        bridge.SetHeading(0f);
        bridge.SetTilt(0f);
        Assert.Equal((-0.25f, -0.2f), (bridge.Heading74, bridge.Tilt70));
        Assert.False(_client.Moved28);
        EnbGadget.Destroy(a);
    }

    [Fact]
    public void AltAnotherStateAndAnotherWindowKeepTheCamera()
    {
        var a = Centre();
        Frame(20);
        (_keyboard.Control, _keyboard.Alt) = (true, true);
        Assert.False(Move(a, 0.2f, 0.2f));
        Assert.Equal(["mouse back"], Take());
        (_keyboard.Control, _keyboard.Shift) = (false, true);
        Assert.False(Move(a, 0.1f, 0.2f));
        Assert.Equal(["mouse back"], Take());
        Assert.Equal((2f, false), (_client.Distance0C, _client.Moved28));
        (_keyboard.Control, _keyboard.Shift, _keyboard.Alt) = (true, false, false);
        _client.Current = false;
        Assert.False(Move(a, 0.3f, 0.2f));
        (_client.Current, _window.Foreground) = (true, false);
        Assert.False(Move(a, 0.3f, 0.2f));
        Assert.Empty(Take());
        Assert.Equal(0.1f, a.LastX48);
        _window.Foreground = true;
        Assert.False(Move(a, float.NaN, float.NaN));
        Assert.Empty(Take());
        Assert.True(Move(a, 0.1f, 0.3f));
        EnbGadget.Destroy(a);
    }

    /// <summary>A client that notes nothing.</summary>
    internal sealed class Still : IEnbInterfaceClient, IEnbInterfaceMouse, IEnbInterfaceCamera
    {
        public IEnbInterfaceClient? GetSClient() => this;
        public EnbClientGameObject? GetPlayerObject() => null;
        public bool IsStateCurrent() => true;
        public uint FrameTime10BC => 0;
        public bool IsOutside117C => true;
        public IEnbInterfaceMouse Mouse1274 => this;
        public IEnbChatPanel? ChatPanel127C => null;
        public EnbClientBridge? Bridge128C => null;
        public IEnbInterfaceCamera Camera12A8 => this;
        public void SetCameraTurned(uint time12B0, int field12B4) { }
        public long AvatarId12E8 => 0;
        public EnbClientGameObject? GetMainViewTarget() => null;
        public bool IsHeld1368 => false;
        public void AddChatMessage(int kind, byte* text, bool plain) { }
        public EnbAuxDataString* FindAuxDataText(EnbClientGameObject obj, ReadOnlySpan<byte> name) => null;
        public void Restore00515400() { }
        public void Hide005153B0() { }
        public int SetPicture00515120(int picture) => 0;
        public System.Numerics.Vector2 Place14 => default;
        public System.Numerics.Vector2 Size1C => default;
        public float Heading08 { get; set; }
        public float Distance0C { get; set; }
        public float Tilt10 { get; set; }
        public bool Moved28 { get; set; }
        public float CameraTurnSpeed { get; set; } = 1f;
    }

    [Fact]
    public void TurningTheCameraAllocatesNothing()
    {
        var a = new EnbCentreGadget(0, 0, 640, 480, new Still());
        Frame(20);
        _keyboard.Control = true;
        _mouse.Set.Capacity = 5000;
        Move(a, 0.1f, 0.1f);
        Move(a, 0.15f, 0.1f);
        long bytes = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) Move(a, 0.2f + i * 1e-4f, 0.1f);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - bytes);
        Assert.Equal(1002, _mouse.Set.Count);
        EnbGadget.Destroy(a);
    }
}
