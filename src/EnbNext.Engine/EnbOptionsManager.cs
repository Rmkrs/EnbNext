using System.Globalization;
using System.Numerics;
using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>An option of the player: its name, what it is and what it is without a choice (0x14 bytes for a yes or no, 0x18 for a number, 0x28 for three; option.cpp
/// 007F7E10, 007F7F50, 007F8090, 007F81A0). On the retail heap for as long as the manager: whoever looks one up may keep the pointer and write to it, as the windows do.</summary>
public struct EnbOption<T> where T : unmanaged
{
    /// <summary>+0</summary>
    public EnbHeapString Name;
    /// <summary>+0x10</summary>
    public T Value;
    /// <summary>Behind it: what the constructor was given.</summary>
    public T Default;
}

/// <summary>What the client starts with for the picture, of which the defaults of four options are made: the sclient's +0x1158, +0x1160, +0x1164 and +0x1168.</summary>
public readonly record struct EnbGraphicsDefaults(int SpacePolygons, int LandPolygons, int LandDetail, int TextureReduction);

/// <summary>The options of a player (g_OptionsManager 00BE8B38, 0x7C bytes; option.cpp): five hash maps by the name, one for each kind, and the file they are kept in,
/// "player%d_options.ini". One for each client here; retail has one for its one client.</summary>
public sealed unsafe class EnbOptionsManager : IEnbMainViewOptions, IEnbFontOptions
{
    private const uint File = 0x00BA233C, Channel = 0x00BA2328, NoTag = 0x00BDA908;

    // +0, +0x18, +0x30, +0x48, +0x60
    private EnbHeapStringMap<nint> _booleans, _integers, _floats, _vectors, _strings;
    // +0x78: the avatar's id without its server: the rest of it by 1000000000.
    private readonly int _player;
    private bool _isDestroyed;

    /// <summary>ConstructOptionsManager 007F1AD0 (raw): every option there is, with its default.</summary>
    private EnbOptionsManager(int player, EnbGraphicsDefaults graphics)
    {
        _player = player;
        _booleans.Construct();
        _integers.Construct();
        _floats.Construct();
        _vectors.Construct();
        _strings.Construct();

        AddBooleans(true, "Chat_Tell Chat_NPC Chat_Combat Chat_Tips Chat_Status_IC Chat_Status_OOC Chat_Warnings Chat_Errors_IC Chat_Errors_OOC Chat_Errors_System Chat_Spam "
            + "Chat_Attention Channel_Broadcast Channel_Local Channel_Guild Channel_Group Channel_Private");
        AddBooleans(false, "Channel_General Channel_OOC Channel_Market");
        AddBooleans(true, "Channel_Newbie");
        AddBooleans(false, "Channel_Jenquai Channel_Terran Channel_Progen Channel_Explorers Channel_Warriors Channel_Traders Channel_Sentinels Channel_Defenders Channel_Enforcers");
        AddBooleans(true, "Camera_Ship Camera_Warp Camera_Loot Camera_Gate Camera_Land Camera_Dock Camera_Bridge Graphics_Default Doppler_Enabled");
        AddBooleans(false, "Interface_Attributes Cpit_ThrottleAZLock Cpit_ThrottleArrowsLock");
        AddBooleans(true, "Cpit_ThrottleClickLocks Cpit_ThrottleRightMouse Starbase_Default_Run");
        AddBooleans(false, "RestrictedStatus Show_Self_Name Trade_Sort_By_Name Bridge_Mode");
        AddBooleans(true, "Starbase_Third_Person_Mode FF_DECAL_REQUEST");
        AddBooleans(false, "Galaxymap_Show_All Inv_Sort_Cargo_Reverse Inv_Sort_Vault_Reverse");
        AddBooleans(true, "Starmap_Maximized");

        Add(ref _floats, "Graphics_Gamma", Percent(1.2f, 1f, 3f));
        Add(ref _floats, "Graphics_Land_Poly", Percent(graphics.LandPolygons, 8000, 40000));
        Add(ref _floats, "Graphics_Land_Detail", Percent(graphics.LandDetail, 0, 8));
        Add(ref _floats, "Graphics_Space_Poly", Percent(graphics.SpacePolygons, 8000, 40000));
        Add(ref _floats, "Graphics_Texture_Size", 100f - Percent(graphics.TextureReduction, 0, 3));
        Add(ref _floats, "Sound_Music", 30f);
        Add(ref _floats, "Sound_SFX", 80f);
        Add(ref _floats, "Sound_Dialog", 100f);
        Add(ref _floats, "Interface_Tooltip_Delay", 50f);
        Add(ref _floats, "Radar_Gutter_Opacity", 0.75f);
        Add(ref _floats, "Scanner_X_Pos", 246f);
        Add(ref _floats, "Scanner_Y_Pos", -161f);
        Add(ref _floats, "Starmap_MinFrame", 29f);
        Add(ref _floats, "Starmap_MaxFrame", 59f);
        Add(ref _floats, "Gutter_Icon_Min_Distance", 1000f);
        Add(ref _floats, "Gutter_Icon_Max_Distance", 6000f);
        Add(ref _floats, "Gutter_Icon_Min_Scale", 0.5f);

        Add(ref _integers, "Starmap_Label", 1);
        Add(ref _integers, "Starmap_ShowCoords", 0);
        Add(ref _integers, "Chat_Default_Channel", 0);
        Add(ref _integers, "ChatWinSplit_NoneSize", 73);
        Add(ref _integers, "ChatWinSplit_NoneSplit", 0);
        Add(ref _integers, "ChatWinSplit_HorzSize", 61);
        Add(ref _integers, "ChatWinSplit_HorzSplit", 30);
        Add(ref _integers, "ChatWinSplit_VertSize", 73);
        Add(ref _integers, "ChatWinSplit_VertSplit", 224);
        Add(ref _integers, "DefaultChatWindow", 3);
        Add(ref _integers, "Current_Log_Page", 1);
        Add(ref _integers, "Inv_Sort0_primary", 5);
        Add(ref _integers, "Inv_Sort0_secondary", 4);
        Add(ref _integers, "Inv_Sort0_tertiary", 1);
        Add(ref _integers, "Inv_Sort1_primary", 1);
        Add(ref _integers, "Inv_Sort1_secondary", 4);
        Add(ref _integers, "Inv_Sort1_tertiary", 8);
        Add(ref _integers, "Inv_Sort2_primary", 10);
        Add(ref _integers, "Inv_Sort2_secondary", 1);
        Add(ref _integers, "Inv_Sort2_tertiary", 8);
        Add(ref _integers, "Inv_Sort_Cargo", 0);
        Add(ref _integers, "Inv_Sort_Vault", 0);

        Vector3 light = new(0.9f), green = new(0.31f, 1f, 0f), orange = new(1f, 0.6f, 0f), red = new(0.99f, 0.33f, 0.33f), blue = new(0.33f, 0.99f, 0.99f);
        Add(ref _vectors, "Color_Context", green);
        Add(ref _vectors, "Color_OOC", light);
        Add(ref _vectors, "Color_Broadcast", orange);
        Add(ref _vectors, "Color_Tell", new Vector3(0.99f, 0.33f, 0.99f));
        Add(ref _vectors, "Color_Group", new Vector3(0.8f, 0.2f, 0.8f));
        Add(ref _vectors, "Color_NPC", green);
        Add(ref _vectors, "Color_Tip", green);
        Add(ref _vectors, "Color_Local", orange);
        Add(ref _vectors, "Color_Guild", new Vector3(0.7f, 0.7f, 1f));
        Add(ref _vectors, "Color_General_Channel", new Vector3(1f, 0.1f, 0.3f));
        Add(ref _vectors, "Color_OOC_Channel", blue);
        Add(ref _vectors, "Color_Newbie_Channel", new Vector3(0.5f, 0.5f, 1f));
        Add(ref _vectors, "Color_Market_Channel", new Vector3(0.5f, 1f, 0.5f));
        Add(ref _vectors, "Color_Private_Channel", Vector3.One);
        Add(ref _vectors, "Color_Race_Channel", new Vector3(0.8f));
        Add(ref _vectors, "Color_Class_Channel", new Vector3(0.9f, 0.9f, 0.5f));
        Add(ref _vectors, "Color_Echo", light);
        Add(ref _vectors, "Color_Error_Context", red);
        Add(ref _vectors, "Color_Error_OOC", light);
        Add(ref _vectors, "Color_Error_System", light);
        Add(ref _vectors, "Color_Combat", light);
        Add(ref _vectors, "Color_Warning", red);
        Add(ref _vectors, "Color_Attention", light);
        Add(ref _vectors, "Color_Debug", blue);

        AddString("Channel_Label", "Broadcast");
        AddString("FONT_CHAT_LINE_00", "");
        AddString("FONT_CHAT_LINE_01", "");
        AddString("Inv_Sort0_Name", "category");
        AddString("Inv_Sort1_Name", "name");
        AddString("Inv_Sort2_Name", "value");
        AddString("Inv_Filter_Cargo", "All");
        AddString("Inv_Filter_Vault", "All");
    }

    /// <summary>007F8410 (graphics_settings.h): where a value stands between two others, 0 to 100 for one between them.</summary>
    internal static float Percent(int value, int min, int max) => (value - min) * 100f / (max - min);

    /// <summary>007F8480: the same for numbers that are not whole; two ends that are one are reported (line 0x5D), with 0.</summary>
    internal static float Percent(float value, float min, float max)
    {
        if (max != min) return (value - min) * 100f / (max - min);
        EnbRetailReport.ReportFailIfTriggered(0x00BA2238, 0x00BA2248, 0x5D);
        return 0f;
    }

    private void AddBooleans(bool value, string names)
    {
        foreach (string name in names.Split(' ')) Add(ref _booleans, name, value ? (byte)1 : (byte)0);
    }

    private static void Add<T>(ref EnbHeapStringMap<nint> map, string name, T value) where T : unmanaged
    {
        var option = EnbRetailHeap.AllocateMemory<EnbOption<T>>();
        option->Name.Construct();
        option->Name.AssignManaged(name);
        option->Value = option->Default = value;
        *map.FindOrAdd(&option->Name) = (nint)option;
    }

    // 007F8260
    private void AddString(string name, string value)
    {
        var option = EnbRetailHeap.AllocateMemory<EnbOption<EnbHeapString>>();
        option->Name.Construct();
        option->Name.AssignManaged(name);
        option->Value.Construct();
        option->Value.AssignManaged(value);
        option->Default.Construct();
        option->Default.AssignManaged(value);
        *_strings.FindOrAdd(&option->Name) = (nint)option;
    }

    /// <summary>The destructor: every option goes.</summary>
    public void Destroy()
    {
        if (_isDestroyed) return;
        _isDestroyed = true;
        if (ReferenceEquals(EnbTextStyleManager.Options, this)) EnbTextStyleManager.Options = null;
        static void Delete(nint* option)
        {
            ((EnbHeapString*)*option)->Destruct();
            EnbRetailHeap.FreeMemory((void*)*option);
        }
        static void DeleteString(nint* option)
        {
            var s = (EnbOption<EnbHeapString>*)*option;
            s->Value.Destruct();
            s->Default.Destruct();
            Delete(option);
        }
        _booleans.Destruct(&Delete);
        _integers.Destruct(&Delete);
        _floats.Destruct(&Delete);
        _vectors.Destruct(&Delete);
        _strings.Destruct(&DeleteString);
    }

    // The names that the callers have as managed text: ASCII, and none is longer than this.
    private static ReadOnlySpan<byte> Bytes(ReadOnlySpan<char> name, Span<byte> buffer)
        => name.Length <= buffer.Length ? buffer[..Encoding.Latin1.GetBytes(name, buffer)] : default;

    private static void* Find(ref readonly EnbHeapStringMap<nint> map, ReadOnlySpan<byte> name)
    {
        var found = map.Find(name);
        return found == null ? null : (void*)*found;
    }

    /// <summary>007F9520 and its like (007FCD10, 007FCE30, 007FCF50, 007FD890): the option of the name, or null.</summary>
    public EnbOption<byte>* FindBoolean(ReadOnlySpan<byte> name) => (EnbOption<byte>*)Find(ref _booleans, name);
    /// <inheritdoc cref="FindBoolean"/>
    public EnbOption<int>* FindInteger(ReadOnlySpan<byte> name) => (EnbOption<int>*)Find(ref _integers, name);
    /// <inheritdoc cref="FindBoolean"/>
    public EnbOption<float>* FindFloat(ReadOnlySpan<byte> name) => (EnbOption<float>*)Find(ref _floats, name);
    /// <inheritdoc cref="FindBoolean"/>
    public EnbOption<Vector3>* FindVector(ReadOnlySpan<byte> name) => (EnbOption<Vector3>*)Find(ref _vectors, name);
    /// <inheritdoc cref="FindBoolean"/>
    public EnbOption<EnbHeapString>* FindString(ReadOnlySpan<byte> name) => (EnbOption<EnbHeapString>*)Find(ref _strings, name);

    /// <summary>OptionsManagerGetBoolean 007F9610: false without an option of the name.</summary>
    public bool GetBoolean(ReadOnlySpan<byte> name)
    {
        var option = FindBoolean(name);
        return option != null && option->Value != 0;
    }

    /// <summary>007F9640: 0 without one.</summary>
    public int GetInteger(ReadOnlySpan<byte> name)
    {
        var option = FindInteger(name);
        return option != null ? option->Value : 0;
    }

    /// <summary>OptionsManagerGetFloat 007F9670: 0 without one.</summary>
    public float GetFloat(ReadOnlySpan<byte> name)
    {
        var option = FindFloat(name);
        return option != null ? option->Value : 0f;
    }

    /// <summary>007F96B0: 0, 0, 0 without one.</summary>
    public Vector3 GetVector(ReadOnlySpan<byte> name)
    {
        var option = FindVector(name);
        return option != null ? option->Value : default;
    }

    /// <summary>007F9700: empty without one.</summary>
    public void GetString(ReadOnlySpan<byte> name, ref EnbHeapString result)
    {
        var option = FindString(name);
        if (option != null) result.Assign(in option->Value);
        else result.Erase(0, EnbHeapString.Npos);
    }

    bool IEnbMainViewOptions.GetBoolean(string name) => GetBoolean(Bytes(name, stackalloc byte[0x40]));
    float IEnbMainViewOptions.GetFloat(string name) => GetFloat(Bytes(name, stackalloc byte[0x40]));

    EnbHeapString* IEnbFontOptions.FindOption(ReadOnlySpan<byte> name)
    {
        var option = FindString(name.IndexOf((byte)0) is >= 0 and var end ? name[..end] : name);
        return option == null ? null : &option->Value;
    }

    void IEnbFontOptions.Save()
    {
        if (EnbIniClass.WritingFiles is { } files) Save(EnbGameFiles.Factory, files);
    }

    /// <summary>+0x78: the number of the player in the names of his files, the end of his avatar's id.</summary>
    public int Player78 => _player;

    internal string FileName => string.Create(CultureInfo.InvariantCulture, $"player{_player}_options.ini");

    // "%s-%03d"
    private static byte[] Section(string kind, int number) => Encoding.Latin1.GetBytes(string.Create(CultureInfo.InvariantCulture, $"{kind}-{number:000}\0"));

    /// <summary>What RunClient makes (005272D8), before any player is there.</summary>
    public static EnbOptionsManager WithoutChoice(EnbGraphicsDefaults graphics) => new(0, graphics);

    /// <summary>ClientOptionsLoadFromIni 007F84F0(avatar, graphics) (from 007664C1): all options with their defaults, then those of the player's file: the sections "BOOL-000",
    /// "BOOL-001" ... to the first that is missing, the same for "INT", "FLOAT", "VECTOR3" and "STRING", each with an "OptionName" and an "OptionValue". A name there is no option for is
    /// logged and passed over; no value is no, 0 or empty.</summary>
    public static EnbOptionsManager Load(long avatarId, EnbGraphicsDefaults graphics, IEnbFileFactory files)
    {
        var options = new EnbOptionsManager((int)(avatarId % 1000000000), graphics);
        try
        {
            using var ini = new EnbIniClass();
            ini.LoadFile(files, options.FileName);
            if (ini.IsLoaded) options.Read(ini);
        }
        catch
        {
            options.Destroy(); // nobody has them yet
            throw;
        }

        return options;
    }

    /// <summary>Not in the original client: his file has changed (another client, one set for all characters). An option that is not in it stays as it is.</summary>
    public void ReadAgain(IEnbFileFactory files)
    {
        using var ini = new EnbIniClass();
        ini.LoadFile(files, FileName);
        if (ini.IsLoaded) Read(ini);
    }

    private void Read(EnbIniClass ini)
    {
        byte* text = stackalloc byte[0x100];
        Span<byte> buffer = new(text, 0x100);
        for (int i = 0; ini.FindSection(Section("BOOL", i)) is not null; i++)
        {
            var section = Section("BOOL", i);
            var option = FindBoolean(NameOf(ini, section, buffer));
            if (option == null) Log(0x23B, 0x00BA236C);
            else option->Value = ini.GetBool(section, "OptionValue"u8, false) ? (byte)1 : (byte)0;
        }
        for (int i = 0; ini.FindSection(Section("INT", i)) is not null; i++)
        {
            var section = Section("INT", i);
            var option = FindInteger(NameOf(ini, section, buffer));
            if (option == null) Log(0x253, 0x00BA22FC);
            else option->Value = ini.GetInt(section, "OptionValue"u8, 0);
        }
        for (int i = 0; ini.FindSection(Section("FLOAT", i)) is not null; i++)
        {
            var section = Section("FLOAT", i);
            var option = FindFloat(NameOf(ini, section, buffer));
            if (option == null) Log(0x26B, 0x00BA22CC);
            else option->Value = ini.GetFloat(section, "OptionValue"u8, 0f);
        }
        for (int i = 0; ini.FindSection(Section("VECTOR3", i)) is not null; i++)
        {
            var section = Section("VECTOR3", i);
            var option = FindVector(NameOf(ini, section, buffer));
            if (option == null)
            {
                Log(0x284, 0x00BA2298);
                continue;
            }
            // 009CBDE0. In retail a number that does not convert is what the stack held; 0 here.
            ini.GetString(section, "OptionValue"u8, ""u8, buffer);
            Vector3 value = default;
            EnbEffectFactory.ScanHsv(buffer[..(EnbIniClass.StrLen(buffer) + 1)], ref value.X, ref value.Y, ref value.Z);
            option->Value = value;
        }
        for (int i = 0; ini.FindSection(Section("STRING", i)) is not null; i++)
        {
            var section = Section("STRING", i);
            var option = FindString(NameOf(ini, section, buffer));
            if (option == null)
            {
                Log(0x29D, 0x00BA226C);
                continue;
            }
            // A text of any length, as retail's StringClass takes it.
            var value = ini.FindEntry(section, "OptionValue"u8) is { } entry ? entry.Value : default;
            fixed (byte* bytes = value) option->Value.Assign(bytes, (uint)value.Length);
        }
    }

    private static ReadOnlySpan<byte> NameOf(EnbIniClass ini, byte[] section, Span<byte> buffer)
    {
        ini.GetString(section, "OptionName"u8, ""u8, buffer);
        return buffer[..EnbIniClass.StrLen(buffer)];
    }

    private static void Log(int line, uint text) => EnbRetailReport.LogInfoMessage(Channel, NoTag, File, line, text, 0);

    /// <summary>ClientOptionsSaveToIni 007F8EF0: every option into the player's file, each kind numbered in the order its map has them. The sections the file has already keep
    /// whatever else is in them, and more of a kind than there are options stay behind the last.</summary>
    public void Save(IEnbFileFactory files, IEnbFileFactory writingFiles)
    {
        using var ini = new EnbIniClass();
        ini.LoadFile(files, FileName);
        int number = 0;
        for (var node = _booleans.First(); node != null; node = _booleans.Next(node))
        {
            var option = (EnbOption<byte>*)node->Value;
            Put(ini, "BOOL", number++, &option->Name, option->Value != 0 ? "yes" : "no");
        }
        number = 0;
        for (var node = _integers.First(); node != null; node = _integers.Next(node))
        {
            var option = (EnbOption<int>*)node->Value;
            Put(ini, "INT", number++, &option->Name, option->Value.ToString(CultureInfo.InvariantCulture));
        }
        number = 0;
        for (var node = _floats.First(); node != null; node = _floats.Next(node))
        {
            var option = (EnbOption<float>*)node->Value;
            Put(ini, "FLOAT", number++, &option->Name, Text(option->Value));
        }
        number = 0;
        for (var node = _vectors.First(); node != null; node = _vectors.Next(node))
        {
            var option = (EnbOption<Vector3>*)node->Value;
            Put(ini, "VECTOR3", number++, &option->Name, $"{Text(option->Value.X)},{Text(option->Value.Y)},{Text(option->Value.Z)}");
        }
        number = 0;
        for (var node = _strings.First(); node != null; node = _strings.Next(node))
        {
            var option = (EnbOption<EnbHeapString>*)node->Value;
            Put(ini, "STRING", number++, &option->Name, option->Value.ToString());
        }
        ini.Save(writingFiles, FileName);
    }

    // "%f"
    private static string Text(float value) => ((double)value).ToString("F6", CultureInfo.InvariantCulture);

    private static void Put(EnbIniClass ini, string kind, int number, EnbHeapString* name, string value)
    {
        var section = Section(kind, number);
        ini.PutString(section, "OptionName"u8, name->Span);
        ini.PutString(section, "OptionValue"u8, Encoding.Latin1.GetBytes(value + "\0"));
    }
}
