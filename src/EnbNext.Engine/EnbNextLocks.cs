using System.Buffers.Binary;

namespace EnbNext.Engine;

public unsafe partial class EnbSClient
{
    /// <summary>Not in the original client: the slots of the hold and the vault that the player has locked; only with the Modern UI, which shows them.</summary>
    public EnbNextLocks? OwnLocks { get; internal set; }
}

/// <summary>A slot that is locked, by its inventory and its number, with the kind of item it is locked for.</summary>
public readonly record struct EnbLockedSlot(int Inventory, int Slot, int Item);

/// <summary>Not in the original client: what each character of the player has locked, by its number.</summary>
public sealed class EnbLockBook
{
    public Dictionary<uint, List<EnbLockedSlot>> Characters { get; private set; } = [];

    /// <summary>Something of it is another: it is to be kept.</summary>
    public Action? Changed { get; set; }

    public void Load(Dictionary<uint, List<EnbLockedSlot>> characters) => Characters = characters;

    public List<EnbLockedSlot>? Of(uint character, bool create = false)
    {
        if (!Characters.TryGetValue(character, out var list) && create) Characters.Add(character, list = []);
        return list;
    }
}

/// <summary>Not in the original client: slots of the hold and the vault that the player has locked against his own clicks. A lock belongs to the kind of item that lies there: with another one in the slot, or none, it holds no more and is forgotten. Asked where a move begins, where a packet of a move is made, and where the server is asked to sort.
/// What the server does of itself it cannot stop.</summary>
public sealed unsafe class EnbNextLocks(IEnbInterfaceClient client, EnbLockBook book)
{
    private const int Hold = 1, Vault = 3, Notice = 0x11;

    /// <summary>Only what lies there can be locked.</summary>
    internal static bool CanBe(int inventory) => inventory is Hold or Vault;

    // As the server means the number, and so in the file: the client keeps its bytes turned.
    private List<EnbLockedSlot>? Own(bool create = false) => book.Of(BinaryPrimitives.ReverseEndianness((uint)client.AvatarId12E8), create);

    // null: the client has no such window.
    private EnbInventoryData? DataOf(int inventory)
        => (client.PlayerWindows1284 as EnbPlayerWindows) is { } windows ? (inventory == Hold ? (EnbInventoryWindow?)windows.Cargo9C : windows.VaultA0)?.Data98 as EnbInventoryData : null;

    private int? ItemIn(int inventory, int slot) => DataOf(inventory)?.Items54.GetItemId(slot);

    // The server has told of that slot, and it holds something else or nothing. One it has not told of yet looks like an empty one, and is left alone.
    private bool IsGone(in EnbLockedSlot its)
        => DataOf(its.Inventory) is { } data && data.Items54.GetItemId(its.Slot) is var now && data.Items54.State80 != EnbPeekState.None && now != -2 && now != its.Item;

    public bool IsLocked(int inventory, int slot, int item)
    {
        if (Own() is not { Count: > 0 } own) return false;
        for (int i = 0; i < own.Count; i++) if (own[i] == new EnbLockedSlot(inventory, slot, item)) return true;
        return false;
    }

    public bool IsLocked(int inventory, int slot) => CanBe(inventory) && Own() is { Count: > 0 } && ItemIn(inventory, slot) is { } item && IsLocked(inventory, slot, item);

    /// <summary>One of its slots is.</summary>
    public bool HasAny(int inventory)
    {
        if (Own() is not { Count: > 0 } own) return false;
        for (int i = 0; i < own.Count; i++) if (own[i].Inventory == inventory && ItemIn(inventory, own[i].Slot) == own[i].Item) return true;
        return false;
    }

    /// <summary>Locks the slot for what lies in it, or no longer.</summary>
    public void Toggle(int inventory, int slot)
    {
        if (!CanBe(inventory) || ItemIn(inventory, slot) is not { } its || its <= 0) return;
        var own = Own(true)!;
        bool was = own.Remove(new(inventory, slot, its));
        own.RemoveAll(l => l.Inventory == inventory && l.Slot == slot);
        if (!was) own.Add(new(inventory, slot, its));
        book.Changed?.Invoke();
    }

    /// <summary>A move out of that slot or into that one is not to be.</summary>
    public bool Stops(int from, int fromSlot, int to, int toSlot) => IsLocked(from, fromSlot) || IsLocked(to, toSlot);

    /// <summary>The same, and the player is told.</summary>
    public bool Refuses(int from, int fromSlot, int to, int toSlot)
    {
        if (!Stops(from, fromSlot, to, toSlot)) return false;
        Say("That slot is locked. Right-click the item to unlock it.\0"u8);
        return true;
    }

    /// <summary>The server is not to sort that inventory, and the player is told.</summary>
    public bool RefusesToSort(int inventory)
    {
        if (!HasAny(inventory)) return false;
        Say("Not sorted: a slot is locked.\0"u8);
        return true;
    }

    private void Say(ReadOnlySpan<byte> text)
    {
        fixed (byte* line = text) client.AddChatMessage(Notice, line, false);
    }

    /// <summary>Once a frame: a lock whose item is gone is forgotten; not before the server has told of its slot, however late that is.</summary>
    internal void Step(bool loading)
    {
        if (loading || Own() is not { Count: > 0 } own) return;
        bool gone = false;
        for (int i = own.Count - 1; i >= 0; i--)
        {
            if (!IsGone(own[i])) continue;
            own.RemoveAt(i);
            gone = true;
        }

        if (!gone) return;
        book.Changed?.Invoke();
    }
}
