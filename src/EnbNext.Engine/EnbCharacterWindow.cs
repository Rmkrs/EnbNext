using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The window of the character (0xD8 bytes, vtable 00AF06E4; ui_cinfo.cpp, 00573480..005745B0): the model TSI15A with a button for each of its pages, the skills, the missions and the factions, and one that closes it. One page is open while it is; opened
/// again it shows the same one. <para>Left out: +0xC0, the page of the life story (ui_bio.cpp, 005603E0, fa_bio.ini): it is made, but nothing ever opens it.</para> Managed with the other windows. Type: base +0xAC, +0xD8.</summary>
public sealed class EnbCharacterWindow : EnbMeshWindow, IEnbCharacterWindow
{
    /// <summary>00B7DB2C: ui_cinfo.cpp.</summary>
    private const uint File = 0x00B7DB2C;
    private const uint False = 0x00B6F5E0;

    /// <summary>The pages by the numbers of their buttons; 0 none.</summary>
    public const int None = 0, SkillsTab = 1, MissionsTab = 2, FactionsTab = 3;
    private const int ExitId = 4, BackId = 6;

    private static ReadOnlySpan<byte> LayoutFile => "fa_cinfo.ini\0"u8;

    /// <summary>+0xAC: the page that is open; +0xB0: the one that opens with the window.</summary>
    public int TabAC { get; private set; }
    /// <inheritdoc cref="TabAC"/>
    public int NextB0 { get; private set; } = SkillsTab;
    /// <summary>+0xB4: the skills, counted.</summary>
    public EnbSkillPage? SkillsB4 { get; private set; }
    /// <summary>+0xB8: the missions, counted.</summary>
    public EnbMissionWindow? MissionsB8 { get; private set; }
    /// <summary>+0xBC: the factions, counted.</summary>
    public EnbFactionWindow? FactionsBC { get; private set; }
    /// <summary>+0xC8..+0xD4: the buttons 1 to 4.</summary>
    private readonly EnbUiButtonGadget[] _buttonsC8 = new EnbUiButtonGadget[ExitId];

    public EnbUiButtonGadget GetButton(int id) => _buttonsC8[id - 1];

    /// <summary>ConstructCharacterInfoView 005734D0(sclient) (RET 4).</summary>
    public EnbCharacterWindow(IEnbInterfaceClient? client) : base(new EnbBridgeInterfaceMesh("TSI15A", 2), client, 0xD8)
    {
        for (int id = 1; id <= ExitId; id++)
        {
            // 00B7DA50
            var button = new EnbUiButtonGadget(Mesh84, id switch { 1 => "TSI15A.BUTTON00", 2 => "TSI15A.BUTTON01", 3 => "TSI15A.BUTTON02", _ => "TSI15A.EXIT" }, 0x55, 3);
            _buttonsC8[id - 1] = button;
            Gadgets64.Add(button, id, View48);
            AddMeshGadget(button);
            button.SetLocalizedTooltip("UI_CINFO\0"u8, id == ExitId ? "EXIT\0"u8 : NameOf(id));
        }
        Gadgets64.Add(new EnbWindowBackGadget(Mesh84.Model1C), BackId, View48);
        EnbInterfaceLayoutMap.Instance!.Load(EnbClientGameObject.Files!, LayoutFile);
    }

    // 00B7DA60: the texts on the buttons, and what they are called beside the mouse.
    private static ReadOnlySpan<byte> NameOf(int tab) => tab switch { SkillsTab => "ATTRIBUTES_MENU\0"u8, MissionsTab => "MISSIONS_MENU\0"u8, _ => "FACTION_MENU\0"u8 };

    private EnbInterfaceWindow? PageOf(int tab) => tab switch { SkillsTab => SkillsB4, MissionsTab => MissionsB8, FactionsTab => FactionsBC, _ => null };

    /// <summary>vt+0 00573740 -> 00573770.</summary>
    protected override void Destruct()
    {
        EnbInterfaceLayoutMap.Instance?.Release(EnbClientGameObject.Files!, LayoutFile);
        FactionsBC?.Release();
        FactionsBC = null;
        MissionsB8?.Release();
        MissionsB8 = null;
        SkillsB4?.Release();
        SkillsB4 = null;
        base.Destruct();
    }

