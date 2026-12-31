using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The ambient sounds of the bridge (0x44 bytes, at the bridge's +0x80; bridgesounds.ini): a channel for each race. Its own fields are +0x2C the fade-out, +0x30 .. +0x3C
/// the default delays and pans, +0x40.</summary>
public sealed class EnbStationAmbientPlayer : EnbAmbientSoundPlayer
{
    /// <summary>The bridge source file string 00B6EF38 00436DC0's assert passes.</summary>
    private const uint BridgeFile = 0x00B6EF38;

    /// <summary>+0x40</summary>
    public int Field40;

    /// <summary>00436A60 (fastcall): 00433D00(this, 3); +0x40 = 0, the defaults; then 00436BF0 (bridgesounds.ini).</summary>
    public EnbStationAmbientPlayer(IEnbFileFactory files)
    {
        Construct(3);
        LoadIni(files);
    }

    /// <summary>00436BF0 (fastcall).</summary>
    private void LoadIni(IEnbFileFactory files)
    {
        using var ini = new EnbIniClass();
        ini.LoadFile(files, "bridgesounds.ini");
        if (!ini.IsLoaded) return;
        LoadGeneral(ini);
        LoadRace(ini, "Terran"u8, 0);
        LoadRace(ini, "Jenquai"u8, 1);
        LoadRace(ini, "Progen"u8, 2);
    }

    /// <summary>00436DC0(ini, section, channel): a null ini -&gt; ReportFailIfTriggered("ini == NULL" 00B6EF28, 00B6EF38, 0xD4).</summary>
    private void LoadRace(EnbIniClass ini, ReadOnlySpan<byte> section, int channel)
    {
        if (ini.IsNull)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B6EF28, BridgeFile, 0xD4);
            return;
        }
        if (ini.FindSection(section) is not null) LoadChannel(ini, section, channel, 16, false);
    }

    /// <summary>00436BA0(race, time): the channel of the race begins, what played fades out.</summary>
    public void Start(int race, int time) => Start(race, FadeOut, time);

    /// <summary>00437070 (thiscall): 00435FA0(this, +0x2C), the stop with the fade-out.</summary>
    public void StopWithFadeOut() => Stop(FadeOut);
}
