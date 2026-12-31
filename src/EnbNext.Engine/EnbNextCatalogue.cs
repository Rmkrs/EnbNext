using System.Diagnostics;
using System.Text;
using EnbNext.Net7.Gameplay;
using EnbNext.Net7.LocalData;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using EnbNext.RetailMath;

namespace EnbNext.Engine;

/// <summary>Not in the original client: every item the game knows, for the window of the catalogue on the ported client; retail has none. They are read from the file of the Net-7 launcher whose records the server's items come from (packet 0x25), by the client's own
/// reader of that packet, so an item here is the one the client would have. It is read a few milliseconds in each frame while somebody waits for it, because what an item is and what is said of it is the client's own and belongs to its thread. The earlier client's is
/// EnbItemCatalogue.</summary>
internal sealed unsafe class EnbNextCatalogue(IEnbInterfaceClient? client) : IDisposable
{
    /// <summary>So many items stay made: those of a window full of rows and the one that is shown.</summary>
    internal const int Kept = 64;

    private readonly record struct Entry(uint Id, string Name, int Level, int Category, int Subcategory, int Type, uint Flags, string Words);

    private readonly List<Entry> _entries = [];
    private readonly Dictionary<int, LinkedListNode<(int Index, EnbItemDefinition Item)>> _made = [];
    private readonly LinkedList<(int Index, EnbItemDefinition Item)> _order = [];   // the one that was asked for last first
    private readonly EnbOwnItemFacts _facts = new();
    private readonly StringBuilder _text = new();
    private EnbInventoryData? _nothing;
    private Net7CDataCatalog? _source;
    private byte[] _record = [];
    private int _next;

    /// <summary>All of them are there, in the order of their names, then of their levels.</summary>
    public bool IsReady { get; private set; }

    /// <summary>Why there are none.</summary>
    public string? Error { get; private set; }

    /// <summary>How much of it is read, 0 to 1.</summary>
    public double Part => IsReady ? 1 : _source is { RecordCount: > 0 } source ? (double)_next / source.RecordCount : 0;

    public int Count => IsReady ? _entries.Count : 0;
    public uint Id(int index) => _entries[index].Id;
    public string Name(int index) => _entries[index].Name;
    public int Level(int index) => _entries[index].Level;

    /// <summary>"Beam Weapon"</summary>
    public string Type(int index) => EnbItemInformation.TypeName((uint)_entries[index].Subcategory);

    /// <summary>It is one of that kind of the inventory's filter (<see cref="EnbItemInformation.Filters"/>).</summary>
    public bool Matches(int index, int kind)
    {
        var entry = _entries[index];
        return EnbItemInformation.Matches((uint)entry.Type, entry.Flags, (uint)entry.Category, (uint)entry.Subcategory, kind);
    }

    /// <summary>Its name, its type, what it does or its description has this word, which is in small letters.</summary>
    public bool Says(int index, string word) => _entries[index].Words.Contains(word, StringComparison.Ordinal);

    /// <summary>The window opens: another installation has other items. Those there are stay when it is the same one.</summary>
    public void Begin()
    {
        Net7CDataCatalog source;
        try { source = Net7LocalDataAssets.CurrentCData; }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or InvalidOperationException)
        {
            Forget();
            Error = "The item catalogue could not be read: " + e.Message;
            return;
        }

