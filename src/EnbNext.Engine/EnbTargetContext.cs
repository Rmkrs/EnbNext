using System.Globalization;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What the <see cref="EnbTargetContextMonitor"/> tells of a target (0xC bytes, vtable 00AF3894; ui_mfd_extended_context.h). Counted in retail, with one owner. Type: +0xC.</summary>
public abstract unsafe class EnbTargetContext(EnbTargetDisplay owner)
{
    /// <summary>00B82378: ui_mfd_extended_context_harvestable.cpp.</summary>
    protected const uint File = 0x00B82378;
    /// <summary>+8.</summary>
    protected readonly EnbTargetDisplay Owner08 = owner;

    /// <summary>vt+4, at the last release.</summary>
    public virtual void Destroy() { }
    /// <summary>vt+8.</summary>
    public abstract void Show();
    /// <summary>vt+0xC.</summary>
    public abstract void Hide();
    /// <summary>vt+0x10.</summary>
    public abstract void Step();

    /// <summary>005BF4F0 with 005BF790(player, object): what can be mined, when the object can be and the player has the skill "Prospect"; while the server has not told what there is, one
    /// that waits for it. What is missing is reported: the skill (line 0x34), the sclient (0x37), its tree (0x3A), the skills in it (0x3F), the object's tree (0x48) and the list in that
    /// (0x4F).</summary>
    public static EnbTargetContext? Create(EnbClientGameObject target, EnbTargetDisplay owner)
    {
        if (!target.IsHarvestable()) return null;
        var client = owner.Client40?.GetSClient();
        int skill = client?.FindSkill(s_prospect) ?? 0;
        if (skill == -1) return Missing(0x00B82340, 0x34);
        if (client is null) return Missing(0x00B82330, 0x37);
        if (client.PlayerTree12C0 == null) return Missing(0x00B82314, 0x3A);
        EnbAuxDataName name = default;
        name.Construct(s_skills);
        var skills = EnbAuxDataTrees.FindArray<EnbSkillAuxData>(client.PlayerTree12C0, &name);
        // A number outside the list cannot come from the skills' own table; retail would read past the end.
        if (skills == null || skills->Property.State == 0 || (uint)skill >= (ulong)(skills->End - skills->Begin)) return Missing(0x00B82304, 0x3F);
        if (((EnbSkillAuxData*)skills->Begin[skill])->Level.Value == 0) return null;
        if (target.AuxDataTree == null) return Missing(0x00B822F0, 0x48);
        name = default;
        name.Construct(EnbAuxDataNames.HarvestableResources);
        var resources = EnbAuxDataTrees.FindArray<EnbItemAuxData>(target.AuxDataTree, &name);
        if (resources == null) return Missing(0x00B822D0, 0x4F);
        return resources->Property.State != 0 ? new EnbHarvestContext(target, owner) : new EnbWaitingContext(target, resources, owner);
    }

    private static readonly byte* s_skills = EnbInternedText.Intern("RPGInfo.Skills"u8), s_prospect = EnbInternedText.Intern("Prospect"u8);

    private static EnbTargetContext? Missing(uint text, int line)
    {
        EnbRetailReport.ReportFailIfTriggered(text, File, line);
        return null;
    }
}

/// <summary>One that waits until a part of the target's tree is there, and then is the real one (0x20 bytes, vtable 00AF395C; ui_mfd_extended_context.h 005C0B70..005C0F10). Type: base +0xC,
/// +0x20.</summary>
public sealed unsafe class EnbWaitingContext(EnbClientGameObject target, EnbAuxDataObject* part, EnbTargetDisplay owner) : EnbTargetContext(owner)
{
    /// <summary>+0x10.</summary>
    private readonly EnbClientGameObject _target10 = target;
    /// <summary>+0x14: in the target's tree, which lives as long as the target; the display lets the target go before that.</summary>
    private readonly EnbAuxDataObject* _part14 = part;
    /// <summary>+0x18.</summary>
    public EnbTargetContext? Context18 { get; private set; }
    /// <summary>+0x1C.</summary>
    private bool _shown1C;

