using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The game's process-wide random generators. All the calls that seed one were looked at (srand 00A28A24, 009CFFD0, 009D0080, 009D0230, 009D03B0). With the time begin only: rand(), at each client
/// (<see cref="EnbClientBase"/>); 00BE3538 (0049FA80, selector.cpp) and 00BE8B34 (007EEF60, the scripted films), whose users are not ported. The others begin with a number of their own, so their row is
/// the same after each start, in retail too: 00BDADC8 and 00BDBB84 here, 00BDB1C0 of the cameras and 00C00720 of the mappers (0x1105), 00BE67E8 of the shakes (the first rand() before the seed), 00C40B10,
/// 00BE6CC8, 00BE6CD0, 00BDB1B8 and 00C1F280 (0, 0), and those a function makes for itself (the decorations of a land from its sector, a line, a particle emitter).</summary>
public static class EnbGameRandom
{
    /// <summary>00BDADC8: the Random2Class the static initializer 00444200 builds with 009D0080(0) (push 0, mov ecx
    /// 00BDADC8). The ship damage effects (00810CF0) pick from it with 009D0180.</summary>
    public static readonly EnbRandom2Class Bdadc8 = new(0);

    /// <summary>00BDBB84: the RandomClass the static initializer 004441E0 builds with 0. The music and the ambient sounds pick from it with 009D0000.</summary>
    public static EnbRandomClass Bdbb84 = new(0);
}
