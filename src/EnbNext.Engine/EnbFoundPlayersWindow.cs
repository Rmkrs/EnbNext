using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Who looks for a group (0x154 bytes, vtable 00AF1D80, model TSI25A; ui_groupfind.cpp 00598DF0..0059A400): eight rows with a name, what he is and his level, sorted by any of the three; a press on a row makes him the target. It
/// belongs to <see cref="EnbGroupFinderWindow"/>, which opens it and asks the server; what comes back (packet 0x53) is only taken while it is open. Not called: 00599B10, 00599B80, 00599D00, 0059A3D0, which stand in line where they
/// are used. Type: +0x154.</summary>
public sealed unsafe class EnbFoundPlayersWindow : EnbChatPanelBase, IEnbServerFound
{
    /// <summary>One of them (0x10 bytes): his name and what he is, C texts on the retail heap; his level; his object. The way back 00599830.</summary>
    internal struct Player
    {
        public byte* Name00, Kind04;
        public int Level08;
        public uint Id0C;
    }

    /// <summary>A pointer to one, as the lists of retail have it.</summary>
    private struct Entry
    {
        public Player* Player;
    }

    /// <summary>00B7FCA4: ui_groupfind.cpp.</summary>
    private const uint File = 0x00B7FCA4;
    private const int Rows = 8;
    internal const int Exit = 1, ByName = 2, ByKind = 3, ByLevel = 4, FirstRowId = 6, SliderId = 0xF;

    private readonly EnbSClient _sclient;
    /// <summary>+0xA0.</summary>
    internal EnbSliderGadget? SliderA0 { get; private set; }
    /// <summary>+0xA4: which of them stands in the first row.</summary>
    internal int FirstA4 { get; private set; }
    /// <summary>+0xA8: by their ids from 1; +0xB8 the rows.</summary>
    private readonly EnbUiButtonGadget?[] _buttonsA8 = new EnbUiButtonGadget?[4];
    private readonly EnbUiButtonGadget?[] _rowsB8 = new EnbUiButtonGadget?[Rows];
    /// <summary>+0xD8: for each row the name, what he is, and the level, counted.</summary>
    private readonly EnbInterfaceTextElementRenderObj?[] _textsD8 = new EnbInterfaceTextElementRenderObj?[3 * Rows];
    /// <summary>+0x138: as they are shown, copies; +0x148: as they came.</summary>
    private EnbHeapVector<Entry> _shown138;
    private EnbHeapList<Entry> _players148;

    internal int Entries => _shown138.Count;
    /// <summary>For Next's own window: counts the lists there were; by which column this one is sorted; and one of it.</summary>
    internal int Changes { get; private set; }
    internal int SortedBy { get; private set; } = ByLevel;
    internal Player* PlayerAt(int entry) => _shown138.First[entry].Player;
    internal EnbUiButtonGadget? Button(int id) => _buttonsA8[id - Exit];
    internal EnbUiButtonGadget? Row(int row) => _rowsB8[row];
    internal EnbInterfaceTextElementRenderObj Text(int row, int column) => _textsD8[3 * row + column]!;
    bool IEnbServerFound.Open7C => Open7C;

    /// <summary>00598DF0(client) (RET 4).</summary>
    public EnbFoundPlayersWindow(EnbSClient sclient) : base(sclient, 0x154)
    {
        _sclient = sclient;
        _shown138.Construct();
        _players148.Construct();
    }

    /// <summary>vt+0 00599050 -&gt; 00599080.</summary>
    protected override void Destruct()
    {
        if (Open7C)
        {
            ClearPlayers();
            CloseBase();
        }
        SliderA0?.Attach(null, false, 0);
        SliderA0 = null;
        for (int i = 0; i < _textsD8.Length; i++)
        {
            _textsD8[i]?.ReleaseRef();
            _textsD8[i] = null;
        }
        _players148.Destruct(&DestructEntry);
        _shown138.Destruct(&DestructEntry);
        base.Destruct();
    }

    private static void DestructEntry(Entry* entry)
    {
        EnbRetailHeap.FreeMemory(entry->Player->Name00);
        EnbRetailHeap.FreeMemory(entry->Player->Kind04);
        EnbRetailHeap.FreeMemory(entry->Player);
    }

    // 00599D00 and 00599E60.
    private void ClearPlayers()
    {
        SortedBy = ByLevel;
        Changes++;
        _shown138.Clear(&DestructEntry);
        _players148.Clear(&DestructEntry);
    }

