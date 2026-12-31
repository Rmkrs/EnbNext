using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The player's sheet over the small list of the skills (0xB0 bytes, vtable 00AEF26C; ui_attrb.cpp, 00546A80..00548290): his name, class, rank, levels, credits and debt, the bars of what he has learned, and his picture. The model TSI12A stands on a
/// bone of the list (TSI12B). Managed with the other windows. Type: base +0x84, +0xB0.</summary>
public sealed unsafe class EnbPlayerSheetWindow : EnbInterfaceWindow
{
    /// <summary>00B79E10: ui_attrb.cpp.</summary>
    private const uint File = 0x00B79E10;
    private const uint NoAvatar = 0x00B79E08;

    private static readonly byte* s_combat = EnbInternedText.Intern("RPGInfo.CombatLevel"u8), s_trade = EnbInternedText.Intern("RPGInfo.TradeLevel"u8), s_explore = EnbInternedText.Intern("RPGInfo.ExploreLevel"u8), s_money = EnbInternedText.Intern("Money"u8),
        s_debt = EnbInternedText.Intern("XPDebt"u8);

    /// <summary>+0x84: the list it stands on, counted.</summary>
    private EnbRenderObjClass? _list84;
    /// <summary>+0x88: TSI12A, counted.</summary>
    public EnbRenderObjClass? Model88 { get; private set; }
    /// <summary>+0x8C.</summary>
    public IEnbExperienceBars? Bars8C { get; private set; }
    /// <summary>+0x90..+0xA4: the texts, counted.</summary>
    private EnbInterfaceTextElementRenderObj? _name90, _level94, _class98, _rank9C, _creditsA0, _debtA4;
    /// <summary>+0xA8: his picture.</summary>
    public EnbAvatarPip? PictureA8 { get; private set; }
    /// <summary>+0xAC: it was opened just now, so the picture is made with the next step.</summary>
    private bool _openedAC;

    /// <summary>00546A80(sclient, the model of the list) (RET 8).</summary>
    public EnbPlayerSheetWindow(IEnbInterfaceClient? client, EnbRenderObjClass list) : base(client, 0xB0)
    {
        _list84 = list;
        list.AddRef();
    }

    /// <summary>vt+0 00546B20 -> 00546B50.</summary>
    protected override void Destruct()
    {
        Close();
        Bars8C?.Destroy();
        Bars8C = null;
        PictureA8?.Release();
        PictureA8 = null;
        EnbAttachedTexts.Instance?.Remove(Model88);
        if (Model88 is not null) EnbInterfaceLayoutMap.Instance?.Release(EnbClientGameObject.Files!, EnbSkillPage.LayoutFile);
        Let(ref _debtA4);
        Let(ref _creditsA0);
        Let(ref _rank9C);
        Let(ref _class98);
        Let(ref _level94);
        Let(ref _name90);
        Model88?.ReleaseRef();
        Model88 = null;
        _list84?.ReleaseRef();
        _list84 = null;
        base.Destruct();
    }

    private static void Let(ref EnbInterfaceTextElementRenderObj? text)
    {
        text?.ReleaseRef();
        text = null;
    }

    /// <summary>vt+0x54 00546DD0. (Without the model retail falls when it opens; here nothing is made and nothing shown.)</summary>
    public override void Load()
    {
        Model88 = EnbW3DAssetManager.Instance!.CreateRenderObj("TSI12A");
        if (Model88 is not { } model) return;
        EnbInterfaceLayoutMap.Instance!.Load(EnbClientGameObject.Files!, EnbSkillPage.LayoutFile);
        var texts = EnbAttachedTexts.Instance!;
        texts.Add(model);
        Bars8C = Client40!.MakeExperienceBars(model, this);
        Bars8C?.SetObject(Client40.GetPlayerObject());
        PictureA8 = new EnbAvatarPip();
        _name90 = texts.Hold("CHARACTER_NAME_ATT\0"u8, model);
        _level94 = texts.Hold("CHARACTER_LEVEL_ATT\0"u8, model);
        _class98 = texts.Hold("CHARACTER_CLASS_NAME_ATT\0"u8, model);
        _rank9C = texts.Hold("CHARACTER_RANK_ATT\0"u8, model);
        _creditsA0 = texts.Hold("CHARACTER_CREDITS_ATT\0"u8, model);
        _debtA4 = texts.Hold("EXP_DEBT_ATT\0"u8, model);
    }

