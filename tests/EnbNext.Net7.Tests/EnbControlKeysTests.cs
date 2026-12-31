using System.Text;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>Control_keys.ini, keymap.ini and the keys of a client, 00719D50..0071CCA0, 0042A1A0 and 0042A410.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbControlKeysTests : IDisposable
{
    internal const string Definitions =
        "[Fire]\r\nText=Fire all weapons\r\nContext=Activation\r\nPSW_1=F\r\nPSW_2=^$@~\r\nSIM_1=Space\r\nSIM_2=\r\n\r\n"
        + "[-Old]\r\nText=Not there\r\nContext=Chat\r\nPSW_1=O\r\n\r\n"
        + "[Silent]\r\nContext=Chat\r\nPSW_1=S\r\n\r\n"
        + "[Look]\r\nText=Look around\r\nContext=Camera\r\nKEY=Left Mouse\r\nPSW_1=L\r\nSIM_1=L\r\n\r\n"
        + "[Next]\r\nText=Next target\r\nContext=Targeting\r\nPSW_1=~\r\nPSW_2=$Tab\r\nSIM_1=T\r\nSIM_2=^NoSuchKey\r\n\r\n"
        + "[Odd]\r\nText=Odd one\r\nContext=camera\r\nPSW_1=O\r\n";

    private readonly EnbRetailReport.DiagnosticQueue? _reportBefore = EnbRetailReport.DiagnosticManager;
    private readonly List<(uint Text, int Line)> _reports = [];
    private readonly Disk _disk = new();

    public EnbControlKeysTests()
    {
        EnbControlKeysManager.Forget();
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, text) => _reports.Add((text.Address, line));
        _disk.Files["control_keys.ini"] = Encoding.Latin1.GetBytes(Definitions);
    }

    public void Dispose()
    {
        EnbControlKeysManager.Forget();
        EnbRetailReport.DiagnosticManager = _reportBefore;
    }

    internal sealed class Client(long id) : IEnbInterfaceClient
    {
        public IEnbInterfaceClient? GetSClient() => this;
        public EnbClientGameObject? GetPlayerObject() => null;
        public bool IsStateCurrent() => true;
        public uint FrameTime10BC => 0;
        public bool IsOutside117C => true;
        public IEnbInterfaceMouse Mouse1274 => null!;
        public IEnbChatPanel? ChatPanel127C => null;
        public EnbClientBridge? Bridge128C => null;
        public IEnbInterfaceCamera Camera12A8 => null!;
        public void SetCameraTurned(uint time12B0, int field12B4) { }
        public long AvatarId12E8 => id;
        public EnbClientGameObject? GetMainViewTarget() => null;
        public bool IsHeld1368 => false;
        public void AddChatMessage(int kind, byte* text, bool plain) { }
        public Net7.Retail.EnbAuxDataString* FindAuxDataText(EnbClientGameObject obj, ReadOnlySpan<byte> name) => null;
    }

    /// <summary>Files that are kept in memory.</summary>
    internal sealed class Disk : IEnbFileFactory
    {
        public readonly Dictionary<string, byte[]> Files = [];
        public int Reads;

        public IEnbFileClass? GetFile(string name)
        {
            if (name == "control_keys.ini") Reads++;
            return new Item(this, name);
        }

        public void ReturnFile(IEnbFileClass file) { }

        private sealed class Item(Disk disk, string name) : IEnbFileClass
        {
            private int _at;
            public bool IsAvailable(int forced) => disk.Files.ContainsKey(name);
            public bool IsOpen { get; private set; }
            public int Open(int mode)
            {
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
                disk.Files[name] = [.. disk.Files[name], .. buffer];
                return buffer.Length;
            }
            public void Close() => IsOpen = false;
            public string FileName() => name;
            public int Seek(int offset, int origin) => throw new NotSupportedException();
            public int Tell() => throw new NotSupportedException();
            public int Size() => throw new NotSupportedException();
            public uint GetDateTime() => throw new NotSupportedException();
            public int Create() => throw new NotSupportedException();
            public int Delete() => throw new NotSupportedException();
            public void Bias(int start, int length) => throw new NotSupportedException();
            public void Error(int error, int canRetry, string? file) => throw new NotSupportedException();
            public bool SetDateTime(uint time) => throw new NotSupportedException();
            public string SetName(string file) => throw new NotSupportedException();
        }
    }

    private string Saved => Encoding.Latin1.GetString(_disk.Files["keymap.ini"]);

    private EnbClientKeys Keys(Client client)
    {
        Assert.True(EnbControlKeysManager.Add(client, _disk));
        return EnbControlKeysManager.Find(client)!;
    }

    private static string Show(EnbClientKeys keys)
    {
        List<string> all = [];
        foreach (ref var mapping in keys.Keys)
            all.Add($"{mapping.Definition->Name.ToString()}={mapping.First.Flags:x}:{mapping.First.Key:x},{mapping.Second.Flags:x}:{mapping.Second.Key:x}");
        return string.Join(" ", all);
    }

    private const string Point = "Fire=0:46,700:7e Look=0:0,0:0 Next=0:c0,100:9 Odd=0:4f,0:0";

    // "~" is a name of the key only when it stands alone, so behind the marks it is no key.
    private const string PointKeys = "Fire=0:46,700:0 Look=0:0,0:0 Next=0:c0,100:9 Odd=0:4f,0:0";

    private const string SimulatorKeys = "Fire=0:20,0:0 Look=0:0,0:0 Next=0:54,200:0 Odd=0:0,0:0";

    [Fact]
    public void AClearedMapIsEmpty()
    {
        EnbUInt32PointerMap map;
        EnbUInt32PointerMap.Construct(&map);
        for (uint i = 0; i < 5; i++) map.Insert(i, null);
        uint buckets = map.BucketCount;
        map.Clear();
        Assert.True(map.Find(3) == null);
        Assert.Equal((0, buckets), (map.Count, map.BucketCount));
        map.Insert(3, null);
        Assert.True(map.Find(3) != null);
        Assert.Equal(1, map.Count);
        map.Destruct();
    }

    [Fact]
    public void TheFileSaysWhatAKeyCanDo()
    {
        var keys = Keys(new Client(7));
        Assert.Equal([(0x00B94C68u, 0x1A1), (0x00B94C34u, 0x1AC)], _reports);
        Assert.Equal((4, 1), (EnbControlKeysManager.Count, _disk.Reads));
        Assert.Equal(PointKeys, Show(keys));
        List<string> texts = [];
        for (int i = 0; i < 4; i++)
        {
            ref var mapping = ref keys.Keys[i];
            Assert.Equal((uint)i, mapping.Definition->Index);
            texts.Add($"{mapping.Definition->Context} {Encoding.Latin1.GetString(EnbGadget.TextOf(mapping.GetText()))}|{Encoding.Latin1.GetString(EnbGadget.TextOf(mapping.GetFixedKey()))}");
        }
        Assert.Equal(["3 Fire all weapons|", "2 Look around|Left Mouse", "0 Next target|", "5 Odd one|"], texts);
        // A second client: the file is not read again.
        _reports.Clear();
        Assert.Equal(PointKeys, Show(Keys(new Client(8))));
        Assert.Equal((4, 1), (EnbControlKeysManager.Count, _disk.Reads));
        Assert.Empty(_reports);
    }

    [Fact]
    public void AGroupHasANumber()
    {
        Assert.Equal([0, 1, 2, 3, 4, 5, -1, -1], ((string[])["Targeting", "Navigation", "Camera", "Activation", "Chat", "General", "general", ""])
            .Select(n => EnbControlKeysManager.ContextOf(Encoding.Latin1.GetBytes(n))));
    }

    [Fact]
    public void AClientHasKeysOnce()
    {
        var client = new Client(7);
        var keys = Keys(client);
        _reports.Clear();
        Assert.False(EnbControlKeysManager.Add(client, _disk));
        Assert.False(EnbControlKeysManager.Add(null, _disk));
        Assert.Equal([(0x00B94914u, 0x43), (0x00B76408u, 0x40)], _reports);
        IEnbControlKeys manager = EnbControlKeysManager.Instance;
        var other = new Client(7);
        Assert.Same(keys, manager.GetClientKeys(client));
        Assert.Null(manager.GetClientKeys(other));
        Assert.Null(manager.GetClientKeys(null));
        var otherKeys = Keys(other);
        Assert.NotEqual(keys.SignalKey, otherKeys.SignalKey);
        _reports.Clear();
        Assert.True(EnbControlKeysManager.Remove(client));
        Assert.Same(otherKeys, manager.GetClientKeys(other));
        Assert.Null(manager.GetClientKeys(client));
        Assert.False(EnbControlKeysManager.Remove(client));
        Assert.Equal([(0x00B9497Cu, 0x4F)], _reports);
        Assert.True(EnbControlKeysManager.Remove(other));
    }

    [Fact]
    public void ThePlayersKeysAreInHisSection()
    {
        _disk.Files["keymap.ini"] = Encoding.Latin1.GetBytes("[Default]\r\nUser=5\r\n[5]\r\n1_Fire=G\r\n[-2]\r\n2_Fire=$H\r\n1_Next=I\r\n1_Look=K\r\n1_Gone=J\r\nbad=1\r\n2_=1\r\n0_Fire=X\r\n3_Fire=X\r\n");
        // His own section, whatever Default says; what it does not have has no key.
        string mine = Show(Keys(new Client(-2)));
        Assert.Equal("Fire=0:0,100:48 Look=0:4b,0:0 Next=0:49,0:0 Odd=0:0,0:0", mine);
        // The two of the file with the definitions, then of each bad line its own.
        Assert.Equal([0x1A1, 0x1AC, 0x1F3, 0x1F8, 0x1FA, 0x207, 0x207], _reports.Select(r => r.Line));
        // Without one: those of Default.
        Assert.Equal("Fire=0:47,0:0 Look=0:0,0:0 Next=0:0,0:0 Odd=0:0,0:0", Show(Keys(new Client(6))));
    }

    [Fact]
    public void SavedKeysComeBack()
    {
        _disk.Files["keymap.ini"] = Encoding.Latin1.GetBytes("[Default]\r\nUser=5\r\n[7]\r\n1_Odd=Q\r\n2_Odd=W\r\n[5]\r\n1_Fire=G\r\n");
        var client = new Client(7);
        var keys = Keys(client);
        Assert.Equal("Fire=0:0,0:0 Look=0:0,0:0 Next=0:0,0:0 Odd=0:51,0:57", Show(keys));
        keys.SetToDefaults(false);
        fixed (EnbKeyMapping* first = keys.Keys)
        {
            Assert.True(keys.SetKey(first, 1, new() { Key = 0x41, Flags = 0x700 }, false) == null);
            keys.Save(_disk, _disk);
        }
        Assert.Equal("[Default]\r\nUser=7\r\n\r\n[5]\r\n1_Fire=G\r\n\r\n[7]\r\n1_Fire=F\r\n2_Fire=^$@A\r\n1_Next=`\r\n2_Next=$Tab\r\n1_Odd=O\r\n\r\n", Saved);
        string shown = Show(keys);
        EnbControlKeysManager.Forget();
        Assert.Equal(shown, Show(Keys(client)));
        // A player without keys gets those of who saved last.
        Assert.Equal(shown, Show(Keys(new Client(8))));
    }

    [Fact]
    public void WithoutFilesThereIsNothing()
    {
        _disk.Files.Clear();
        var keys = Keys(new Client(7));
        Assert.Equal((0, 0), (EnbControlKeysManager.Count, keys.Keys.Length));
        keys.Save(_disk, _disk);
        Assert.Equal("[Default]\r\nUser=7\r\n\r\n", Saved);
        Assert.Empty(_reports);
    }

    [Fact]
    public void TheDefaultsAndTheWayBack()
    {
        var keys = Keys(new Client(7));
        keys.SetToDefaults(true);
        Assert.Equal(SimulatorKeys, Show(keys));
        keys.Restore();
        Assert.Equal(PointKeys, Show(keys));
        keys.SetToDefaults(true);
        keys.Save(_disk, _disk);
        keys.SetToDefaults(false);
        Assert.Equal(PointKeys, Show(keys));
        keys.Restore();
        Assert.Equal(SimulatorKeys, Show(keys));
    }

    [Fact]
    public void AKeyBelongsToOne()
    {
        var keys = Keys(new Client(7));
        _reports.Clear();
        fixed (EnbKeyMapping* all = keys.Keys)
        {
            // Odd has O: it is told, and nothing changes; with force it loses it.
            Assert.True(keys.SetKey(all, 0, new() { Key = 'O' }, false) == all + 3);
            Assert.Equal(PointKeys, Show(keys));
            Assert.True(keys.SetKey(all, 0, new() { Key = 'O' }, true) == null);
            Assert.Equal("Fire=0:4f,700:0 Look=0:0,0:0 Next=0:c0,100:9 Odd=0:0,0:0", Show(keys));
            // With something held down it is another key.
            Assert.True(keys.SetKey(all + 3, 0, new() { Key = 'O', Flags = 0x100 }, false) == null);
            // Its own other key moves over.
            Assert.True(keys.SetKey(all, 1, new() { Key = 'O' }, false) == null);
            Assert.Equal("Fire=0:0,0:4f Look=0:0,0:0 Next=0:c0,100:9 Odd=100:4f,0:0", Show(keys));
            // No key, whatever is held down.
            Assert.True(keys.SetKey(all, 1, new() { Flags = 0x100 }, false) == null);
            Assert.Equal("Fire=0:0,0:0 Look=0:0,0:0 Next=0:c0,100:9 Odd=100:4f,0:0", Show(keys));
            Assert.Empty(_reports);
            Assert.True(keys.SetKey(all, 2, new() { Key = 'O' }, false) == null);
            Assert.Equal([(0x00B94AB4u, 0xC7)], _reports);
            Assert.Equal("Fire=0:0,0:0 Look=0:0,0:0 Next=0:c0,100:9 Odd=100:4f,0:0", Show(keys));
        }
    }

    [Fact]
    public void TheOptionsShowAKey()
    {
        var keys = Keys(new Client(7));
        _reports.Clear();
        EnbHeapString text = default;
        text.Construct();
        text.AssignManaged("before");
        keys.Keys[2].DescribeKey(1, ref text);
        Assert.Equal("Shift-Tab", text.ToString());
        keys.Keys[2].DescribeKey(0, ref text);
        Assert.Equal("`", text.ToString());
        keys.Keys[2].DescribeKey(2, ref text);
        Assert.Equal("", text.ToString());
        text.Destruct();
        EnbKeyMapping none = default;
        Assert.Equal((0, 0), (*none.GetText(), *none.GetFixedKey()));
        Assert.Equal([(0x00B94AB4u, 0x282), (0x00B94A9Cu, 0x28B), (0x00B94A9Cu, 0x297)], _reports);
    }

    [Fact]
    public void AGroupIsListedInTheOrderOfTheFile()
    {
        _disk.Files["control_keys.ini"] = Encoding.Latin1.GetBytes("[A]\r\nText=a\r\nContext=Chat\r\n[B]\r\nText=b\r\nContext=Camera\r\n[C]\r\nText=c\r\nContext=Chat\r\n");
        var keys = Keys(new Client(7));
        EnbHeapVector<nint> list = default;
        list.Construct();
        for (int i = 0; i < 2; i++)
        {
            keys.GetKeysOf(4, &list);
            Assert.Equal(["A", "C"], list.Entries.ToArray().Select(m => ((EnbKeyMapping*)m)->Definition->Name.ToString()));
        }
        keys.Keys[0].Definition = null;
        keys.GetKeysOf(4, &list);
        Assert.Equal((1, 0x29E), (list.Count, _reports.Single().Line));
        keys.GetKeysOf(1, &list);
        Assert.Equal(0, list.Count);
        list.Destruct();
    }

    private sealed class Listener
    {
        public readonly EnbWindowKeys List = new();
        public readonly List<string> Log = [];
        public EnbClientKeys? Keys;

        public static void Changed(object target, ref EnbKeysChangedEvent e, nuint key, object? sender)
        {
            var self = (Listener)target;
            Assert.Same(self.Keys, sender);
            self.Log.Add($"{self.Keys!.RemoveKeys(self.List, "Next"u8, 0x400)} away, {self.List.Count} left, {self.Keys.AddKeys(self.List, "Next"u8, 5, 0x400)} new");
        }
    }

    [Fact]
    public void AWindowChangesItsKeysWhenTheyAreSaved()
    {
        var keys = Keys(new Client(7));
        _reports.Clear();
        var window = new Listener { Keys = keys };
        Assert.Equal((2, 1), (keys.AddKeys(window.List, "Next"u8, 5, 0x400), keys.AddKeys(window.List, "Odd"u8, 6)));
        Assert.Equal(3, window.List.Count);
        Assert.Equal((0, 0), (keys.AddKeys(window.List, "Look"u8, 7), keys.RemoveKeys(window.List, "Look"u8)));
        Assert.Equal((-1, -1), (keys.AddKeys(window.List, "Gone"u8, 7), keys.RemoveKeys(window.List, "Gone"u8)));
        Assert.Equal([(0x00B94B14u, 0xF2), (0x00B94B14u, 0x10D)], _reports);
        EnbInterfaceWindow.KeySignals.Connect<EnbKeysChangedEvent>(keys.SignalKey, window, Listener.Changed);
        fixed (EnbKeyMapping* all = keys.Keys)
        {
            keys.SetKey(all + 2, 1, default, false);
            keys.SetKey(all + 2, 0, new() { Key = 'Z' }, false);
            // The windows do not know of it yet.
            Assert.Equal((0, 3), (window.Log.Count, window.List.Count));
            keys.Save(_disk, _disk);
            Assert.Equal(["2 away, 1 left, 1 new"], window.Log);
            keys.SetKey(all + 2, 0, new() { Key = 'Y' }, false);
            keys.Save(_disk, _disk);
            Assert.Equal("1 away, 1 left, 1 new", window.Log[^1]);
        }
        EnbInterfaceWindow.KeySignals.Disconnect<EnbKeysChangedEvent>(keys.SignalKey, window, Listener.Changed);
        window.List.Destroy();
    }

    private static T With<T>(string module, string name, Func<nint, nint, T> f)
    {
        EnbHeapString a = default, b = default;
        a.Construct();
        b.Construct();
        a.AssignManaged(module);
        b.AssignManaged(name);
        T result = f((nint)(&a), (nint)(&b));
        a.Destruct();
        b.Destruct();
        return result;
    }

    private static bool SetId(string module, string name, int id) => With(module, name, (m, n) => EnbControlKeysManager.Instance.SetKeyId(in *(EnbHeapString*)m, in *(EnbHeapString*)n, id));

    private static int IdOf(Client client, string module, ushort key, ushort flags = 0) => With(module, "", (m, _) =>
    {
        var e = new EnbInputEvent { Key = key, Flags = flags, X = 1f, Time = 5 };
        return EnbControlKeysManager.Instance.FindKeyId(client, in *(EnbHeapString*)m, ref e);
    });

    [Fact]
    public void AModuleIsToldItsKeyByItsId()
    {
        var client = new Client(7);
        var keys = Keys(client);
        _reports.Clear();
        Assert.True(SetId("Chat", "Odd", 30));
        Assert.True(SetId("Chat", "Next", 0));
        Assert.True(SetId("Radar", "Fire", 31));
        Assert.Empty(_reports);
        Assert.False(SetId("Chat", "Gone", 1));
        Assert.False(SetId("Chat", "Look", -1));
        Assert.False(SetId("Radar", "Odd", 32));
        Assert.Equal([(0x00B949DCu, 0x65), (0x00B949CCu, 0x66), (0x00B949A4u, 0x6C)], _reports);
        _reports.Clear();
        Assert.Equal((30, 0, 31), (IdOf(client, "Chat", 'O'), IdOf(client, "Chat", 9, 0x100), IdOf(client, "Radar", 'F')));
        // Another module's, one with something else held down, one without a definition.
        Assert.Equal((-1, -1, -1, -1), (IdOf(client, "Radar", 'O'), IdOf(client, "Chat", 9), IdOf(client, "chat", 'O'), IdOf(client, "Chat", 'P')));
        // The options change the keys for good with Save only.
        fixed (EnbKeyMapping* all = keys.Keys) keys.SetKey(all + 3, 0, new() { Key = 'P' }, false);
        Assert.Equal((30, -1), (IdOf(client, "Chat", 'O'), IdOf(client, "Chat", 'P')));
        keys.Save(_disk, _disk);
        Assert.Equal((-1, 30), (IdOf(client, "Chat", 'O'), IdOf(client, "Chat", 'P')));
        Assert.Empty(_reports);
        Assert.Equal(-1, IdOf(new Client(7), "Chat", 'P'));
        Assert.Equal([(0x00B94A14u, 0x76)], _reports);
    }

    [Fact]
    public void AKeyThatTwoHaveBelongsToTheLast()
    {
        _disk.Files["keymap.ini"] = Encoding.Latin1.GetBytes("[7]\r\n1_Fire=G\r\n2_Odd=G\r\n");
        var client = new Client(7);
        Keys(client);
        Assert.Equal((0x00B94B78u, 0x163), _reports[^1]);
        SetId("Chat", "Fire", 1);
        SetId("Chat", "Odd", 2);
        Assert.Equal(2, IdOf(client, "Chat", 'G'));
    }

    [Fact]
    public void PressingAKeyTakesNothingFromTheHeap()
    {
        var client = new Client(7);
        Keys(client);
        SetId("Chat", "Odd", 30);
        EnbHeapString module = default;
        module.Construct();
        module.AssignManaged("Chat");
        var e = new EnbInputEvent { Key = 'O' };
        int sum = 0;
        for (int round = 0; round < 2; round++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++) sum += EnbControlKeysManager.Instance.FindKeyId(client, in module, ref e);
            if (round == 1) Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        }
        Assert.Equal(60000, sum);
        module.Destruct();
    }

    [Fact]
    public void ANumberBehindTheKeysIsReported()
    {
        var keys = Keys(new Client(7));
        _reports.Clear();
        var window = new EnbWindowKeys();
        ref uint index = ref keys.Keys[3].Definition->Index;
        index = 4;
        Assert.Equal((-1, -1), (keys.AddKeys(window, "Odd"u8, 6), keys.RemoveKeys(window, "Odd"u8)));
        Assert.Equal([(0x00B94AE0u, 0xF7), (0x00B94B48u, 0x114)], _reports);
        index = 3;
        Assert.Equal(1, keys.AddKeys(window, "Odd"u8, 6));
        window.Destroy();
    }

    [Fact]
    public void AKeyTakenAwayLosesWhatIsHeldDownToo()
    {
        var keys = Keys(new Client(7));
        fixed (EnbKeyMapping* all = keys.Keys) Assert.True(keys.SetKey(all, 0, new() { Key = 9, Flags = 0x100 }, true) == null);
        Assert.Equal("Fire=100:9,700:0 Look=0:0,0:0 Next=0:c0,0:0 Odd=0:4f,0:0", Show(keys));
    }

    [Fact]
    public void TheDefaultsHoldAtOnce()
    {
        var client = new Client(7);
        var keys = Keys(client);
        SetId("Radar", "Fire", 31);
        Assert.Equal((31, -1), (IdOf(client, "Radar", 'F'), IdOf(client, "Radar", ' ')));
        keys.SetToDefaults(true);
        Assert.Equal((-1, 31), (IdOf(client, "Radar", 'F'), IdOf(client, "Radar", ' ')));
    }

    [Fact]
    public void ANameForTheSecondTimeIsLeftOut()
    {
        _disk.Files["control_keys.ini"] = Encoding.Latin1.GetBytes(Definitions + "\r\n[Fire]\r\nText=Again\r\nContext=Chat\r\nPSW_1=Z\r\n");
        Assert.Equal(PointKeys, Show(Keys(new Client(7))));
        Assert.Equal(4, EnbControlKeysManager.Count);
    }

    private sealed class Taken : IEnbInputAction
    {
        public int Id;
        public bool Do(int id)
        {
            Id = id;
            return true;
        }
    }

    [Fact]
    public void WhatIsHeldDownBesideAKeyCounts()
    {
        var keys = Keys(new Client(7));
        var window = new EnbWindowKeys();
        Assert.Equal(2, keys.AddKeys(window, "Next"u8, 5, 0x400));
        var dispatcher = new EnbInputDispatcher();
        var taken = new Taken();
        window.Show(dispatcher, taken, null!);
        EnbInputEvent alone = new() { Key = 9, Flags = 0x100 }, both = new() { Key = 9, Flags = 0x500 };
        Assert.Equal((false, true, 5), (dispatcher.Dispatch(in alone), dispatcher.Dispatch(in both), taken.Id));
        // A window lets a key go whatever is held down beside it (00721EF0).
        keys.RemoveKeys(window, "Next"u8);
        Assert.Equal(0, window.Count);
        dispatcher.Destroy();
        window.Destroy();
    }
}

