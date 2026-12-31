using EnbNext.Assets;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>AvatarData (0x10C) inside an object on the retail heap, as packet 0x61 has it: what its constructor sets and how it reads
/// itself from a packet. <see cref="EnbClientAvatarData"/> is the same class where a managed object owns it; it takes its defaults from
/// here.</summary>
public unsafe struct EnbAvatarData
{
    /// <summary>+0x00: the table 00AEB9D0, whose first two functions write and read the data. (+0x04, the second table 00AEB9CC, starts
    /// with its destructor thunk; nothing calls it here.)</summary>
    public EnbPacketPartVt* Vt;
    /// <summary>The data by its retail offsets, +0x08 to +0xFB; the first 8 bytes are not used.</summary>
    public fixed byte Bytes[0xFC];
    /// <summary>+0xFC: the skeleton's name.</summary>
    public EnbHeapString Text;

    public static readonly EnbPacketPartVt* Table = MakeTable();

    private static EnbPacketPartVt* MakeTable()
    {
        var table = EnbRetailHeap.StaticTable<EnbPacketPartVt>(typeof(EnbAvatarData));
        table->Write = &Write;
        table->Read = &Read;
        table->Size = &Size;
        return table;
    }

    /// <summary>004BEB50. The bytes +0x0E, +0x0F, +0x2E, +0x2F and the ends of the two names keep what the block held.</summary>
    public static void Construct(EnbAvatarData* self)
    {
        self->Text.Construct();
        self->Vt = Table;
        self->Reset(0);
        self->LoadDefinition(0, null);
    }

    /// <summary>004BEBF0: the same for a race, a profession and a gender.</summary>
    public static void Construct(EnbAvatarData* self, int race, int profession, int gender)
    {
        self->Text.Construct();
        self->Vt = Table;
        self->Reset(0);
        self->Int(0x10) = race;
        self->Int(0x14) = profession;
        self->Int(0x18) = gender;
        self->Bytes[0xD] = 2;
        self->LoadDefinition(0, null);
    }

    /// <summary>004BECC0(kind, section) (RET 8): one of avatardef.ini: 1 the narrator, 2 the section's; +8 is the kind.</summary>
    public static void Construct(EnbAvatarData* self, int kind, string? section)
    {
        self->Text.Construct();
        self->Vt = Table;
        self->Reset(kind);
        self->Bytes[0xD] = 2;
        self->LoadDefinition(kind, section);
    }

    /// <summary>A copy of one that a managed object owns (operator= 0085CB00 behind the constructor, in 00864090): everything but the bytes +0x0E, +0x0F, +0x2E and +0x2F, which are no part of a packet.</summary>
    public static void ConstructCopy(EnbAvatarData* self, EnbClientAvatarData from)
    {
        self->Text.Construct();
        self->Vt = Table;
        from.Bytes.AsSpan(8).CopyTo(new Span<byte>(self->Bytes + 8, 0xF4));
        if (from.Text is not { Length: > 0 } text) return;
        fixed (byte* name = text) self->Text.Assign(name, (uint)text.Length);
    }

    /// <summary>The destructor: the name goes back.</summary>
    public void Destruct() => Text.Destruct();

    private ref int Int(int offset)
    {
        fixed (byte* bytes = Bytes) return ref *(int*)(bytes + offset);
    }

    private ref float Single(int offset)
    {
        fixed (byte* bytes = Bytes) return ref *(float*)(bytes + offset);
    }

    /// <summary>004BF260 (table +0): as it is read.</summary>
    private static void Write(void* part, EnbByteBuffer* to)
    {
        var self = (EnbAvatarData*)part;
        byte* data = self->Bytes;
        to->Append(data + 0xD4, 0x14);
        to->Append(data + 0xE8, 0x14);
        to->Append(data + 0x08, 4);
        to->Append(data + 0x0C, 1);
        to->Append(data + 0x0D, 1);
        for (int o = 0x10; o <= 0x1C; o += 4) to->Append(data + o, 4);
        for (int o = 0x20; o <= 0x2D; o++) to->Append(data + o, 1);
        for (int o = 0x30; o <= 0x90; o += 12) to->Append(data + o, 12);
        for (int o = 0x9C; o <= 0xA8; o += 4) to->Append(data + o, 4);
        to->AppendCString(self->Text.CStr());
        for (int o = 0xAC; o <= 0xD0; o += 4) to->Append(data + o, 4);
    }

