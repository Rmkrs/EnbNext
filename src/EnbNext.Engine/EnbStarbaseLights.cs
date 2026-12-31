using System.Globalization;
using System.Numerics;
using System.Text;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The lights of the rooms of the stations (00BE82D0, an INIClass of starbase_lights.ini; 00764480 loads it, 00764510 sets the word): sections "STARBASE-whose-room-look" (00B9B588). The start of the client reads it and its end lets it go (005275CD, 005276E9 in RunClient); without a start (the tests) whoever asks first reads it. What its
/// other functions (00764060..00764FD0) write is for the console.</summary>
public static class EnbStarbaseLights
{
    private static EnbIniClass s_ini;

    /// <summary>00764480 and 00764510.</summary>
    public static void Start(IEnbFileFactory files)
    {
        End();
        s_ini = new EnbIniClass();
        s_ini.LoadFile(files, "starbase_lights.ini");       // 00B9B530
    }

    /// <summary>005276E9..00527705.</summary>
    public static void End()
    {
        s_ini.Dispose();
        s_ini = default;
    }

    internal static bool IsThere => !s_ini.IsNull;

    private static bool Load()
    {
        if (!s_ini.IsNull) return true;
        if (EnbClientGameObject.Files is not { } files) return false;
        Start(files);
        return true;
    }

    private static byte[] Text(FormattableString text) => Encoding.Latin1.GetBytes(text.ToString(CultureInfo.InvariantCulture));

    private static byte[] SectionOf(int whose, int room, int look) => Text($"STARBASE-{whose}-{room}-{look}");

    /// <summary>00764570(whose, room, look, number) (RET 0x10): one light; without its section it is white, with the reach and the strength every light begins with. Who asks lets it go.</summary>
    public static EnbLightClass MakeLight(int whose, int room, int look, int number)
    {
        var light = new EnbLightClass(0) { Ambient = Vector3.Zero, Diffuse = Vector3.One, Specular = Vector3.Zero };
        if (!Load()) return light;
        byte[] section = SectionOf(whose, room, look);
        if (s_ini.FindSection(section) is null) return light;
        byte[] key = Text($"LightRGB{number}");         // 00B9B578
        if (s_ini.FindEntry(section, key) is not null) light.Diffuse = s_ini.GetVector3(section, key, Vector3.Zero);
        key = Text($"AmbientRGB{number}");              // 00B9B568
        if (s_ini.FindEntry(section, key) is not null) light.Ambient = s_ini.GetVector3(section, key, Vector3.Zero);
        light.AttenuationStart = s_ini.GetFloat(section, Text($"Near{number}"), 0f);        // 00B9B560
        light.AttenuationEnd = s_ini.GetFloat(section, Text($"Far{number}"), 50f);          // 00B9B558
        light.Intensity = s_ini.GetFloat(section, Text($"Intensity{number}"), 0f);          // 00B9B548
        return light;
    }

    /// <summary>00764CF0(out, whose, room, look) (RET 0x10): the light of all.</summary>
    public static Vector3 GetAmbient(int whose, int room, int look)
    {
        if (!Load()) return Vector3.Zero;
        byte[] section = SectionOf(whose, room, look);
        return s_ini.FindEntry(section, "Ambient"u8) is null ? Vector3.Zero : s_ini.GetVector3(section, "Ambient"u8, Vector3.Zero);     // 00B9B5AC
    }

    /// <summary>00764EA0(whose, room, look) (RET 0xC): how strongly the light from the other side fills; 00AFF7EC, which is the same 0.75, without the section.</summary>
    public static float GetFill(int whose, int room, int look)
        => Load() ? s_ini.GetFloat(SectionOf(whose, room, look), "Fill"u8, 0.75f) : 0.75f;       // 00B9B5B8
}
