using EnbNext.Engine.Packets;

namespace EnbNext.Engine;

// The windows of a station: of its terminals, of the talk, and in which looks are bought.
public unsafe partial class EnbStationView
{
    /// <summary>+0x5C: what the window that is open was opened with, -1 for none.</summary>
    public int Command5C { get; private set; } = -1;

    /// <summary>+0x64: the window that is open, counted; one of those below.</summary>
    public EnbInterfaceWindow? Window64 { get; private set; }

    /// <summary>+0x184 to +0x18C: the terminals for ore, for the analysis and where things are made; +0x190 the talk, +0x194 the jobs, +0x198 the page of the browser, +0x19C and +0x1A0 the looks of the player and of the ship. Counted.</summary>
    public EnbRefineryWindow? Refinery184 { get; private set; }
    public EnbAnalyzeWindow? Analyze188 { get; private set; }
    public EnbManufacturingWindow? Manufacturing18C { get; private set; }
    public EnbTalkWindow? Talk190 { get; private set; }
    public EnbJobWindow? Jobs194 { get; private set; }
    public EnbStationNewsWindow? Web198 { get; private set; }
    public EnbAvatarPurchaseInterface? AvatarLooks19C { get; private set; }
    public EnbShipPurchaseInterface? ShipLooks1A0 { get; private set; }

    /// <summary>+0x1B0: the window that is open closes with the next frame.</summary>
    private bool _closes1B0;

    IEnbServerJobs? IEnbServerStation.Jobs194 => Jobs194;
    IEnbServerAvatarLooks? IEnbServerStation.AvatarLooks19C => AvatarLooks19C;
    IEnbServerShipLooks? IEnbServerStation.ShipLooks1A0 => ShipLooks1A0;

    /// <summary>0069CBE0 (raw): not while it is about to close.</summary>
    public bool HasWindow => !_closes1B0 && Window64 is { Open7C: true };

    /// <summary>0069CC10 (raw).</summary>
    public bool HasTerminal => Refinery184 is { Open7C: true } || Analyze188 is { Open7C: true } || Manufacturing18C is { Open7C: true } || Jobs194 is { Open7C: true } || Web198 is { Open7C: true } || AvatarLooks19C is { Open7C: true }
        || ShipLooks1A0 is { Open7C: true };

    /// <summary>0069CCD0 (raw).</summary>
    public bool HasPanel => Trade1A4 is { Open7C: true } || Talk190 is { } talk && (talk.Open7C || talk.Other160 is not null) || HasTerminal;

    /// <summary>0069F440: the window that is open closes with the next frame.</summary>
    public void AskToLeave() => _closes1B0 = true;

    /// <summary>CloseCurrentStarbaseInterface 0069CDE0 (raw): the window that is open leaves the view and all eight go; the talk of the sclient is the one in space again (0074C9D0), the room comes back, and with it the player's windows work (00695FE0).</summary>
    public void CloseWindow()
    {
        _closes1B0 = false;
        if (Window64 is not { } window) return;
        window.SetView(null, false);
        LetWindow();
        Command5C = -1;
        LetTerminals();
        _sclient.ShowTalk(null);
        if (Shown60 is not { } room) return;
        room.Return();
        (_sclient.Player1284 as EnbPlayerWindows)?.SetWorks(true);
    }

    private void LetWindow()
    {
        Window64?.Release();
        Window64 = null;
    }

    // In 0069CDE0 and 0069C0D0: whichever is open, all eight go.
    private void LetTerminals()
    {
        Refinery184?.Release();
        Refinery184 = null;
        Analyze188?.Release();
        Analyze188 = null;
        Manufacturing18C?.Release();
        Manufacturing18C = null;
        Talk190?.Release();
        Talk190 = null;
        Jobs194?.Release();
        Jobs194 = null;
        Web198?.Release();
        Web198 = null;
        AvatarLooks19C?.Release();
        AvatarLooks19C = null;
        ShipLooks1A0?.Release();
        ShipLooks1A0 = null;
    }
}
