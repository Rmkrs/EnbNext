using System.Text;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A random (non-looping) ambient sound entry (0x28, AllocateMemory'd by 00434C60): +0 the flag byte, +4..+0xC
/// its name (a SharedString), +0x10 / +0x14 the min / max delay, +0x18, +0x1C / +0x20 the min / max pan (0.5f from the
/// inline constructor), +0x24 the byte (1 from the constructor, then the flag).</summary>
public sealed class EnbStationAmbientRandomSound
{
    /// <summary>+0</summary>
    public byte Flag0;
    /// <summary>+4..+0xC (null: no string storage, as the inline constructor and 004346C0 leave it)</summary>
    public string? Name;
    /// <summary>+0x10</summary>
    public int MinDelay10;
    /// <summary>+0x14</summary>
    public int MaxDelay14;
    /// <summary>+0x18: the time it plays next.</summary>
    public int Field18;
    /// <summary>+0x1C</summary>
    public float MinPan1C = 0.5f;
    /// <summary>+0x20</summary>
    public float MaxPan20 = 0.5f;
    /// <summary>+0x24: it plays at the place the player is given; else flat, at a pan by chance.</summary>
    public byte Byte24 = 1;
}

/// <summary>An entry of the player's +0x18 per-channel pointer vectors (destroyed by 00436120 in 00434360; 00435390 starts
/// it, 00435FA0 stops it): +4..+0xC its name (a SharedString), +0x10 the sound object 0043EFE0 made, +0x14 the render
/// object it plays on (reference counted), +0x18 the bone. 0x1C bytes, made by 004348C0 for the starbase.</summary>
public sealed class EnbStationAmbientPositionalSound
{
    /// <summary>+4..+0xC</summary>
    public string? Name4;
    /// <summary>+0x10</summary>
    public IEnbRslSound? Sound10;
    /// <summary>+0x14</summary>
    public EnbRefCountClass? RenderObj14;
    /// <summary>+0x18: the bone.</summary>
    public int Field18;

    /// <summary>00436120 (fastcall): a +0x10 sound: vt+0xA0(1), vt+0x70, its reference released, +0x10 = 0; a +0x14 render
    /// object: its reference released, +0x14 = 0; the name string released, +4..+0xC = 0.</summary>
    public void Destruct()
    {
        if (Sound10 is not null)
        {
            Sound10.SlotA0(1);
            Sound10.Slot70();
            Sound10.Release();
            Sound10 = null;
        }
        if (RenderObj14 is not null)
        {
            RenderObj14.ReleaseRef();
            RenderObj14 = null;
        }
        Name4 = null;
    }
}

/// <summary>An entry of the player's +0x1C per-channel pointer vectors (destroyed by 00436200 in 00434360; 00435390 draws
/// its next time): +0 a reference-counted object, +0xC..+0x14 its name (a SharedString), +0x18 / +0x1C the min / max
/// delay, +0x20 the next time. 0x24 bytes, made by 00434FD0 for the starbase.</summary>
public sealed class EnbStationAmbientPositionalRandom
{
    /// <summary>+0: the render object it plays on.</summary>
    public EnbRefCountClass? Object0;
    /// <summary>+4: the bone.</summary>
    public int Bone4;
    /// <summary>+0xC..+0x14</summary>
    public string? NameC;
    /// <summary>+0x18</summary>
    public int MinDelay18;
    /// <summary>+0x1C</summary>
    public int MaxDelay1C;
    /// <summary>+0x20</summary>
    public int NextTime20;

    /// <summary>00436200 (fastcall): a +0 object: its reference released, +0 = 0; the name string released, +0xC..+0x14 =
    /// 0.</summary>
    public void Destruct()
    {
        if (Object0 is not null)
        {
            Object0.ReleaseRef();
            Object0 = null;
        }
        NameC = null;
    }
}

/// <summary>The ambient sounds of a place (ambientsound.cpp, 0x2C bytes; no vtable): channels, each with looping sounds, sounds by chance that are flat or at a place, and
/// both kinds on a bone of a render object; one channel is on. The bridge, the starbase and the sector each have one with their own ini file behind it.
/// +0 the channel count byte, +4..+0xC the playing sound objects, +0x10 the per-channel looping names, +0x14 the per-channel random sounds, +0x18 / +0x1C the two on bones,
/// +0x20 the channel count, +0x24 the current channel (-1), +0x28 a byte.</summary>
public abstract class EnbAmbientSoundPlayer
{
    /// <summary>The ambient source file string 00B6ED20 the asserts pass.</summary>
    private const uint AmbientFile = 0x00B6ED20;

    /// <summary>+0: the channel count as a byte (00433D00).</summary>
    public byte ChannelCount0;
    /// <summary>+4..+0xC: the playing sound objects.</summary>
    public readonly EnbStdVector<IEnbRslSound?> Sounds4 = new();
    /// <summary>+0x10: one looping-name vector per channel.</summary>
    public EnbStdVector<string>[]? Looping10;
    /// <summary>+0x14: one random-sound pointer vector per channel.</summary>
    public EnbStdVector<EnbStationAmbientRandomSound?>[]? Random14;
    /// <summary>+0x18: one positional-sound pointer vector per channel.</summary>
    public EnbStdVector<EnbStationAmbientPositionalSound?>[]? Positional18;
    /// <summary>+0x1C: one positional random-sound pointer vector per channel.</summary>
    public EnbStdVector<EnbStationAmbientPositionalRandom?>[]? PositionalRandom1C;
    /// <summary>+0x20</summary>
    public int ChannelCount20;
    /// <summary>+0x24: the current channel.</summary>
    public int Channel24;
    /// <summary>+0x28: the channel was changed by <see cref="ChangeTo"/> and has not begun yet.</summary>
    public byte Byte28;

    // The section [General] of the three ini files; the fields stand behind the base in each of the three classes.
    /// <summary>The fade-out when the channel changes, in milliseconds.</summary>
    public int FadeOut = 500;
    /// <summary>Seconds.</summary>
    public float DefaultMinDelay = 10f, DefaultMaxDelay = 20f;
    /// <summary>0 left .. 1 right.</summary>
    public float DefaultMinPan = 0.5f, DefaultMaxPan = 0.5f;

    /// <summary>00433D00(this, channels) (thiscall): +0 = the count's byte, +4..+0xC 0 (the vector empty),
    /// +0x10..+0x1C 0, +0x20 = the count, +0x24 = -1, +0x28 = 0; a nonzero count -&gt; 00433D90.</summary>
    protected void Construct(int channels)
    {
        ChannelCount0 = (byte)channels;
        Looping10 = null;
        Random14 = null;
        Positional18 = null;
        PositionalRandom1C = null;
        ChannelCount20 = channels;
        Channel24 = -1;
        Byte28 = 0;
        if (channels != 0) MakeChannels(channels);
    }

    /// <summary>00433D90(this, channels) (thiscall): +0x10 set -&gt; ReportFailIfTriggered("LoopingSounds != NULL" 00B6ED04,
    /// 00B6ED20, 0x54); else +0x14 set -&gt; ("RandomSounds != NULL" 00B6ECE8, 0x55); else a count below 1 -&gt;
    /// ("num_channels &lt;= 0" 00B6ECD0, 0x56); else +0x20 = the count and four counted blocks (AllocateMemory(count * 0x10 +
    /// 4), the count stored, ConstructFixedStrideArray of empty 0x10 vectors: 00413142 / 0040E6C4 / 00402FEF / 0041564A) into
    /// +0x10, +0x14, +0x18, +0x1C in that order.</summary>
    protected void MakeChannels(int channels)
    {
        if (Looping10 is not null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B6ED04, AmbientFile, 0x54);
            return;
        }
        if (Random14 is not null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B6ECE8, AmbientFile, 0x55);
            return;
        }
        if (channels < 1)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B6ECD0, AmbientFile, 0x56);
            return;
        }
        ChannelCount20 = channels;
        var looping = new EnbStdVector<string>[channels];
        for (int i = 0; i < channels; i++) looping[i] = new();
        Looping10 = looping;
        var random = new EnbStdVector<EnbStationAmbientRandomSound?>[channels];
        for (int i = 0; i < channels; i++) random[i] = new();
        Random14 = random;
        var positional = new EnbStdVector<EnbStationAmbientPositionalSound?>[channels];
        for (int i = 0; i < channels; i++) positional[i] = new();
        Positional18 = positional;
        var positionalRandom = new EnbStdVector<EnbStationAmbientPositionalRandom?>[channels];
        for (int i = 0; i < channels; i++) positionalRandom[i] = new();
        PositionalRandom1C = positionalRandom;
    }

    /// <summary>The end of 00436AF0, 004419B0 and 0043C560: 00434360, then 004342E0.</summary>
    public virtual void Destroy()
    {
        Clear();
        ReleaseSoundStorage();
    }

    /// <summary>004342E0 (fastcall): 00434360 again, then the +4 vector's storage freed and +4..+0xC = 0.</summary>
    private void ReleaseSoundStorage()
    {
        Clear();
        Sounds4.Tidy();
    }

    /// <summary>00434360 (fastcall): 00435FA0(this, 0) first; then with a +0x10 block, per channel the looping vector
    /// erased (00433540 copies [end, end) to begin, 00432C30 releases the names, end = begin), the block destroyed
    /// (00432B80 per vector: the names released, the storage freed; FUN_00A26564) and freed, +0x10 = 0; with a +0x14
    /// block, per channel each set random entry destroyed (004346C0: its name released) and freed, the vector erased
    /// (00436980 / 004363C0), the block destroyed and freed, +0x14 = 0; the +0x18 block likewise with 00436120 (004369C0 /
    /// 004363E0), +0x18 = 0; the +0x1C block with 00436200 and end = begin, +0x1C = 0; then +0x20 = 0 and +0x24 = -1. Each
    /// per-channel loop runs over +0x20.</summary>
    protected void Clear()
    {
        Stop(0);
        if (Looping10 is not null)
        {
            for (int i = 0; i < ChannelCount20; i++)
            {
                var v = Looping10[i];
                v.Erase(0, v.Count);
            }
            for (int i = 0; i < Looping10.Length; i++) Looping10[i].Tidy();
            Looping10 = null;
        }
        if (Random14 is not null)
        {
            for (int i = 0; i < ChannelCount20; i++)
            {
                var v = Random14[i];
                for (int j = 0; j < v.Count; j++)
                {
                    var entry = v[j];
                    if (entry is null) continue;
                    entry.Name = null;
                }
                v.Erase(0, v.Count);
            }
            for (int i = 0; i < Random14.Length; i++) Random14[i].Tidy();
            Random14 = null;
        }
        if (Positional18 is not null)
        {
            for (int i = 0; i < ChannelCount20; i++)
            {
                var v = Positional18[i];
                for (int j = 0; j < v.Count; j++) v[j]?.Destruct();
                v.Erase(0, v.Count);
            }
            for (int i = 0; i < Positional18.Length; i++) Positional18[i].Tidy();
            Positional18 = null;
        }
        if (PositionalRandom1C is not null)
        {
            for (int i = 0; i < ChannelCount20; i++)
            {
                var v = PositionalRandom1C[i];
                for (int j = 0; j < v.Count; j++) v[j]?.Destruct();
                v.Erase(0, v.Count);
            }
            for (int i = 0; i < PositionalRandom1C.Length; i++) PositionalRandom1C[i].Tidy();
            PositionalRandom1C = null;
        }
        ChannelCount20 = 0;
        Channel24 = -1;
    }

    /// <summary>00435FA0(this, fade) (thiscall RET 4), the stop of what plays: each +4 sound object that is set: fade 0
    /// -&gt; its vt+0xA0(1), else vt+0xAC(fade); its reference released (the +0x10 sub-object's count, vt+0 on 0); then
    /// the +4 vector erased (end = begin, the storage kept). Then per channel (0 .. +0x20) each +0x18 entry: null -&gt;
    /// ReportFailIfTriggered("sound == NULL" 00B6EE04, 00B6ED20, 0x241) and on; one with a +0x10 sound: vt+0xA0(1) /
    /// vt+0xAC(fade) as above, vt+0x70, its reference released, +0x10 = 0.</summary>
    public void Stop(int fade)
    {
        for (int i = 0; i < Sounds4.Count; i++)
        {
            var sound = Sounds4[i];
            if (sound is null) continue;
            if (fade == 0) sound.SlotA0(1);
            else sound.SlotAC(fade);
            sound.Release();
        }
        Sounds4.Erase(0, Sounds4.Count);
        for (int channel = 0; channel < ChannelCount20; channel++)
        {
            var entries = Positional18![channel];
            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (entry is null)
                {
                    EnbRetailReport.ReportFailIfTriggered(0x00B6EE04, AmbientFile, 0x241);
                    continue;
                }
                var sound = entry.Sound10;
                if (sound is null) continue;
                if (fade == 0) sound.SlotA0(1);
                else sound.SlotAC(fade);
                sound.Slot70();
                sound.Release();
                entry.Sound10 = null;
            }
        }
    }

    // ---- What plays. ----

    /// <summary>00435390(channel, fade, time): what plays stops or fades out; the looping sounds of the channel begin, those on bones too; the sounds by chance get their
    /// first time.</summary>
    public void Start(int channel, int fade, int time)
    {
        if (channel >= ChannelCount20)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B6ED6C, AmbientFile, 0x15A);
            return;
        }
        if (channel < 0)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B6ED5C, AmbientFile, 0x15B);
            return;
        }
        Channel24 = channel;
        Stop(fade);
        foreach (string name in Looping10![channel].AsSpan()) Sounds4.PushBack(Load(name));
        foreach (var entry in Positional18![channel].AsSpan())
        {
            if (entry!.RenderObj14 is not EnbRenderObjClass on)
            {
                EnbRetailReport.ReportAssertionFailure(0x00B6EDD0, AmbientFile, 0x16A);
                continue;                              // retail goes on with the null pointer
            }
            IEnbRslSound? sound = Create(entry.Name4, on.GetBoneTransform(entry.Field18), 0);
            if (sound is null) continue;
            sound.Attach(on, entry.Field18);
            sound.Slot6C(1);
            if (entry.Sound10 is not null) EnbRetailReport.ReportAssertionFailure(0x00B6EDB4, AmbientFile, 0x170);
            entry.Sound10 = sound;
        }
        foreach (var entry in Random14![channel].AsSpan()) entry!.Field18 = EnbGameRandom.Bdbb84.Pick(entry.MinDelay10, entry.MaxDelay14) + time;
        foreach (var entry in PositionalRandom1C![channel].AsSpan()) entry!.NextTime20 = EnbGameRandom.Bdbb84.Pick(entry.MinDelay18, entry.MaxDelay1C) + time;
    }

    /// <summary>00435E50(time): the sounds that have ended are let go. With +0x28 the channel starts again when all that is left loops for ever.</summary>
    private void LetEndedGo(int time)
    {
        bool onlyLoops = true;
        for (int i = 0; i < Sounds4.Count;)
        {
            IEnbRslSound? sound = Sounds4[i];
            if (sound is null || sound.GetState() == 0)
            {
                sound?.Release();
                Sounds4.Erase(i, i + 1);
                continue;
            }
            if (sound.GetLoopCount() != 0) onlyLoops = false;
            i++;
        }
        if (Byte28 == 0 || !onlyLoops) return;
        Byte28 = 0;
        Start(Channel24, 0, time);
    }

    /// <summary>00435F80(channel), of the starbase through 00441A30, when another room is looked at: its sounds begin once all that plays and has an end is over.</summary>
    public void ChangeTo(int channel)
    {
        Byte28 = 1;
        Channel24 = channel;
    }

    private static bool IsDue(int time, int next) => (uint)(time - next) < 0x80000000;

    /// <summary>00435AE0(time), once a frame, for the bridge and the sector: the flat sounds by chance.</summary>
    public void Update(int time)
    {
        if (IsOnAndGoesOn(time, 0x1C1)) UpdateRandom(time, 0x1CB, null);
    }

    /// <summary>00435610(time, place), once a frame, for the starbase: also those that play at the place, and those on bones.</summary>
    public void Update(int time, in EnbMatrix3D place)
    {
        if (!IsOnAndGoesOn(time, 0x193) || !UpdateRandom(time, 0x19D, place)) return;
        foreach (var entry in PositionalRandom1C![Channel24].AsSpan())
        {
            if (entry is null)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00B6EE04, AmbientFile, 0x1B3);
                return;
            }
            if (!IsDue(time, entry.NextTime20)) continue;
            if (entry.Object0 is not EnbRenderObjClass on)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00B6EDE4, AmbientFile, 0x1B7);
                return;
            }
            IEnbRslSound? sound = Create(entry.NameC, on.GetBoneTransform(entry.Bone4), 1);
            entry.NextTime20 = EnbGameRandom.Bdbb84.Pick(entry.MinDelay18, entry.MaxDelay1C) + time;
            Sounds4.PushBack(sound);
        }
    }

    private bool IsOnAndGoesOn(int time, int line)
    {
        if (Channel24 >= ChannelCount20)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B6EE14, AmbientFile, line);
            return false;
        }
        if (Channel24 < 0) return false;
        LetEndedGo(time);
        return Byte28 == 0;
    }

    private bool UpdateRandom(int time, int line, EnbMatrix3D? place)
    {
        foreach (var entry in Random14![Channel24].AsSpan())
        {
            if (entry is null)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00B6EE04, AmbientFile, line);
                return false;
            }
            if (!IsDue(time, entry.Field18)) continue;
            if (entry.Byte24 != 0 && place is { } at) Sounds4.PushBack(Create(entry.Name, at, 1));
            else if (Load(entry.Name) is { } sound)
            {
                sound.SetPan((entry.MaxPan20 - entry.MinPan1C) * EnbSoundDefinition.Random() + entry.MinPan1C);
                Sounds4.PushBack(sound);
            }
            entry.Field18 = EnbGameRandom.Bdbb84.Pick(entry.MinDelay10, entry.MaxDelay14) + time;
        }
        return true;
    }

    private static ReadOnlySpan<byte> Bytes(string? name, Span<byte> buffer) =>
        name is null ? default : buffer[..Encoding.Latin1.GetBytes(name.AsSpan(0, Math.Min(name.Length, buffer.Length)), buffer)];

    // 0043ED30(name, 1), 0043EFE0(name, transform, mode, 1).
    private static IEnbRslSound? Load(string? name)
    {
        Span<byte> text = stackalloc byte[0x80];
        return EnbRslSoundSystem.LoadAudioResource(Bytes(name, text), 1);
    }

    private static IEnbRslSound? Create(string? name, in EnbMatrix3D transform, int mode)
    {
        Span<byte> text = stackalloc byte[0x80];
        return EnbRslSoundSystem.Create(Bytes(name, text), transform, mode, 1f);
    }

    // ---- The ini files. ----

    /// <summary>[General], the same in 00436BF0, 00441C40 and 0043C780. FadeOut is in seconds: retail multiplies by 1000 (00AE73B4) before the conversion.</summary>
    protected void LoadGeneral(EnbIniClass ini)
    {
        if (ini.FindSection("General"u8) is null) return;
        FadeOut = (int)EnbX87.Ftol(ini.GetFloat("General"u8, "FadeOut"u8, 0.5f) * 1000f);
        DefaultMinDelay = ini.GetFloat("General"u8, "DefaultMinDelay"u8, 10f);
        DefaultMaxDelay = ini.GetFloat("General"u8, "DefaultMaxDelay"u8, 20f);
        DefaultMinPan = ini.GetFloat("General"u8, "DefaultMinPan"u8, DefaultMinPan);
        DefaultMaxPan = ini.GetFloat("General"u8, "DefaultMaxPan"u8, DefaultMaxPan);
    }

    /// <summary>The sounds of one section, the same in 00436DC0, 0043CB70 (numbers 1 .. 16) and 00441DD0 (1 .. 64, with FixedPosition): "LoopingAmbient%d" to 00434710;
    /// "NonLoopingAmbient%d" with "MinDelay%d" and "MaxDelay%d" in seconds, "MinPan%d", "MaxPan%d" to 00434C60.</summary>
    protected void LoadChannel(EnbIniClass ini, ReadOnlySpan<byte> section, int channel, int last, bool canBePlaced)
    {
        Span<byte> key = stackalloc byte[128];
        Span<byte> value = stackalloc byte[128];
        for (int i = 1; i <= last; i++)
        {
            if (ini.FindEntry(section, Format(key, "LoopingAmbient", i)) is not null)
            {
                ini.GetString(section, Format(key, "LoopingAmbient", i), "ERROR"u8, value);
                AddLooping(channel, Text(value));
            }
            if (ini.FindEntry(section, Format(key, "NonLoopingAmbient", i)) is null) continue;
            ini.GetString(section, Format(key, "NonLoopingAmbient", i), "ERROR"u8, value);
            string name = Text(value);
            int minDelay = Milliseconds(ini, section, Format(key, "MinDelay", i), DefaultMinDelay);
            int maxDelay = Milliseconds(ini, section, Format(key, "MaxDelay", i), DefaultMaxDelay);
            float minPan = ini.GetFloat(section, Format(key, "MinPan", i), DefaultMinPan);
            float maxPan = ini.GetFloat(section, Format(key, "MaxPan", i), DefaultMaxPan);
            bool placed = canBePlaced && Flag(ini, section, Format(key, "FixedPosition", i), true);
            AddRandom(channel, name, minDelay, maxDelay, minPan, maxPan, placed ? (byte)1 : (byte)0);
        }
    }

    protected static int Milliseconds(EnbIniClass ini, ReadOnlySpan<byte> section, ReadOnlySpan<byte> key, float otherwise) =>
        (int)EnbX87.Ftol(ini.GetFloat(section, key, otherwise) * 1000f);

    // 009CB860 looks at the first character only.
    protected static bool Flag(EnbIniClass ini, ReadOnlySpan<byte> section, ReadOnlySpan<byte> key, bool otherwise)
    {
        Span<byte> value = stackalloc byte[0x80];
        if (ini.FindEntry(section, key) is null) return otherwise;
        ini.GetString(section, key, default, value);
        return value[0] switch
        {
            (byte)'1' or (byte)'T' or (byte)'t' or (byte)'Y' or (byte)'y' => true,
            (byte)'0' or (byte)'F' or (byte)'f' or (byte)'N' or (byte)'n' => false,
            _ => otherwise,
        };
    }

    /// <summary>FormatStringToBuffer(buffer, "&lt;name&gt;%d", i) into the 0x80 stack key.</summary>
    protected static ReadOnlySpan<byte> Format(Span<byte> buffer, string name, int i)
    {
        int n = Encoding.ASCII.GetBytes(name, buffer);
        i.TryFormat(buffer[n..], out int digits, default, System.Globalization.CultureInfo.InvariantCulture);
        return buffer[..(n + digits)];
    }

    /// <summary>The 0-ended stack string as the char* the adds take.</summary>
    protected static string Text(ReadOnlySpan<byte> buffer) => Encoding.Latin1.GetString(buffer[..EnbIniClass.StrLen(buffer)]);

    /// <summary>00434710(channel, name) (thiscall RET 8): channel not below +0x20 -&gt; ReportFailIfTriggered("channel
    /// &gt;= NumChannels" 00B6ED6C, 00B6ED20, 0xCB) and return; below 0 -&gt; ("channel &lt; 0" 00B6ED5C, 0xCC) and return.
    /// A stack SharedString of the name (SharedStringReserve, the bytes copied), then 00432D50(+0x10 entry, its end, 1, the
    /// string): the insert at the end (a full storage grows to size + max(size, 1), the elements copied with 00433700 and
    /// the old ones reset); the stack string released.</summary>
    public void AddLooping(int channel, string name)
    {
        if (channel >= ChannelCount20)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B6ED6C, AmbientFile, 0xCB);
            return;
        }
        if (channel < 0)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B6ED5C, AmbientFile, 0xCC);
            return;
        }
        var vector = Looping10![channel];
        vector.Insert(vector.Count, 1, name);
    }

    /// <summary>00434C60(channel, name, minDelay, maxDelay, minPan, maxPan, flag) (thiscall RET 0x1C): channel not below
    /// +0x20 -&gt; ReportFailIfTriggered(00B6ED6C, 00B6ED20, 0x10A) and return; below 0 -&gt; (00B6ED5C, 0x10B) and
    /// return. The pans swapped when the max is below the min. A 0x28 entry (+0 the flag, the name empty, +0x10..+0x18 0,
    /// +0x1C / +0x20 0.5f, +0x24 1); +0x10 / +0x14 the delays; the name copied (SharedStringReserve); +0x18 = 0, +0x1C /
    /// +0x20 the pans, +0x24 the flag; the pointer appended to the +0x14 entry's vector (spare storage: in place, 004367A0
    /// / 004367E0; full: new storage of size + max(size, 1), 00436770 the size).</summary>
    public void AddRandom(int channel, string name, int minDelay, int maxDelay, float minPan, float maxPan, byte flag)
    {
        if (channel >= ChannelCount20)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B6ED6C, AmbientFile, 0x10A);
            return;
        }
        if (channel < 0)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B6ED5C, AmbientFile, 0x10B);
            return;
        }
        float max = maxPan;
        if (maxPan < minPan)
        {
            maxPan = minPan;
            minPan = max;
        }
        var sound = new EnbStationAmbientRandomSound { Flag0 = flag };
        sound.MinDelay10 = minDelay;
        sound.MaxDelay14 = maxDelay;
        sound.Name = name;
        sound.Field18 = 0;
        sound.MinPan1C = minPan;
        sound.MaxPan20 = maxPan;
        sound.Byte24 = flag;
        Random14![channel].PushBack(sound);
    }

    // The two on bones: 004348C0 and 00434FD0 begin alike. 0 when there is no such bone (or it is the root): nothing is added.
    private int BoneFor(int channel, EnbRenderObjClass? on, string? bone, int line)
    {
        if (channel >= ChannelCount20) EnbRetailReport.ReportFailIfTriggered(0x00B6ED6C, AmbientFile, line);
        else if (channel < 0) EnbRetailReport.ReportFailIfTriggered(0x00B6ED5C, AmbientFile, line + 1);
        else if (on is null) EnbRetailReport.ReportFailIfTriggered(0x00B6EDA0, AmbientFile, line + 2);
        else if (bone is null) EnbRetailReport.ReportFailIfTriggered(0x00B6ED88, AmbientFile, line + 3);
        else return on.GetBoneIndex(bone);
        return 0;
    }

    /// <summary>004348C0(channel, name, render object, bone name): a looping sound on a bone.</summary>
    public void AddLoopingOnBone(int channel, string name, EnbRenderObjClass? on, string? bone)
    {
        int index = BoneFor(channel, on, bone, 0xE3);
        if (index == 0) return;
        on!.AddRef();
        Positional18![channel].PushBack(new EnbStationAmbientPositionalSound { Name4 = name, RenderObj14 = on, Field18 = index });
    }

    /// <summary>00434FD0(channel, name, delays, render object, bone name): a sound by chance on a bone.</summary>
    public void AddRandomOnBone(int channel, string name, int minDelay, int maxDelay, EnbRenderObjClass? on, string? bone)
    {
        int index = BoneFor(channel, on, bone, 0x131);
        if (index == 0) return;
        on!.AddRef();
        PositionalRandom1C![channel].PushBack(new EnbStationAmbientPositionalRandom { NameC = name, MinDelay18 = minDelay, MaxDelay1C = maxDelay, Object0 = on, Bone4 = index });
    }
}
