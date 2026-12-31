using System.Buffers.Text;
using EnbNext.Engine.Packets;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A job of the terminal (0x48 bytes on the retail heap; 005A3BC0, 005A2250): what the list shows of it are texts.</summary>
public unsafe struct EnbJobInfo
{
    /// <summary>+0: 0 combat, 1 trade, 2 exploring.</summary>
    public int Category;
    /// <summary>+4, +0x14, +0x24, +0x34.</summary>
    public EnbHeapString Type, Level, Sponsor, Reward;
    /// <summary>+0x44.</summary>
    public int Id;

    internal static void Copy(EnbJobInfo* to, EnbJobInfo* from)
    {
        *to = default;
        to->Category = from->Category;
        to->Type.ConstructCopy(in from->Type);
        to->Level.ConstructCopy(in from->Level);
        to->Sponsor.ConstructCopy(in from->Sponsor);
        to->Reward.ConstructCopy(in from->Reward);
        to->Id = from->Id;
    }

    /// <summary>005A2250.</summary>
    internal static void Destruct(EnbJobInfo* self)
    {
        self->Reward.Destruct();
        self->Sponsor.Destruct();
        self->Level.Destruct();
        self->Type.Destruct();
    }
}

/// <summary>The terminal of the jobs in a station (0x1F8 bytes, vtable 00AF27E4; ui_jobs.cpp, 005A1170..005A4A50; the actions, the choice, the order of two jobs and the answer ): the jobs of one of three kinds, ten at once, in an order the player chooses; what the chosen
/// one is about comes from the server, and so does whether he gets it. While it waits for the server it does not listen. The model is JNEWS00. The view of the station makes it (+0x194). Type: base +0xAC, +0x1F8.</summary>
public sealed unsafe class EnbJobWindow : EnbMeshWindow, IEnbServerJobs
{
    /// <summary>00B80858: ui_jobs.cpp.</summary>
    private const uint File = 0x00B80858;

    public const int Rows = 10;
    private const int Buttons = 10, None = -1;
    /// <summary>What <see cref="OnAction"/> hears: the exit, the three kinds, the four columns, the chosen job is wanted, the rows, the scroll bar.</summary>
    internal const int ExitId = 2, FirstCategoryId = 3, FirstOrderId = 6, AcceptId = 10;
    private const int FirstRowId = 12, SliderId = 0x16;
    /// <summary>What the packet 0x4E asks for.</summary>
    private const int AskJobs = 6, AskAbout = 7, Take = 8, Leave = 9;
    /// <summary>+0xC4: it waits for nothing, for what a job is about, for whether the player gets it.</summary>
    internal const int ForNothing = 0, ForDescription = 2, ForAnswer = 3;

    private static ReadOnlySpan<byte> LayoutFile => "FA_JNEWS00.INI\0"u8;
    /// <summary>00B80780.</summary>
    private static readonly string[] s_parts = ["exit", "exit_button", "button00", "button01", "button02", "name", "Level", "Sponsor", "Reward", "accept"];

    /// <summary>+0xAC: the scroll bar.</summary>
    public EnbSliderGadget? SliderAC { get; private set; }
    /// <summary>+0xB0: the slot of what the job brings; counted.</summary>
    public EnbPartsInventoryWindow? RewardB0 { get; private set; }
    /// <summary>+0xB4: the first job that is shown.</summary>
    public int FirstB4 { get; private set; }
    /// <summary>+0xBC: open.</summary>
    private bool _openBC;
    /// <summary>+0xC4.</summary>
    public int WaitsC4 { get; private set; }
    /// <summary>+0xCC: the place of the chosen job in the list that is shown, -1 none; +0xD0: its number.</summary>
    public int ChosenCC { get; private set; } = None;
    public int ChosenIdD0 { get; private set; }
    /// <summary>+0xD4: the kind that is shown, -1 none yet.</summary>
    public int CategoryD4 { get; private set; } = None;
    /// <summary>+0xD8: the other way round.</summary>
    private bool _downD8;
    /// <summary>+0xDC (its entries +0xE0..+0xE8): the jobs of the kind that is shown, in their order; copies, as in retail.</summary>
    private EnbHeapVector<EnbJobInfo> _shownDC;
    /// <summary>+0xEC (a std::list in retail): all of them.</summary>
    private EnbHeapVector<EnbJobInfo> _jobsEC;
    /// <summary>+0xFC: the buttons; +0x124: those of the rows.</summary>
    private readonly EnbUiButtonGadget?[] _buttonsFC = new EnbUiButtonGadget?[Buttons], _rows124 = new EnbUiButtonGadget?[Rows];
    /// <summary>+0x14C: the four texts of each row, counted.</summary>
    private readonly EnbInterfaceTextElementRenderObj?[] _texts14C = new EnbInterfaceTextElementRenderObj?[Rows * 4];
    /// <summary>+0x1EC: the columns by which they are in order, the last one chosen first.</summary>
    private int _first1EC = 0, _second1F0 = 1, _third1F4 = 2;

