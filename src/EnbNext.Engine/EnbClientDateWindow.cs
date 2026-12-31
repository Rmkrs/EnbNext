using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The function-static object 00BE8E68 that 008190D0 returns (0xC: +0 vtable 00B08100, +4 a time_t, +8 a
/// byte "not decided yet", +9 the decision). 00783B50 asks it (00819280) which head object of the avatar to show.</summary>
public sealed class EnbClientDateWindow
{
    /// <summary>+4: the time 008191E0 hands gmtime 00A2A68F; 008190D0 writes 0, <see cref="SetTime"/> the day of the server.</summary>
    public int Time;
    /// <summary>+8: 1 until 00819280 decides.</summary>
    public byte Undecided;
    /// <summary>+9: the decision 00819280 keeps.</summary>
    public byte Decision;

    /// <summary>The 008190D0 construction: +4 = 0, +8 = 1, +9 = 0 (the vtable 00B08100; atexit 00819170 puts it back).</summary>
    public EnbClientDateWindow()
    {
        Time = 0;
        Undecided = 1;
        Decision = 0;
    }

    /// <summary>00BE8E60 bit 1: the guard of the function-static object.</summary>
    private static EnbClientDateWindow? _instance;

    /// <summary>008190D0: guard bit 1 of 00BE8E60 clear -&gt; the bit set and the object 00BE8E68 built (<see
    /// cref="EnbClientDateWindow"/>); returns 00BE8E68.</summary>
    public static EnbClientDateWindow Instance() => _instance ??= new EnbClientDateWindow();

    /// <summary>008191B0(time) (thiscall RET 4), from the login task when a session begins (00769E70): below 0 it is 0; decided anew.</summary>
    public void SetTime(int time)
    {
        Time = Math.Max(time, 0);
        Undecided = 1;
    }

    /// <summary>00819280 (thiscall): +8 set -&gt; +9 = 00410456 -&gt; 008191E0(10, 30, 17, 11, 3, 17) and +8 = 0;
    /// returns +9.</summary>
    public bool Decide()
    {
        if (Undecided != 0)
        {
            Decision = (byte)(Within(10, 30, 17, 11, 3, 17) ? 1 : 0);
            Undecided = 0;
        }
        return Decision != 0;
    }

    /// <summary>008191E0(month0, day0, hour0, month1, day1, hour1) (thiscall RET 0x18): gmtime 00A2A68F(+4) (null for
    /// a negative time) null -&gt; ReportFailIfTriggered(00BA7E9C, 00BA7EA4, 0x21) and false. Else m = tm_mon + 1, d
    /// = tm_mday, h = tm_hour: m below month0 or above month1 -&gt; false; m == month0 with d below day0, or d ==
    /// day0 with h below hour0 -&gt; false; m == month1 with d above day1, or d == day1 with h above hour1 -&gt;
    /// false; else true.</summary>
    public bool Within(int month0, int day0, int hour0, int month1, int day1, int hour1)
    {
        if (Time < 0)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00BA7E9C, 0x00BA7EA4, 0x21);
            return false;
        }
        var t = DateTimeOffset.FromUnixTimeSeconds(Time).UtcDateTime;
        int m = t.Month, d = t.Day, h = t.Hour;
        if (m < month0) return false;
        if (m > month1) return false;
        if (m == month0)
        {
            if (d < day0) return false;
            if (d == day0 && h < hour0) return false;
        }
        if (m == month1)
        {
            if (d > day1) return false;
            if (d == day1 && h > hour1) return false;
        }
        return true;
    }
}
