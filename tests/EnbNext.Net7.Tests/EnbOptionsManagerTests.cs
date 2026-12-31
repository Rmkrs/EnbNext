using System.Numerics;
using System.Text;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The options of a player, 007F1AD0, 007F84F0, 007F8EF0.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbOptionsManagerTests : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _reportBefore = EnbRetailReport.DiagnosticManager;
    private readonly List<(uint Format, int Line)> _reports = [];
    private readonly Disk _disk = new();
    private readonly List<EnbOptionsManager> _made = [];
    private static readonly EnbGraphicsDefaults Graphics = new(24000, 40000, 2, 0);

    public EnbOptionsManagerTests() => EnbRetailReport.DiagnosticManager = (_, _, _, line, format, _) => _reports.Add((format, line));

    public void Dispose()
    {
        foreach (var options in _made) options.Destroy();
        EnbRetailReport.DiagnosticManager = _reportBefore;
    }

    private EnbOptionsManager Load(long avatar = 7)
    {
        var options = EnbOptionsManager.Load(avatar, Graphics, _disk);
        _made.Add(options);
        return options;
    }

    private void Put(string text, string name = "player7_options.ini") => _disk.Files[name] = Encoding.Latin1.GetBytes(text.Replace("\n", "\r\n"));

    private static string Text(EnbOptionsManager options, ReadOnlySpan<byte> name)
    {
        EnbHeapString text = default;
        text.Construct();
        text.AssignManaged("before");
        options.GetString(name, ref text);
        string result = text.ToString();
        text.Destruct();
        return result;
    }

    /// <summary>Files that are kept in memory.</summary>
    private sealed class Disk : IEnbFileFactory
    {
        public readonly Dictionary<string, byte[]> Files = [];
        public IEnbFileClass? GetFile(string name) => new Item(this, name);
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

    [Fact]
    public void WithoutAFileTheOptionsAreAsRetailHasThem()
    {
        var options = Load();
        foreach (string name in (string[])["Chat_Tell", "Channel_Private", "Channel_Newbie", "Camera_Bridge", "Doppler_Enabled", "Starbase_Default_Run", "Starbase_Third_Person_Mode", "FF_DECAL_REQUEST", "Starmap_Maximized"])
            Assert.True(options.GetBoolean(Encoding.Latin1.GetBytes(name)), name);
        foreach (string name in (string[])["Channel_General", "Channel_Market", "Channel_Enforcers", "Interface_Attributes", "RestrictedStatus", "Bridge_Mode", "Galaxymap_Show_All", "Inv_Sort_Vault_Reverse"])
        {
            Assert.False(options.GetBoolean(Encoding.Latin1.GetBytes(name)), name);
            Assert.True(options.FindBoolean(Encoding.Latin1.GetBytes(name)) != null, name);
        }
        // Of the picture: half way, at the top, 2 of 8, and nothing taken off.
        Assert.Equal((50f, 100f, 25f, 100f), (options.GetFloat("Graphics_Space_Poly"u8), options.GetFloat("Graphics_Land_Poly"u8), options.GetFloat("Graphics_Land_Detail"u8), options.GetFloat("Graphics_Texture_Size"u8)));
        Assert.Equal((10.000002f, 30f, 0.75f, -161f), (options.GetFloat("Graphics_Gamma"u8), options.GetFloat("Sound_Music"u8), options.GetFloat("Radar_Gutter_Opacity"u8), options.GetFloat("Scanner_Y_Pos"u8)));
        Assert.Equal((1, 224, 3, 10), (options.GetInteger("Starmap_Label"u8), options.GetInteger("ChatWinSplit_VertSplit"u8), options.GetInteger("DefaultChatWindow"u8), options.GetInteger("Inv_Sort2_primary"u8)));
        Assert.Equal((new Vector3(0.31f, 1f, 0f), new Vector3(0.9f, 0.9f, 0.5f)), (options.GetVector("Color_Tip"u8), options.GetVector("Color_Class_Channel"u8)));
        Assert.Equal((new Vector3(1f, 0.6f, 0f), new Vector3(0.99f, 0.33f, 0.33f)), (options.GetVector("Color_Broadcast"u8), options.GetVector("Color_Warning"u8)));
        Assert.Equal(("Broadcast", "", "All"), (Text(options, "Channel_Label"u8), Text(options, "FONT_CHAT_LINE_00"u8), Text(options, "Inv_Filter_Vault"u8)));
        // What there is not, also a name of another kind and one with other capitals.
        Assert.Equal((false, 0, 0f, default, ""), (options.GetBoolean("chat_tell"u8), options.GetInteger("Chat_Tell"u8), options.GetFloat("Starmap_Label"u8), options.GetVector("x"u8), Text(options, "x"u8)));
        Assert.Empty(_reports);
    }

    // Read from the raw of 007F1AD0 by a script, in its order. The five of the picture are computed there: 007F8480 and 007F8410, the test below.
    private const string Yes = """
        Chat_Tell Chat_NPC Chat_Combat Chat_Tips Chat_Status_IC Chat_Status_OOC Chat_Warnings Chat_Errors_IC Chat_Errors_OOC Chat_Errors_System Chat_Spam 
        Chat_Attention Channel_Broadcast Channel_Local Channel_Guild Channel_Group Channel_Private Channel_Newbie Camera_Ship Camera_Warp Camera_Loot 
        Camera_Gate Camera_Land Camera_Dock Camera_Bridge Graphics_Default Doppler_Enabled Cpit_ThrottleClickLocks Cpit_ThrottleRightMouse 
        Starbase_Default_Run Starbase_Third_Person_Mode FF_DECAL_REQUEST Starmap_Maximized
        """;
    private const string No = """
        Channel_General Channel_OOC Channel_Market Channel_Jenquai Channel_Terran Channel_Progen Channel_Explorers Channel_Warriors Channel_Traders 
        Channel_Sentinels Channel_Defenders Channel_Enforcers Interface_Attributes Cpit_ThrottleAZLock Cpit_ThrottleArrowsLock RestrictedStatus Show_Self_Name 
        Trade_Sort_By_Name Bridge_Mode Galaxymap_Show_All Inv_Sort_Cargo_Reverse Inv_Sort_Vault_Reverse
        """;
    private static readonly (string Name, int Value)[] Whole =
    [
        ("Starmap_Label", 1), ("Starmap_ShowCoords", 0), ("Chat_Default_Channel", 0), ("ChatWinSplit_NoneSize", 73), ("ChatWinSplit_NoneSplit", 0), 
        ("ChatWinSplit_HorzSize", 61), ("ChatWinSplit_HorzSplit", 30), ("ChatWinSplit_VertSize", 73), ("ChatWinSplit_VertSplit", 224), 
        ("DefaultChatWindow", 3), ("Current_Log_Page", 1), ("Inv_Sort0_primary", 5), ("Inv_Sort0_secondary", 4), ("Inv_Sort0_tertiary", 1), 
        ("Inv_Sort1_primary", 1), ("Inv_Sort1_secondary", 4), ("Inv_Sort1_tertiary", 8), ("Inv_Sort2_primary", 10), ("Inv_Sort2_secondary", 1), 
        ("Inv_Sort2_tertiary", 8), ("Inv_Sort_Cargo", 0), ("Inv_Sort_Vault", 0),
    ];
    private static readonly (string Name, float Value)[] Parts =
    [
        ("Sound_Music", 30f), ("Sound_SFX", 80f), ("Sound_Dialog", 100f), ("Interface_Tooltip_Delay", 50f), ("Radar_Gutter_Opacity", 0.75f), 
        ("Scanner_X_Pos", 246f), ("Scanner_Y_Pos", -161f), ("Starmap_MinFrame", 29f), ("Starmap_MaxFrame", 59f), ("Gutter_Icon_Min_Distance", 1000f), 
        ("Gutter_Icon_Max_Distance", 6000f), ("Gutter_Icon_Min_Scale", 0.5f),
    ];
    private static readonly (string Name, Vector3 Value)[] Colours =
    [
        ("Color_Context", new(0.310000002f, 1f, 0f)), ("Color_OOC", new(0.899999976f, 0.899999976f, 0.899999976f)), 
        ("Color_Broadcast", new(1f, 0.600000024f, 0f)), ("Color_Tell", new(0.99000001f, 0.330000013f, 0.99000001f)), 
        ("Color_Group", new(0.800000012f, 0.200000003f, 0.800000012f)), ("Color_NPC", new(0.310000002f, 1f, 0f)), ("Color_Tip", new(0.310000002f, 1f, 0f)), 
        ("Color_Local", new(1f, 0.600000024f, 0f)), ("Color_Guild", new(0.699999988f, 0.699999988f, 1f)), 
        ("Color_General_Channel", new(1f, 0.100000001f, 0.300000012f)), ("Color_OOC_Channel", new(0.330000013f, 0.99000001f, 0.99000001f)), 
        ("Color_Newbie_Channel", new(0.5f, 0.5f, 1f)), ("Color_Market_Channel", new(0.5f, 1f, 0.5f)), ("Color_Private_Channel", new(1f, 1f, 1f)), 
        ("Color_Race_Channel", new(0.800000012f, 0.800000012f, 0.800000012f)), ("Color_Class_Channel", new(0.899999976f, 0.899999976f, 0.5f)), 
        ("Color_Echo", new(0.899999976f, 0.899999976f, 0.899999976f)), ("Color_Error_Context", new(0.99000001f, 0.330000013f, 0.330000013f)), 
        ("Color_Error_OOC", new(0.899999976f, 0.899999976f, 0.899999976f)), ("Color_Error_System", new(0.899999976f, 0.899999976f, 0.899999976f)), 
        ("Color_Combat", new(0.899999976f, 0.899999976f, 0.899999976f)), ("Color_Warning", new(0.99000001f, 0.330000013f, 0.330000013f)), 
        ("Color_Attention", new(0.899999976f, 0.899999976f, 0.899999976f)), ("Color_Debug", new(0.330000013f, 0.99000001f, 0.99000001f)),
    ];
    private static readonly (string Name, string Value)[] Texts =
    [
        ("Channel_Label", "Broadcast"), ("FONT_CHAT_LINE_00", ""), ("FONT_CHAT_LINE_01", ""), ("Inv_Sort0_Name", "category"), ("Inv_Sort1_Name", "name"), 
        ("Inv_Sort2_Name", "value"), ("Inv_Filter_Cargo", "All"), ("Inv_Filter_Vault", "All"),
    ];

    [Fact]
    public void EveryDefaultIsRetails()
    {
        var options = Load();
        static byte[] Bytes(string name) => Encoding.Latin1.GetBytes(name);
        string[] yes = Yes.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries), no = No.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal((55, 22, 12, 24, 8), (yes.Length + no.Length, Whole.Length, Parts.Length, Colours.Length, Texts.Length));
        Assert.All(yes, name => Assert.True(options.GetBoolean(Bytes(name)), name));
        Assert.All(no, name => Assert.True(options.FindBoolean(Bytes(name)) != null && !options.GetBoolean(Bytes(name)), name));
        Assert.All(Whole, option => Assert.Equal((option.Name, option.Value), (option.Name, options.FindInteger(Bytes(option.Name))->Value)));
        Assert.All(Parts, option => Assert.Equal((option.Name, option.Value), (option.Name, options.FindFloat(Bytes(option.Name))->Value)));
        Assert.All(Colours, option => Assert.Equal((option.Name, option.Value), (option.Name, options.FindVector(Bytes(option.Name))->Value)));
        Assert.All(Texts, option => Assert.Equal((option.Name, option.Value), (option.Name, options.FindString(Bytes(option.Name))->Value.ToString())));
        Assert.Empty(_reports);
    }

    private sealed class NoFiles : IEnbFileFactory
    {
        public IEnbFileClass? GetFile(string name) => null;
        public void ReturnFile(IEnbFileClass file) { }
    }

    [Fact]
    public void WithoutFilesThereAreTheDefaults()
    {
        var options = EnbOptionsManager.Load(7, Graphics, new NoFiles());
        _made.Add(options);
        Assert.True(options.GetBoolean("Chat_Tell"u8));
        Assert.Equal(80f, options.GetFloat("Sound_SFX"u8));
        Assert.Empty(_reports);
    }

    [Fact]
    public void ANameThatFillsTheBufferIsNoOption()
    {
        // 0x100 bytes with the 0 at the end: a longer name is cut, and the one behind it is read as ever.
        foreach (int length in new[] { 254, 255, 256, 300, 5000 })
        {
            _reports.Clear();
            Put("[BOOL-000]\nOptionName=" + new string('n', length) + "\nOptionValue=yes\n[BOOL-001]\nOptionName=Bridge_Mode\nOptionValue=yes\n");
            Assert.True(Load().GetBoolean("Bridge_Mode"u8));
            Assert.Equal([0x23B], _reports.Select(static report => report.Line));
        }
    }

    [Fact]
    public void ThePictureOptionsAreShares()
    {
        Assert.Equal((0f, 100f, 12.5f, -25f, 33.333332f), (EnbOptionsManager.Percent(8000, 8000, 40000), EnbOptionsManager.Percent(40000, 8000, 40000), EnbOptionsManager.Percent(1, 0, 8),
            EnbOptionsManager.Percent(0, 8000, 40000), EnbOptionsManager.Percent(1, 0, 3)));
        Assert.Equal((10.000002f, 0f, 100f, 0f), (EnbOptionsManager.Percent(1.2f, 1f, 3f), EnbOptionsManager.Percent(1f, 1f, 3f), EnbOptionsManager.Percent(3f, 1f, 3f), EnbOptionsManager.Percent(3f, 1f, 1f)));
        Assert.Equal([0x5D], _reports.Select(static report => report.Item2));
        var options = EnbOptionsManager.Load(7, new(8000, 8000, 8, 1), _disk);
        _made.Add(options);
        Assert.Equal((0f, 0f, 100f, 100f - 33.333332f), (options.GetFloat("Graphics_Space_Poly"u8), options.GetFloat("Graphics_Land_Poly"u8), options.GetFloat("Graphics_Land_Detail"u8), options.GetFloat("Graphics_Texture_Size"u8)));
    }

    [Fact]
    public void ThePlayersFileComesOverThem()
    {
        Put("[BOOL-000]\nOptionName=Chat_Tell\nOptionValue=no\n[BOOL-001]\nOptionName=Gone\nOptionValue=yes\n[BOOL-002]\nOptionName=Bridge_Mode\nOptionValue=yes\n[BOOL-003]\nOptionName=Chat_Tips\n[BOOL-005]\nOptionName=Chat_NPC\nOptionValue=no\n"
            + "[INT-000]\nOptionName=Starmap_Label\nOptionValue=-5\n[INT-001]\nOptionName=Chat_Tell\nOptionValue=1\n"
            + "[FLOAT-000]\nOptionName=Sound_Music\nOptionValue=12.5\n[FLOAT-001]\nOptionName=Sound_SFX\n[FLOAT-002]\nOptionName=Gone\n"
            + "[VECTOR3-000]\nOptionName=Color_Echo\nOptionValue=0.1,0.2,0.3\n[VECTOR3-001]\nOptionName=Color_Tip\nOptionValue=0.4,x\n[VECTOR3-002]\nOptionName=Gone\n"
            + "[STRING-000]\nOptionName=Channel_Label\nOptionValue=Group\n[STRING-001]\nOptionName=Inv_Filter_Cargo\n[STRING-002]\nOptionName=Gone\n[STRING-003]\nOptionName=Inv_Sort0_Name\nOptionValue=" + new string('n', 200) + "\n");
        // The avatar's id without its server.
        var options = Load(3_000_000_007);
        Assert.Equal([(0x00BA236Cu, 0x23B), (0x00BA22FCu, 0x253), (0x00BA22CCu, 0x26B), (0x00BA2298u, 0x284), (0x00BA226Cu, 0x29D)], _reports);
        // A number that is missing ends its kind.
        Assert.Equal((false, true, false, true), (options.GetBoolean("Chat_Tell"u8), options.GetBoolean("Bridge_Mode"u8), options.GetBoolean("Chat_Tips"u8), options.GetBoolean("Chat_NPC"u8)));
        Assert.Equal((-5, 12.5f, 0f), (options.GetInteger("Starmap_Label"u8), options.GetFloat("Sound_Music"u8), options.GetFloat("Sound_SFX"u8)));
        Assert.Equal((new Vector3(0.1f, 0.2f, 0.3f), new Vector3(0.4f, 0, 0)), (options.GetVector("Color_Echo"u8), options.GetVector("Color_Tip"u8)));
        Assert.Equal(("Group", "", new string('n', 200)), (Text(options, "Channel_Label"u8), Text(options, "Inv_Filter_Cargo"u8), Text(options, "Inv_Sort0_Name"u8)));
        // The default is what it was.
        Assert.Equal((1, 1, 30f), (options.FindBoolean("Chat_Tell"u8)->Default, options.FindInteger("Starmap_Label"u8)->Default, options.FindFloat("Sound_Music"u8)->Default));
        Assert.Equal((new Vector3(0.9f), "Broadcast"), (options.FindVector("Color_Echo"u8)->Default, options.FindString("Channel_Label"u8)->Default.ToString()));
    }

    [Fact]
    public void WhatIsSavedComesBack()
    {
        Put("[BOOL-000]\nOptionName=x\nKept=1\n[Other]\na=b\n[BOOL-999]\nOptionName=y\n");
        var options = Load();
        _reports.Clear();       // of "x", which is no option
        options.FindBoolean("Chat_Tell"u8)->Value = 0;
        options.FindInteger("Starmap_Label"u8)->Value = -12;
        options.FindFloat("Scanner_X_Pos"u8)->Value = -1.25f;
        options.FindVector("Color_Echo"u8)->Value = new(0.5f, 1f, 0.123456f);
        options.FindString("Channel_Label"u8)->Value.AssignManaged("Guild");
        options.Save(_disk, _disk);
        string text = Encoding.Latin1.GetString(_disk.Files["player7_options.ini"]);
        foreach (var (kind, count) in new[] { ("BOOL", 55), ("INT", 22), ("FLOAT", 17), ("VECTOR3", 24), ("STRING", 8) })
        {
            Assert.Contains($"[{kind}-{count - 1:000}]\r\nOptionName=", text);
            Assert.DoesNotContain($"[{kind}-{count:000}]", text);
        }
        Assert.Contains("[Other]\r\na=b\r\n", text);
        Assert.Contains("[BOOL-000]\r\nKept=1\r\nOptionName=", text);
        Assert.Contains("[BOOL-999]\r\nOptionName=y\r\n", text);
        Assert.Contains("OptionName=Chat_Tell\r\nOptionValue=no\r\n", text);
        Assert.Contains("OptionName=Chat_NPC\r\nOptionValue=yes\r\n", text);
        Assert.Contains("OptionName=Starmap_Label\r\nOptionValue=-12\r\n", text);
        Assert.Contains("OptionName=Scanner_X_Pos\r\nOptionValue=-1.250000\r\n", text);
        Assert.Contains("OptionName=Color_Echo\r\nOptionValue=0.500000,1.000000,0.123456\r\n", text);
        Assert.Contains("OptionName=Channel_Label\r\nOptionValue=Guild\r\n", text);
        // An empty text is no entry.
        Assert.Contains("OptionName=FONT_CHAT_LINE_00\r\n\r\n", text);
        var again = Load();
        Assert.Equal((false, -12, -1.25f, new Vector3(0.5f, 1f, 0.123456f), "Guild"), (again.GetBoolean("Chat_Tell"u8), again.GetInteger("Starmap_Label"u8), again.GetFloat("Scanner_X_Pos"u8),
            again.GetVector("Color_Echo"u8), Text(again, "Channel_Label"u8)));
        Assert.Empty(_reports);
    }

    [Fact]
    public void AWalkSeesTheFirstBucket()
    {
        EnbHeapStringMap<int> map = default;
        map.Construct();
        Assert.True(map.First() == null);
        EnbHeapString text = default;
        text.Construct();
        int name = 0;
        for (; ; name++)
        {
            text.AssignManaged("n" + name);
            if ((uint)text.HashTimesFive() % 193 == 0) break;
        }
        text.Destruct();
        *map.FindOrAdd(Encoding.Latin1.GetBytes("n" + name)) = 1;
        *map.FindOrAdd("other"u8) = 2;
        var first = map.First();
        Assert.Equal("n" + name, first->Name.ToString());
        var second = map.Next(first);
        Assert.Equal("other", second->Name.ToString());
        Assert.True(map.Next(second) == null);
        map.Destruct();
    }

    [Fact]
    public void TheNumbersFollowTheMap()
    {
        Load().Save(_disk, _disk);
        var names = Encoding.Latin1.GetString(_disk.Files["player7_options.ini"]).Split("\r\n").Where(l => l.StartsWith("OptionName=")).Select(l => l["OptionName=".Length..]).Take(55).ToArray();
        static uint Bucket(string name)
        {
            EnbHeapString text = default;
            text.Construct();
            text.AssignManaged(name);
            uint bucket = (uint)text.HashTimesFive() % 193;
            text.Destruct();
            return bucket;
        }
        Assert.Equal(55, names.Distinct().Count());
        Assert.Equal(names.Select(Bucket).Order(), names.Select(Bucket));
    }

    [Fact]
    public void AskingTakesNothingFromTheHeap()
    {
        var options = Load();
        IEnbMainViewOptions asked = options;
        float sum = 0;
        for (int round = 0; round < 2; round++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++) sum += asked.GetFloat("Interface_Tooltip_Delay") + (asked.GetBoolean("Camera_Bridge") ? 1 : 0) + options.GetInteger("Starmap_Label"u8);
            if (round == 1) Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        }
        Assert.Equal(2000 * 52f, sum);
        Assert.Equal((0f, false), (asked.GetFloat("none"), asked.GetBoolean(new string('n', 100))));
    }
}

/// <summary>The blocks are counted for the whole process.</summary>
[Collection(LoadSensitiveCollection.Name)]
public sealed unsafe class EnbOptionsManagerBlocksTests
{
    private sealed class NoFiles : IEnbFileFactory
    {
        public IEnbFileClass? GetFile(string name) => null;
        public void ReturnFile(IEnbFileClass file) { }
    }

    [Fact]
    public void EveryTextOfAnOptionGoesWithIt()
    {
        // The first one makes what stays for the program.
        for (int round = 0; round < 2; round++)
        {
            uint blocks = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
            var options = EnbOptionsManager.Load(7, new(8000, 8000, 0, 0), new NoFiles());
            options.FindString("Inv_Sort0_Name"u8)->Value.AssignManaged(new string('v', 300));
            options.FindString("Inv_Sort1_Name"u8)->Default.AssignManaged(new string('d', 300));
            options.Destroy();
            if (round == 1) Assert.Equal(blocks, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
        }
    }
}
