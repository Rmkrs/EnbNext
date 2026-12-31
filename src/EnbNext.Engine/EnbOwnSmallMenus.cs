namespace EnbNext.Engine;

/// <summary>A small menu of the client's that stands at the mouse until something is chosen.</summary>
internal interface IEnbOwnSmallMenu
{
    /// <summary>The window of the menu.</summary>
    EnbInterfaceWindow Window { get; }

    /// <summary>A button pressed at this place (in the window's own units, 0 to 1) is the menu's; else it is beside it.</summary>
    bool Has(float x, float y);

    /// <summary>It goes, as by its Cancel. False: it was going already.</summary>
    bool Dismiss();
}

/// <summary>Next's own, not in retail ("I know this is how retail works. I'm just saying we need to offer the better experience."): a small menu goes with a press beside it and with Escape, and that press does nothing else. Retail's stay until something is chosen, or let the
/// press go on to what lies there, and Escape opens the menu of the options behind them. <para><see cref="EnbGadget.RunInput"/> asks here before anybody else hears of an event, in the Original and in the Modern UI alike. Where a window of Next's stands for the menu, a press
/// beside it is that window's matter (<see cref="EnbOwnWindow.IsMenu"/>).</para></summary>
internal static class EnbOwnSmallMenus
{
    private const int Escape = 0x1B;

    // Those that are open, the last one in front.
    private static readonly List<IEnbOwnSmallMenu> s_open = [];
    // What was pressed for a menu and is still held: a bit for each button, and one for Escape.
    private static int s_held;

    internal static void Opened(IEnbOwnSmallMenu menu)
    {
        s_open.Remove(menu);
        s_open.Add(menu);
    }

    internal static void Closed(IEnbOwnSmallMenu menu) => s_open.Remove(menu);

    /// <summary>A button that closed a menu is still held: nothing is under the mouse until it is let go of.</summary>
    internal static bool HasMouse => (s_held & 7) != 0;

    /// <summary>What was pressed has not been heard yet: a menu that looks at the buttons themselves waits for it, or the press would go on to what lies there.</summary>
    internal static bool PressWaits => EnbInputHandlers.State is { } state && state.Read != state.Write;

    /// <summary>A window of the client's opened: a question, a page or one of the player's windows closes the menus at the mouse, as retail's room does with its own (0063DFE0); what always stands on the screen, the lists in the windows and what is only said about an item do not.</summary>
    internal static void WindowOpened(EnbInterfaceWindow window)
    {
        if (s_open.Count == 0) return;
        if (window is EnbQuestionWindow or EnbTalkWindow or EnbPlayerTradeWindow or EnbTextEntryWindow or EnbAvatarDialog or EnbStarMapWindow or EnbMissionWindow or EnbFactionWindow or EnbFactionPanelWindow or EnbCharacterWindow or EnbPlayerSheetWindow
            or EnbSkillPage or EnbSkillTrainingWindow or EnbAnalyzeWindow or EnbRefineryWindow or EnbManufacturingWindow or EnbJobWindow or EnbStationNewsWindow or EnbAvatarPurchaseInterface or EnbShipPurchaseInterface
            or (EnbInventoryWindow and not EnbCockpitItemsWindow) or (EnbChatPanelBase and not (EnbChatPanel or EnbChatWindow))) CloseAll();
    }

    /// <summary>All of them at the mouse, without a choice. The menus of the chat and the filters stay: a press beside them goes on, so they are in nobody's way.</summary>
    internal static void CloseAll()
    {
        for (int i = s_open.Count - 1; i >= 0; i--)
            if (i < s_open.Count && s_open[i] is not EnbComboBox) s_open[i].Window.Close();
    }

    private static int BitOf(ushort key) => key switch { 1 => 1, 2 => 2, 4 => 4, Escape => 8, _ => 0 };

    /// <summary>True: it was for a menu, and nobody else hears of it; so is its repeating while it is held, and its release.</summary>
    internal static bool Take(in EnbInputEvent e, EnbGadgetListManager gadgets)
    {
        if (s_open.Count == 0 && s_held == 0) return false;
        int bit = BitOf(e.Key);
        if (bit == 0) return false;
        bool held = (s_held & bit) != 0;
        if ((e.Flags & 0x1000) != 0)
        {
            s_held &= ~bit;
            return held;
        }

        if (held) return true;      // Escape repeats; a button does not, and its release always comes (EnbInputHandlers.Settle)
        if (EnbOwnInterface.IsHidden) return false;     // none of them is seen; Escape brings the interface back
        bool takes = false;
        for (int i = s_open.Count - 1; i >= 0; i--)
        {
            if (i >= s_open.Count) continue;
            var menu = s_open[i];
            var window = menu.Window;
            if (window.View48?.Gadgets2C != gadgets) continue;
            if (e.Key == Escape)
            {
                if (!menu.Dismiss()) continue;
                takes = true;
                break;
            }

            if (EnbOwnInterface.Replaces(window.Key)) continue;
            float x = e.X, y = e.Y;
            EnbOwnClassicLayout.ToWindow(window.Key, ref x, ref y);
            if (!menu.Has(x, y)) takes |= menu.Dismiss();
        }

        if (takes) s_held |= bit;
        return takes;
    }
}
