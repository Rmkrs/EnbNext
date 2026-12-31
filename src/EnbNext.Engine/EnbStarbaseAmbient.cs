using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The ambient sounds of a starbase (0x4C bytes, at the starbase view's +0x1F4; starbase.cpp): a channel for each of the five kinds of rooms, filled when a room is made.
/// Its own fields are +0x2C, +0x30 the number of the starbase, +0x34 the fade-out, +0x38 .. +0x44 the default delays and pans, +0x48 the ini file, which stays open as an
/// object as long as the player.
/// <para>Not ported, for nothing that is reached calls it: 00441A50, which reads the file again.</para></summary>
public sealed class EnbStarbaseAmbient : EnbAmbientSoundPlayer
{
    // The source file string 00B6F7AC.
    private const uint StarbaseFile = 0x00B6F7AC;

    // 00B6F73C: the sections of the rooms, when a room has none of its own.
    private static ReadOnlySpan<byte> Room(int room) => room switch
    {
        0 => "Hangar"u8, 1 => "MainHall"u8, 2 => "Bazaar"u8, 3 => "NPCLounge"u8, 4 => "PlayerLounge"u8,
        _ => default,
    };

    /// <summary>+0x30.</summary>
    public readonly int Number;
    // +0x48
    private EnbIniClass _ini;

    /// <summary>00441910(number), with 00441C40: starbasesounds%d.ini.</summary>
    public EnbStarbaseAmbient(int number)
    {
        Construct(5);
        Number = number;
        _ini = new EnbIniClass();
        _ini.LoadFile(EnbGameFiles.Factory, $"starbasesounds{number}.ini");
        if (_ini.IsLoaded) LoadGeneral(_ini);
    }

    /// <summary>004419B0.</summary>
    public override void Destroy()
    {
        _ini.Dispose();
        _ini = default;
        base.Destroy();
    }

    // A room has a section of its own or that of its kind.
    private ReadOnlySpan<byte> SectionOf(int room, ReadOnlySpan<byte> own) => !own.IsEmpty && _ini.FindSection(own) is not null ? own : Room(room);

    /// <summary>00441DD0(room, section): the sounds of the room, 64 of each kind at most. Retail asks the file for the section before it looks whether there is a file, and
    /// reads behind its table for a room that is none of the five; both are refused here.</summary>
    public void LoadRoom(int room, ReadOnlySpan<byte> own)
    {
        if (_ini.IsNull)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B6EF28, StarbaseFile, 0xEB);
            return;
        }
        ReadOnlySpan<byte> section = SectionOf(room, own);
        if (_ini.FindSection(section) is not null) LoadChannel(_ini, section, room, 64, true);
    }

    /// <summary>004420E0(room, mesh, section): the sounds that belong to the mesh, by its name: those by chance ("Tracked...") and those that loop ("LoopingTracked...").</summary>
    public void LoadMesh(int room, EnbRenderObjClass? mesh, ReadOnlySpan<byte> own)
    {
        if (room is < 0 or >= 5 || mesh is null || _ini.IsNull) return;
        ReadOnlySpan<byte> section = SectionOf(room, own);
        string name = mesh.GetName() ?? "";
        Span<byte> key = stackalloc byte[128];
        for (int i = 1; i <= 64; i++)
        {
            if (Tracked(section, name, "TrackedMesh", "TrackedSound", "TrackedBone", "OnlyAddSoundIfBoneUsed", mesh, i, out string sound, out string bone))
            {
                int least = Milliseconds(_ini, section, Format(key, "TrackedMinDelay", i), DefaultMinDelay);
                int most = Milliseconds(_ini, section, Format(key, "TrackedMaxDelay", i), DefaultMaxDelay);
                AddRandomOnBone(room, sound, least, most, mesh, bone);
            }
            if (Tracked(section, name, "LoopingTrackedMesh", "LoopingTrackedSound", "LoopingTrackedBone", "OnlyAddLoopingSoundIfBoneUsed", mesh, i, out sound, out bone))
                AddLoopingOnBone(room, sound, mesh, bone);
        }
    }

    private bool Tracked(ReadOnlySpan<byte> section, string name, string meshKey, string soundKey, string boneKey, string onlyKey, EnbRenderObjClass mesh, int i,
        out string sound, out string bone)
    {
        sound = bone = "";
        Span<byte> key = stackalloc byte[128];
        Span<byte> value = stackalloc byte[128];
        if (_ini.FindEntry(section, Format(key, meshKey, i)) is null) return false;
        _ini.GetString(section, Format(key, meshKey, i), "ERROR"u8, value);
        if (!string.Equals(Text(value), name, StringComparison.Ordinal)) return false;
        if (_ini.FindEntry(section, Format(key, soundKey, i)) is null) return false;
        _ini.GetString(section, Format(key, soundKey, i), "ERROR"u8, value);
        sound = Text(value);
        _ini.GetString(section, Format(key, boneKey, i), "ROOTTRANSFORM"u8, value);
        bone = Text(value);
        // Something hangs on the bone: vt+0xB0, then vt+0x74.
        return !Flag(_ini, section, Format(key, onlyKey, i), false) || mesh.GetNumSubObjectsOnBone(mesh.GetBoneIndex(bone)) >= 1;
    }

    /// <summary>00441A90(time, mesh of the room), once a frame: what plays at a place plays at a bone of the room by chance.</summary>
    public void Update(int time, EnbBridgeInterfaceMesh? mesh)
    {
        if (mesh is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B6F79C, StarbaseFile, 0x9B);
            return;
        }
        if (mesh.Model1C is not { } model)      // 005B8B00
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B6F78C, StarbaseFile, 0x9D);
            return;
        }
        EnbMatrix3D place = model.GetBoneTransform(EnbGameRandom.Bdbb84.Pick(0, model.GetNumBones() - 1));
        Update(time, place);
    }
}
