using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The question that stands in front (+0x34 of the main view +0x1354, or of +0x135C while an avatar is shown), as the moving of items uses it (<see cref="EnbQuestionWindow"/>).</summary>
public interface IEnbQuestion
{
    /// <summary>+0x7C: it is open.</summary>
    bool Open7C { get; }
    /// <summary>+0x18C: which question it is, a section of dialogbox.ini.</summary>
    ReadOnlySpan<byte> Name18C { get; }
    /// <summary>00588A70(name, 1, 0, 0, 0, 0): asks that one.</summary>
    void Ask(ReadOnlySpan<byte> name);
    /// <summary>DialogConsumeResultIfTypeMatches(name): the answer to that one, 0 none yet, 1 no, 2 yes.</summary>
    int TakeAnswer(ReadOnlySpan<byte> name);
    /// <summary>vt+0x5C.</summary>
    void Close();
}

/// <summary>Items on their way from one slot to another (0x24 bytes, constructor 00690880; inv_transaction.cpp): how many of a pile is asked with the number bar, whether they shall be thrown away with a question, then the server is told. Each
/// window of slots has one. Managed: its gadget, its view and the question are.</summary>
public sealed class EnbInventoryTransaction
{
    /// <summary>00B90764: inv_transaction.cpp.</summary>
    private const uint File = 0x00B90764;

    private static ReadOnlySpan<byte> DumpItem => "UI_TRANSACTION_DUMP_ITEM"u8;

    /// <summary>The kinds of inventory of the packet that are looked at here: the hold (1), away with it (0xB), and two that ask no question (0xC and 0xE).</summary>
    private const int Hold = 1, Vault = 3, Away = 0xB, NoQuestionC = 0xC, NoQuestionE = 0xE;

    /// <summary>Not in the original client, whose vault opens in a station alone: in space it is only looked at, and nothing goes into it, out of it or about in it. Asked where a move begins and once more where a packet is made.</summary>
    internal static bool IsShut(IEnbInterfaceClient? client, int from, int to) => (from == Vault || to == Vault) && client is { IsStationShown: false };

    /// <summary>+0: 0 nothing, 1 the number is asked, 2 the question, 3 the server is told.</summary>
    public int State00 { get; private set; }
    /// <summary>+0x18: the slot they come from.</summary>
    internal int FromSlot => _fromSlot18;
    /// <summary>+4: the view (its vt+0x20, the client view), not counted.</summary>
    public EnbClientView? View04 { get; private set; }
    /// <summary>+8.</summary>
    public EnbQuantityGadget? Quantity08 { get; private set; }
    /// <summary>+0xC.</summary>
    private IEnbQuestion? _question0C;
    /// <summary>+0x10: how many; +0x14, +0x18: from where; +0x1C, +0x20: to where.</summary>
    private int _count10, _from14, _fromSlot18 = -1, _to1C, _toSlot20 = -1;

    /// <summary>006908C0, the destructor.</summary>
    public void Destroy() => SetView(null);

    /// <summary>006908E0(view) (RET 4; raw): another view: what is asked is taken back, and the number bar is made for it. (Retail makes a layer of the view here too, and uses it for nothing.)</summary>
    public void SetView(EnbUiView? ofWindow)
    {
        if (ofWindow == View04) return;
        Cancel();
        if (Quantity08 is { } old)
        {
            EnbGadget.Destroy(old);
            Quantity08 = null;
        }
        _question0C = null;
        var view = View04 = ofWindow?.AsClientView();
        if (view is null) return;
        Quantity08 = new EnbQuantityGadget(view, 0);
        Quantity08.SetFirstSortGroup(true);
        Quantity08.SetEnabled(false);
        _question0C = view.Client4C?.GetSClient()?.Question34;
    }

    private bool IsAsked => _question0C is { Open7C: true } question && question.Name18C.SequenceEqual(DumpItem);

    /// <summary>Not in the original client: a window of the Modern UI asks for this one how many, so the bar is not seen, from its first picture on.</summary>
    internal static Func<EnbInventoryTransaction, bool>? AsksInstead;

    /// <summary>InventoryTransaction_IsDumpItemDialogOpen 006910C0.</summary>
    public bool IsQuestionOpen() => IsAsked;