    /// <summary>vt+0x54 00599260 (raw).</summary>
    public override void Load()
    {
        if (!LoadModel("tsi25a\0"u8, "fa_tsi25a.ini\0"u8)) return; // 00B7FC64, 00B7FC6C
        for (int id = Exit; id <= ByLevel; id++)
        {
            // 00B7FB40
            var button = _buttonsA8[id - Exit] = AddButton(id switch { Exit => "exit", ByName => "name", ByKind => "rc", _ => "level" }, id, default);
            button?.SetLocalizedTooltip("UI_GROUPFIND\0"u8, id switch { Exit => "exit\0"u8, ByName => "name\0"u8, ByKind => "rc\0"u8, _ => "level\0"u8 }); // 00B7FC54
            if (id > Exit && button is not null) button.Flags2C |= 0x400;
        }
        for (int i = 0; i < Rows; i++)
        {
            var row = _rowsB8[i] = AddButton($"name{i + 1:00}", FirstRowId + i, default); // 00B7E4FC
            row?.SetLocalizedTooltip("UI_FIND_LEAVE\0"u8, "CLICK_TARGET\0"u8); // 00B7FC34, 00B7FC44
            if (row is not null) row.Flags2C |= 0x400;
            _textsD8[3 * i] = HoldText($"name{i + 1:00}_opt01\0"); // 00B7FC20
            _textsD8[3 * i + 1] = HoldText($"rc{i + 1:00}_opt01\0"); // 00B7FC10
            _textsD8[3 * i + 2] = HoldText($"level{i + 1:00}_opt01\0"); // 00B7FBFC
        }
        SliderA0 = AddSlider(SliderId, false);
        SliderA0.Attach(Model84, false, 0);
        AddBack(false, default);
    }

    private EnbInterfaceTextElementRenderObj HoldText(string name) => EnbAttachedTexts.Instance!.Hold(System.Text.Encoding.ASCII.GetBytes(name), Model84);

