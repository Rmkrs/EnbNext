using System.Globalization;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A place behind the ship the player can choose (0x14 bytes, a section of spacecam.ini; angles in radians).</summary>
public struct EnbCameraMode
{
    public float Heading, Distance, Tilt, FieldOfView, ElevationOffset;
}

/// <summary>The camera modes of the player (soptions.cpp 0075A530..0075A6F1, sclient +0x117C..+0x1190): mode 0 is the view from the ship, the keys go round the others.</summary>
public sealed unsafe class EnbCameraModes
{
    private const uint ModeText = 0x00B9AD74, CountText = 0x00B9ADDC, File = 0x00B9ADAC;
    private const double Radians = 0.017453293005625408;     // 00AFBDD0
    private const double Degrees = 57.29577791868204;        // 00AF3630
    private const int Step = 10;

    private EnbCameraMode* _all;        // +0x3C
    private uint _room;                 // +0x40

    /// <summary>+0x2C: the mode that is on; 1 from 0075A280.</summary>
    public uint Current { get; private set; } = 1;
    /// <summary>+0x30</summary>
    public uint Count { get; private set; }
    /// <summary>+0x34: the last one that was not 0; 1 from 0075A280.</summary>
    public uint Last { get; private set; } = 1;

    /// <summary>A mode, to read or to change.</summary>
    public ref EnbCameraMode this[uint mode]
    {
        get
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(mode, Count);
            return ref _all[mode];
        }
    }

    /// <summary>vt+0 0075A530: a mode that is not there is reported, and 0.</summary>
    public void Set(uint mode)
    {
        if (mode >= Count)
        {
            EnbRetailReport.ReportAssertionFailure(ModeText, File, 0x35);
            mode = 0;
        }

        Current = mode;
        if (mode != 0) Last = mode;
    }

    /// <summary>0075A570: the next one, behind the last the first; never 0.</summary>
    public void Next() => Set(Current + 1 < Count ? Current + 1 : 1);

    /// <summary>0075A5A0: the one before, before the first the last.</summary>
    public void Previous() => Set(Current > 1 ? Current - 1 : Count - 1);

    /// <summary>0075A5D0: back from the view of the ship.</summary>
    public void Restore() => Set(Last);

    /// <summary>0075A5F0(ini, section): one more.</summary>
    public void Add(EnbIniClass ini, ReadOnlySpan<byte> section)
    {
        if (Count > _room) EnbRetailReport.ReportAssertionFailure(CountText, File, 0x5D);
        if (Count >= _room)
        {
            uint room = Count + Step;
            var all = (EnbCameraMode*)EnbRetailHeap.AllocateMemory(room * (uint)sizeof(EnbCameraMode));
            new ReadOnlySpan<EnbCameraMode>(_all, (int)Count).CopyTo(new Span<EnbCameraMode>(all, (int)room));
            EnbRetailHeap.FreeMemory(_all);
            _all = all;
            _room = room;
        }

        ref var mode = ref _all[Count];
        mode.Heading = (float)(ini.GetFloat(section, "Heading"u8, 0f) * Radians);
        mode.Distance = ini.GetFloat(section, "Distance"u8, 0f);
        mode.Tilt = (float)(ini.GetFloat(section, "Tilt"u8, 0f) * Radians);
        mode.FieldOfView = (float)(ini.GetFloat(section, "FOV"u8, 90f) * Radians);
        mode.ElevationOffset = (float)(ini.GetFloat(section, "ElevationOffset"u8, 0f) * Radians);
        Count++;
    }

    /// <summary>00745350: the sections "Mode00", "Mode01", ... (00B98A54) to the first that is missing, of the player's own file "cam%d.ini" (00B98A70; the number is the low half of the sclient's +0x12E8, with a sign), or of
    /// spacecam.ini, which the game brings. The player's own file is the one he shares with the retail client (<see cref="PlayerFiles"/>). Not as in retail: spacecam.ini is not written as the
    /// player's at once, but when the player saves a mode.</summary>
    public void Load(IEnbFileFactory files, long player)
    {
        using var ini = new EnbIniClass();
        Read(ini, files, player);
        for (uint i = 0; ; i++)
        {
            byte[] section = Section(i);
            if (ini.FindSection(section) == null) return;
            Add(ini, section);
        }
    }

    /// <summary>The player's own files, his cam%d.ini among them: data/client/output of the game's folder, which he shares with retail. The host gives it; without it a mode is not saved.</summary>
    public static IEnbFileFactory? PlayerFiles;

    private static string FileOf(long player) => string.Create(CultureInfo.InvariantCulture, $"cam{unchecked((int)player)}.ini");
    private static byte[] Section(uint mode) => System.Text.Encoding.ASCII.GetBytes(string.Create(CultureInfo.InvariantCulture, $"Mode{mode:00}"));

    private static void Read(EnbIniClass ini, IEnbFileFactory files, long player)
    {
        if (PlayerFiles != null) ini.LoadFile(PlayerFiles, FileOf(player));
        if (!ini.IsLoaded) ini.LoadFile(files, FileOf(player));
        if (!ini.IsLoaded) ini.LoadFile(files, "spacecam.ini");
    }

    /// <summary>00745490: the mode that is on goes into the player's file, in degrees; the other modes stay as the file has them. False: it has no such mode, or it could not be written.</summary>
    public bool Save(IEnbFileFactory files, long player)
    {
        using var ini = new EnbIniClass();
        Read(ini, files, player);
        byte[] section = Section(Current);
        if (ini.FindSection(section) == null || PlayerFiles == null) return false;
        ref var mode = ref this[Current];
        Put(ini, section, "Heading"u8, (float)(mode.Heading * Degrees));
        Put(ini, section, "Distance"u8, mode.Distance);
        Put(ini, section, "Tilt"u8, (float)(mode.Tilt * Degrees));
        Put(ini, section, "FOV"u8, (float)(mode.FieldOfView * Degrees));
        Put(ini, section, "ElevationOffset"u8, (float)(mode.ElevationOffset * Degrees));
        if (PlayerFiles is EnbRawFileFactory folder) Directory.CreateDirectory(folder.Directory);
        return ini.Save(PlayerFiles, FileOf(player)) > 0;
    }

    // 009CA8F0, "%f"
    private static void Put(EnbIniClass ini, byte[] section, ReadOnlySpan<byte> key, float value)
    {
        Span<byte> text = stackalloc byte[0x40];
        var line = new EnbCrtSnprintf(text, "%f"u8);
        line.Float(value);
        line.End();
        ini.PutString(section, key, text);
    }

    /// <summary>0075A920</summary>
    public void Destroy()
    {
        EnbRetailHeap.FreeMemory(_all);
        _all = null;
        (_room, Count) = (0, 0);
    }
}