    /// <summary>005C0EE0 -&gt; 005C0F10.</summary>
    public override void Destroy()
    {
        Context18?.Destroy();
        Context18 = null;
    }

    /// <summary>vt+8 005C0C80.</summary>
    public override void Show()
    {
        Look();
        _shown1C = true;
        Context18?.Show();
    }

    /// <summary>vt+0xC 005C0CB0.</summary>
    public override void Hide()
    {
        Look();
        _shown1C = false;
        Context18?.Hide();
    }

    /// <summary>vt+0x10 005C0CE0.</summary>
    public override void Step()
    {
        Look();
        Context18?.Step();
    }

    /// <summary>005C0D30: there now, or gone again. None made is asserted (line 0x77).</summary>
    internal void Look()
    {
        if (_part14->Property.State == 0)
        {
            if (Context18 is not { } gone) return;
            if (_shown1C) gone.Hide();
            gone.Destroy();
            Context18 = null;
            return;
        }
        if (Context18 is not null) return;
        Context18 = Create(_target10, Owner08);
        if (Context18 is null) EnbRetailReport.ReportAssertionFailure(0x00B82498, 0x00B82458, 0x77);
        else if (_shown1C) Context18.Show();
    }
}

/// <summary>Lines of text at the place of the display's own (0x30 bytes, vtable 00AF39FC; ui_mfd_extended_context_strings.cpp 005C1090..005C1970): as many as the ini files have styles for. What
/// they say is the derived class's. Type: base +0xC, +0x30.</summary>
public abstract unsafe class EnbLinesContext(EnbTargetDisplay owner) : EnbTargetContext(owner)
{
    private const uint StringsFile = 0x00B824BC;

    /// <summary>+0xC.</summary>
    private readonly EnbStdVector<EnbInterfaceTextElementRenderObj> _fonts0C = new();
    /// <summary>+0x1C: which are empty.</summary>
    private EnbHeapVector<bool> _empty1C;
    /// <summary>+0x2C: how many are not.</summary>
    public int Used2C { get; private set; }

    /// <summary>How many of its blocks it still has, for the tests.</summary>
    internal virtual int Blocks => _empty1C.First != null ? 1 : 0;

    /// <summary>+0xC.</summary>
    public ReadOnlySpan<EnbInterfaceTextElementRenderObj> Fonts => _fonts0C.AsSpan();

    /// <summary>005C10E0 -&gt; 005C1110.</summary>
    public override void Destroy()
    {
        foreach (var font in _fonts0C.AsSpan()) font.ReleaseRef();
        _fonts0C.Tidy();
        _empty1C.Destruct();
        base.Destroy();
    }

    /// <summary>vt+0x14: the style of this line, a C string; empty behind the last.</summary>
    protected abstract ReadOnlySpan<byte> GetStyle(Span<byte> room, int line);
    /// <summary>vt+0x18: it says something else than at the last look.</summary>
    protected abstract bool HasChanged(int line);
    /// <summary>vt+0x1C: what it says, a C string.</summary>
    protected abstract ReadOnlySpan<byte> GetText(Span<byte> room, int line);

    /// <summary>005C1220 (raw to 005C139D): the texts, on the level of the display's first line. None of that is asserted (line 0x31).</summary>
    protected void MakeLines()
    {
        int level = 0xF;
        if (Owner08.Lines[0].Text40 is { } first) level = first.GetStaticSortLevel();
        else EnbRetailReport.ReportAssertionFailure(0x00B824AC, StringsFile, 0x31);
        Span<byte> room = stackalloc byte[0x20];
        for (int i = 0; ; i++)
        {
            var style = GetStyle(room, i);
            if (style.Length <= 1 || EnbTextStyleManager.Instance!.FindStyle(style) is null) break;
            var font = new EnbInterfaceTextElementRenderObj(style, null, null);
            font.SetStaticSortLevel(level);
            _fonts0C.PushBack(font);
        }
        _empty1C.AppendCopies(true, _fonts0C.Count);
    }

