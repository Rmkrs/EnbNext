using EnbNext.RetailMath;

namespace EnbNext.Engine;

/// <summary>What was said last (0x70 bytes; 0067D430..0067DC50): a ring of messages with their kinds, from which a window that is opened gets its lines, and which window shows which kind. The panel has one; the messages
/// are on the retail heap. Type: +0x70.</summary>
public sealed unsafe class EnbChatLog
{
    /// <summary>How many kinds of message there are.</summary>
    public const int Kinds = 0x18;

    private struct Entry
    {
        public int Kind;
        public EnbHeapString Text;
    }

    /// <summary>+0x00: how many windows of lines there are.</summary>
    public int Windows00 { get; private set; }
    /// <summary>+0x04: the messages it has room for.</summary>
    private readonly uint _room04;
    /// <summary>+0x08: the messages that came.</summary>
    private uint _count08;
    /// <summary>+0x0C.</summary>
    private Entry* _entries0C;
    /// <summary>+0x10: the window of each kind; -1 until <see cref="SetWindows"/>.</summary>
    private readonly int[] _window10 = new int[Kinds];

    private readonly EnbOptionsManager _options;

    /// <summary>0067D430(room) (RET 4), and the options of the player (g_OptionsManager 00BE8B38 in retail). A room of 0 counts as 1 in retail but has no block; the port gives it one.</summary>
    public EnbChatLog(uint room, EnbOptionsManager options)
    {
        _options = options;
        _room04 = Math.Max(room, 1);
        Array.Fill(_window10, -1);
        _entries0C = (Entry*)EnbRetailHeap.AllocateMemory(checked(_room04 * (uint)sizeof(Entry)));
        for (uint i = 0; i < _room04; i++)
        {
            _entries0C[i].Kind = 0;
            _entries0C[i].Text.Allocator = 0;
            _entries0C[i].Text.Construct();
        }
    }

    /// <summary>0067D610.</summary>
    public void Destruct()
    {
        if (_entries0C == null) return;
        for (uint i = 0; i < _room04; i++) _entries0C[i].Text.Destruct();
        EnbRetailHeap.FreeMemory(_entries0C);
        _entries0C = null;
    }

    /// <summary>0067D660(windows) (RET 4; raw): with more windows the kinds are parted: the messages of the game to the second, those of a fight to the third, and the last kind to the fourth.</summary>
    public void SetWindows(int windows)
    {
        Windows00 = windows;
        int last = windows - 1;
        for (int kind = 0; kind < Kinds; kind++)
        {
            int window = kind switch
            {
                0 or 1 or 5 or 6 or 0x14 or 0x16 => 1,
                0x11 or 0x12 or 0x13 or 0x15 => 2,
                0x17 => 3,
                _ => 0,
            };
            _window10[kind] = Math.Min(window, last);
        }
    }

    /// <summary>AddChatMessageToRingBuffer 0067D780(kind, text) (RET 8): in the place of the oldest one when it is full.</summary>
    public void Add(int kind, ref readonly EnbHeapString text)
    {
        var entry = _entries0C + _count08++ % _room04;
        entry->Kind = kind;
        entry->Text.Assign(in text);
    }

    /// <summary>0067D980(i, window) (RET 8): a message from the oldest, with its kind and its window; empty, with -1, when there are not so many.</summary>
    public ref readonly EnbHeapString FromOldest(uint i, out int kind, out int window)
    {
        if (i < Math.Min(_room04, _count08)) return ref At(_count08 >= _room04 ? i + (_count08 - _room04) : i, out kind, out window);
        return ref None(out kind, out window);
    }

    /// <summary>0067DA60(i, window) (RET 8): the same from the newest.</summary>
    public ref readonly EnbHeapString FromNewest(uint i, out int kind, out int window)
    {
        if (i < Math.Min(_room04, _count08)) return ref At(_count08 - i - 1, out kind, out window);
        return ref None(out kind, out window);
    }

    private ref readonly EnbHeapString At(uint number, out int kind, out int window)
    {
        var entry = _entries0C + number % _room04;
        kind = entry->Kind;
        window = GetWindow(kind);
        return ref entry->Text;
    }

    // 00BE6068 and 00BE6050: an entry without a text.
    private static readonly EnbHeapString* s_none = (EnbHeapString*)System.Runtime.CompilerServices.RuntimeHelpers.AllocateTypeAssociatedMemory(typeof(EnbChatLog), sizeof(EnbHeapString));

    private static ref readonly EnbHeapString None(out int kind, out int window)
    {
        kind = 0;
        window = -1;
        return ref *s_none;
    }

    /// <summary>0067DB40(kind) (RET 4): the window of a kind; -1 when the player has switched it off. A kind that is not one of them has no window: the number that is given for it makes the caller report it.</summary>
    public int GetWindow(int kind)
    {
        if (IsOff(kind)) return -1;
        return (uint)kind < Kinds ? _window10[kind] : int.MaxValue;
    }

    /// <summary>The player has switched that kind off (in 0067DB40; Next's chat asks it too).</summary>
    public bool IsOff(int kind)
    {
        // The options are found by their names without the 0.
        var option = kind switch
        {
            0 => "Chat_Status_IC"u8, // 00B82EB0
            2 => "Channel_Broadcast"u8, // 00B7C70C
            3 => "Chat_Tell"u8, // 00B82EDC
            4 => "Channel_Group"u8, // 00B7C6C4
            5 => "Chat_NPC"u8, // 00B82ED0
            6 => "Chat_Tips"u8, // 00B82EC4
            7 => "Channel_Local"u8, // 00B7C6F4
            8 => "Channel_Guild"u8, // 00B7C6DC
            0x11 => "Chat_Errors_IC"u8, // 00B82E8C
            0x15 => "Chat_Warnings"u8, // 00B82EA0
            0x16 => "Chat_Attention"u8, // 00B82E78
            _ => default,
        };
        return !option.IsEmpty && !_options.GetBoolean(option);
    }
}
