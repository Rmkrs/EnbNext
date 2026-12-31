using System.Globalization;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What each kind of window with slots gets: the class that draws a slot (006A90A0, slot_data_render.cpp) and the window that examines one (00630280, ui_slot_info.cpp).</summary>
public static class EnbSlotRenders
{
    /// <summary>00B91684: slot_data_render.cpp; 00B8A6DC: ui_slot_info.cpp.</summary>
    private const uint File = 0x00B91684, InfoFile = 0x00B8A6DC;

    /// <summary>Where the slot is drawn: in its window, in the shortcut bar, or with the mouse.</summary>
    public const int InWindow = 0, InShortcutBar = 1, Dragged = 2;

    /// <summary>006A90A0(where, window, mesh) (thunk 004131FB, cdecl; decompile): made and given the window's list and the mesh; none when that fails. A window that shows neither items nor skills, and in the shortcut bar one of other items
    /// than those of the ship: reported ("!render" 00B8A41C, line 0x1FC). No window: reported ("!iface" 00B917D8, line 0x1C0).</summary>
    public static EnbSlotRenderBase? Make(int where, EnbSlotWindow? window, EnbRenderObjClass? mesh)
    {
        if (window is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B917D8, File, 0x1C0);
            return null;
        }
        EnbSlotRenderBase? render = (where, window.ItemsKind90) switch
        {
            (InWindow or InShortcutBar or Dragged, EnbInventoryWindowKind.None) => window.HasSkills94 ? new EnbSkillRender() : null,
            (_, EnbInventoryWindowKind.None) => null,
            (InShortcutBar, EnbInventoryWindowKind.ShipCargo or EnbInventoryWindowKind.PdaCargo) => new EnbInventoryTotalRender(),
            (InShortcutBar, EnbInventoryWindowKind.ShipEquip or EnbInventoryWindowKind.PdaEquip) => new EnbInventoryActionRender(),
            (InShortcutBar, _) => null,
            (InWindow, EnbInventoryWindowKind.VendorTrade) => new EnbInventoryTradeRender(),
            (InWindow or Dragged, EnbInventoryWindowKind.ManufactureDisplay or EnbInventoryWindowKind.ManufactureSlot) => new EnbManufacturingSlotRender(),
            (InWindow or Dragged, _) => new EnbInventoryRender(),
            _ => null,
        };
        if (render is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8A41C, File, 0x1FC);
            return null;
        }
        if (render.Init(window.Data98, mesh)) return render;
        render.ReleaseRef();
        return null;
    }

    /// <summary>CreateSlotExaminationPanel 00630280(client, list) (thunk 004122F1, cdecl; decompile): the list's vt+0x10 says items, vt+0x14 skills; neither is asserted ("false" 00B6F5E0, line 0xFC).</summary>
    public static EnbSlotInfoWindow? MakeExamination(IEnbInterfaceClient? client, EnbSlotDataBase data)
    {
        if (data is EnbInventoryData items) return new EnbItemExaminationWindow(client, items);
        if (data is EnbSkillData skills) return new EnbSkillInfoWindow(client, skills);
        EnbRetailReport.ReportAssertionFailure(0x00B6F5E0, InfoFile, 0xFC);
        return null;
    }

    /// <summary>FormatStringToBuffer 00A266DA(name, number) for the names of a model's parts: one %d, %02d or the like.</summary>
    public static string PartName(string format, int number)
    {
        int at = format.IndexOf('%');
        if (at < 0) return format;
        int end = format.IndexOf('d', at);
        int digits = end > at + 1 ? int.Parse(format.AsSpan(at + 1, end - at - 1), CultureInfo.InvariantCulture) : 1;
        return string.Concat(format.AsSpan(0, at), number.ToString("D" + digits, CultureInfo.InvariantCulture), format.AsSpan(end + 1));
    }
}