    /// <summary>vt+0x58 00599660: empty, until the server's list is there.</summary>
    public override void Open()
    {
        if (Open7C) return;
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            OpenPanel();
            ClearPlayers();
            SetCount(0);
            Button(Exit)?.Undim();
        }
        finally { sort.Close(); }
    }

    /// <summary>vt+0x5C 00599880.</summary>
    public override void Close()
    {
        if (!Open7C) return;
        ClearPlayers();
        CloseBase();
    }

    /// <summary>vt+0x60 005999F0.</summary>
    public override void Step()
    {
        LightRows();
        ReadSlider();
    }

    /// <summary>vt+0x68 00599A30(id) (RET 4; raw).</summary>
    public override bool OnAction(int id)
    {
        switch (id)
        {
            case Exit:
                EnbRslSoundSystem.LoadAudioResource("Roll_Select02b.wav"u8, 2); // 00B79A78
                Close();
                return true;
            case ByName or ByKind or ByLevel:
                EnbRslSoundSystem.LoadAudioResource("fontclick.wav"u8, 2); // 00B7A2D8
                Sort(id);
                return true;
            case >= FirstRowId and < FirstRowId + Rows:
                Choose(FirstA4 + id - FirstRowId);
                return true;
            default: return false;
        }
    }

    /// <summary>The row of that one was pressed.</summary>
    internal void Choose(int entry)
    {
        EnbRslSoundSystem.LoadAudioResource("fontclick.wav"u8, 2);
        SelectPlayer(entry);
    }

    // 00599B10 without its last call.
    private void SetCount(int count)
    {
        FirstA4 = -1;
        SliderA0!.SetRange(count, Rows, true);
        ReadSlider();
    }

    // 00599B80
    private void ReadSlider()
    {
        int first = (int)SliderA0!.Value_D4; // __ftol 00A264EC
        if (FirstA4 == first) return;
        FirstA4 = first;
        ShowRows();
    }

    /// <summary>00599BC0 (raw).</summary>
    private void ShowRows()
    {
        Span<byte> number = stackalloc byte[0x10];
        for (int i = 0; i < Rows; i++)
        {
            bool there = (uint)(FirstA4 + i) < (uint)_shown138.Count;
            var player = there ? _shown138.First[FirstA4 + i].Player : null;
            scoped ReadOnlySpan<byte> level = "\0"u8;
            if (there)
            {
                var text = new EnbCrtSnprintf(number, "%d"u8); // 00B71A6C
                text.Int(player->Level08);
                number[text.End()] = 0;
                level = number[..(text.End() + 1)];
            }
            Text(i, 0).SetTextWidgetText(there ? TextOf(player->Name00) : "\0"u8, 0); // 00BDA908
            Text(i, 1).SetTextWidgetText(there ? TextOf(player->Kind04) : "\0"u8, 0);
            Text(i, 2).SetTextWidgetText(level, 0);
            _rowsB8[i]?.SetEnabled(there);
        }
    }

    // With its 0.
    private static ReadOnlySpan<byte> TextOf(byte* text) => new(text, EnbGadget.TextOf(text).Length + 1);

    /// <summary>0059A1D0: the row under the mouse is lit.</summary>
    private void LightRows()
    {
        EnbOwnClassicLayout.GetMouse(this, out float x, out float y);
        for (int i = 0; i < Rows; i++)
        {
            bool lit = _rowsB8[i]?.HitTest(x, y) == true;
            for (int column = 0; column < 3; column++) Text(i, column).SetActiveColour(lit);
        }
    }

    // strcoll 00A297A7 as the client has it: strcmp.
    private static int Compare(byte* a, byte* b)
    {
        for (; *a == *b; a++, b++)
            if (*a == 0) return 0;
        return *a - *b;
    }

    /// <summary>By the name; by what he is, the level and the name; or by the level, what he is and the name.</summary>
    private static bool ComesBefore(Player* player, Player* other, int by)
    {
        int order = by == ByName ? 0 : by == ByKind ? Compare(player->Kind04, other->Kind04) : player->Level08.CompareTo(other->Level08);
        if (order == 0 && by != ByName) order = by == ByKind ? player->Level08.CompareTo(other->Level08) : Compare(player->Kind04, other->Kind04);
        if (order == 0) order = Compare(player->Name00, other->Name00);
        return order < 0;
    }

    private static byte* Copy(ReadOnlySpan<byte> text)
    {
        byte* copy = (byte*)EnbRetailHeap.AllocateMemory((uint)text.Length + 1); // DuplicateCString 009D05B0
        text.CopyTo(new Span<byte>(copy, text.Length));
        copy[text.Length] = 0;
        return copy;
    }

    private static Player* Make(ReadOnlySpan<byte> name, ReadOnlySpan<byte> kind, int level, uint id)
    {
        var player = EnbRetailHeap.AllocateMemory<Player>();
        player->Name00 = Copy(name);
        player->Kind04 = Copy(kind);
        player->Level08 = level;
        player->Id0C = id;
        return player;
    }

    /// <summary>RebuildSortedGroupFinderList 00599F30(by) (RET 4; raw): all of them sorted anew, each a copy, but the player himself.</summary>
    private void Sort(int by)
    {
        SortedBy = by;
        Changes++;
        _shown138.Clear(&DestructEntry);
        for (var node = _players148.First; node != _players148.Head; node = node->Next)
        {
            var player = node->Value.Player;
            if (player->Id0C == _sclient.PlayerObjectId) continue;
            int at = 0;
            while (at < _shown138.Count && !ComesBefore(player, _shown138.First[at].Player, by)) at++;
            var copy = new Entry { Player = Make(EnbGadget.TextOf(player->Name00), EnbGadget.TextOf(player->Kind04), player->Level08, player->Id0C) };
            _shown138.Insert(at, &copy);
        }
        SetCount(_shown138.Count);
    }

    /// <summary>GroupPanelSelectMemberTarget 0059A290(row) (RET 4; raw), with +0xA4 added: he is the target. Reported: a row behind the last (00B7FC7C, line 0x15B) or before the first (0x15C), no targeting (0x166), and that he is not in the sector (0x169).
    /// The number 0 is nobody.</summary>
    private void SelectPlayer(int at)
    {
        if (at >= _shown138.Count)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7FC7C, File, 0x15B);
            return;
        }
        if (at < 0)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B70B90, File, 0x15C);
            return;
        }
        uint id = _shown138.First[at].Player->Id0C;
        if (id == 0) return;
        if (_sclient.Targeting12A4 is not { } targeting)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7F900, File, 0x166);
            return;
        }
        if (_sclient.FindClientObjectByObjectId(id) is not { } obj)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7EAFC, File, 0x169);
            return;
        }
        targeting.Select(obj);
    }

    /// <summary>0059A400(packet) (RET 4; raw): others, by their level. Who is not in the sector is "Anonymous" (00B7FD24). A race or a profession of 3 and above: reported (lines 0x19A, 0x19D) and taken as 0.</summary>
    public void Show(EnbFindMemberPacket* packet)
    {
        _players148.Clear(&DestructEntry);
        EnbHeapString name = default;
        name.Construct();
        for (var node = packet->Head->Next; node != packet->Head; node = node->Next)
        {
            var member = node->Member;
            fixed (byte* anonymous = "Anonymous\0"u8) name.Assign(anonymous);
            _sclient.FindClientObjectByObjectId(member->Field00)?.GetPlainName(ref name);
            uint race = member->Field08, profession = member->Field0C;
            if (race >= 3)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00B7FD00, File, 0x19A);
                race = 0;
            }
            if (profession >= 3)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00B7FCD8, File, 0x19D);
                profession = 0;
            }
            // 00B7FB54
            var kind = (3 * race + profession) switch
            {
                0 => "Ter/Enf"u8, 1 => "Ter/Tra"u8, 2 => "Ter/Sct"u8, 3 => "Jen/Def"u8, 4 => "Jen/Skr"u8, 5 => "Jen/Exp"u8, 6 => "Pro/War"u8, 7 => "Pro/Pvt"u8, _ => "Pro/Sen"u8,
            };
            _players148.Append()->Player = Make(name.Span, kind, (int)member->Field04, member->Field00);
        }
        name.Destruct();
        Sort(ByLevel);
    }
}