    /// <summary>vt+0x54 CreateCharacterInfoSubpanels 005738B0.</summary>
    public override void Load()
    {
        var sclient = Client40?.GetSClient();
        SkillsB4 = new EnbSkillPage(sclient);
        SkillsB4.JoinWindow(this);
        SkillsB4.Load();
        MissionsB8 = new EnbMissionWindow(sclient);
        MissionsB8.JoinWindow(this);
        MissionsB8.Load();
        FactionsBC = new EnbFactionWindow(sclient);
        FactionsBC.JoinWindow(this);
        FactionsBC.Load();
    }

    /// <summary>vt+0x7C 00573C70(view, open) (RET 8): its pages come into that view too, closed.</summary>
    public override void SetView(EnbUiView? view, bool open)
    {
        base.SetView(view, open);
        SkillsB4?.SetView(view, false);
        MissionsB8?.SetView(view, false);
        FactionsBC?.SetView(view, false);
    }

    /// <summary>vt+0x58 00573CE0.</summary>
    public override void Open()
    {
        if (Open7C) return;
        base.Open();
        EnbAttachedTexts.Instance!.Add(Mesh84.Model1C);
        Select(NextB0);
        GetButton(ExitId).SetEnabled(true);
    }

    /// <summary>vt+0x5C 00573D50: the page that is open will be the first again.</summary>
    public override void Close()
    {
        if (!Open7C) return;
        NextB0 = TabAC;
        Select(None);
        EnbAttachedTexts.Instance!.Remove(Mesh84.Model1C);
        base.Close();
    }

    /// <summary>vt+0x68 00573DC0(id) (RET 4; raw): 1 to 3 a page, 4 the exit, which the player's windows close, so that the bridge turns back; 5 and 6 are its own and do nothing.</summary>
    public override bool OnAction(int id)
    {
        switch (id)
        {
            case SkillsTab or MissionsTab or FactionsTab:
                EnbBridgeInterfaceMesh.PlaySound("Roll_Select02b.wav"u8);
                Select(id);
                return true;
            case ExitId:
                EnbBridgeInterfaceMesh.PlaySound("Roll_Select02b.wav"u8);
                Client40!.GetSClient()!.PlayerWindows1284!.Close(EnbPlayerWindows.Character, true);
                return true;
            default:
                return id is ExitId + 1 or BackId;
        }
    }

    // In line in 00573E80: the text on its button stays as it is with the mouse on it, or does not.
    private void Hold(int tab, bool on)
    {
        if (tab is >= SkillsTab and <= FactionsTab) EnbAttachedTexts.Instance!.Get(NameOf(tab), Mesh84.Model1C).Byte301 = (byte)(on ? 1 : 0);
    }

    /// <summary>SelectCharacterInfoTab 00573E80(tab) (RET 4; decompile, the end of a page raw): that page, or none. Its text is the bright one, and the server hears of it (0x44 with 4, 5 or 6). No client is reported (line 0xFA).</summary>
    private void Select(int tab)
    {
        if (tab == TabAC) return;
        int old = TabAC;
        PageOf(old)?.Close();
        Hold(old, false);
        TabAC = tab;
        if (Client40 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7DB1C, File, 0xFA);
            return;
        }
        if (tab == None) return;
        PageOf(tab)?.Open();
        for (int i = SkillsTab; i <= FactionsTab; i++) EnbAttachedTexts.Instance!.Get(NameOf(i), Mesh84.Model1C).RestartText(i == tab ? 0 : 1);
        Client40.GetSClient()!.SendUiTrigger(3 + tab);
        Hold(tab, true);
    }

    /// <summary>00574220(page) (RET 4; raw): that page is open, or will be with the window. Another number is asserted (line 0x150), false.</summary>
    public bool Shows(int page)
    {
        if ((uint)page < FactionsTab) return page + 1 == (Open7C ? TabAC : NextB0);
        EnbRetailReport.ReportAssertionFailure(False, File, 0x150);
        return false;
    }

    /// <summary>005742B0(page) (RET 4): that page now, or with the window. Another number is asserted (lines 0x150 and 0x173).</summary>
    public void ShowPage(int page)
    {
        if (Shows(page)) return;
        if ((uint)page >= FactionsTab) EnbRetailReport.ReportAssertionFailure(False, File, 0x173);
        else if (Open7C) Select(page + 1);
        else NextB0 = page + 1;
    }
}