    /// <summary>005C1670.</summary>
    protected void FillLines()
    {
        Used2C = 0;
        Span<byte> room = stackalloc byte[0x80];
        for (int i = 0; i < _fonts0C.Count; i++)
        {
            var text = GetText(room, i);
            bool empty = text.Length <= 1;
            _empty1C[i] = empty;
            _fonts0C[i].SetTextWidgetText(text, 2);
            if (!empty) Used2C++;
        }
    }

    /// <summary>005C1970.</summary>
    protected void UpdateLines()
    {
        Span<byte> room = stackalloc byte[0x80];
        for (int i = 0; i < _fonts0C.Count; i++)
        {
            if (!HasChanged(i)) continue;
            if (!_empty1C[i]) Used2C--;
            var text = GetText(room, i);
            bool empty = text.Length <= 1;
            _empty1C[i] = empty;
            if (!empty) Used2C++;
            _fonts0C[i].SetTextWidgetText(text, 0);
        }
    }

    /// <summary>vt+8 005C17D0: into the display's scene, at the place of its first line. No line is asserted (line 100), no scene too (0x6A); then they are not shown.</summary>
    public override void Show()
    {
        var place = default(System.Numerics.Vector3);
        if (Owner08.Lines[0].Text40 is { } first) place = EnbTargetMonitor.PlaceOf(first);
        else EnbRetailReport.ReportAssertionFailure(0x00B824AC, StringsFile, 100);
        if (Owner08.LayerA4.Scene1C is not { } scene)
        {
            EnbRetailReport.ReportAssertionFailure(0x00B82514, StringsFile, 0x6A);
            return;
        }
        foreach (var font in _fonts0C.AsSpan())
        {
            if (font.PeekScene() is null) font.AddToScene(scene);
            font.SetPosition(place);
        }
    }

    /// <summary>vt+0xC 005C18F0.</summary>
    public override void Hide()
    {
        foreach (var font in _fonts0C.AsSpan())
            if (font.PeekScene() is not null) font.RemoveFromScene();
    }
}

/// <summary>What can be mined from the target, a line for each kind, "name (how many)" (0xE4 bytes, vtable 00AF3934; ui_mfd_extended_context_harvestable.cpp 005BFB00..005C0970; 005BFF50
/// and 005C07E0). With fewer kinds than lines they stand in the middle. <para>With as many kinds as lines, or more, retail shows none: 005C07E0 then copies the other way round, from the lines
/// (all -1) into its list. It is so here too.</para> Type: base +0x30, +0xE4.</summary>
public sealed unsafe class EnbHarvestContext : EnbLinesContext
{
    private static readonly byte* s_list = EnbInternedText.Intern("HarvestableResources"u8);

    /// <summary>+0x30.</summary>
    private EnbInventoryPeek _peek30;
    /// <summary>+0xB8: the slots with something in them, in the order they came (a std::list in retail).</summary>
    private EnbHeapVector<int> _slotsB8;
    /// <summary>+0xC4: the slot of each line, -1 none; +0xD4: the same at the last look.</summary>
    private EnbHeapVector<int> _mapC4, _beforeD4;

    /// <summary>005BFB00(object) (RET 8).</summary>
    public EnbHarvestContext(EnbClientGameObject target, EnbTargetDisplay owner) : base(owner)
    {
        _peek30.Construct(owner.Client40, s_list, false);
        _peek30.Bind(target.AuxDataTree);
        MakeLines();
        for (int slot = 0; slot < _peek30.Count44; slot++)
            if (HasItem(slot)) _slotsB8.Append(slot);
        MapLines();
        fixed (EnbHeapVector<int>* map = &_mapC4) _beforeD4.Assign(map);
        FillLines();
    }

    /// <summary>For Next's own frame of the target, which has room for all: something of it is new.</summary>
    internal bool IsNew => _peek30.IsNew();

    /// <summary>Each with its number, in the order of the slots.</summary>
    internal void List(List<string> into)
    {
        for (int slot = 0; slot < _peek30.Count44; slot++)
            if (HasItem(slot)) into.Add(System.Text.Encoding.Latin1.GetString(_peek30.FindItem(slot, true)!.Name14.Span) + " (" + _peek30.GetStackCount(slot).ToString(CultureInfo.InvariantCulture) + ")");
    }