    /// <summary>InventoryTransaction_Start 00690AA0(from, its slot, how many, all of them, to, its slot) (RET 0x18; raw): true: it is on its way; false: no view, something else is on its way, or reported: none of them (line 0x7B), as many as
    /// there are without all (0x7C), from nowhere (0x7D), a slot below 0 (0x7E). Not as in retail: another number below 0 is reported as in line 0x7C, for the number bar would never end with it.</summary>
    public bool Start(int from, int fromSlot, int count, bool all, int to, int toSlot)
    {
        var client = View04?.Client4C?.GetSClient();
        if (View04 is null || IsShut(client, from, to) || client?.OwnLocks?.Refuses(from, fromSlot, to, toSlot) == true) return false;
        if (count == 0) return Refuse(0x00B90758, 0x7B);
        if (!all && count < 0) return Refuse(0x00B90738, 0x7C);
        if (from == 0) return Refuse(0x00B9071C, 0x7D);
        if (fromSlot < 0) return Refuse(0x00B9070C, 0x7E);
        if (State00 != 0 || IsAsked) return false;
        (_from14, _fromSlot18, _to1C, _toSlot20, _count10) = (from, fromSlot, to, toSlot, count);
        if (count == 1 || all) State00 = 2;
        else
        {
            var sort = new EnbLocalInterfaceSort(View04, true);
            try
            {
                State00 = 1;
                Quantity08!.Most44 = count;
                Quantity08.AddToList(View04.Gadgets2C, 0);
                Quantity08.SetEnabled(true);
                if (AsksInstead?.Invoke(this) == true) Quantity08.Show(false);
            }
            finally { sort.Close(); }
        }
        Continue();
        return true;
    }

    private static bool Refuse(uint text, int line)
    {
        EnbRetailReport.ReportFailIfTriggered(text, File, line);
        return false;
    }

    /// <summary>Not in the original client: its window of the Modern UI asks how many instead, and the bar is not seen; or it is again.</summary>
    internal void ShowQuantity(bool on)
    {
        if (State00 != 1) return;
        var sort = new EnbLocalInterfaceSort(View04!, true);
        try { Quantity08!.Show(on); }
        finally { sort.Close(); }
    }

    private void CloseQuantity()
    {
        Quantity08!.SetEnabled(false);
        Quantity08.RemoveFromList(View04!.Gadgets2C);
    }

    /// <summary>InventoryTransaction_Continue 00690D20 (raw from 00690E58), once a frame. No view is reported (line 0xAE; retail reads through it then). An answer that is neither yes nor no is asserted (line 0xDB) and is a no.</summary>
    public void Continue()
    {
        if (View04 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B793DC, File, 0xAE);
            return;
        }
        if (State00 == 1)
        {
            _count10 = Quantity08!.Count48;
            if (!Quantity08.Done40) return;
            CloseQuantity();
            State00 = _count10 == 0 ? 0 : 2;
        }
        if (State00 == 2)
        {
            if (IsAsked)
            {
                int answer = _question0C!.TakeAnswer(DumpItem);
                if (answer == 0) return;
                _question0C.Close();
                if (answer != 2)
                {
                    if (answer != 1) EnbRetailReport.ReportAssertionFailure(0x00B8405C, File, 0xDB);
                    State00 = 0;
                    return;
                }
            }
            else if (_to1C == Away)
            {
                if (_from14 is not (NoQuestionC or NoQuestionE))
                {
                    // Another question stands there: it does not come to it. (Without one at all retail ends the client; nothing is thrown away then.)
                    if (_question0C is null or { Open7C: true }) State00 = 0;
                    else _question0C.Ask(DumpItem);
                    return;
                }
                _to1C = Hold;
            }
            State00 = 3;
        }
        if (State00 != 3) return;
        View04.Client4C?.GetSClient()?.SendInventoryTransaction(_from14, _fromSlot18, _to1C, _toSlot20, _count10);
        State00 = 0;
    }

    /// <summary>00690FA0 (raw): what is asked is taken back. (Without a question window retail keeps the state too; here it cannot come to it.)</summary>
    public void Cancel()
    {
        if (State00 == 1) CloseQuantity();
        else if (State00 == 2)
        {
            if (_question0C is null) EnbRetailReport.ReportFailIfTriggered(0x00B907B0, File, 0x114);
            else if (IsAsked) _question0C.Close();
        }
        State00 = 0;
    }
}
