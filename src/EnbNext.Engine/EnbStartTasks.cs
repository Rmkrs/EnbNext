using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Who plays a film over the whole window (retail: Bink, 00A161B0..00A162D0). The host has it.</summary>
public interface IEnbFilmPlayer
{
    /// <summary>00A161B0: from its start; a film that cannot be played is over at once.</summary>
    void Open(string name);
    /// <summary>00A162D0: none is played, or it is at its end.</summary>
    bool IsOver { get; }
    /// <summary>00A16250: the next picture, when its time has come.</summary>
    void Step();
    /// <summary>00A16280: the picture, between the begin and the end of a frame.</summary>
    void Draw();
    /// <summary>00A16220.</summary>
    void Close();
}

/// <summary>The task of the films before the login (0x38 bytes, vtable 00B04280; 0076BF40..0076C5EF): one after the other. After three seconds a key ends the one that is played.</summary>
public sealed class EnbFilmTask(IEnbFilmPlayer player) : EnbKernelTask
{
    /// <summary>00B6FFD4.</summary>
    public const string First = "..//data//client//mixfiles//eb_sizzle.bik";
    private const uint File = 0x00B9C7F0, NoName = 0x00B9C7E0;

    // +0x10: the films; +0x2C: which of them; +0x30: when its first picture came; +0x34: that is still to come.
    private readonly List<string> _films10 = [];
    private int _film2C;
    private uint _since30;
    private bool _first34 = true;

    /// <summary>0076C2C0(name) (RET 4): one more. Without a name: reported (line 0x57).</summary>
    public void Add(string? name)
    {
        if (name is null) EnbRetailReport.ReportFailIfTriggered(NoName, File, 0x57);
        else _films10.Add(name);
    }

    /// <summary>vt+0x28 0076C140.</summary>
    public override bool ComeToFront()
    {
        if (_film2C < _films10.Count) Open();
        return true;
    }

    private void Open()
    {
        _first34 = true;
        player.Open(_films10[_film2C]);
    }

    /// <summary>vt+0x2C 0076C1C0: behind the last one.</summary>
    public override bool LeaveFront() => player.IsOver && _film2C == _films10.Count;

    /// <summary>vt+0x30 0076C430: is one over the next comes, and behind the last one the task goes.</summary>
    public override void Run()
    {
        if (!player.IsOver) return;
        if (++_film2C >= _films10.Count)
        {
            Kernel04?.Remove(this);
            return;
        }

        player.Close();
        Open();
    }

    /// <summary>vt+0x34 0076C200: at once while there are pictures, else twice a second.</summary>
    public override int Interval => Kernel04 is { Draws0D: true, DeviceReady0E: true } ? 0 : 500;

    /// <summary>vt+0x38 0076C4D0 (raw): the keys that wait; one that is pressed ends the film, not in its first three seconds.</summary>
    public override void BeforeRun()
    {
        while (EnbInputHandlers.PeekEvent(out var e))
        {
            EnbInputHandlers.GetEvent(out e);
            if (e.Key == 0 || (e.Flags & 0x1000) != 0 || _first34 || EnbTimerOrigin.GetMilliseconds() - _since30 < 3000) continue;
            player.Close();
            Kernel04?.Remove(this);
        }
    }

    /// <summary>vt+0x3C 0076C230.</summary>
    public override void Render()
    {
        if (player.IsOver || Kernel04 is not { Draws0D: true }) return;
        if (_first34)
        {
            _since30 = EnbTimerOrigin.GetMilliseconds();
            _first34 = false;
        }

        player.Step();
        EnbWW3D.BeginRender(true, true, Vector3.Zero, null);
        player.Draw();
        EnbWW3D.EndRender(true);
    }

    /// <summary>0076C030: what plays them ends with it (00A162A0).</summary>
    public override void Destroy() => player.Close();

    /// <summary>vt+0x44 0076BFE0.</summary>
    public override bool IsKernels => true;
}

/// <summary>The task between the films and the login (0x10 bytes, vtable 00B04228; 0076BC50..0076BF0F). Once it was a menu whose key C began the login; its turn presses that key by itself, also behind the films, so the login is made while the first one plays, has its turns behind them and comes to the front when they are over; and the menu goes. Left out: its key Q, which nothing presses, and the login's mode
/// 9 for a client that is not registered (EA's registration).</summary>
public sealed class EnbMenuTask(Func<EnbKernelTask> makeLogin) : EnbKernelTask
{
    // +0xC. A login that cannot be made is tried again in the next turn.
    private bool _yields0C;

    /// <summary>vt+0x28 0076BD10.</summary>
    public override bool ComeToFront() => true;

    /// <summary>vt+0x2C 0076BD30.</summary>
    public override bool LeaveFront() => _yields0C;

    /// <summary>vt+0x30 0076BD70 and 0076BDB0, in its order.</summary>
    public override void Run()
    {
        if (Kernel04 is not { } kernel) return;
        _yields0C = true;
        var login = makeLogin();
        kernel.Add(login);
        kernel.BringToFront(login);
        kernel.Remove(this);
    }

    /// <summary>vt+0x34 0076BCA0.</summary>
    public override int Interval => 0;

    /// <summary>vt+0x44 0076BC80.</summary>
    public override bool IsKernels => true;
}
