using EnbNext.Engine;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>What a test adds to the ported client of <see cref="EnbPortedClientRunTests"/>: a class of its own over this one, in a file of its own, and
/// one line in <see cref="All"/>. Each method is a place in the frame of SClientRunFrame 00742B60, in the order they stand here. A part makes in <see
/// cref="Begin"/> what the program makes when the client starts, and lets all of it go in <see cref="End"/>.</summary>
internal abstract class EnbPortedClientPart
{
    /// <summary>The parts of every run, in the order they are begun; they end the other way round.</summary>
    public static readonly Func<EnbPortedClientPart>[] All =
    [
        static () => new EnbPortedClientSimulationPart(),
        static () => new EnbPortedClientSoundPart(),
    ];

    public virtual void Begin(EnbPortedClientWorld client) { }

    /// <summary>00742BA5: the connection is lost: a sound, a dialog, a line in the chat.</summary>
    public virtual void ConnectionLost(EnbPortedClientWorld client) { }
    /// <summary>00742D2E: the player's own data (+0x12C0 vt+0x20), before the objects' vt+0x1C.</summary>
    public virtual void OwnData(EnbPortedClientWorld client) { }
    /// <summary>00742DC0: the mouse and the keys, once the frame has its time.</summary>
    public virtual void Input(EnbPortedClientWorld client) { }
    /// <summary>00742F28: 0075B320, behind the packets.</summary>
    public virtual void AfterPackets(EnbPortedClientWorld client) { }
    /// <summary>The rest of SClientProcessAI 00744260, behind its walk of the objects.</summary>
    public virtual void AfterObjects(EnbPortedClientWorld client) { }
    /// <summary>00742F48: the active view's vt+0x14, the avatar's window and the view's own work.</summary>
    public virtual void View(EnbPortedClientWorld client) { }
    /// <summary>00742FB3: the dialogs that wait for an answer, then the films.</summary>
    public virtual void Dialogs(EnbPortedClientWorld client) { }
    /// <summary>The picture of the frame, which the caller of 00742B60 draws behind it.</summary>
    public virtual void Render(EnbPortedClientWorld client) { }

    /// <summary>The handoff to another sector (00745750), behind the end of the game objects.</summary>
    public virtual void SectorLeft(EnbPortedClientWorld client) { }
    public virtual void End(EnbPortedClientWorld client) { }
}

/// <summary>The client of the test: the sclient.</summary>
internal sealed unsafe class EnbPortedClientWorld : EnbSClient
{
    public readonly EnbPortedClientPart[] Parts = [.. EnbPortedClientPart.All.Select(static make => make())];
    public bool Lost;
    public int Starts;
    /// <summary>Whoever runs the client goes to the next server.</summary>
    public Action? OnHandoff;
    /// <summary>What the other threads do during a frame: before it (0), between its look at the connection and its packets (1), behind its packets (2) and behind it (3).</summary>
    public Action<int>? Meanwhile;

    /// <summary>SClientRunFrame 00742B60, with what the parts add at their places.</summary>
    public void RunFrame(uint time)
    {
        Meanwhile?.Invoke(0);
        foreach (var part in Parts) part.OwnData(this);
        if (base.RunFrame(time, true) == FrameResult.NextSector) Handoff();
        Meanwhile?.Invoke(3);
        foreach (var part in Parts) part.Render(this);
    }

    protected override void AskAboutLostConnection()
    {
        foreach (var part in Parts) part.ConnectionLost(this);
        Lost = true;
    }

    protected override void ProcessInput()
    {
        Meanwhile?.Invoke(1);
        foreach (var part in Parts) part.Input(this);
    }

    protected override void ProcessTalk()
    {
        Meanwhile?.Invoke(2);
        foreach (var part in Parts) part.AfterPackets(this);
    }

    protected override void UpdateStation()
    {
        foreach (var part in Parts) part.AfterObjects(this);
        foreach (var part in Parts) part.View(this);
    }

    protected override void ProcessDialogs()
    {
        foreach (var part in Parts) part.Dialogs(this);
    }

    public void Handoff()
    {
        foreach (var part in Parts) part.SectorLeft(this);
        OnHandoff!();
    }

    /// <summary>There is no main view, which the sclient would report.</summary>
    public override void PrepareMainViewForStart()
    {
        IsLoading = false;
        Starts++;
    }

    /// <summary>How many effects there are, and how many there have been.</summary>
    public int EffectCount => Effects.Count;
    public int EffectsMade;

    private sealed class Eye : EnbRenderObjClass
    {
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override int GetClassId() => 8;
    }

    private readonly Eye _eye = new();
    private readonly EnbSimpleSceneClass _scene = new();

    public override void AddEffect(EnbEffectBase effect)
    {
        EffectsMade++;
        base.AddEffect(effect);
        effect.SetScene(_scene);
        effect.SetCamera(_eye);
    }

    public override void Destroy()
    {
        base.Destroy();
        _eye.ReleaseRef();
    }

    /// <summary>The effects that are marked for their end go, or all.</summary>
    public void EndEffects(bool all)
    {
        for (var node = Effects.Head.Next; node is { Record: { } effect };)
        {
            var next = node.Next;
            if (all || (effect.Flags & 4) != 0)
            {
                Effects.Take(node);
                EnbEffectBase.End(effect);
            }
            node = next;
        }
    }
}
