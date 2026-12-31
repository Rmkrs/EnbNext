using System.Runtime.InteropServices;

namespace EnbNext.App;

/// <summary>How loud a film of the start is. The installed codec plays its sound in a process of its own, which Windows' list of volumes has apart from EnbNext: that one takes the level and the mute the player has given EnbNext there, before its first sound and
/// for as long as the film runs, so the two sliders stand at the same place. The music's level of the game's options is not in it: that is the codec's own volume.</summary> <param name="program">EnbNext's own level (0 to 1) and mute in Windows; null: not known,
/// and it is full.</param> <param name="quiet">The player wants no sound now: another window is in front.</param>
internal sealed class NextFilmVolume(Func<(float Level, bool Muted)?> program, Func<bool> quiet, Func<long> milliseconds)
{
    // Windows is asked so often and not with each picture.
    private const int Pace = 50;
    private long? _next;
    private (float Level, bool Muted) _program = (1f, false);

    internal const int Full = 0x8000;

    /// <summary>For the codec's process: its level in Windows, of 0x8000, and whether it is silent.</summary>
    public (int Level, bool Muted) Now()
    {
        long now = milliseconds();
        if (_next is not { } next || now >= next)
        {
            _next = now + Pace;
            _program = program() ?? _program;
        }

        return ((int)Math.Round(Full * Math.Clamp((double)_program.Level, 0, 1)), _program.Muted || quiet());
    }

    /// <summary>What Windows has for this process; its session is looked up with the first question. It has one of its own as soon as the game's sound has begun, which is before the first film.</summary>
    public static unsafe Func<(float Level, bool Muted)?> OfThisProgram()
    {
        nint volume = 0;
        bool tried = false;
        return () =>
        {
            if (!OperatingSystem.IsWindows()) return null;
            if (!tried)
            {
                tried = true;
                volume = Find();
            }

            if (volume == 0) return null;
            float level;
            int muted;
            void** calls = *(void***)volume;
            return ((delegate* unmanaged<nint, float*, int>)calls[4])(volume, &level) >= 0 && ((delegate* unmanaged<nint, int*, int>)calls[6])(volume, &muted) >= 0 ? (level, muted != 0) : null;
        };
    }

    // ISimpleAudioVolume of this process' session at the device that plays; 0: there is none. It stays to the end of the process, as the session does.
    private static unsafe nint Find()
    {
        Guid type = new("BCDE0395-E52F-467C-8E3D-C4579291692E"), enumerator = new("A95664D2-9614-4F35-A746-DE8DB63617E6"), manager = new("BFA971F1-4D5E-40BB-935E-967039BFBEE4");
        nint devices = 0, device = 0, sessions = 0, volume = 0;
        CoInitializeEx(0, 0); // a thread that has another kind of its own keeps it
        if (CoCreateInstance(&type, 0, 23, &enumerator, &devices) >= 0
            && ((delegate* unmanaged<nint, int, int, nint*, int>)(*(void***)devices)[4])(devices, 0, 0, &device) >= 0
            && ((delegate* unmanaged<nint, Guid*, uint, nint, nint*, int>)(*(void***)device)[3])(device, &manager, 23, 0, &sessions) >= 0)
            ((delegate* unmanaged<nint, Guid*, int, nint*, int>)(*(void***)sessions)[4])(sessions, null, 0, &volume);
        foreach (nint one in (ReadOnlySpan<nint>)[sessions, device, devices])
            if (one != 0) Marshal.Release(one);
        return volume;
    }

    [DllImport("ole32.dll")] private static extern int CoInitializeEx(nint reserved, uint kind);
    [DllImport("ole32.dll")] private static extern unsafe int CoCreateInstance(Guid* type, nint outer, uint context, Guid* face, nint* made);
}
