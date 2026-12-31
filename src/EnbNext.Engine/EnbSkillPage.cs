using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The page of the skills in the window of the character (0x124 bytes, vtable 00AEF4FC; ui_attrb_skills.cpp, 00549640..0054B7B0; the list, its size, the points and the actions raw): the list of the skills (TSI12B), from 5 to 10 places high, a place
/// more or less in each frame; one with abilities takes two places. Over the small list lies the player's sheet (<see cref="SheetC0"/>), beside it what a skill brings and its training (<see cref="DetailsFC"/>). <para>Not called and not ported: 0054A860,
/// 0054ABE0, 0054B370 and 0054B400, whose code stands in line in the others.</para> Managed with the other windows. Type: base +0xBC, +0x124.</summary>
public sealed unsafe class EnbSkillPage : EnbSkillWindow
{
    /// <summary>00B7A298: ui_attrb_skills.cpp.</summary>
    private const uint File = 0x00B7A298;
    private const uint NoGadget = 0x00B76BEC, NoPart = 0x00B78C78;

    /// <summary>The numbers of its parts; a skill has <see cref="FirstSkillId"/> and its place in the list.</summary>
    public const int MinusId = 5000, PlusId = 0x1389, LargeSliderId = 0x138A, SmallSliderId = 0x138B, BackId = 0x138C, FirstSkillId = 0x138D;
    /// <summary>How many places the list has, small and large.</summary>
    public const int Fewest = 5, Most = 10;

    private static readonly byte* s_points = EnbInternedText.Intern("RPGInfo.SkillPoints"u8);

    internal static ReadOnlySpan<byte> LayoutFile => "fa_att.ini\0"u8;

    /// <summary>+0xBC: the list, TSI12B, counted.</summary>
    public EnbRenderObjClass? ModelBC { get; private set; }
    /// <summary>+0xC0: the player's sheet, counted.</summary>
    public EnbPlayerSheetWindow? SheetC0 { get; private set; }
    /// <summary>+0xC8 (its entries +0xC8..+0xD0): the skills, in the order of the list.</summary>
    private readonly EnbStdVector<EnbAttributeSkillGadget> _skillsC8 = new();
    /// <summary>+0xD4 / +0xD8: the bar of the large list and of the small one.</summary>
    public EnbSliderGadget? LargeSliderD4 { get; private set; }
    /// <inheritdoc cref="LargeSliderD4"/>
    public EnbSliderGadget? SmallSliderD8 { get; private set; }
    /// <summary>+0xDC: makes the list large.</summary>
    public EnbUiButtonGadget? PlusDC { get; private set; }
    /// <summary>+0xE0: makes it small.</summary>
    public EnbUiButtonGadget? MinusE0 { get; private set; }
    /// <summary>+0xE4: the list is to be large.</summary>
    public bool LargeE4 { get; private set; }
    /// <summary>+0xE8: the first skill that is shown.</summary>
    public int FirstE8 { get; private set; }
    /// <summary>+0xEC: the chosen one, by its place in the list; -1 none.</summary>
    public int ChosenEC { get; private set; } = -1;
    /// <summary>+0xF0: how many places the list has now.</summary>
    public int PlacesF0 { get; private set; }
    /// <summary>+0xF4: the points the player has.</summary>
    public int PointsF4 { get; private set; }
    /// <summary>+0xF8: how many of the last skills that fill the list take two places.</summary>
    public int DoubleF8 { get; private set; }
    /// <summary>+0xFC: what a skill brings, counted.</summary>
    public EnbSkillTrainingWindow? DetailsFC { get; private set; }
    /// <summary>+0x100: where the skills are drawn.</summary>
    private EnbRenderLayer _layer100 = new();

    /// <summary>The skills of the list.</summary>
    public ReadOnlySpan<EnbAttributeSkillGadget> List => _skillsC8.AsSpan();

    /// <summary>00549640(sclient) (RET 4). (+0xC4, which gets the low byte of the sclient's address, is read by nobody.)</summary>
    public EnbSkillPage(IEnbInterfaceClient? client) : base(client, 0x124) { }