    // ---- for Next's own window over it (EnbOwnJobs)

    /// <summary>What the texts beside the list are: nothing, about the chosen job, what the server said when he wanted it.</summary>
    internal const int SaysNothing = 0, SaysAbout = 1, SaysAnswer = 2;
    internal int Says { get; private set; }
    /// <summary>The job it is about can still be had.</summary>
    internal bool IsThere { get; private set; }
    /// <summary>Counts whatever changes of what it shows.</summary>
    internal int Changes { get; private set; }
    internal bool DownD8 => _downD8;
    internal int First1EC => _first1EC;
    internal int Second1F0 => _second1F0;
    internal int Third1F4 => _third1F4;
    /// <summary>One of all, in the server's order.</summary>
    internal EnbJobInfo* JobAt(int place) => _jobsEC.First + place;
    /// <summary>The jobs that ended since the window was opened and were not listed again: the server can list one twice, and only the first goes.</summary>
    internal readonly List<int> Gone = [];
    private EnbHeapString _title, _text, _reward;
    internal ReadOnlySpan<byte> TitleNow => _title.Span;
    internal ReadOnlySpan<byte> TextNow => _text.Span;
    internal ReadOnlySpan<byte> RewardNow => _reward.Span;

    /// <summary>As a press on its row: the last one with that number.</summary>
    internal void ChooseJob(int id)
    {
        if (WaitsC4 != ForNothing) return;
        for (int i = _shownDC.Count - 1; i >= 0; i--)
        {
            if (_shownDC[i].Id != id) continue;
            ChooseAt(i);
            return;
        }
    }

    private static void Keep(ref EnbHeapString to, ReadOnlySpan<byte> text)
    {
        int end = text.IndexOf((byte)0);
        fixed (byte* p = text) to.Assign(p, (uint)(end < 0 ? text.Length : end));
    }

    public EnbUiButtonGadget? GetButton(int id) => _buttonsFC[id - 1];
    public EnbUiButtonGadget? GetRow(int row) => _rows124[row];
    public int ShownCount => _shownDC.Count;
    public int JobCount => _jobsEC.Count;

    private IEnbStationTerminals? Station => View48 as IEnbStationTerminals;

    /// <summary>005A1170(sclient) (RET 4).</summary>
    public EnbJobWindow(IEnbInterfaceClient? client) : base(new EnbBridgeInterfaceMesh("JNEWS00", 1), client, 0x1F8)
    {
        _shownDC.Construct();
        _jobsEC.Construct();
        _title.Construct();
        _text.Construct();
        _reward.Construct();
        EnbInterfaceLayoutMap.Instance!.Load(EnbClientGameObject.Files!, LayoutFile);
        EnbAttachedTexts.Instance!.Add(Mesh84.Model1C);
        ShowDetails(default, default, default);
    }