    /// <summary>004BF550 (table +4): every field in its order, the name as a text with its 0, then the two sets of five weights.</summary>
    private static void Read(void* part, EnbByteBuffer* from)
    {
        var self = (EnbAvatarData*)part;
        byte* data = self->Bytes;
        EnbFrameTexts.Fixed(from->Position, 0x14); // Not in the original client: the two names
        EnbFrameTexts.Fixed(from->Position + 0x14, 0x14);
        from->Read(data + 0xD4, 0x14);
        from->Read(data + 0xE8, 0x14);
        from->Read(data + 0x08, 4);
        from->Read(data + 0x0C, 1);
        from->Read(data + 0x0D, 1);
        for (int o = 0x10; o <= 0x1C; o += 4) from->Read(data + o, 4);
        for (int o = 0x20; o <= 0x2D; o++) from->Read(data + o, 1);
        for (int o = 0x30; o <= 0x90; o += 12) from->Read(data + o, 12);
        for (int o = 0x9C; o <= 0xA8; o += 4) from->Read(data + o, 4);
        byte* text = from->ReadCString();
        self->Text.Assign(text);
        EnbRetailHeap.FreeMemory(text);
        for (int o = 0xAC; o <= 0xD0; o += 4) from->Read(data + o, 4);
    }

    /// <summary>004BF910 (table +8): the bytes it takes of a packet, 0xF1 and the name.</summary>
    private static int Size(void* part) => (int)((EnbAvatarData*)part)->Text.Length + 0xF1;

    /// <summary>004C0310(param): +8 = param, +0xC = 0, +0xD = 2, sprintf(+0xD4, "player" 00B74008), sprintf(+0xE8, ""), +0x10 to +0x1C 0,
    /// the bytes +0x20 to +0x2D 0, +0x30 / +0x34 0, +0x38 = 1.0, +0x3C to +0x98 0, +0x9C to +0xA8 = -1, the name assigned "", +0xAC =
    /// 1.0, +0xB0 to +0xBC 0, +0xC0 = 1.0, +0xC4 to +0xD0 0.</summary>
    private void Reset(int param)
    {
        Int(8) = param;
        Bytes[0xC] = 0;
        Bytes[0xD] = 2;
        for (int i = 0; i < 7; i++) Bytes[0xD4 + i] = "player\0"u8[i];
        Bytes[0xE8] = 0;
        for (int o = 0x10; o <= 0x1C; o += 4) Int(o) = 0;
        for (int o = 0x20; o <= 0x2D; o++) Bytes[o] = 0;
        Int(0x30) = 0;
        Int(0x34) = 0;
        Single(0x38) = 1f;
        for (int o = 0x3C; o <= 0x98; o += 4) Int(o) = 0;
        for (int o = 0x9C; o <= 0xA8; o += 4) Int(o) = -1;
        byte none = 0;
        Text.Assign(&none);
        Single(0xAC) = 1f;
        for (int o = 0xB0; o <= 0xBC; o += 4) Int(o) = 0;
        Single(0xC0) = 1f;
        for (int o = 0xC4; o <= 0xD0; o += 4) Int(o) = 0;
    }

    /// <summary>The string pointers 00B73CC8..00B73CEC: male_ / female_ (00B73CC8, by gender), terran_ / jenquai_ / progen_ (00B73CD0, by
    /// race), warrior / tradesman / explorer (00B73CDC, by profession), then default (00B73CE8) and narrator (00B73CEC); one table, as an
    /// index past its part reads the next entry.</summary>
    internal static readonly string[] SectionParts =
        ["male_", "female_", "terran_", "jenquai_", "progen_", "warrior", "tradesman", "explorer", "default", "narrator"];

    // The 18 names the sprintf on 004C05D0's stack makes from indices inside their parts; made once, as the reader of the document wants a string.
    private static readonly string[] s_sections = MakeSections();

    private static string[] MakeSections()
    {
        var names = new string[2 * 3 * 3];
        for (int i = 0; i < names.Length; i++) names[i] = SectionParts[i / 9] + SectionParts[2 + i / 3 % 3] + SectionParts[5 + i % 3];
        return names;
    }

    private static string Section(int gender, int race, int profession)
        => (uint)gender < 2 && (uint)race < 3 && (uint)profession < 3
            ? s_sections[gender * 9 + race * 3 + profession]
            : SectionParts[gender] + SectionParts[2 + race] + SectionParts[5 + profession];