    /// <summary>vt+0x58 005472F0.</summary>
    public override void Open()
    {
        if (Open7C || Model88 is not { } model) return;
        OpenBase();
        _list84!.AddSubObjectToBone(model, "CHAR_ATTRIB");
        ShowPerson();
        ShowLevels(true);
        ShowCredits(true);
        ShowDebt(true);
        _openedAC = true;
    }

    /// <summary>vt+0x5C 00547370.</summary>
    public override void Close()
    {
        if (!Open7C) return;
        Model88!.RemoveFromScene();
        PictureA8!.Leave();
        CloseBase();
    }

    /// <summary>vt+0x60 005473F0: the picture, in the box of "PICTURE", from nearer; in a station the room moves the person, and tells the sheet (<see cref="StepPicture"/>).</summary>
    public override void Step()
    {
        if (!_openedAC)
        {
            if (!Client40!.GetSClient()!.IsStationShown) StepPicture();
        }
        else
        {
            _openedAC = false;
            var place = Model88!.GetSubObjectByName("PICTURE");
            PictureA8!.Init(Client40!.GetSClient(), place, true);
            place?.ReleaseRef();
            StepPicture();
        }
        ShowCredits(false);
        ShowLevels(false);
        ShowRank(false);
        ShowDebt(false);
    }

    /// <summary>005473B0 (thunk 0040791E): the picture of a frame, once it is made. The room of the station (00638390, after its persons) calls it for the sheet of the player's windows while it is open.</summary>
    public void StepPicture()
    {
        if (!_openedAC) PictureA8!.Show(null, Client40!.PlayerId112C, null);
    }

    private static void SetText(EnbInterfaceTextElementRenderObj? element, Span<byte> text) => element!.SetTextWidgetText(text, 0);

    /// <summary>00547570 (raw): his name, and his race and class; "Not Found" while there is no person, which is asserted (line 0xED). Nothing while there are no skills.</summary>
    private void ShowPerson()
    {
        if (EnbSkillNames.Count == 0) return;
        var person = Client40!.GetSClient()!.TakeAvatar(Client40.PlayerId112C);
        Span<byte> text = stackalloc byte[0x40];
        text.Clear();
        uint race = 0, kind;
        if (person is null)
        {
            EnbRetailReport.ReportAssertionFailure(NoAvatar, File, 0xED);
            "Not Found"u8.CopyTo(text);
            kind = 0;
        }
        else
        {
            byte* name = stackalloc byte[2 * EnbClientAvatarData.NameSize + 2];
            EnbClientAvatarData.FullName(person.AvatarData, name);
            EnbGadget.TextOf(name).CopyTo(text);
            race = (uint)person.AvatarData.ReadInt32(0x10);
            kind = EnbSkillNames.KindOf(person.AvatarData);
            person.ReleaseRef();
        }
        SetText(_name90, text);
        text.Clear();
        var word = EnbSkillNames.RaceName(race);
        word.CopyTo(text);
        text[word.Length] = (byte)' ';
        if (kind < EnbSkillNames.PlayerKinds) EnbSkillNames.KindName((int)kind).CopyTo(text[(word.Length + 1)..]);
        SetText(_class98, text);
        ShowRank(true);
    }

    // 00514B60: a whole number of the tree that is there and, without "all", came with the last update.
    private static EnbAuxDataValue<int>* Find(EnbAuxDataObject* tree, byte* text, bool all)
    {
        EnbAuxDataName name = default;
        name.Construct(text);
        var value = EnbAuxDataTrees.FindValue<int>(tree, &name);
        return value == null || (all ? value->Property.State == 0 : value->Property.State < 2) ? null : value;
    }

    /// <summary>What he owes of what he learns, for Next's own windows; 0 without a valid number.</summary>
    internal static int DebtOf(EnbAuxDataObject* tree)
    {
        var debt = tree == null ? null : Find(tree, s_debt, true);
        return debt == null ? 0 : debt->Value;
    }