    /// <summary>vt+0 005A1510 -> 005A1540: while it is open asserted ("State == UI_CLOSED" 00B79954, line 0x62). (Retail forgets the jobs that are left; here they go.)</summary>
    protected override void Destruct()
    {
        if (_openBC) EnbRetailReport.ReportAssertionFailure(0x00B79954, File, 0x62);
        SliderAC?.Detach();
        RewardB0?.Release();
        RewardB0 = null;
        EnbAttachedTexts.Instance?.Remove(Mesh84.Model1C);
        EnbInterfaceLayoutMap.Instance?.Release(EnbClientGameObject.Files!, LayoutFile);
        for (int i = 0; i < _texts14C.Length; i++)
        {
            _texts14C[i]?.ReleaseRef();
            _texts14C[i] = null;
        }
        _jobsEC.Destruct(&EnbJobInfo.Destruct);
        _shownDC.Destruct(&EnbJobInfo.Destruct);
        _reward.Destruct();
        _text.Destruct();
        _title.Destruct();
        base.Destruct();
    }

    private EnbInterfaceTextElementRenderObj Find(ReadOnlySpan<byte> name) => EnbAttachedTexts.Instance!.Get(name, Mesh84.Model1C);

    // A name with two digits and the rest, with its 0.
    private EnbInterfaceTextElementRenderObj Hold(ReadOnlySpan<byte> name, int number)
    {
        Span<byte> full = stackalloc byte[0x20];
        full.Clear();
        name.CopyTo(full);
        int at = full.IndexOf((byte)'#');
        full[at] = (byte)('0' + number / 10);
        full[at + 1] = (byte)('0' + number % 10);
        var text = Find(full);
        text.AddRef();
        return text;
    }

    /// <summary>vt+0x54 005A1760 (decompile, raw at its end): the buttons that are in the model, the last one with its text; the ten rows "name01" to "name10" with their texts; the first button is off and not seen; the scroll bar, the slot "JNEWS00.C00" and Escape.
    /// Without its model nothing, where retail reads through a null.</summary>
    public override void Load()
    {
        if (Mesh84.Model1C is not { } model) return;
        for (int i = 0; i < Buttons; i++)
        {
            if (model.GetSubObjectByName(s_parts[i]) is { } part)
            {
                EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(part, false);
                var button = _buttonsFC[i] = new EnbUiButtonGadget(part, 0x55, 3);
                Gadgets64.Add(button, i + 1, View48);
                AddMeshGadget(button);
                part.ReleaseRef();
            }
            if (i == AcceptId - 1) _buttonsFC[i]?.SetTextElement(Find("Accept_JNEWS00\0"u8));
        }
        for (int i = 0; i < Rows; i++)
        {
            var row = _rows124[i] = new EnbUiButtonGadget(Mesh84, $"name{i + 1:00}", 0x55, 3);
            Gadgets64.Add(row, FirstRowId + i, View48);
            AddMeshGadget(row);
            _texts14C[i * 4] = Hold("Type##_JNEWS00"u8, i + 1);
            _texts14C[i * 4 + 1] = Hold("Level##_JNEWS00"u8, i + 1);
            _texts14C[i * 4 + 2] = Hold("Sponsor##_JNEWS00"u8, i + 1);
            _texts14C[i * 4 + 3] = Hold("Reward##_JNEWS00"u8, i + 1);
        }
        HideFirst();
        SliderAC = new EnbSliderGadget(false);
        SliderAC.Attach(model, false, 0);
        Gadgets64.Add(SliderAC, SliderId, View48);
        AddMeshGadget(SliderAC);
        RewardB0 = new EnbPartsInventoryWindow(Client40?.GetSClient(), model, 1, "JNEWS00.C00", EnbInventoryWindowKind.RewardSlot);
        RewardB0.Load();
        var escape = new EnbInputEvent { Key = 0x1B };
        Keys4C.Add(in escape, ExitId);
        var tutorial = model.GetSubObjectByName("tutorial");
        tutorial?.SetHidden(true);
        tutorial?.ReleaseRef();
    }

    private void HideFirst()
    {
        _buttonsFC[0]?.SetEnabled(false);
        _buttonsFC[0]?.SetHidden(true);
    }

    private void AllowAccept(bool on) => _buttonsFC[AcceptId - 1]?.SetEnabled(on);

    /// <summary>vt+0x7C 005A2010(view, open) (RET 8).</summary>
    public override void SetView(EnbUiView? view, bool open)
    {
        base.SetView(view, open);
        RewardB0?.SetView(view, false);
    }

