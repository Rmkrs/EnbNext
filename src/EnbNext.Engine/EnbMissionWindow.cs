using System.Buffers.Text;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The player's missions (0xEC bytes, vtable 00AF3C9C; ui_missn.cpp, 005C4170..005C7360; the view, the actions, the list, the row, the time and the steps ): three at once, the newest first, with a scroll bar, and beside them the one that is
/// chosen with what it gives and its steps, and a button that gives it up or, when it is over, takes it away. A page of the window of the character. The models are TSI22A and, for what is beside it, tsi23a. Its data are the twelve missions of the
/// player's own tree. Type: base +0xAC, +0xEC.</summary>
public sealed unsafe partial class EnbMissionWindow : EnbMeshWindow
{
    /// <summary>00B82708: ui_missn.cpp.</summary>
    private const uint File = 0x00B82708;
    private const uint NoSClient = 0x00B766B4, NoPlayer = 0x00B7F154, NoStage = 0x00B80E6C, NoRow = 0x00B82814;

    public const int Rows = 3;
    internal const int Missions = 12;
    private const int Stages = 20, None = -1;
    private const int GiveUpId = 4, SliderId = 6, BackId = 7;

    private static ReadOnlySpan<byte> LayoutFile => "fa_TSI22A.ini\0"u8;
    private static ReadOnlySpan<byte> QuestionName => "UI_MISSN\0"u8;
    private static ReadOnlySpan<byte> GiveUpText => "Forfeit_TSI22A\0"u8;

    /// <summary>+0xAC: what is beside the list, counted.</summary>
    public EnbRenderObjClass? PanelAC { get; private set; }
    /// <summary>+0xB0 / +0xB4: the picture behind a row, and behind the one that is chosen; counted.</summary>
    private EnbTextureClass? _plainB0, _chosenB4;
    /// <summary>+0xB8: the scroll bar.</summary>
    public EnbSliderGadget? SliderB8 { get; private set; }
    /// <summary>+0xBC: the first mission that is shown.</summary>
    public int FirstBC { get; private set; }
    /// <summary>+0xC0: the button gives the mission up, which is asked about; else it is over.</summary>
    private bool _givesUpC0;
    /// <summary>+0xC4: its own question, counted; one for each view.</summary>
    public EnbQuestionWindow? QuestionC4 { get; private set; }
    /// <summary>+0xC8: the row that is chosen, -1 none.</summary>
    public int ChosenC8 { get; private set; } = None;
    /// <summary>+0xCC: the mission of each row, in the tree of the player.</summary>
    private readonly EnbMissionAuxData*[] _shownCC = new EnbMissionAuxData*[Rows];
    /// <summary>+0xDC: the button behind each row.</summary>
    private readonly EnbUiButtonGadget?[] _rowsDC = new EnbUiButtonGadget?[Rows];
    /// <summary>+0xE8.</summary>
    public EnbUiButtonGadget? GiveUpE8 { get; private set; }

    public EnbUiButtonGadget? GetRow(int row) => _rowsDC[row];

    /// <summary>005C4170(sclient) (RET 4).</summary>
    public EnbMissionWindow(IEnbInterfaceClient? client) : base(new EnbBridgeInterfaceMesh("TSI22A", 2), client, 0xEC)
        => EnbInterfaceLayoutMap.Instance!.Load(EnbClientGameObject.Files!, LayoutFile);

    /// <summary>vt+0 005C42B0 -> 005C42E0.</summary>
    protected override void Destruct()
    {
        _plainB0?.ReleaseRef();
        _chosenB4?.ReleaseRef();
        _plainB0 = _chosenB4 = null;
        EnbAttachedTexts.Instance?.Remove(Mesh84.Model1C);
        EnbAttachedTexts.Instance?.Remove(PanelAC);
        EnbInterfaceLayoutMap.Instance?.Release(EnbClientGameObject.Files!, LayoutFile);
        if (PanelAC is not null) Objects58.Remove(PanelAC);
        PanelAC?.ReleaseRef();
        PanelAC = null;
        QuestionC4?.Release();
        QuestionC4 = null;
        SliderB8?.Detach();
        DropOwnTrack();
        base.Destruct();
    }

