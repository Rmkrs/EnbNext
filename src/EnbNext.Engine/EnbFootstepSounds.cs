using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The footstep sounds (avatar footsteps): the two 32-entry name tables 00BDAC84 (SoundWalking) and
/// 00BDAD04 (SoundRunning) that 00442650 fills from footsteps.ini, and the two players 00442930 / 004428E0 the
/// avatar's 00783620 calls.</summary>
public static class EnbFootstepSounds
{
    /// <summary>00BDAC84: the walking sound per surface type, the DuplicateCString block (null: none).</summary>
    public static readonly byte[]?[] Walking = new byte[]?[32];

    /// <summary>00BDAD04: the running sound per surface type, the DuplicateCString block (null: none).</summary>
    public static readonly byte[]?[] Running = new byte[]?[32];

    /// <summary>The 0xF dwords after the running table that the load's asserted stores past entry 0x1F reach: entries
    /// 0x20..0x2C are 00BDAD84..00BDADB4, which nothing in client.exe references (a scan of every dword of the file); 0x2D /
    /// 0x2E are 00BDADB8 / 00BDADBC, the two globals of the game's WW3D init 00442AC0 (also read by 00443100 and RunClient
    /// 00526DE0) that the port does not hold, so nothing else reads these. Entry 0x2F would be 00BDADC0, the asset manager
    /// pointer, which retail overwrites with the char* and crashes on later: past this backing the array's own range check
    /// stands. Not cleared by 00442650 (only the 32 dwords are).</summary>
    public static readonly byte[]?[] RunningTail = new byte[]?[0x2F - 0x20];

    /// <summary>00442930(surface, transform) (cdecl; thunk 004156AE): surface below 0 or not below 0x20 -&gt; 0; its
    /// 00BDAC84 entry null -&gt; 0; that entry set -&gt; 0043EFE0(name, transform, 2, 1.0f) through 0040D7B5
    /// (<see cref="EnbRslSoundSystem.Create"/>; the result not kept).</summary>
    public static void PlayWalking(int surface, in EnbMatrix3D transform) => Play(Walking, surface, transform);

    /// <summary>004428E0(surface, transform) (cdecl; thunk 0041737D): as 00442930 on 00BDAD04.</summary>
    public static void PlayRunning(int surface, in EnbMatrix3D transform) => Play(Running, surface, transform);

    /// <summary>00442650 (cdecl; thunk 0040363E), in the asm order: 00BDAD04 then 00BDAC84 cleared (32 dwords each; the old
    /// names are not freed); ResolveFile("footsteps.ini" 00B6F9C4) through the factory (PTR_00BC77DC); a 0x10 INIClass
    /// 009C7DA0(the file) (vtable 00AE7500); the surface counter from 0 over the section list (+4: the head's next when
    /// that has a next; each step the node's next, none or with no next ending it): a section whose name is not empty: the
    /// counter above 0x1F -&gt; ReportAssertionFailure("surfacetype &lt; SURFACE_TYPE_MAX" 00B6F968, 00B6F990, 0x41) and
    /// on; SoundWalking (00B6F958) then SoundRunning (00B6F948) through IniGetString(default "" 00BDA908, 0x80 bytes), a
    /// nonempty one DuplicateCString'd into 00BDAC84 / 00BDAD04 at the counter; the counter + 1 for every section. A list
    /// with sections ending at a count of 0x20 skips the second assert; otherwise ReportAssertionFailure("surfacetype ==
    /// SURFACE_TYPE_MAX" 00B6F920, 00B6F990, 0x50). The document deleted (vt+0(1), 00441220), ReleaseResolvedFile. The
    /// caller is the sound init 0043E8D0 (and its reloads 0043E9A0 / 0043EB90), after 0043FE30("sounds.ini"): the audio
    /// engine (0043E8D0).</summary>
    public static void Load(IEnbFileFactory files)
    {
        Array.Clear(Running);
        Array.Clear(Walking);
        IEnbFileClass? file = files.GetFile("footsteps.ini");
        int surface = 0;
        using var ini = new EnbIniClass();
        ini.LoadFromFile(file);
        Span<byte> value = stackalloc byte[0x80];
        var node = ini.FirstSection;
        bool full = false;
        if (node is { } section)
        {
            do
            {
                var name = section.Name;
                if (name.Length > 0 && name[0] != 0)
                {
                    if (surface > 0x1F)
                        EnbRetailReport.ReportAssertionFailure(0x00B6F968, 0x00B6F990, 0x41);
                    ini.GetString(name, "SoundWalking"u8, ""u8, value);
                    if (value[0] != 0) StoreWalking(surface, Duplicate(value));
                    ini.GetString(name, "SoundRunning"u8, ""u8, value);
                    if (value[0] != 0) StoreRunning(surface, Duplicate(value));
                }
                node = section.Next;
                surface++;
                if (node is not { } next) break;
                section = next;
            } while (true);
            full = surface == 0x20;
        }
        if (!full)
            EnbRetailReport.ReportAssertionFailure(0x00B6F920, 0x00B6F990, 0x50);
        if (file is not null) files.ReturnFile(file);
    }

    // DuplicateCString 009D05B0 of the 0x80-byte buffer: the text up to and with its 0.
    private static byte[] Duplicate(ReadOnlySpan<byte> value) => EnbNlpCrt.Duplicate(value);

    // (&00BDAC84)[i]: the walking table is followed in memory by the running one (00BDAC84 + 0x80 = 00BDAD04), so the
    // asserted stores past entry 0x1F land in 00BDAD04 as in retail.
    private static void StoreWalking(int surface, byte[] name)
    {
        if (surface < 0x20) Walking[surface] = name;
        else StoreRunning(surface - 0x20, name);
    }

    // (&00BDAD04)[i]: past entry 0x1F retail writes the dwords after the table (00BDAD84..00BDADBC: RunningTail; only
    // after the 0x41 assert, with more than 32 sections; the installed footsteps.ini has 32). From 0x2F (00BDADC0, the
    // asset manager pointer) the array's range check stands.
    private static void StoreRunning(int surface, byte[] name)
    {
        if (surface < 0x20) Running[surface] = name;
        else RunningTail[surface - 0x20] = name;
    }

    private static void Play(byte[]?[] table, int surface, in EnbMatrix3D transform)
    {
        if (surface < 0 || surface >= 0x20) surface = 0;
        if (table[surface] is null) surface = 0;
        byte[]? name = table[surface];
        if (name is not null)
            EnbRslSoundSystem.Create(name, transform, 2, 1.0f);
    }
}