    /// <summary>004C05D0(param_1, param_2): avatardef.ini loaded when not loaded; still not loaded: LogErrorMessage("Avatar Descriptions"
    /// 00B741A8, "", file 00B741C0, 0x26D, "avatardef.ini file not found" 00B741F4) and return. The section: param_1 0 -> "%s%s%s" of
    /// gender, race and profession; 1 -> "narrator"; 2 with param_2 -> param_2; else return. No section: return. Then each key present
    /// (009C8FD0) read in its order: Gender (+0x18 dword), BodyType +0x22, PantsType +0x23, HeadType +0x24, HeadTextureNum +0x2C,
    /// TattooTexture +0x2D, HairNum +0x25, BeardNum +0x28, EarNum +0x26, GoggleNum +0x27, BeardNum +0x28 again, Personality +0x20, NLP
    /// +0x21 (ConfigGetInteger, 0; bytes truncated); the vectors (009CBDE0, default 0,0,0): HairColor into +0x3C and +0x48, EyeColor +0x54,
    /// SkinColor +0x60, ShirtPrimaryColor +0x6C, ShirtSecondaryColor +0x78, PantsPrimaryColor +0x84, PantsSecondaryColor +0x90,
    /// TattooOffset +0x30; the metals (ConfigGetInteger, -1) +0x9C..+0xA8; Skeleton (IniGetString, "", 0xFF) into the name.</summary>
    private void LoadDefinition(int param1, string? param2)
    {
        var ini = EnbClientAvatarData.AvatarDefIni ??=
            EnbClientGameObject.Files is { } files ? EnbRenderStateListStore.ReadIni(files, "avatardef.ini") : null;
        if (ini is null)
        {
            EnbRetailReport.LogErrorMessage(0x00B741A8, 0x00BDA908, 0x00B741C0, 0x26D, 0x00B741F4, 0);
            return;
        }
        string section;
        if (param1 == 0) section = Section(Int(0x18), Int(0x10), Int(0x14));
        else if (param1 == 1) section = SectionParts[9];
        else if (param1 == 2 && param2 is not null) section = param2;
        else return;
        if (!ini.TryGetSection(section, out var values)) return;
        if (values.ContainsKey("Gender")) Int(0x18) = EnbRetailIni.GetInt(ini, section, "Gender", 0);
        ReadByte(ini, section, values, "BodyType", 0x22);
        ReadByte(ini, section, values, "PantsType", 0x23);
        ReadByte(ini, section, values, "HeadType", 0x24);
        ReadByte(ini, section, values, "HeadTextureNum", 0x2C);
        ReadByte(ini, section, values, "TattooTexture", 0x2D);
        ReadByte(ini, section, values, "HairNum", 0x25);
        ReadByte(ini, section, values, "BeardNum", 0x28);
        ReadByte(ini, section, values, "EarNum", 0x26);
        ReadByte(ini, section, values, "GoggleNum", 0x27);
        ReadByte(ini, section, values, "BeardNum", 0x28);
        ReadByte(ini, section, values, "Personality", 0x20);
        ReadByte(ini, section, values, "NLP", 0x21);
        if (values.ContainsKey("HairColor"))
        {
            var v = EnbRetailIni.GetVector3(ini, section, "HairColor", default);
            WriteVector(0x3C, v);
            WriteVector(0x48, v);
        }
        ReadVector(ini, section, values, "EyeColor", 0x54);
        ReadVector(ini, section, values, "SkinColor", 0x60);
        ReadVector(ini, section, values, "ShirtPrimaryColor", 0x6C);
        ReadVector(ini, section, values, "ShirtSecondaryColor", 0x78);
        ReadVector(ini, section, values, "PantsPrimaryColor", 0x84);
        ReadVector(ini, section, values, "PantsSecondaryColor", 0x90);
        ReadVector(ini, section, values, "TattooOffset", 0x30);
        ReadMetal(ini, section, values, "ShirtPrimaryMetal", 0x9C);
        ReadMetal(ini, section, values, "ShirtSecondaryMetal", 0xA0);
        ReadMetal(ini, section, values, "PantsPrimaryMetal", 0xA4);
        ReadMetal(ini, section, values, "PantsSecondaryMetal", 0xA8);
        if (!values.ContainsKey("Skeleton")) return;
        string skeleton = EnbRetailIni.GetString(ini, section, "Skeleton", "", 0xFF);
        byte* characters = stackalloc byte[0xFF];
        int count = System.Text.Encoding.Latin1.GetBytes(skeleton, new Span<byte>(characters, 0xFF));
        Text.Assign(characters, (uint)count);
    }

    private void ReadByte(EnbRetailIniDocument ini, string section, IReadOnlyDictionary<string, string> values, string key, int offset)
    {
        if (values.ContainsKey(key)) Bytes[offset] = (byte)EnbRetailIni.GetInt(ini, section, key, 0);
    }

    private void ReadMetal(EnbRetailIniDocument ini, string section, IReadOnlyDictionary<string, string> values, string key, int offset)
    {
        if (values.ContainsKey(key)) Int(offset) = EnbRetailIni.GetInt(ini, section, key, -1);
    }

    private void ReadVector(EnbRetailIniDocument ini, string section, IReadOnlyDictionary<string, string> values, string key, int offset)
    {
        if (values.ContainsKey(key)) WriteVector(offset, EnbRetailIni.GetVector3(ini, section, key, default));
    }

    private void WriteVector(int offset, System.Numerics.Vector3 v)
    {
        Single(offset) = v.X;
        Single(offset + 4) = v.Y;
        Single(offset + 8) = v.Z;
    }
}