    internal override int Blocks => base.Blocks + (_slotsB8.First != null ? 1 : 0) + (_mapC4.First != null ? 1 : 0) + (_beforeD4.First != null ? 1 : 0);

    /// <summary>005BFDA0 -&gt; 005BFDD0.</summary>
    public override void Destroy()
    {
        _beforeD4.Destruct();
        _mapC4.Destruct();
        _slotsB8.Destruct();
        _peek30.Destruct();
        base.Destroy();
    }

    /// <summary>vt+0x10 005BFF50 (raw).</summary>
    public override void Step()
    {
        if (!_peek30.IsNew()) return;
        for (int slot = 0; slot < _peek30.Count44; slot++)
        {
            if (!_peek30.IsNew(slot)) continue;
            int at = _slotsB8.Entries.IndexOf(slot);
            if (!HasItem(slot))
            {
                if (at < 0) continue;
                _slotsB8.Entries[(at + 1)..].CopyTo(_slotsB8.Entries[at..]);
                _slotsB8.Last--;
            }
            else if (at < 0) _slotsB8.Append(slot);
        }
        MapLines();
        UpdateLines();
        fixed (EnbHeapVector<int>* map = &_mapC4) _beforeD4.Assign(map);
    }

    /// <summary>005C0750(slot) (RET 4): an item whose kind the client does not know is reported (line 0xEB), and is none.</summary>
    private bool HasItem(int slot)
    {
        if (_peek30.GetItemId(slot) is -2 or -1) return false;
        if (_peek30.FindItem(slot, true) is not null) return _peek30.GetStackCount(slot) > 0;
        EnbRetailReport.ReportFailIfTriggered(0x00B823C8, File, 0xEB);
        return false;
    }

    /// <summary>005C07E0 (raw).</summary>
    private void MapLines()
    {
        int lines = Fonts.Length;
        _mapC4.Clear();
        _mapC4.AppendCopies(-1, lines);
        int used = _slotsB8.Count;
        if (used < lines) _slotsB8.Entries.CopyTo(_mapC4.Entries[((lines - used) / 2)..]);
        else _mapC4.Entries.CopyTo(_slotsB8.Entries);
    }

    /// <summary>vt+0x14 005C0110.</summary>
    protected override ReadOnlySpan<byte> GetStyle(Span<byte> room, int line)
    {
        "TEXT"u8.CopyTo(room);
        line.TryFormat(room[4..], out int digits, "D2", CultureInfo.InvariantCulture);
        "_HARV\0"u8.CopyTo(room[(4 + digits)..]);
        return room[..(4 + digits + 6)];
    }

    /// <summary>vt+0x18 005C0240. (The lines and the two maps always have one length, so the reports of the lines 0xAD, 0xAF and 0xC1 cannot come.)</summary>
    protected override bool HasChanged(int line)
    {
        int slot = _mapC4[line];
        return slot != _beforeD4[line] || slot != -1 && _peek30.IsNew(slot);
    }

    /// <summary>vt+0x1C 005C0350: an unknown kind is reported (line 0xD1), and says nothing. A name that is too long for retail's 0x80 bytes is cut here.</summary>
    protected override ReadOnlySpan<byte> GetText(Span<byte> room, int line)
    {
        room[0] = 0;
        int slot = _mapC4[line];
        if (slot == -1 || _peek30.GetItemId(slot) is -2 or -1) return room[..1];
        if (_peek30.FindItem(slot, true) is not { } item)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B823C8, File, 0xD1);
            return room[..1];
        }
        int count = _peek30.GetStackCount(slot);
        if (count == 0) return room[..1];
        var name = item.Name14.Span;
        if (name.Length > room.Length - 16) name = name[..(room.Length - 16)];
        name.CopyTo(room);
        int at = name.Length;
        " ("u8.CopyTo(room[at..]);
        count.TryFormat(room[(at + 2)..], out int digits, default, CultureInfo.InvariantCulture);
        at += 2 + digits;
        ")\0"u8.CopyTo(room[at..]);
        return room[..(at + 2)];
    }
}
