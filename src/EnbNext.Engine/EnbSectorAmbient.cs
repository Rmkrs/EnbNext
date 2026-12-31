using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>One layer of a sector (0xC bytes): its sounds play between the two heights.</summary>
public struct EnbSectorAmbientLayer
{
    /// <summary>+0x00.</summary>
    public int Channel;
    /// <summary>+0x04, +0x08.</summary>
    public float MaxElevation, MinElevation;
}

/// <summary>The ambient sounds of a sector (0x58 bytes, at the sclient's +0x1330; sectorsound.cpp): a channel for each layer of sectorsounds%d.ini, by the height of the player.
/// Its own fields are +0x2C the layer, +0x30 the vector of layers, +0x40 the number of the sector, +0x44 the fade-out, +0x48 .. +0x54 the default delays and pans.
/// <para>Not ported, for nothing that is reached calls it: 0043C630, which reads the file again.</para></summary>
public sealed class EnbSectorAmbient : EnbAmbientSoundPlayer
{
    // 00AE7440: a section without this key is no layer, and the lowest layer goes down to here.
    private const float NoElevation = -9999.999f;

    // +0x30
    private EnbHeapVector<EnbSectorAmbientLayer> _layers;
    /// <summary>+0x2C: the layer that plays, -1 for none.</summary>
    public int Layer { get; private set; } = -1;
    /// <summary>+0x40.</summary>
    public readonly int Sector;

    /// <summary>The layers, for tests.</summary>
    internal unsafe ReadOnlySpan<EnbSectorAmbientLayer> Layers => new(_layers.First, _layers.Count);

    /// <summary>0043C4A0(sector).</summary>
    public EnbSectorAmbient(int sector)
    {
        Construct(0);
        _layers.Construct();
        Sector = sector;
        Load();
    }

    /// <summary>0043C560.</summary>
    public override void Destroy()
    {
        _layers.Destruct();
        base.Destroy();
    }

    /// <summary>0043C780: a layer for every section with a MaxElevation, in the order of the file; each goes down to the next lower one.</summary>
    private unsafe void Load()
    {
        using var ini = new EnbIniClass();
        ini.LoadFile(EnbGameFiles.Factory, $"sectorsounds{Sector}.ini");
        if (!ini.IsLoaded) return;
        LoadGeneral(ini);
        int count = 0;
        for (var node = ini.FirstSection; node is { } section; node = section.Next)
            if (Elevation(ini, section) != NoElevation) count++;
        if (count == 0) return;
        MakeChannels(count);
        int channel = 0;
        for (var node = ini.FirstSection; node is { } section; node = section.Next)
        {
            float elevation = Elevation(ini, section);
            if (elevation == NoElevation) continue;
            LoadChannel(ini, section.Name, channel, 16, false);       // 0043CB70
            var layer = new EnbSectorAmbientLayer { Channel = channel++, MaxElevation = elevation, MinElevation = NoElevation };
            _layers.Append(&layer);
        }
        for (int i = 0; i < count; i++)
        {
            float below = NoElevation, own = _layers.First[i].MaxElevation;
            for (int k = 0; k < count; k++)
            {
                float other = _layers.First[k].MaxElevation;
                if (k != i && other < own && below < other) below = other;
            }
            _layers.First[i].MinElevation = below;
        }
    }

    private static float Elevation(EnbIniClass ini, EnbIniSection section) => ini.GetFloat(section.Name, "MaxElevation"u8, NoElevation);

    /// <summary>0043C660(time, height), once a frame.</summary>
    public unsafe void Update(int time, float elevation)
    {
        int count = _layers.Count;
        if (count == 0) return;
        if (Layer == -1 || elevation > _layers.First[Layer].MaxElevation || !(elevation >= _layers.First[Layer].MinElevation))
        {
            for (int i = 0; i < count; i++)
            {
                if (!(elevation >= _layers.First[i].MinElevation) || elevation > _layers.First[i].MaxElevation) continue;
                Layer = i;
                Start(_layers.First[i].Channel, FadeOut, time);
                break;
            }
        }
        if (Layer != -1) Update(time);
    }

    /// <summary>00750A70(sector), from the packet that brings the client into a sector: the music hears of it, and the old sounds are gone at once.</summary>
    public static EnbSectorAmbient Enter(EnbMusicManager? music, EnbSectorAmbient? before, int sector)
    {
        music?.SetSector(sector);
        before?.Destroy();
        return new EnbSectorAmbient(sector);
    }
}
