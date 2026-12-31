using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The head of the item examination (0x70 bytes, vtables 00AEE818 and 00AEE808 over the row; ui_item_examination_title.cpp): the icon, the name, and below it the level, the kind of damage and what it is.</summary>
public sealed unsafe class EnbItemExaminationTitle : EnbDynamicRow
{
    /// <summary>00B78C04: ui_item_examination_title.cpp.</summary>
    private const uint File = 0x00B78C04, NoText = 0x00B78BFC;

    /// <summary>+0x64, +0x68, +0x6C, all counted: the icon, the name, the line below it.</summary>
    private EnbDynamicIcon? _icon64;
    private EnbDynamicText? _name68;
    private EnbDynamicRow? _line6C;

    /// <summary>+0x64.</summary>
    public EnbDynamicIcon? Icon64 => _icon64;
    /// <summary>+0x68.</summary>
    public EnbDynamicText? Name68 => _name68;
    /// <summary>+0x6C.</summary>
    public EnbDynamicRow Line6C => _line6C!;

    /// <summary>00539980: until an item is shown the picture of the category 100 (007EA190), "im_000.tga", 32 by 32 (00539950).</summary>
    public EnbItemExaminationTitle() : base(GrowX | GrowY)
    {
        _icon64 = EnbDynamicIcon.Make("im_000.tga", new Vector2(32f, 32f), 0);
        _icon64?.RemoveFlags(GrowX | GrowY);
        var column = new EnbDynamicColumn(GrowX | GrowY);
        _name68 = EnbDynamicText.Make("TITLE_IEI00\0"u8, "\0"u8, GrowX | GrowY);
        _line6C = new EnbDynamicRow(GrowX | GrowY);
        column.Set(_name68, 0);
        column.Set(_line6C, 1);
        if (_icon64 is not null) Set(_icon64, 0);
        Set(column, 1);
        column.ReleaseRef();
    }

    /// <summary>00539E50 -&gt; 00539E80.</summary>
    protected override void Destruct()
    {
        Clear(true);
        _line6C?.ReleaseRef();
        _line6C = null;
        _name68?.ReleaseRef();
        _name68 = null;
        _icon64?.ReleaseRef();
        _icon64 = null;
        base.Destruct();
    }

    /// <summary>00539F70: no name and nothing below it.</summary>
    public void Forget()
    {
        _name68?.SetText("\0"u8);
        _line6C!.Clear(true);
    }

    /// <summary>0053A0A0(name).</summary>
    public void Take(ref EnbHeapString name) => _name68?.SetText(EnbItemExaminationWindow.TextOf(ref name));

    /// <summary>0053A2C0(icon).</summary>
    public void Take(EnbTextureClass? texture) => _icon64?.SetTexture(texture);

    /// <summary>0053A2F0(level) (thiscall; decompile): a text that is not made is reported (lines 0x57, 0x62, 0x6B) and ends it.</summary>
    public void TakeLevel(EnbItemProperty* level)
    {
        var line = _line6C!;
        line.Clear(true);
        Span<byte> text = stackalloc byte[0x40];
        text.Clear();
        var format = new EnbCrtSnprintf(text[..0x20], "Level %d "u8);
        format.Int(level->Order08);
        format.End();
        if (!Add(line, "SUBTITLE_TECH_LEVEL_IEI00\0"u8, text, Right, 0x57, true)) return;
        // 00530310: an item with the field 6 has a kind of damage.
        if (level->Field0C != 9)
        {
            var damage = NameOfDamage(level->Field0C);
            if (!damage.IsEmpty)
            {
                text.Clear();
                damage.CopyTo(text);
                text[damage.Length] = (byte)' ';
                if (!Add(line, "SUBTITLE_DAMAGE_TYPE_IEI00\0"u8, text, 0, 0x62, false)) return;
            }
        }
        Add(line, "SUBTITLE_TYPE_IEI00\0"u8, NameOfCategory(level->Category10), Left, 0x6B, false);
    }

    private static bool Add(EnbDynamicRow line, ReadOnlySpan<byte> font, ReadOnlySpan<byte> text, uint flags, int report, bool first)
    {
        var made = EnbDynamicText.Make(font, text, flags);
        if (made is null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoText, File, report);
            return false;
        }
        if (first) line.Set(made, 0);
        else line.Append(made);
        made.ReleaseRef();
        return true;
    }

    /// <summary>0049E210(kind) (damtype.cpp; decompile, its names from 00B72810): below 0 and above 8 are reported (lines 0x139 and 0x13A) and have none.</summary>
    internal static ReadOnlySpan<byte> NameOfDamage(int kind)
    {
        switch (kind)
        {
            case 0: return "Impact"u8;
            case 1: return "Explosive"u8;
            case 2: return "Plasma"u8;
            case 3: return "Energy"u8;
            case 4: return "EMP"u8;
            case 5: return "Chemical"u8;
            case 6 or 7 or 8: return default;
            default:
                EnbRetailReport.ReportFailIfTriggered(kind < 0 ? 0x00B72B98u : 0x00B72B74u, 0x00B72928, kind < 0 ? 0x139 : 0x13A);
                return default;
        }
    }

    /// <summary>007EB4D0(category) (manufacturing_category_ui_util.cpp; decompile), each with its 0; -1 has none, any other one is asserted (line 0xD1).</summary>
    internal static ReadOnlySpan<byte> NameOfCategory(int category)
    {
        switch (category)
        {
            case 100: return "Beam Weapon\0"u8;
            case 101: return "Projectile Weapon\0"u8;
            case 102: return "Missile Launcher\0"u8;
            case 103: return "Ammunition\0"u8;
            case 110: return "Device\0"u8;
            case 111: return "Drone\0"u8;
            case 120: return "Reactor\0"u8;
            case 121: return "Engine\0"u8;
            case 122: return "Shield\0"u8;
            case 130: return "Consumable\0"u8;
            case 140: return "Software\0"u8;
            case 141: return "Electronic Item\0"u8;
            case 142: return "Computer\0"u8;
            case 150: return "Power Converter\0"u8;
            case 151: return "Power Coupling\0"u8;
            case 152: return "Power Core\0"u8;
            case 153: return "Power Generator\0"u8;
            case 160: return "Casing\0"u8;
            case 161: return "Engine Frame\0"u8;
            case 162: return "Drone Frame\0"u8;
            case 163: return "Mount\0"u8;
            case 170: return "Firing Mechanism\0"u8;
            case 171: return "Ammunition Feeder\0"u8;
            case 172: return "Beam Optic\0"u8;
            case 173: return "Weapon Barrel\0"u8;
            case 180: return "Ammunition Slug\0"u8;
            case 181: return "Warhead\0"u8;
            case 182: return "Propellant\0"u8;
            case 183: return "Shell Casing\0"u8;
            case 200: return "Optic Gem\0"u8;
            case 201: return "Metal\0"u8;
            case 202: return "Conductor\0"u8;
            case 203: return "Alloy\0"u8;
            case 204: return "Radioactive\0"u8;
            case 205: return "Catalyst\0"u8;
            case 206: return "Hydrocarbon\0"u8;
            case 207: return "Silicate\0"u8;
            case 208: return "Magnetic\0"u8;
            case 209: return "Gemstone\0"u8;
            case 210: return "Gas\0"u8;
            case 211: return "Core Metal\0"u8;
            case -1: return "\0"u8;
            default:
                EnbRetailReport.ReportAssertionFailure(0x00B6E944, 0x00BA165C, 0xD1);
                return "\0"u8;
        }
    }
}
