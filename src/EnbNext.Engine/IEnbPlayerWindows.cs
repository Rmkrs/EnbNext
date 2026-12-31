namespace EnbNext.Engine;

/// <summary>The player's windows (the sclient's +0x1284, 0xC0 bytes; pdaint.cpp) as the windows in it and beside it use them. Their numbers: 0 the hold (+0x9C), 1 the equipment (+0x98), 2 the character (+0xA4), 3 the vault (+0xA0),
/// 4 the map (+0xA8): <see cref="EnbPlayerWindows"/>.</summary>
public interface IEnbPlayerWindows
{
    /// <summary>00695D70(window) (thunk 004022C0, RET 4): opened, or closed when it is open.</summary>
    void Toggle(int window);
    /// <summary>00695780(window) (RET 4): opened, the others closed; false when it is open already, or while the bridge moves.</summary>
    bool Open(int window);
    /// <summary>00695A00(window, the bridge too) (RET 8): closed, and only that; with the second one the bridge turns home (0053C670(0)).</summary>
    void Close(int window, bool bridge);
    /// <summary>00695DC0(on) (RET 4): the hold is open and a press chooses its slots, or it is closed.</summary>
    void ChooseInHold(bool on);
    /// <summary>00695680: the hold; 00695630: the hold while it is open. (Counted for the caller in retail.)</summary>
    EnbInventoryWindow? Hold { get; }
    EnbInventoryWindow? OpenHold => Hold is { Open7C: true } hold ? hold : null;
    /// <summary>00695CE0: one of the five is open, or the one that was opened last is kept (+0xB0).</summary>
    bool IsAnyOpen { get; }
    /// <summary>+0xA8: the map, for the radar (007C8DB0 of it, in the frame 00742B60).</summary>
    EnbStarMapWindow? StarMapA8 => null;
}