    /// <summary>vt+0 00549800 -> 00549830.</summary>
    protected override void Destruct()
    {
        if (ModelBC is not null) Objects58.Remove(ModelBC);
        RemoveSkills();
        DetailsFC?.Release();
        DetailsFC = null;
        LargeSliderD4?.Detach();
        SmallSliderD8?.Detach();
        LargeSliderD4 = SmallSliderD8 = null;
        PlusDC = MinusE0 = null;
        EnbAttachedTexts.Instance?.Remove(ModelBC);
        if (ModelBC is not null) EnbInterfaceLayoutMap.Instance?.Release(EnbClientGameObject.Files!, LayoutFile);
        _layer100.Release();
        _skillsC8.Tidy();
        SheetC0?.Release();
        SheetC0 = null;
        ModelBC?.ReleaseRef();
        ModelBC = null;
        base.Destruct();
    }

    /// <summary>vt+0x54 00549AA0 (decompile, the sliders and what follows raw): without the model reported (line 0x79), and no more is made. A button without its part is asserted (lines 0x93 and 0x9B).</summary>
    public override void Load()
    {
        ModelBC = EnbW3DAssetManager.Instance!.CreateRenderObj("TSI12B");
        if (ModelBC is not { } model)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7A284, File, 0x79);
            return;
        }
        Objects58.Add(model, Scene44);
        EnbInterfaceLayoutMap.Instance!.Load(EnbClientGameObject.Files!, LayoutFile);
        EnbAttachedTexts.Instance!.Add(model);
        SheetC0 = new EnbPlayerSheetWindow(Client40!.GetSClient(), model);
        SheetC0.JoinWindow(this);
        SheetC0.Load();
        DetailsFC = new EnbSkillTrainingWindow(Client40.GetSClient());
        DetailsFC.JoinWindow(this);
        DetailsFC.Load();
        LargeSliderD4 = new EnbSliderGadget(false);
        LargeSliderD4.Attach(model, false, 1);
        Gadgets64.Add(LargeSliderD4, LargeSliderId, View48);
        SmallSliderD8 = new EnbSliderGadget(false);
        SmallSliderD8.Attach(model, false, 0);
        Gadgets64.Add(SmallSliderD8, SmallSliderId, View48);
        MinusE0 = AddButton(model, "MINUS", MinusId, 0x93, "MINIMIZE\0"u8);
        PlusDC = AddButton(model, "PLUS_00", PlusId, 0x9B, "MAXIMIZE\0"u8);
        var back = model.GetSubObjectByName("new_frame");
        AddBackground(back, BackId);
        base.Load();
        back?.ReleaseRef();
    }

    private EnbUiButtonGadget AddButton(EnbRenderObjClass model, string name, int id, int line, ReadOnlySpan<byte> tooltip)
    {
        var part = model.GetSubObjectByName(name);
        if (part is null) EnbRetailReport.ReportAssertionFailure(NoPart, File, line);
        var button = new EnbUiButtonGadget(part, 5, 5);
        Gadgets64.Add(button, id, View48);
        button.SetLocalizedTooltip("UI_ATTRB_SKILLS\0"u8, tooltip);
        part?.ReleaseRef();
        return button;
    }

    /// <summary>vt+0x7C 0054A5B0(view, open) (RET 8; raw): the two windows come into that view too, closed.</summary>
    public override void SetView(EnbUiView? view, bool open)
    {
        _layer100.SetScene(view?.GetScene());
        _layer100.SetCamera(view?.GetUiCamera());
        DetailsFC?.SetView(view, false);
        SheetC0?.SetView(view, false);
        base.SetView(view, open);
    }

    /// <summary>vt+0x58 0054A200, on its own layer: the small list, from where it was, none chosen, with the sheet. (The large list keeps its bar's place.)</summary>
    public override void Open()
    {
        if (Open7C) return;
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            base.Open();
            if (Skills.GetSlotCount() == 0) Skills.Refresh();
            ChosenEC = -1;
            PlacesF0 = Fewest;
            LargeE4 = false;
            SetWorks(true);
            SheetC0!.Open();
            CountDouble();
            ShowList();
            ShowPoints(true);
        }
        finally { sort.Close(); }
    }

    /// <summary>vt+0x5C 0054A3C0.</summary>
    public override void Close()
    {
        if (!Open7C) return;
        DetailsFC!.Close();
        SheetC0!.Close();
        base.Close();
    }

    /// <summary>vt+0x60 0054A400 (raw).</summary>
    public override void Step()
    {
        base.Step();
        StepSize();
        int first = (int)EnbX87.Ftol((LargeE4 ? LargeSliderD4 : SmallSliderD8)!.Value_D4);
        if (FirstE8 != first)
        {
            FirstE8 = first;
            ShowList();
        }
        ShowPoints(false);
        StepShown();
    }

    /// <summary>vt+0x68 0054A480(id) (RET 4; raw, its table 0054A560): 5000 the small list, 0x1389 the large one; a skill is chosen, and what it brings is shown. The rest is the base's.</summary>
    public override bool OnAction(int id)
    {
        switch (id)
        {
            case MinusId or PlusId:
                LargeE4 = id == PlusId;
                ShowList();
                break;
            case >= FirstSkillId:
                EnbBridgeInterfaceMesh.PlaySound("fontclick.wav"u8);
                ChosenEC = id - FirstSkillId;
                ShowDetails();
                ShowList();
                return true;
        }
        return base.OnAction(id);
    }

    // Which bar and which button there are: those of the list as it is, or none while its size changes.
    private void SetWorks(bool on)
    {
        PlusDC!.SetEnabled(on && !LargeE4);
        MinusE0!.SetEnabled(on && LargeE4);
        LargeSliderD4!.SetEnabled(on && LargeE4);
        SmallSliderD8!.SetEnabled(on && !LargeE4);
    }

    /// <summary>0054B140 (raw): a place more or less in each frame until the list has its size. When it leaves the one the other bar gets its place and nothing works; there, they work again. The sheet goes when the list is large, and comes when it begins to
    /// be smaller.</summary>
    private void StepSize()
    {
        int from = LargeE4 ? Fewest : Most, to = LargeE4 ? Most : Fewest, way = LargeE4 ? 1 : -1;
        if (PlacesF0 == to) return;
        PlacesF0 += way;
        if (PlacesF0 == from + way)
        {
            if (!LargeE4) SheetC0!.Open();
            var (old, now) = LargeE4 ? (SmallSliderD8!, LargeSliderD4!) : (LargeSliderD4!, SmallSliderD8!);
            now.SetValue(old.Value_D4, false);
            SetWorks(false);
        }
        else if (PlacesF0 == to)
        {
            if (LargeE4) SheetC0!.Close();
            CountDouble();
            SetWorks(true);
        }
        ShowList();
    }

    /// <summary>In line in 0054A200 and 0054B140 (raw): how many of the last skills that fill the list take two places, so that its bar can go to the end. (None in the list, line 0x241, cannot be.)</summary>
    private void CountDouble()
    {
        DoubleF8 = 0;
        int left = PlacesF0;
        var skills = _skillsC8.AsSpan();
        for (int i = skills.Length - 1; i >= 0 && left > 0; i--)
        {
            if (skills[i].Abilities110 != 0)
            {
                DoubleF8++;
                left--;
            }
            left--;
        }
    }

    /// <summary>0054A900 (raw): the skills from the first one on, each in its place of the ten, of which the list has the last ones; what an ability is used with stands in the next place, which the last one does not have. Then the bar. (None in the list,
    /// line 0x166, cannot be.)</summary>
    private void ShowList()
    {
        var skills = _skillsC8.AsSpan();
        foreach (var skill in skills) skill.Hide();
        int at = FirstE8, place = Most - PlacesF0;
        bool taken = false;
        for (int i = 0; i < PlacesF0 && at < skills.Length; i++, place++)
        {
            if (taken)
            {
                taken = false;
                continue;
            }
            var skill = skills[at];
            skill.SetView(in _layer100);
            taken = skill.Show(place, place < Most - 1) != 0;
            if (ChosenEC == at) skill.SetSelected(true);
            at++;
        }
        (LargeE4 ? LargeSliderD4 : SmallSliderD8)!.SetRange((uint)(DoubleF8 + skills.Length), PlacesF0, true);
    }

    /// <summary>0054AB20: what is shown when something of the skills came with the last update. (None in the list, line 0x192, cannot be.)</summary>
    private void StepShown()
    {
        if (!Skills.Skills50.IsNew()) return;
        var skills = _skillsC8.AsSpan();
        for (int i = 0; i < PlacesF0 && FirstE8 + i < skills.Length; i++) skills[FirstE8 + i].Step(false);
    }

    /// <summary>0054A640(all) (RET 4; raw): the points when they have changed, or <paramref name="all"/>, and with them what is shown of the chosen skill.</summary>
    private void ShowPoints(bool all)
    {
        EnbAuxDataName name = default;
        name.Construct(s_points);
        var points = EnbAuxDataTrees.FindValue<int>(Client40!.GetSClient()!.PlayerTree12C0, &name);
        if (points == null || (all ? points->Property.State == 0 : points->Property.State < 2)) return;
        PointsF4 = points->Value;
        Span<byte> text = stackalloc byte[0x20];
        text.Clear();
        EnbSkillNames.Numbered(text, default, PointsF4);
        EnbAttachedTexts.Instance!.Get("SKILL_VAL_ATT\0"u8, ModelBC).SetTextWidgetText(text, 0);
        if (DetailsFC!.Open7C && ChosenEC >= 0) ShowDetails();
    }

    // The kind of player (its +0xF8, race and profession), as 0054A480 and the others ask for it; false while there is no person.
    private bool FindKind(out uint kind)
    {
        kind = 0;
        if (Client40!.GetSClient()!.TakeAvatar(Client40.GetSClient()!.PlayerId112C) is not { } person) return false;
        kind = EnbSkillNames.KindOf(person.AvatarData);
        person.ReleaseRef();
        return true;
    }

    // In line in 0054A480 and 0054A640.
    private void ShowDetails()
    {
        if (FindKind(out uint kind)) DetailsFC!.Show(Skills, Skills.GetKey(ChosenEC), kind);
    }

    /// <summary>vt+0xB0 0054AC50: nothing; its slots are those of the skills.</summary>
    protected override void ShowSlotsB0() { }

    /// <summary>vt+0xD0 0054AC90: an ability he can use now is heard, one he cannot is not.</summary>
    protected override void OnContentsChangedD0()
    {
        foreach (var skill in _skillsC8.AsSpan()) if (skill.IsEnabled()) skill.StepSlots();
    }

    /// <summary>vt+0xCC 0054ACE0: a gadget for each skill he can have; an open window closes for it, and opens again. As in retail: it stays closed while there is no person.</summary>
    protected override void OnSlotsChangedCC()
    {
        bool open = Open7C;
        if (open) base.Close();
        RemoveSkills();
        if (!FindKind(out uint kind)) return;
        int count = Skills.GetSlotCount();
        for (int i = 0; i < count; i++)
        {
            var skill = new EnbAttributeSkillGadget();
            skill.Attach(this, ModelBC, Skills.GetKey(i), kind);
            Gadgets64.Add(skill, FirstSkillId + i, View48, true, true);
            _skillsC8.PushBack(skill);
        }
        if (open) base.Open();
    }

    /// <summary>0054B050: no skills any more, and none of their slots. While it is open asserted (line 0x1E6). (None in the list, line 0x1EB, cannot be.)</summary>
    private void RemoveSkills()
    {
        if (Open7C) EnbRetailReport.ReportAssertionFailure(0x00B7A310, File, 0x1E6);
        foreach (var skill in _skillsC8.AsSpan())
        {
            skill.Detach();
            Gadgets64.Remove(skill);
            EnbGadget.Destroy(skill);
        }
        _skillsC8.Erase(0, _skillsC8.Count);
        RemoveSlotsBC();
    }
}