    /// <summary>vt+0x58 005A2050 (decompile), on its own layer: nothing is chosen, the camera goes to the terminal, and the server is asked for the jobs; those there were go. The combat jobs first.</summary>
    public override void Open()
    {
        if (_openBC) return;
        var client = Client40!.GetSClient()!;
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            _openBC = true;
            ChosenCC = None;
            ChosenIdD0 = 0;
            CategoryD4 = None;
            _downD8 = false;
            SliderAC?.SetRange(0f, Rows, true);
            TakeScroll();
            ShowDetails(default, default, default);
            AllowAccept(false);
            ShowRows();
            ShowButtons();
            RewardB0?.SetView(View48, true);
            Station?.GoToTerminal(2, "FE_COMP1");
            OpenMesh();
            ShowRows();
            _jobsEC.Clear(&EnbJobInfo.Destruct);
            client.SendUiTrigger(0x1B);
            client.SendStationAction(AskJobs, 0);
            ShowCategory(0);
        }
        finally { sort.Close(); }
    }

    /// <summary>vt+0x5C 005A2480 (decompile).</summary>
    public override void Close()
    {
        if (!_openBC) return;
        _openBC = false;
        var client = Client40!.GetSClient()!;
        Station?.LeaveTerminal(2);
        client.SendStationAction(Leave, 0);
        RewardB0?.Close();
        CloseMesh();
        client.SendUiTrigger(0x1C);
    }

    /// <summary>vt+0x60 005A2560.</summary>
    public override void Step()
    {
        TakeScroll();
        base.Step();
    }

    /// <summary>005A3400, and in line in 005A2560, 005A3440, 005A3AF0, 005A3BC0, 005A3FB0 and 005A4430: the rows from where the scroll bar stands.</summary>
    private void TakeScroll()
    {
        int first = (int)EnbX87.Ftol(SliderAC!.Value_D4);
        if (FirstB4 == first) return;
        FirstB4 = first;
        ShowRows();
    }

    /// <summary>vt+0x68 005A25B0(id) (RET 4; raw): nothing while it waits for the server.</summary>
    public override bool OnAction(int id)
    {
        if (WaitsC4 != ForNothing) return false;
        switch (id)
        {
            case ExitId:
                EnbBridgeInterfaceMesh.PlaySound("INTERFACE_MenuSlide01C.wav"u8);
                Station?.AskToLeave();
                return true;
            case >= FirstCategoryId and < FirstOrderId:
                ShowCategory(id - FirstCategoryId);
                return true;
            case >= FirstOrderId and < AcceptId:
                int column = id - FirstOrderId;
                if (_first1EC == column) _downD8 = !_downD8;
                else (_first1EC, _second1F0, _third1F4) = (column, _first1EC, _second1F0);
                SortJobs();
                return true;
            case AcceptId:
                AskForJob();
                return true;
            case >= FirstRowId and < FirstRowId + Rows:
                Choose(id - FirstRowId);
                return true;
            default:
                return false;
        }
    }

    /// <summary>005A2730(row) (RET 4; raw): what it is about is asked for. A row without a job is reported (line 0x166).</summary>
    private void Choose(int row) => ChooseAt(FirstB4 + row);

    private void ChooseAt(int place)
    {
        if (place >= _shownDC.Count)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B80928, File, 0x166);
            return;
        }
        ChosenCC = place;
        ChosenIdD0 = _shownDC[place].Id;
        ShowRows();
        ShowButtons();
        Client40!.GetSClient()!.SendStationAction(AskAbout, ChosenIdD0);
        WaitsC4 = ForDescription;
        Changes++;
    }

    /// <summary>005A36F0 (decompile).</summary>
    private void AskForJob()
    {
        if (ChosenCC < 0 || ChosenCC >= _shownDC.Count) return;
        Client40!.GetSClient()!.SendStationAction(Take, _shownDC[ChosenCC].Id);
        WaitsC4 = ForAnswer;
        Changes++;
    }

    // strcoll 00A297A7: strcmp, as nothing sets another language for it.
    private static int Compare(ref readonly EnbHeapString a, ref readonly EnbHeapString b) => EnbGadget.TextOf(a.CStr()).SequenceCompareTo(EnbGadget.TextOf(b.CStr()));

    /// <summary>005A2AA0(a, b, column) (RET 0xC; raw): the names of the kind and of the sponsor as texts, the level as a text too, a shorter one first, the reward as the number it begins with.</summary>
    private int Compare(EnbJobInfo* a, EnbJobInfo* b, int column)
    {
        int order;
        switch (column)
        {
            case 0: order = Compare(in a->Type, in b->Type); break;
            case 1:
                order = EnbGadget.TextOf(a->Level.CStr()).Length.CompareTo(EnbGadget.TextOf(b->Level.CStr()).Length);
                if (order == 0) order = Compare(in a->Level, in b->Level);
                break;
            case 2: order = Compare(in a->Sponsor, in b->Sponsor); break;
            default: order = EnbCrtCType.Installed.Atoi(EnbGadget.TextOf(a->Reward.CStr()), 0).CompareTo(EnbCrtCType.Installed.Atoi(EnbGadget.TextOf(b->Reward.CStr()), 0)); break;
        }
        return _downD8 ? -order : order;
    }

    /// <summary>005A2C50 (decompile): the jobs of the kind that is shown anew, each before the first one it belongs before; the chosen one is looked for by its number.</summary>
    private void SortJobs()
    {
        _shownDC.Clear(&EnbJobInfo.Destruct);
        for (var job = _jobsEC.First; job != _jobsEC.Last; job++)
        {
            if (job->Category != CategoryD4) continue;
            int at = 0;
            for (; at < _shownDC.Count; at++)
            {
                var other = _shownDC.First + at;
                int order = Compare(job, other, _first1EC);
                if (order == 0) order = Compare(job, other, _second1F0);
                if (order == 0) order = Compare(job, other, _third1F4);
                if (order < 0) break;
            }
            EnbJobInfo copy;
            EnbJobInfo.Copy(&copy, job);
            _shownDC.Insert(at, &copy); // moved as it is: the copy is the entry
        }
        if (ChosenIdD0 > 0)
        {
            ChosenCC = None;
            for (int i = 0; i < _shownDC.Count; i++)
                if (_shownDC[i].Id == ChosenIdD0) ChosenCC = i;
            if (ChosenCC < 0) ChosenIdD0 = 0;
        }
        ShowRows();
    }

    private static ReadOnlySpan<byte> WithEnd(ref readonly EnbHeapString text) => text.Length == 0 ? "\0"u8 : new(text.CStr(), EnbGadget.TextOf(text.CStr()).Length + 1);

    /// <summary>005A3090 (decompile), with 005A2FB0(row): the ten rows; one without a job is empty and off; the chosen one has the active colour.</summary>
    private void ShowRows()
    {
        Changes++;
        for (int i = 0; i < Rows; i++)
        {
            int place = FirstB4 + i;
            bool any = (uint)place < (uint)_shownDC.Count;
            var job = _shownDC.First + (any ? place : 0);
            var texts = _texts14C.AsSpan(i * 4, 4);
            texts[0]?.SetTextWidgetText(any ? WithEnd(in job->Type) : "\0"u8, 0);
            texts[1]?.SetTextWidgetText(any ? WithEnd(in job->Level) : "\0"u8, 0);
            texts[2]?.SetTextWidgetText(any ? WithEnd(in job->Sponsor) : "\0"u8, 0);
            texts[3]?.SetTextWidgetText(any ? WithEnd(in job->Reward) : "\0"u8, 0);
            _rows124[i]?.SetEnabled(any);
            foreach (var text in texts) text?.SetActiveColour(ChosenCC == place);
        }
    }

    /// <summary>005A3240 (raw).</summary>
    private void ShowButtons()
    {
        AllowAccept(ChosenCC >= 0);
        _buttonsFC[ExitId - 1]?.SetEnabled(true);
        HideFirst();
    }

    /// <summary>005A3440(category) (RET 4; decompile): another kind of jobs from the first on; its button flashes on, and the title says what they are.</summary>
    private void ShowCategory(int category)
    {
        if (CategoryD4 == category) return;
        SliderAC!.SetRange(0f, Rows, true);
        TakeScroll();
        ShowDetails(default, default, default);
        AllowAccept(false);
        ShowRows();
        ShowButtons();
        CategoryD4 = category;
        for (int i = 0; i < 3; i++)
        {
            if (_buttonsFC[FirstCategoryId - 1 + i] is not { } button) continue;
            if (i == category)
            {
                button.Flags2C |= 0x800;
                button.StartFlash(false, null);
            }
            else
            {
                button.Flags2C &= ~0x800u;
                button.StopFlash();
            }
        }
        Find("TITLE_JNEWS00\0"u8).SetTextWidgetText(category switch { 0 => "COMBAT JOBS\0"u8, 1 => "TRADE JOBS\0"u8, _ => "EXPLORE JOBS\0"u8 }, 0);
        ShowJobs();
    }

    /// <summary>005A3AF0, and in line in 005A3440, 005A3BC0, 005A3FB0 and 005A4430: the list and the scroll bar; nothing before a kind is shown.</summary>
    private void ShowJobs()
    {
        if (CategoryD4 < 0) return;
        SortJobs();
        SliderAC!.SetRange(_shownDC.Count, Rows, true);
        TakeScroll();
    }

    /// <summary>005A3930(title, text, reward) (RET 0xC; decompile): a space for one that is empty.</summary>
    private void ShowDetails(ReadOnlySpan<byte> title, ReadOnlySpan<byte> text, ReadOnlySpan<byte> reward)
    {
        Changes++;
        (Says, IsThere) = (SaysNothing, false);
        Keep(ref _title, title);
        Keep(ref _text, text);
        Keep(ref _reward, reward);
        static ReadOnlySpan<byte> OrSpace(ReadOnlySpan<byte> s) => s.IsEmpty || s[0] == 0 ? " \0"u8 : s;
        Find("JOB_TITLE_JNEWS00\0"u8).SetTextWidgetText(OrSpace(title), 0);
        EnbAttachedTexts.Instance!.Peek(Mesh84.Model1C)?.SetLines("WRAP_DETAIL_JNEWS00\0"u8, OrSpace(text));
        Find("ITEM_NAME_JNEWS00\0"u8).SetTextWidgetText(OrSpace(reward), 0);
    }

    private static ReadOnlySpan<byte> WithEnd(byte* text) => text == null ? default : new(text, EnbGadget.TextOf(text).Length + 1);

    /// <summary>005A3BC0(packet 0x93) (RET 4; decompile): the jobs are more.</summary>
    public void Add(EnbJobListPacket* packet)
    {
        Span<byte> digits = stackalloc byte[0xC];
        for (nint* entry = packet->Jobs.First; entry != packet->Jobs.Last; entry++)
        {
            var from = (EnbJobEntry*)*entry;
            EnbJobInfo job = default;
            job.Category = from->Field04;
            job.Type.ConstructCopy(in from->Text10);
            job.Level.Construct();
            Utf8Formatter.TryFormat(from->Field0C, digits, out int length);
            fixed (byte* p = digits) job.Level.Assign(p, (uint)length);
            job.Sponsor.ConstructCopy(in from->Text20);
            job.Reward.ConstructCopy(in from->Text30);
            job.Id = from->Field00;
            Gone.Remove(job.Id);
            _jobsEC.Append(&job); // moved as it is
        }
        ShowJobs();
    }

    /// <summary>005A3F10(packet 0x94) (RET 4; decompile): what the chosen job is about; one that is gone stays in the list until the server says so (0x95). Not as in retail: when none is chosen any more there is no reward; retail reads before the list.</summary>
    public void Describe(EnbJobDescriptionPacket* packet)
    {
        WaitsC4 = ForNothing;
        if (packet->StillAvail == 0)
        {
            ShowDetails("Job no longer available\0"u8, "Sorry, this job has either just been taken by another player or has been retracted by the sponsor\0"u8, default);
            Says = SaysAbout;
            return;
        }
        ShowDetails(WithEnd(packet->Title), WithEnd(packet->Description), (uint)ChosenCC < (uint)_shownDC.Count ? WithEnd(in _shownDC[ChosenCC].Reward) : default);
        (Says, IsThere) = (SaysAbout, true);
        AllowAccept(true);
    }

    /// <summary>005A3FB0(packet 0x96) (RET 4; raw): 0 he has it, 1 it is gone (both take it out of the list), 2 he has too many, 3 he has to wait; another number changes no text, nor does an answer without one (<see cref="EnbJobAcceptReplyPacket.NotSaid"/>): the 0x95 behind it takes the job out of the list. What it says is cut at 0x7F letters. That there is no title is reported (line 0x33A):
    /// there always is one.</summary>
    public void Answer(EnbJobAcceptReplyPacket* packet)
    {
        WaitsC4 = ForNothing;
        int status = packet->AcceptStatus;
        EnbHeapString text = default, whole = default;
        text.Construct();
        whole.Construct();
        void Put(ref EnbHeapString to, ReadOnlySpan<byte> part)
        {
            fixed (byte* p = part)
            {
                to.Append(p, (uint)Math.Min(part.Length, 0x7F - (int)to.Length));
                whole.Append(p, (uint)(part.IndexOf((byte)0) is >= 0 and var end ? end : part.Length)); // for Next's window, which has the room
            }
        }
        var title = Find("JOB_TITLE_JNEWS00\0"u8).Text.Text;
        switch (status)
        {
            case 0 when CategoryD4 == 1:
                Put(ref text, title);
                Put(ref text, " mission will be added to your journal if you satisfy the cargo requirements of this mission."u8);
                ShowDetails("Acquiring Trade Job\0"u8, WithEnd(in text), default);
                break;
            case 0:
                Put(ref text, title);
                Put(ref text, " mission added to journal."u8);
                ShowDetails("Job Accepted\0"u8, WithEnd(in text), default);
                break;
            case 1:
                Put(ref text, "The ("u8);
                Put(ref text, title);
                Put(ref text, ") mission has either just been taken by another player or has been retracted by the sponsor."u8);
                ShowDetails("Job no longer available\0"u8, WithEnd(in text), default);
                break;
            case 2:
                ShowDetails("Cannot Accept another mission\0"u8, "You already have the maximum number of missions. Please complete them before requesting another job.\0"u8, default);
                break;
            case 3:
                int left = packet->SecondsRemaining;
                bool minutes = left > 60;
                if (minutes) left /= 60;
                Span<byte> digits = stackalloc byte[0xC];
                Utf8Formatter.TryFormat(left, digits, out int length);
                Put(ref text, "You have to wait another "u8);
                Put(ref text, digits[..length]);
                Put(ref text, minutes ? " minute"u8 : " second"u8);
                if (left > 1) Put(ref text, "s"u8);
                Put(ref text, " before your computer is ready to accept another mission."u8);
                ShowDetails("Cannot Accept another mission now.\0"u8, WithEnd(in text), default);
                break;
        }
        text.Destruct();
        if (whole.Length != 0) Keep(ref _text, whole.Span);
        whole.Destruct();
        if (status is >= 0 and <= 3) Says = SaysAnswer;
        if (status is 0 or 1)
        {
            Delete(ChosenIdD0);
            ShowJobs();
            ChosenCC = None;
            ChosenIdD0 = 0;
        }
        AllowAccept(false);
        ShowJobs();
    }

    // In line in 005A3FB0 and 005A4430.
    private void Delete(int id)
    {
        if (!Gone.Contains(id)) Gone.Add(id);
        for (var job = _jobsEC.First; job != _jobsEC.Last; job++)
        {
            if (job->Id != id) continue;
            if (ChosenIdD0 == id)
            {
                ChosenCC = None;
                ChosenIdD0 = 0;
            }
            EnbJobInfo.Destruct(job);
            for (; job + 1 != _jobsEC.Last; job++) *job = job[1];
            _jobsEC.Last--;
            return;
        }
    }

    /// <summary>005A4430(number) (RET 4; decompile): somebody else has it.</summary>
    public void Remove(int id)
    {
        Delete(id);
        ShowJobs();
    }
}
