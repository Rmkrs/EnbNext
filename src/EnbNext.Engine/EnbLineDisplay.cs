using System.Numerics;
using System.Runtime.CompilerServices;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The lines of text over the picture (the sclient's +0x1280; 0x100 bytes, vtable 00AF2930; ui_line_display.cpp 005A4B50..005A8A87): what the server says there, and what becomes of the missions. One line at a time, those with the smaller
/// number first; what was shown can be looked at again, thirty lines back. The texts stand in the fonts of fc_line_display.ini, one for each kind of line; a "super line" is a kind of ephemeral.ini, which has a text and up to five fonts of which one
/// is drawn by lot. Managed with the other windows; the lines and the kinds are on the retail heap. Type: base +0x84, +0x100. <para>Not called and not ported: 005A8310, the end of a line that is looked at again, and 005A8B60, a kind by its name,
/// which stands in line in 005A7A80.</para></summary>
public sealed unsafe class EnbLineDisplay : EnbInterfaceWindow, IEnbServerLines, IEnbFontUser
{
    /// <summary>00B80D7C: ui_line_display.cpp.</summary>
    private const uint File = 0x00B80D7C, NoManager = 0x00B7D218, NoSClient = 0x00B766B4;
    private const int PreviousId = 1, NextId = 2;
    /// <summary>How many lines are kept, and how long one of them is shown again.</summary>
    internal const int MostKept = 30, ShownAgainMs = 5000;
    /// <summary>What a line about a mission has: the time, and the number of what is over and of a new stage.</summary>
    private const int MissionMs = 5000, MissionEnds = 3, MissionGoesOn = 7, SuperLinePriority = 2;
    /// <summary>Where the lines stand: C3210000.</summary>
    private const float Height = -161f;
    private const int MaxFonts = 5;

    private static ReadOnlySpan<byte> LayoutFile => "fc_line_display.ini\0"u8;
    private static ReadOnlySpan<byte> MessageLine => "MessageLine\0"u8; // 00B80E28
    private static readonly byte* s_missions = EnbInternedText.Intern("Missions"u8); // 00B80F44

    /// <summary>A line that waits, is shown, or was (0x28 bytes).</summary>
    internal struct Line
    {
        /// <summary>+0 / +0x10: its text and its font.</summary>
        public EnbHeapString Text00, Font10;
        /// <summary>+0x20: how long it is still shown, in milliseconds; 0: until its font has done with it.</summary>
        public uint TimeMs20;
        /// <summary>+0x24: the smaller the sooner.</summary>
        public uint Priority24;
    }

    [InlineArray(MaxFonts)]
    internal struct Fonts { private EnbHeapString _first; }

    /// <summary>A kind of super line, a section "Ephemeral-00" of ephemeral.ini (0x88 bytes).</summary>
    internal struct Ephemeral
    {
        /// <summary>+0 / +0x10: its name and its text.</summary>
        public EnbHeapString Type00, Text10;
        /// <summary>+0x20: its fonts; +0x70: the chance of each, together with those before it; +0x84: of all.</summary>
        public Fonts Fonts20;
        /// <summary>+0x70.</summary>
        public fixed int Chances70[MaxFonts];
        /// <summary>+0x84.</summary>
        public int All84;
    }

    /// <summary>+0x84: the line that is shown.</summary>
    internal Line* Current84;
    /// <summary>+0x88: those that wait; the first of them is the one that is shown.</summary>
    internal EnbHeapVector<nint> Waiting88;
    /// <summary>+0x98: those that were shown, the last one last.</summary>
    internal EnbHeapVector<nint> Kept98;
    /// <summary>+0xA8: which of them is looked at again; -1 none.</summary>
    public int KeptAtA8 { get; private set; } = -1;
    /// <summary>+0xAC: the line that is shown is one of them.</summary>
    public bool IsAgainAC { get; private set; }
    /// <summary>+0xAD: the view is that of the station.</summary>
    public bool IsStationAD { get; private set; } = true;
    /// <summary>+0xB8: the missions were there before: only what changes is told.</summary>
    public bool KnowsMissionsB8 { get; private set; }
    /// <summary>+0xBC: the kinds of super line by their names.</summary>
    internal EnbHeapStringMap<nint> KindsBC;
    /// <summary>+0xD4: the fonts by their names, each the number of its element here.</summary>
    internal EnbHeapStringMap<int> FontsD4;
    private readonly List<EnbInterfaceTextElementRenderObj> _elements = [];
    /// <summary>+0xEC: the font of the line that is shown.</summary>
    internal EnbHeapString FontEC;
    /// <summary>+0xFC: the line that is shown ends with its font.</summary>
    public bool EndsWithFontFC { get; private set; } = true;

    /// <summary>ConstructClientSubsystem1280 005A5410(client) (RET 4). No client is asserted (00B80D74, line 0xAC).</summary>
    public EnbLineDisplay(IEnbInterfaceClient? client) : base((EnbUiView?)null, null, 0x100)
    {
        Waiting88.Construct();
        Kept98.Construct();
        KindsBC.Construct();
        FontsD4.Construct();
        FontEC.Construct();
        (_styles = EnbTextStyleManager.Instance)?.FontUsers.Add(this);
        EnbInterfaceLayoutMap.Instance!.Load(EnbGameFiles.Factory, LayoutFile);
        Client40 = client;
        if (client is null) EnbRetailReport.ReportAssertionFailure(0x00B80D74, File, 0xAC);
    }

    /// <summary>vt+0 005A56D0 -> 005A58A0 (decompile): the layout, the line that is shown, the lines, the kinds, the fonts.</summary>
    protected override void Destruct()
    {
        _styles?.FontUsers.Remove(this);
        EnbInterfaceLayoutMap.Instance!.Release(EnbGameFiles.Factory, LayoutFile);
        EndLine();
        Free(ref Waiting88);
        Free(ref Kept98);
        KindsBC.Destruct(&FreeKind);
        FontsD4.Destruct();
        foreach (var element in _elements) element.ReleaseRef();
        _elements.Clear();
        FontEC.Destruct();
        base.Destruct();
    }

    private static void Free(ref EnbHeapVector<nint> lines)
    {
        foreach (nint line in lines.Entries) Free((Line*)line);
        lines.Destruct();
    }

    private static void Free(Line* line)
    {
        line->Font10.Destruct();
        line->Text00.Destruct();
        EnbRetailHeap.FreeMemory(line);
    }

    // 005A5CC0
    private static void FreeKind(nint* value)
    {
        var kind = (Ephemeral*)*value;
        for (int i = MaxFonts - 1; i >= 0; i--) kind->Fonts20[i].Destruct();
        kind->Text10.Destruct();
        kind->Type00.Destruct();
        EnbRetailHeap.FreeMemory(kind);
    }

    /// <summary>vt+0x54 005A5DA0 (decompile): the kinds of ephemeral.ini and the fonts of fc_line_display.ini ("STR-1" and on), all of them one level under the interface.</summary>
    public override void Load()
    {
        Span<byte> room = stackalloc byte[0x40];
        using var kinds = new EnbIniClass();
        kinds.LoadFile(EnbGameFiles.Factory, "ephemeral.ini");
        KindsBC.Clear(&FreeKind);
        for (int i = 0; kinds.FindSection(Name(room, "Ephemeral-"u8, i, 2)) is not null; i++)
        {
            var kind = ReadKind(kinds, Name(room, "Ephemeral-"u8, i, 2));
            nint* value = KindsBC.FindOrAdd(&kind->Type00);
            if (*value != 0) FreeKind(value); // retail forgets the first one of two with the same name
            *value = (nint)kind;
        }
        FontsD4.Clear();
        using var fonts = new EnbIniClass();
        fonts.LoadFile(EnbGameFiles.Factory, "fc_line_display.ini");
        for (int i = 1; fonts.FindSection(Name(room, "STR-"u8, i, 1)) is not null; i++)
        {
            var style = EnbSkillNames.TextOf(fonts, Name(room, "STR-"u8, i, 1), "StringID"u8, " "u8);
            byte[] named = [.. style, 0];
            var element = new EnbInterfaceTextElementRenderObj(named, null, null);
            element.SetStaticSortLevel(1);
            *FontsD4.FindOrAdd(style) = _elements.Count;
            _elements.Add(element);
        }
    }

    private static ReadOnlySpan<byte> Name(Span<byte> room, ReadOnlySpan<byte> name, int number, int digits)
    {
        name.CopyTo(room);
        number.TryFormat(room[name.Length..], out int written, digits == 2 ? "D2" : "D", System.Globalization.CultureInfo.InvariantCulture);
        return room[..(name.Length + written)];
    }

    /// <summary>005A4B50(number, file) (RET 8; decompile, raw 005A4EE0..005A4F0C for the chance): "Type", "Text", and a pair "FontType00" and "FontChance00" for each font. Not as in retail: a sixth font is left out, where retail writes behind the
    /// five.</summary>
    private static Ephemeral* ReadKind(EnbIniClass ini, ReadOnlySpan<byte> section)
    {
        var kind = EnbRetailHeap.AllocateMemory<Ephemeral>();
        *kind = default;
        kind->Type00.Construct();
        kind->Text10.Construct();
        for (int i = 0; i < MaxFonts; i++) kind->Fonts20[i].Construct();
        Set(ref kind->Type00, EnbSkillNames.TextOf(ini, section, "Type"u8, " "u8));
        Set(ref kind->Text10, EnbSkillNames.TextOf(ini, section, "Text"u8, " "u8));
        Span<byte> room = stackalloc byte[0x40];
        for (int i = 0; i < MaxFonts && ini.FindEntry(section, Name(room, "FontType"u8, i, 2)) is not null; i++)
        {
            Set(ref kind->Fonts20[i], EnbSkillNames.TextOf(ini, section, Name(room, "FontType"u8, i, 2), " "u8));
            kind->All84 = (int)(float)(kind->All84 + (double)ini.GetFloat(section, Name(room, "FontChance"u8, i, 2), 0f));
            kind->Chances70[i] = kind->All84;
        }
        return kind;
    }

    private static void Set(ref EnbHeapString to, ReadOnlySpan<byte> text)
    {
        fixed (byte* p = text) to.Assign(p, (uint)text.Length);
    }

    // ---- as a window ----

    /// <summary>vt+0x58 005A6500: the missions that are there are not told.</summary>
    public override void Open()
    {
        KnowsMissionsB8 = false;
        OpenBase();
    }

    /// <summary>vt+0x5C 005A6520.</summary>
    public override void Close()
    {
        EndLine();
        CloseBase();
    }

    /// <summary>vt+0x70 005A6550(keys) (RET 4). None are reported (line 0x11B).</summary>
    protected override void AddKeys(IEnbClientKeys? keys)
    {
        if (keys is null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoManager, File, 0x11B);
            return;
        }
        keys.AddKeys(Keys4C, "Prev Ephemeral History"u8, PreviousId);
        keys.AddKeys(Keys4C, "Next Ephemeral History"u8, NextId);
    }

    /// <summary>vt+0x74 005A6780(keys) (RET 4). None are reported (line 0x122).</summary>
    protected override void RemoveKeys(IEnbClientKeys? keys)
    {
        if (keys is null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoManager, File, 0x122);
            return;
        }
        keys.RemoveKeys(Keys4C, "Prev Ephemeral History"u8);
        keys.RemoveKeys(Keys4C, "Next Ephemeral History"u8);
    }

    /// <summary>vt+0x7C 005A7E80(view, open) (RET 8; raw): in the main view and in that of the station, and in no other. No sclient is reported (line 0x253).</summary>
    public override void SetView(EnbUiView? view, bool open)
    {
        EndLine();
        var sclient = Client40?.GetSClient();
        if (sclient is null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoSClient, File, 0x253);
            view = null;
        }
        float height = 0f;
        if (view is not null)
        {
            if (sclient!.IsMainView1354(view)) (height, IsStationAD) = (Height, false);
            else if (sclient.IsStationView135C(view)) (height, IsStationAD) = (Height, true);
            else view = null;
        }
        for (var font = FontsD4.First(); font != null; font = FontsD4.Next(font)) _elements[font->Value].SetPosition(new Vector3(0f, height, 0f));
        SetViewBase(view, open);
    }

    /// <summary>vt+0x60 005A69B0 (decompile, raw 005A6C89..005A6F1E), once a frame: the news of the missions; the time of the line that is shown, and at its end the next one. A line without a time stays until its font has done with it: that has been
    /// closed, or has nothing to do. One that is looked at again comes before those that wait, but not before one without a time.</summary>
    public override void Step()
    {
        StepMissions();
        if (Scene44 is not { } scene) return;
        if (Current84 != null && !StepLine()) return;
        if (Current84 != null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B73810, File, 0x177);
            Current84 = null;
        }
        if (Waiting88.Count != 0) Current84 = (Line*)Waiting88[0];
        if (Current84 == null || Current84->TimeMs20 != 0)
        {
            if (KeptAtA8 >= 0)
            {
                Current84 = (Line*)Kept98[KeptAtA8];
                Current84->TimeMs20 = ShownAgainMs;
                IsAgainAC = true;
            }
            if (Current84 == null) return;
        }
        FontEC.Assign(in Current84->Font10);
        if (GetFont(FontEC.CStr()) is not { } font) return;
        EndsWithFontFC = Current84->TimeMs20 == 0;
        font.SetActiveColour(IsAgainAC);
        if (IsAgainAC) ShowAgain(font);
        else font.SetTextWidgetText(Whole(ref Current84->Text00), 1);
        // The lines over the chat stand on it.
        if ((FontEC.Span.SequenceEqual("Simple"u8) || FontEC.Span.SequenceEqual(MessageLine[..^1])) && Client40?.GetSClient()?.ChatPanel127C?.LowerEdge138 is { } edge)
            font.SetPosition(new Vector3(0f, edge, 0f));
        var sort = new EnbLocalInterfaceSort(this);
        font.AddToScene(scene);
        sort.Close();
    }

    // 006CE420 with "(%d) %s" 00B80E40: 1 for the last one that was kept; at most 0x3FF letters.
    private void ShowAgain(EnbInterfaceTextElementRenderObj font)
    {
        Span<byte> text = stackalloc byte[0x400];
        text.Clear();
        var print = new EnbCrtSnprintf(text[..0x3FF], "(%d) %s"u8);
        print.Int(Kept98.Count - KeptAtA8);
        print.Str(Current84->Text00.Span);
        print.End();
        font.SetTextWidgetText(text, 2);
    }

    private static ReadOnlySpan<byte> Whole(ref EnbHeapString text) => new(text.CStr(), (int)text.Length + 1);

    // 005A69DE..005A6C82: false while it is still shown. One that waited goes to those that were shown.
    private bool StepLine()
    {
        var line = Current84;
        bool isFirst = Waiting88.Count != 0 && (nint)line == Waiting88[0];
        if (line->TimeMs20 == 0)
        {
            if (GetFont(FontEC.CStr()) is not { } font) return false;
            if (!(font.Field440 == 2 && font.IsComplete()) && font.Field440 != 3 && !font.IsStill006D89C0()) return false;
            if (isFirst) Keep();
            EndLine();
            return true;
        }
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        uint time = dx8.TextureClock - dx8.PreviousTextureClock;
        if (time < line->TimeMs20)
        {
            if (!IsAgainAC && Waiting88.Count != 0 && !isFirst)
            {
                // Another one came that is sooner; this one waits behind it, with the time it has left.
                EndLine();
                return true;
            }
            line->TimeMs20 -= time; // never 0 (asserted in retail, 00B80E4C, line 0x15B)
            return false;
        }
        line->TimeMs20 = 0;
        if (IsAgainAC) KeptAtA8 = -1;
        else if (isFirst)
        {
            while (Kept98.Count >= MostKept)
            {
                Free((Line*)Kept98[0]);
                RemoveFirst(ref Kept98);
            }
            Keep();
        }
        EndLine();
        return true;
    }

    private void Keep()
    {
        Kept98.Append((nint)Current84);
        RemoveFirst(ref Waiting88);
    }

    private static void RemoveFirst(ref EnbHeapVector<nint> lines)
    {
        lines.Entries[1..].CopyTo(lines.Entries);
        lines.Last--;
    }

    /// <summary>005A8100 (thunk 004126D9; decompile): no line is shown any more: every font leaves its scene.</summary>
    private void EndLine()
    {
        FontEC.Erase(0, EnbHeapString.Npos);
        EndsWithFontFC = false;
        for (var font = FontsD4.First(); font != null; font = FontsD4.Next(font))
        {
            var element = _elements[font->Value];
            if (element.PeekScene() is not null) element.RemoveFromScene();
        }
        Current84 = null;
        IsAgainAC = false;
    }

    /// <summary>vt+0x68 005A70B0(id) (RET 4; decompile): the line before the one that is looked at, or the one after it; behind the last one those that wait go on. When none is looked at, the first key takes the line away that is shown, and the second one ends
    /// it.</summary>
    public override bool OnAction(int id)
    {
        if (id == PreviousId)
        {
            if (KeptAtA8 == -1)
            {
                if (!EndsWithFontFC && FontEC.Length != 0) EndLine();
                KeptAtA8 = Kept98.Count - 1;
                return true;
            }
            EndAgain();
            KeptAtA8 = KeptAtA8 > 0 ? KeptAtA8 - 1 : -1;
        }
        else if (id == NextId)
        {
            if (KeptAtA8 == -1)
            {
                if (Current84 != null && Current84->TimeMs20 != 0) Current84->TimeMs20 = 1;
                return true;
            }
            if (++KeptAtA8 >= Kept98.Count) KeptAtA8 = -1;
            EndAgain();
        }
        return true;
    }

    private void EndAgain()
    {
        if (!IsAgainAC || Current84 == null) return;
        Current84->TimeMs20 = 0;
        EndLine();
    }

    // 005A8C70 and 005A80D0.
    internal EnbInterfaceTextElementRenderObj? GetFont(byte* name)
    {
        int* at = FontsD4.Find(EnbGadget.TextOf(name));
        return at == null ? null : _elements[*at];
    }

    // ---- what is said ----

    /// <summary>005A7690(text, milliseconds, font, priority) (RET 0x10; decompile): cut into lines of 575 units of its font, each a line of its own, with dots where it goes on; behind those that are as soon as it. A font that is not there: nothing.</summary>
    public void Show(byte* text, int milliseconds, byte* kind, int priority)
    {
        if (text == null || kind == null || GetFont(kind) is not { } font) return;
        var wrap = new EnbTextWrap { Font28 = font.Font };
        wrap.Wrap(text, 575f, 0);
        int count = wrap.LineCount, place = 0;
        while (place < Waiting88.Count && ((Line*)Waiting88[place])->Priority24 <= (uint)priority) place++;
        for (int i = count - 1; i >= 0; i--)
        {
            var line = EnbRetailHeap.AllocateMemory<Line>();
            line->Text00 = default;
            line->Font10 = default;
            line->Text00.Construct();
            line->Font10.Construct();
            line->Font10.Assign(kind);
            Cut(ref line->Text00, wrap.Line(i), count, i);
            line->TimeMs20 = (uint)milliseconds;
            line->Priority24 = (uint)priority;
            nint value = (nint)line;
            Waiting88.Insert(place, &value);
        }
        wrap.Destruct();
    }

    // ---- Next's own: another size of the window (EnbFontsAgain.cs) ----

    private readonly EnbTextStyleManager? _styles;

    /// <summary>What waits and what was shown is cut anew; the line that is shown begins again, with the time it has left.</summary>
    void IEnbFontUser.FontsChosenAgain()
    {
        if (Current84 != null) EndLine();
        KeptAtA8 = -1;
        CutAgain(ref Waiting88);
        CutAgain(ref Kept98);
        while (Kept98.Count > MostKept)
        {
            Free((Line*)Kept98[0]);
            RemoveFirst(ref Kept98);
        }
    }

    // The lines of one text follow each other, and each but the last ends with the dots with which the next one begins.
    private void CutAgain(ref EnbHeapVector<nint> lines)
    {
        nint[] old = lines.Entries.ToArray();
        lines.Clear();
        for (int i = 0, next; i < old.Length; i = next)
        {
            var first = (Line*)old[i];
            for (next = i + 1; next < old.Length && Ends((Line*)old[next - 1]) && Begins((Line*)old[next]) && first->Font10.Span.SequenceEqual(((Line*)old[next])->Font10.Span);) next++;
            var last = (Line*)old[next - 1];
            if (GetFont(first->Font10.CStr()) is not { } font)
            {
                for (int k = i; k < next; k++) lines.Append(old[k]);
                continue;
            }

            bool begins = Begins(first), ends = Ends(last);
            var whole = new List<byte>();
            for (int k = i; k < next; k++)
            {
                var part = ((Line*)old[k])->Text00.Span;
                if (Begins((Line*)old[k])) part = part[3..];
                if (Ends((Line*)old[k])) part = part[..Math.Max(0, part.Length - 3)];
                if (k > i) whole.Add((byte)' ');
                whole.AddRange(part);
            }

            whole.Add(0);
            var wrap = new EnbTextWrap { Font28 = font.Font };
            fixed (byte* text = whole.ToArray()) wrap.Wrap(text, 575f, 0);
            int count = wrap.LineCount;
            for (int k = 0; k < count; k++)
            {
                var line = EnbRetailHeap.AllocateMemory<Line>();
                line->Text00 = default;
                line->Font10 = default;
                line->Text00.Construct();
                line->Font10.Construct();
                line->Font10.Assign(first->Font10.CStr());
                if (k > 0 || begins) EnbSkillNames.Append(ref line->Text00, "..."u8);
                line->Text00.Append(wrap.Line(k));
                if (k < count - 1 || ends) EnbSkillNames.Append(ref line->Text00, "..."u8);
                line->TimeMs20 = k == 0 ? first->TimeMs20 : last->TimeMs20;
                line->Priority24 = first->Priority24;
                lines.Append((nint)line);
            }

            wrap.Destruct();
            for (int k = i; k < next; k++)
                if (count > 0) Free((Line*)old[k]);
                else lines.Append(old[k]);
        }
    }

    private static bool Begins(Line* line) => line->Text00.Span.StartsWith("..."u8);
    private static bool Ends(Line* line) => line->Text00.Span is { Length: > 3 } text && text.EndsWith("..."u8);

    /// <summary>005A72B0(text, line, lines, number) (decompile): "..." (00B750A8) where the text goes on.</summary>
    private static void Cut(ref EnbHeapString text, byte* line, int count, int number)
    {
        if (number != 0) EnbSkillNames.Append(ref text, "..."u8);
        text.Append(line);
        if (number != count - 1) EnbSkillNames.Append(ref text, "..."u8);
    }

    /// <summary>005A7A80(name) (RET 4; decompile): the text of that kind of ephemeral.ini in one of its fonts, until that has done with it. A kind that is not there: nothing.</summary>
    public void ShowSuperLine(byte* text)
    {
        if (text == null) return;
        nint* found = KindsBC.Find(EnbGadget.TextOf(text));
        if (found == null) return;
        var kind = (Ephemeral*)*found;
        Show(kind->Text10.CStr(), 0, DrawFont(kind), SuperLinePriority);
    }

    // 005A5080: one of its fonts by lot; none when the number is that of all.
    private static byte* DrawFont(Ephemeral* kind)
    {
        int drawn = EnbGameRandom.Bdbb84.Pick(0, kind->All84);
        for (int i = 0; i < MaxFonts; i++) if (drawn < kind->Chances70[i] && kind->Fonts20[i].Length != 0) return kind->Fonts20[i].CStr();
        return EnbInternedText.Empty;
    }

    /// <summary>005A7DE0 (thunk 0041721F; decompile): those that wait count as shown.</summary>
    public void Clear()
    {
        foreach (nint line in Waiting88.Entries) Kept98.Append(line);
        Waiting88.Clear();
        EndLine();
    }

    // ---- the missions ----

    /// <summary>ProcessMissionUpdateNotifications 005A8350 (decompile, raw 005A8350..005A8460): what the last update of the player's missions says, each with a line and one sound for all that is new of it. The first time nothing is told. No sclient (line
    /// 0x292), no tree of the player (0x295) and no mission in the list (0x29F) are reported, a stage below 1 asserted (0x2DF).</summary>
    private void StepMissions()
    {
        if (Client40?.GetSClient() is not { } sclient)
        {
            EnbRetailReport.ReportFailIfTriggered(NoSClient, File, 0x292);
            return;
        }
        var player = sclient.PlayerTree12C0;
        if (player == null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7F154, File, 0x295);
            return;
        }
        EnbAuxDataName name = default;
        name.Construct(s_missions);
        var missions = EnbAuxDataTrees.FindArray<EnbMissionAuxData>(player, &name);
        if (missions == null || missions->Property.State <= 1) return;
        if (KnowsMissionsB8)
        {
            for (int i = 0; i < missions->End - missions->Begin; i++)
            {
                var mission = (EnbMissionAuxData*)missions->Begin[i];
                if (mission == null) EnbRetailReport.ReportFailIfTriggered(0x00B80F34, File, 0x29F);
                else if (mission->Name.Value != null && *mission->Name.Value != 0) StepMission(mission);
            }
        }
        KnowsMissionsB8 = true;
    }

    private static bool IsNewAndSet(ref EnbAuxDataValue<byte> value) => value.Property.State > 1 && value.Value != 0;

    private void StepMission(EnbMissionAuxData* mission)
    {
        int stage = mission->Stage.Value;
        bool isNewStage = mission->Stage.Property.State > 1;
        ReadOnlySpan<byte> sound = default;
        var title = EnbGadget.TextOf(mission->Name.Value);
        EnbHeapString text = default;
        text.Construct();
        Span<byte> number = stackalloc byte[0x40];
        if (isNewStage)
        {
            if (stage < 2 && mission->HasGivenNewMissionMessage.Value == 0) (Client40?.GetSClient() as EnbSClient)?.OwnMissions?.HearNew(mission->ID.Value); // Next's own
            if (stage < 2) sound = mission->HasGivenNewMissionMessage.Value != 0 ? "Mission_Updated\0"u8 : "Mission_New\0"u8;
            else
            {
                EnbSkillNames.Append(ref text, EnbSkillNames.Numbered(number, "Completed Stage "u8, stage - 1));
                EnbSkillNames.Append(ref text, " of "u8);
                EnbSkillNames.Append(ref text, title);
                EnbSkillNames.Append(ref text, "."u8);
                Say(ref text, MissionEnds);
            }
        }
        if (IsNewAndSet(ref mission->IsComplete)) End(" Completed!"u8, "Mission_Accomplished\0"u8, title, ref text, ref sound);
        else if (IsNewAndSet(ref mission->IsExpired)) End(" Time Expired!"u8, "Mission_Failed\0"u8, title, ref text, ref sound);
        else if (IsNewAndSet(ref mission->IsFailed)) End(" Failed!"u8, "Mission_Failed\0"u8, title, ref text, ref sound);
        else if (isNewStage)
        {
            text.Erase(0, EnbHeapString.Npos);
            EnbSkillNames.Append(ref text, EnbSkillNames.Numbered(number, "("u8, stage));
            if (mission->StageCount.Value != 0) EnbSkillNames.Append(ref text, EnbSkillNames.Numbered(number, "/"u8, mission->StageCount.Value));
            EnbSkillNames.Append(ref text, ") "u8);
            if (stage < 1) EnbRetailReport.ReportAssertionFailure(0x00B80E6C, File, 0x2DF);
            // Not as in retail: a stage that is not in the list has no text, where retail reads behind it.
            else if (stage <= mission->Stages.End - mission->Stages.Begin) EnbSkillNames.Append(ref text, EnbGadget.TextOf(((EnbMissionStageAuxData*)mission->Stages.Begin[stage - 1])->Text.Value));
            Say(ref text, MissionGoesOn);
            if (sound.IsEmpty) sound = "Mission_Updated\0"u8;
        }
        if (!sound.IsEmpty) EnbRslSoundSystem.LoadAudioResource(sound, 2);
        text.Destruct();
    }

    private void End(ReadOnlySpan<byte> how, ReadOnlySpan<byte> says, ReadOnlySpan<byte> title, ref EnbHeapString text, ref ReadOnlySpan<byte> sound)
    {
        text.Erase(0, EnbHeapString.Npos);
        EnbSkillNames.Append(ref text, title);
        EnbSkillNames.Append(ref text, how);
        ShowMission(ref text, MissionEnds);
        if (sound.IsEmpty) sound = says;
    }

    private void Say(ref EnbHeapString text, int priority)
    {
        RemoveTags(ref text);
        ShowMission(ref text, priority);
    }

    private void ShowMission(ref EnbHeapString text, int priority)
    {
        fixed (byte* font = MessageLine) Show(text.CStr(), MissionMs, font, priority);
    }

    /// <summary>005C69D0(text) (cdecl; decompile): without what stands between &lt; and &gt;. A text in which no &gt; follows a &lt; stays as it is.</summary>
    internal static void RemoveTags(ref EnbHeapString text)
    {
        int length = (int)text.Length, to = 0;
        byte* clean = (byte*)EnbRetailHeap.AllocateMemory((uint)length + 1), from = text.CStr();
        bool isInside = false, any = false;
        for (int i = 0; i < length; i++)
        {
            if (isInside)
            {
                if (from[i] == (byte)'>') (isInside, any) = (false, true);
            }
            else if (from[i] == (byte)'<') isInside = true;
            else clean[to++] = from[i];
        }
        if (any)
        {
            clean[to] = 0;
            text.Assign(clean);
        }
        EnbRetailHeap.FreeMemory(clean);
    }
}