    /// <summary>vt+0x54 005C4610 (decompile, raw to 005C46D0): without what is beside the list reported ("!DescriptionPanel" 00B826F0, line 0x7B), and without its part "FORFEIT" ("!forfeit" 00B826D8, 0x9B), and no more is made. A picture that is not
    /// there is asserted (00B7F0E8, 0x93; 00B7F0BC, 0x97).</summary>
    public override void Load()
    {
        PanelAC = EnbW3DAssetManager.Instance!.CreateRenderObj("tsi23a");
        if (PanelAC is not { } panel)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B826F0, File, 0x7B);
            return;
        }
        panel.SetHidden(true);
        Objects58.Add(panel, null);
        EnbAttachedTexts.Instance!.Add(Mesh84.Model1C);
        EnbAttachedTexts.Instance.Add(panel);
        for (int i = 0; i < Rows; i++)
        {
            var row = _rowsDC[i] = new EnbUiButtonGadget(Mesh84, i switch { 0 => "HIGHLIGHT00", 1 => "HIGHLIGHT01", _ => "HIGHLIGHT02" }, 0x55, 3);
            Gadgets64.Add(row, i + 1, View48);
            AddMeshGadget(row);
        }
        _plainB0 = _rowsDC[0]!.GetTexture();
        _plainB0?.AddRef();
        if (_plainB0 is null) EnbRetailReport.ReportAssertionFailure(0x00B7F0E8, File, 0x93);
        _chosenB4 = EnbW3DAssetManager.Instance.GetTexture("I_blank_SEL.tga", 1, 0, true);
        if (_chosenB4 is null) EnbRetailReport.ReportAssertionFailure(0x00B7F0BC, File, 0x97);
        if (panel.GetSubObjectByName("FORFEIT") is not { } part)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B826D8, File, 0x9B);
            return;
        }
        GiveUpE8 = new EnbUiButtonGadget(part, 0x55, 5);
        Gadgets64.Add(GiveUpE8, GiveUpId, View48);
        AddMeshGadget(GiveUpE8);
        part.ReleaseRef();
        AllowGiveUp(false);
        Gadgets64.Add(new EnbWindowBackGadget(panel), BackId, View48);
        Gadgets64.Add(new EnbWindowBackGadget(Mesh84.Model1C), BackId, View48);
        SliderB8 = new EnbSliderGadget(false);
        SliderB8.Attach(Mesh84.Model1C, false, 0);
        Gadgets64.Add(SliderB8, SliderId, View48);
    }

    /// <summary>vt+0x7C 005C4490(view, open) (RET 8; raw): with a question of its own in that view.</summary>
    public override void SetView(EnbUiView? view, bool open)
    {
        if (QuestionC4 is { } old)
        {
            old.SetView(null, false);
            old.Release();
            QuestionC4 = null;
        }
        base.SetView(view, open);
        if (View48 is not { } shown) return;
        var layer = new EnbRenderLayer();
        layer.SetScene(shown.GetScene());
        layer.SetCamera(shown.GetUiCamera());
        QuestionC4 = new EnbQuestionWindow(shown, in layer);
        QuestionC4.Load();
        QuestionC4.SetView(shown, false);
        layer.Release();
    }

    /// <summary>vt+0x58 005C4BB0, on its own layer: from the first mission on.</summary>
    public override void Open()
    {
        if (Open7C) return;
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            MakeOwnTrack();
            OpenMesh();
            FirstBC = 0;
            ShowList(true);
        }
        finally { sort.Close(); }
    }

    /// <summary>vt+0x5C 005C4C40.</summary>
    public override void Close()
    {
        if (!Open7C) return;
        if (QuestionC4 is { Open7C: true }) QuestionC4.Close();
        Choose(None);
        CloseMesh();
    }

    // In line everywhere (its copy 005C68C0 is dead): the button at the side with its text.
    private void AllowGiveUp(bool on)
    {
        if (GiveUpE8 is not { } button || button.IsEnabled() == on) return;
        button.SetEnabled(on);
        EnbAttachedTexts.Instance!.Get(GiveUpText, PanelAC).SetHidden(!on);
    }

    // The missions of the player, null until they are there.
    internal static EnbAuxDataObject* MissionsOf(EnbAuxDataObject* player)
    {
        var missions = &((EnbLocalPlayerAuxData*)player)->Missions;
        return missions->Property.State != 0 ? missions : null;
    }

    internal static bool IsOver(EnbMissionAuxData* mission) => mission->IsComplete.Value != 0 || mission->IsFailed.Value != 0 || mission->IsExpired.Value != 0;
    internal static bool CanGiveUp(EnbMissionAuxData* mission) => !IsOver(mission) && mission->IsForfeitable.Value != 0;

    /// <summary>vt+0x60 RefreshMissionLogUi 005C4C90 (raw): the list when the missions have changed, else the times; the button is on for a mission that is over or can be given up, but not to give one up while somebody talks to the player. Without the
    /// sclient (line 0xD6) and the player's tree (0xD9) reported, and no more.</summary>
    public override void Step()
    {
        if (Client40?.GetSClient() is not { } client)
        {
            EnbRetailReport.ReportFailIfTriggered(NoSClient, File, 0xD6);
            return;
        }
        if (client.PlayerTree12C0 == null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoPlayer, File, 0xD9);
            return;
        }
        var missions = MissionsOf(client.PlayerTree12C0);
        if (missions == null || missions->Property.State < 2)
        {
            for (int i = 0; i < Rows; i++) ShowTime(i, false);
        }
        else ShowList(false);
        var mission = ChosenC8 == None ? null : _shownCC[ChosenC8];
        AllowGiveUp(!(client.IsTalkOpen1298 && _givesUpC0) && mission != null && (IsOver(mission) || mission->IsForfeitable.Value != 0));
        StepOwnTrack();
        StepQuestion(client);
        base.Step();
    }

    /// <summary>vt+0x68 005C4EA0(id) (RET 4; raw): 1 to 3 the rows, a second time none; 4 the button at the side; 6 the scroll bar, which others hear too; 7 the back.</summary>
    public override bool OnAction(int id)
    {
        switch (id)
        {
            case >= 1 and <= Rows:
                if (id - 1 == ChosenC8)
                {
                    Choose(None);
                    return true;
                }
                EnbBridgeInterfaceMesh.PlaySound("TextClick03.wav"u8);
                Choose(id - 1);
                return true;
            case GiveUpId:
                EnbBridgeInterfaceMesh.PlaySound("TextClick03.wav"u8);
                if (_givesUpC0 && QuestionC4 is { } question) question.Ask(QuestionName, true, default, 0, false, false);
                else GiveUp();
                return true;
            case SliderId:
                int first = (int)EnbX87.Ftol(SliderB8!.Value_D4);
                if (FirstBC != first)
                {
                    FirstBC = first;
                    ShowList(true);
                }
                return false;
            case ActionOwnTrack:
                return PressOwnTrack();
            default:
                return id == BackId;
        }
    }

    /// <summary>005C4FC0(list) (RET 4; decompile, with its std::sort 005C7050..005C72C0): the missions that have a name, the one that began last first; those of the same time in their order. Reported: no sclient (line 0x139), no tree (0x13C), no missions
    /// yet (00B8274C, 0x13F). (Line 0x145, no mission in the array, cannot be.)</summary>
    private int ListMissions(EnbMissionAuxData** list)
    {
        if (Client40?.GetSClient() is not { } client)
        {
            EnbRetailReport.ReportFailIfTriggered(NoSClient, File, 0x139);
            return 0;
        }
        if (client.PlayerTree12C0 == null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoPlayer, File, 0x13C);
            return 0;
        }
        var missions = MissionsOf(client.PlayerTree12C0);
        if (missions == null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8274C, File, 0x13F);
            return 0;
        }
        return List(missions, list);
    }

    /// <summary>The same without what is missing: the missions of that list of the tree.</summary>
    internal static int List(EnbAuxDataObject* missions, EnbMissionAuxData** list)
    {
        int count = 0;
        for (int i = 0; i < Missions; i++)
        {
            var mission = (EnbMissionAuxData*)missions->Begin[i];
            if (mission->Name.Value == null || *mission->Name.Value == 0) continue;
            int at = count++;
            for (; at > 0 && list[at - 1]->StartTime.Value < mission->StartTime.Value; at--) list[at] = list[at - 1];
            list[at] = mission;
        }
        return count;
    }

    /// <summary>RebuildMissionLists 005C5330(all) (RET 4; raw): the rows whose mission is another one or has changed, and with <paramref name="all"/> those that have one or had one; then the scroll bar.</summary>
    private void ShowList(bool all)
    {
        var list = stackalloc EnbMissionAuxData*[Missions];
        int count = ListMissions(list);
        while (FirstBC != 0 && count < FirstBC + Rows)
        {
            FirstBC--;
            all = true;
        }
        for (int i = 0; i < Rows; i++)
        {
            var mission = FirstBC + i < count ? list[FirstBC + i] : null;
            if (mission == _shownCC[i] && !all && (mission == null || mission->Object.Property.State < 2))
            {
                ShowTime(i, true);
                continue;
            }
            _shownCC[i] = mission;
            ShowRow(i);
            if (i == ChosenC8) Choose(i);
        }
        if (SliderB8 is not { } slider) return;
        slider.SetRange(count, Rows, true);
        if ((int)EnbX87.Ftol(slider.Value_D4) != FirstBC) slider.SetValue(FirstBC, false);
    }

    private static ReadOnlySpan<byte> WithEnd(byte* text) => new(text, EnbGadget.TextOf(text).Length + 1);

    // A name with two digits and the rest: "Time%02d_TSI22A" and the like.
    private static ReadOnlySpan<byte> NameOf(Span<byte> into, ReadOnlySpan<byte> name, int number)
    {
        name.CopyTo(into);
        int at = into.IndexOf((byte)'#');
        into[at] = (byte)'0';
        into[at + 1] = (byte)('0' + number);
        return into[..name.Length];
    }

    private static void Append(ref EnbHeapString to, ReadOnlySpan<byte> text)
    {
        fixed (byte* p = text) to.Append(p, (uint)text.Length);
    }

    private static void Append(ref EnbHeapString to, int number)
    {
        Span<byte> digits = stackalloc byte[0xC];
        Utf8Formatter.TryFormat(number, digits, out int length);
        Append(ref to, digits[..length]);
    }

    /// <summary>005C5500(row) (RET 4; raw): its number, its name and what is to be done; without a mission all empty. The texts of the model that are not there are reported (lines 0x192, 0x197, 0x19C): they always are.</summary>
    private void ShowRow(int row)
    {
        var texts = EnbAttachedTexts.Instance!.Peek(Mesh84.Model1C);
        if (texts is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B827C4, File, 0x197);
            return;
        }
        Span<byte> number = stackalloc byte[0x20], buffer = stackalloc byte[0x20], buffer2 = stackalloc byte[0x20];
        number.Clear();
        "0_TSI22A"u8.CopyTo(number);
        number[0] += (byte)(row + 1);
        var count = EnbAttachedTexts.Instance.Get(number, Mesh84.Model1C);
        var title = NameOf(buffer, "WRAP_Title##_TSI22A\0"u8, row);
        var what = NameOf(buffer2, "WRAP_DESC##_TSI22A\0"u8, row);
        ShowTime(row, true);
        var mission = _shownCC[row];
        if (mission == null)
        {
            count.SetTextWidgetText(" \0"u8, 0);
            texts.SetLines(what, " \0"u8);
            texts.SetLines(title, " \0"u8);
            return;
        }
        number.Clear();
        Utf8Formatter.TryFormat(FirstBC + row + 1, number, out _);
        count.SetTextWidgetText(number, 0);
        texts.SetLines(title, WithEnd(mission->Name.Value));
        EnbHeapString text = default;
        text.Construct();
        SayStep(mission, ref text);
        texts.SetLines(what, new ReadOnlySpan<byte>(text.CStr(), (int)text.Length + 1));
        text.Destruct();
    }

    /// <summary>In line there: what is to be done now, or how it ended.</summary>
    internal static void SayStep(EnbMissionAuxData* mission, ref EnbHeapString text)
    {
        text.Erase(0, EnbHeapString.Npos);
        if (mission->IsComplete.Value != 0) Append(ref text, "Mission Complete!"u8);
        else if (mission->IsFailed.Value != 0) Append(ref text, "Mission Failed!"u8);
        else if (mission->IsExpired.Value != 0) Append(ref text, "Mission Expired!"u8);
        else
        {
            int stage = mission->Stage.Value;
            Append(ref text, "("u8);
            Append(ref text, stage);
            if (mission->StageCount.Value != 0)
            {
                Append(ref text, "/"u8);
                Append(ref text, mission->StageCount.Value);
            }
            Append(ref text, ") "u8);
            if (StageOf(mission, 0x1C2) is var at && at != null) Append(ref text, EnbGadget.TextOf(at->Text.Value));
        }
        TakeMarks(ref text);
    }

    // The stage the mission is in; below the first asserted ("stage_idx >= 0"). One behind the last: none, where retail reads behind the array.
    private static EnbMissionStageAuxData* StageOf(EnbMissionAuxData* mission, int line)
    {
        int stage = mission->Stage.Value - 1;
        if (stage < 0) EnbRetailReport.ReportAssertionFailure(NoStage, File, line);
        return (uint)stage < Stages ? (EnbMissionStageAuxData*)mission->Stages.Begin[stage] : null;
    }

    /// <summary>005C69D0(text) (cdecl; decompile): what stands between "&lt;" and "&gt;" goes, but only in a text in which such a mark ends.</summary>
    private static void TakeMarks(ref EnbHeapString text)
    {
        var bytes = new Span<byte>(text.CStr(), (int)text.Length + 1);
        int open = bytes.IndexOf((byte)'<');
        if (text.Length == 0 || open < 0 || bytes[open..].IndexOf((byte)'>') < 0) return;
        int to = 0;
        bool inside = false;
        foreach (byte c in bytes[..^1])
        {
            if (inside) inside = c != '>';
            else if (c == '<') inside = true;
            else bytes[to++] = c;
        }
        text.Erase((uint)to, EnbHeapString.Npos);
    }

    // In line in 005C5AC0: the milliseconds of a time, as much as an int holds.
    private static int Milliseconds(ref readonly EnbAuxDataTime time)
    {
        if (time.Value <= int.MaxValue) return (int)Math.Max(time.Value, int.MinValue);
        EnbRetailReport.ReportFailIfTriggered(0x00B73118, 0x00B7312C, 0xBE);
        return int.MaxValue;
    }

    /// <summary>RefreshMissionSlotTimerText 005C5AC0(row, without a mission too) (RET 8; raw): how long there is for the stage, or for the mission: "%d:%02d", hours and minutes, without the seconds; below a minute "%d secs"; empty when there is no end or it has come.</summary>
    private void ShowTime(int row, bool always)
    {
        var mission = _shownCC[row];
        if (mission == null && !always) return;
        Span<byte> text = stackalloc byte[0x20];
        var element = EnbAttachedTexts.Instance!.Get(NameOf(text, "Time##_TSI22A\0"u8, row), Mesh84.Model1C);
        int left = TimeLeft(mission, Client40!.FrameTime10BC);
        text.Clear();
        if (left < 1) text[0] = (byte)' ';
        else
        {
            int seconds = left / 1000, minutes = seconds / 60;
            Utf8Formatter.TryFormat(minutes == 0 ? seconds : minutes / 60, text, out int length);
            if (minutes == 0) " secs"u8.CopyTo(text[length..]);
            else
            {
                text[length] = (byte)':';
                Utf8Formatter.TryFormat(minutes % 60, text[(length + 1)..], out _, new System.Buffers.StandardFormat('D', 2));
            }
        }
        element.SetTextWidgetText(text, 0);
    }

    /// <summary>In line there: the milliseconds until the stage ends, or the mission; below 1 when there is no end or it has come.</summary>
    internal static int TimeLeft(EnbMissionAuxData* mission, uint now)
    {
        int end = 0;
        if (mission != null)
        {
            var stage = StageOf(mission, 0x1E9);
            if (stage != null && stage->IsTimed.Value != 0) end = Milliseconds(in mission->StageExpirationTime);
            else if (mission->IsTimed.Value != 0) end = Milliseconds(in mission->ExpirationTime);
        }
        return unchecked(end - (int)now);
    }

    /// <summary>ShowMissionDetailsForVisibleRow 005C5DB0(row) (RET 4; raw): that row, or none (-1): the server hears of it (0x44 with 8, and 9 when what is beside the list goes, before a new one too). What it gives, what it costs to fail, what it is about
    /// and its steps. (A row that is not there is reported, lines 0x210 and 0x211; nobody asks for one.)</summary>
    private void Choose(int row)
    {
        if (QuestionC4 is { Open7C: true }) QuestionC4.Close();
        AllowGiveUp(false);
        if (ChosenC8 != None) _rowsDC[ChosenC8]?.SetTexture(_plainB0);
        ChosenC8 = row;
        if (Client40?.GetSClient() is not { } client)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7DB1C, File, 0x21A);
            return;
        }
        if (PanelAC is not { } panel) return;
        var mission = row == None ? null : _shownCC[row];
        if (mission == null)
        {
            ChosenC8 = None;
            panel.SetHidden(true);
            client.SendUiTrigger(9);
            return;
        }
        if (!panel.IsHidden()) client.SendUiTrigger(9);
        client.SendUiTrigger(8);
        panel.SetHidden(false);
        _rowsDC[row]?.SetTexture(_chosenB4);

        if (EnbAttachedTexts.Instance!.Peek(panel) is { } texts)
        {
            EnbHeapString text = default;
            text.Construct();
            SayAll(mission, ref text);
            texts.SetLines("WRAP_DESC_DETAIL_TSI22A\0"u8, new ReadOnlySpan<byte>(text.CStr(), (int)text.Length + 1));
            text.Destruct();
            texts.SetLines("WRAP_Title_Detail_TSI22A\0"u8, WithEnd(mission->Name.Value));
        }
        bool over = IsOver(mission);
        _givesUpC0 = !over && mission->IsForfeitable.Value != 0;
        if (!over && !_givesUpC0) return;
        EnbAttachedTexts.Instance.Get(GiveUpText, panel).SetTextWidgetText(over ? "Clear\0"u8 : "Forfeit\0"u8, 0);
        if (!client.IsTalkOpen1298) AllowGiveUp(true);
    }

    /// <summary>In line there: what it gives, what it costs to fail, what it is about, and its steps.</summary>
    internal static void SayAll(EnbMissionAuxData* mission, ref EnbHeapString text)
    {
        text.Erase(0, EnbHeapString.Npos);
        AppendPart(ref text, "Reward: "u8, mission->Reward.Value);
        AppendPart(ref text, "Failure: "u8, mission->FailureConsequence.Value);
        AppendPart(ref text, default, mission->Summary.Value);
        Append(ref text, "Mission Steps:\n"u8);
        for (int i = 0; i < mission->StageCount.Value; i++)
        {
            var step = i < Stages ? EnbGadget.TextOf(((EnbMissionStageAuxData*)mission->Stages.Begin[i])->Text.Value) : "Error: Designer exceeded MAX_STAGES"u8;
            if (step.IsEmpty) break;
            Append(ref text, i + 1);
            Append(ref text, ". "u8);
            Append(ref text, step);
            Append(ref text, "\n"u8);
        }
        TakeMarks(ref text);
    }

    private static void AppendPart(ref EnbHeapString to, ReadOnlySpan<byte> before, byte* text)
    {
        var part = EnbGadget.TextOf(text);
        if (part.IsEmpty) return;
        Append(ref to, before);
        Append(ref to, part);
        Append(ref to, "\n\n"u8);
    }

    /// <summary>005C6610 (decompile): the answer to the question; it goes while somebody talks to the player.</summary>
    private void StepQuestion(IEnbInterfaceClient client)
    {
        if (QuestionC4 is not { Open7C: true } question) return;
        if (client.IsTalkOpen1298)
        {
            question.Close();
            return;
        }
        int answer = question.TakeAnswer(QuestionName);
        if (answer == 0) return;
        question.Close();
        if (answer == 1) GiveUp();
    }

    /// <summary>005C66D0 (decompile): the server hears that the mission is given up (0x86, 0089C640, with a sound), or that it can go (0x87, 0089C880). Reported: no row (line 0x2B0), no mission in it (0x2B1).</summary>
    private void GiveUp()
    {
        if (ChosenC8 == None)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B829A8, File, 0x2B0);
            return;
        }
        var mission = _shownCC[ChosenC8];
        if (mission == null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B82980, File, 0x2B1);
            return;
        }
        if (_givesUpC0)
        {
            Client40!.SendMissionForfeit(mission->ID.Value);
            EnbBridgeInterfaceMesh.PlaySound("Mission_Forfeited"u8);
        }
        else Client40!.SendMissionDismissal(mission->ID.Value);
        Choose(None);
    }
}