        if (ReferenceEquals(source, _source)) return;
        Forget();
        _source = source;
    }

    /// <summary>Once a frame while somebody waits: so long it reads on. True: now they are all there.</summary>
    public bool Step(double milliseconds = 3)
    {
        if (IsReady || _source is not { } source) return false;
        long begun = Stopwatch.GetTimestamp();
        while (_next < source.RecordCount)
        {
            Take(source.RecordIdAt(_next++));
            if (Stopwatch.GetElapsedTime(begun).TotalMilliseconds >= milliseconds) return false;
        }

        _entries.Sort(static (a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase) is var n and not 0 ? n : a.Level.CompareTo(b.Level) is var l and not 0 ? l : a.Id.CompareTo(b.Id));
        (IsReady, _record) = (true, []);
        return true;
    }

    private void Take(uint id)
    {
        if (Make(id, false) is not { } item) return;
        string name = Encoding.Latin1.GetString(item.Name14.Span);
        if (name.AsSpan().Trim().Length > 0)
        {
            _facts.Read(null, item, Nothing, EnbInventoryPeek.NoSlot);
            _text.Clear().Append(name).Append('\n').Append(EnbItemInformation.TypeName((uint)item.Subcategory08));
            foreach (var (special, _, _) in _facts.Specials) _text.Append('\n').Append(special.Text);
            _text.Append('\n').Append(_facts.Description);
            _entries.Add(new(id, name, item.TechLevel48, item.Category04, item.Subcategory08, item.ItemType0C, (uint)item.Flags58, _text.ToString().ToLowerInvariant()));
        }

        item.Destroy();
    }

    // The item as the packet of the server makes it, but not known to the client. None: the record is no item.
    private EnbItemDefinition? Make(uint id, bool withIcon)
    {
        if (_source is not { } source || !source.TryGetRecordLength(id, out int length)) return null;
        if (_record.Length < length) _record = new byte[Math.Max(length, _record.Length * 2)];
        try { if (!source.TryDecodeRecord(id, _record, out length)) return null; }
        catch (InvalidDataException) { return null; }
        fixed (byte* bytes = _record)
        {
            EnbPacketEnvelope envelope = default;
            envelope.Opcode = 0x25;
            envelope.Size = (short)(length + 4);
            envelope.Buffer.ConstructView(bytes, length, 0x400, copy: false);
            var packet = Packets.EnbItemBasePacket.Create(&envelope);
            var self = (Packets.EnbItemBasePacket*)packet;
            var item = new EnbItemDefinition(self->ItemId, self->Field14, self->Field18, self->Info, self->Field58, withIcon ? self->Field5A : -1, self->ItemType, self->Field5C, self->Field50, self->Field54, self->Field60, self->Field64,
                in self->Name, in self->Text30, in self->Text40);
            packet->Vt->ScalarDeletingDestructor(packet, 1);
            return item;
        }
    }

    /// <summary>The item, which this keeps; it stays as long as no more than <see cref="Kept"/> others were asked for.</summary>
    public EnbItemDefinition? Item(int index)
    {
        if (_made.TryGetValue(index, out var there))
        {
            _order.Remove(there);
            _order.AddFirst(there);
            return there.Value.Item;
        }

        if (Make(_entries[index].Id, true) is not { } item) return null;
        _made[index] = _order.AddFirst((index, item));
        if (_order.Count > Kept)
        {
            var last = _order.Last!;
            _order.RemoveLast();
            _made.Remove(last.Value.Index);
            last.Value.Item.Destroy();
        }

        return item;
    }

    /// <summary>What there is to say of an item of its kind: no quality and no structure, which only one in a slot has.</summary>
    public EnbOwnItemFacts Read(EnbItemDefinition item, EnbOwnItemFacts into) => into.Read(client, item, Nothing, EnbInventoryPeek.NoSlot);

    /// <summary>The list an item of the catalogue does not lie in, for a card: its slot is <see cref="EnbInventoryPeek.NoSlot"/>.</summary>
    public EnbInventoryData Nothing => _nothing ??= new(EnbInventoryKind.Cargo, null);

    private void Forget()
    {
        foreach (var (_, item) in _order) item.Destroy();
        _order.Clear();
        _made.Clear();
        _entries.Clear();
        (_source, _next, IsReady, Error) = (null, 0, false, null);
    }

    public void Dispose()
    {
        Forget();
        _nothing?.ReleaseRef();
        _nothing = null;
    }
}