    // One of the three; one that is not there is -1.
    private bool ShowLevel(EnbAuxDataObject* tree, byte* text, ReadOnlySpan<byte> element, bool all)
    {
        var level = Find(tree, text, all);
        if (level == null && !all) return false;
        Span<byte> number = stackalloc byte[0x20];
        number.Clear();
        EnbSkillNames.Numbered(number, default, level == null ? -1 : level->Value);
        EnbAttachedTexts.Instance!.Get(element, Model88).SetTextWidgetText(number, 0);
        return true;
    }

    /// <summary>005477C0(all) (RET 4; raw): the levels of fight, trade and exploration that have changed, or <paramref name="all"/>, and then their sum; then the bars, which get the player's object when it is another one. (A level that is not there: retail reads
    /// through a null for the sum; here it is 0.)</summary>
    private void ShowLevels(bool all)
    {
        var tree = Client40!.GetSClient()!.PlayerTree12C0;
        bool changed = ShowLevel(tree, s_combat, "Combat_val\0"u8, all);
        changed |= ShowLevel(tree, s_trade, "Trade_val\0"u8, all);
        changed |= ShowLevel(tree, s_explore, "Exploration_val\0"u8, all);
        if (changed)
        {
            int sum = 0;
            foreach (nint name in (ReadOnlySpan<nint>)[(nint)s_combat, (nint)s_trade, (nint)s_explore]) if (Find(tree, (byte*)name, true) is var level && level != null) sum += level->Value;
            Span<byte> text = stackalloc byte[0x20];
            text.Clear();
            EnbSkillNames.Numbered(text, "Level: "u8, sum);
            SetText(_level94, text);
        }
        if (Bars8C is not { } bars) return;
        var player = Client40.GetPlayerObject();
        if (bars.Object04 != player) bars.SetObject(player);
        bars.Step();
    }

    /// <summary>00547C20(all) (RET 4; raw): 0 while there are none.</summary>
    private void ShowCredits(bool all)
    {
        EnbAuxDataName name = default;
        name.Construct(s_money);
        var money = EnbAuxDataTrees.FindUInt64(Client40!.GetSClient()!.PlayerTree12C0, &name);
        if (!all && (money == null || money->Property.State < 2)) return;
        Span<byte> text = stackalloc byte[9 + EnbNumberText.Size];
        text.Clear();
        "Credits: "u8.CopyTo(text);
        EnbNumberText.Write(money != null && money->Property.State != 0 ? (long)money->Value : 0, true, text[9..]);
        SetText(_creditsA0, text);
    }

    /// <summary>00547E40(all) (RET 4; raw): the rank his ship tells; without an object asserted (line 0x17E).</summary>
    private void ShowRank(bool all)
    {
        var player = Client40!.GetPlayerObject();
        if (player is null) EnbRetailReport.ReportAssertionFailure(NoAvatar, File, 0x17E);
        else if (player.AuxDataTree != null)
        {
            EnbAuxDataName name = default;
            name.Construct(EnbAuxDataNames.Rank);
            var rank = EnbAuxDataTrees.FindString(player.AuxDataTree, &name);
            if (rank != null && (all ? rank->Property.State != 0 : rank->Property.State > 1))
            {
                var text = EnbGadget.TextOf(rank->Value);
                _rank9C!.SetTextWidgetText(new ReadOnlySpan<byte>(rank->Value, text.Length + 1), 0);
                return;
            }
        }
        if (all) _rank9C!.SetTextWidgetText("\0"u8, 0);
    }

    /// <summary>00547FD0(all) (RET 4; raw): what he owes of what he learns, when he does.</summary>
    private void ShowDebt(bool all)
    {
        var debt = Find(Client40!.GetSClient()!.PlayerTree12C0, s_debt, all);
        if (debt == null && !all) return;
        Span<byte> text = stackalloc byte[0x40];
        text.Clear();
        if (debt != null && debt->Value > 0) EnbSkillNames.Numbered(text, "XP Debt: "u8, debt->Value);
        else text[0] = (byte)' ';
        SetText(_debtA4, text);
    }
}