/// <summary>The blocks are counted for the whole process.</summary>
[Collection(LoadSensitiveCollection.Name)]
public sealed unsafe class EnbKeyBlocksTests
{
    private static uint Blocks => EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();

    [Fact]
    public void TheKeysOfAClientGoWithIt()
    {
        var disk = new EnbControlKeysTests.Disk();
        disk.Files["control_keys.ini"] = Encoding.Latin1.GetBytes(EnbControlKeysTests.Definitions);
        var client = new EnbControlKeysTests.Client(7);
        var reportBefore = EnbRetailReport.DiagnosticManager;
        EnbRetailReport.DiagnosticManager = (_, _, _, _, _, _) => { };
        EnbControlKeysManager.Forget();
        try
        {
            // The first one reads the definitions, which stay.
            for (int round = 0; round < 2; round++)
            {
                uint before = Blocks;
                Assert.True(EnbControlKeysManager.Add(client, disk));
                Assert.True(EnbControlKeysManager.Remove(client));
                if (round == 1) Assert.Equal(before, Blocks);
            }
        }
        finally
        {
            EnbControlKeysManager.Forget();
            EnbRetailReport.DiagnosticManager = reportBefore;
        }
    }

    [Fact]
    public void AStringMapGivesBackAllItTook()
    {
        static byte[] Name(int i) => Encoding.Latin1.GetBytes("a name that is longer than a short string " + i);
        for (int round = 0; round < 2; round++)
        {
            uint before = Blocks;
            EnbHeapStringMap<int> map = default;
            map.Construct();
            for (int i = 0; i < 200; i++) *map.FindOrAdd(Name(i)) = -1;
            Assert.Equal(389, map.Buckets);
            map.Clear();
            // The same blocks again: a new value is 0 whatever they held.
            for (int i = 0; i < 200; i++) Assert.Equal(0, *map.FindOrAdd(Name(i)));
            map.Destruct();
            if (round == 1) Assert.Equal(before, Blocks);
        }
    }
}
