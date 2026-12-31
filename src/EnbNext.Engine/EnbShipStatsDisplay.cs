using System.Numerics;
using System.Text;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The numbers of the player's ship beside its picture (0xCC bytes, no vtable; ship_stats_display.cpp, 006A2DA0..006A3C30): the hull and fourteen more, each with a mark that says whether it is more or less than when the window was opened or
/// the player clicked on them last. Blue: as the ship is made; green: better, red: worse; the hull is red below its half. Managed: one, with the equipment window; counted: the model, the texts, the marks and three textures. Type: +0xCC.</summary>
public sealed unsafe class EnbShipStatsDisplay : IEnbShipStatsDisplay
{
    /// <summary>00B91100: ship_stats_display.cpp.</summary>
    private const uint File = 0x00B91100;

    /// <summary>How many numbers there are; the scan range and the visibility are shown in thousands.</summary>
    public const int Fields = 15;
    internal const int Hull = 0, ScanRange = 6, Visibility = 7;

    // 00BE65E0, filled by 006A2DA0. Of all but the visibility more is better (00BE661C).
    private static readonly string[] s_fields =
        ["HullStrength", "Defense", "MissileDefense", "Speed", "WarpSpeed", "TurnRate", "ScanRange", "Visibility", "ResistImpact", "ResistExplosive", "ResistPlasma", "ResistEnergy", "ResistEMP", "ResistChemical", "ResistPsionic"];

    /// <summary>The names in the ship's tree, which retail puts together anew each time.</summary>
    private struct Names
    {
        public byte* Base, Current;
    }

    private static readonly Names[] s_names = [.. s_fields.Select(field => new Names { Base = EnbInternedText.Intern(Encoding.ASCII.GetBytes("BaseStats." + field)), Current = EnbInternedText.Intern(Encoding.ASCII.GetBytes("CurrentStats." + field)) })];
    private static readonly byte* s_hull = EnbInternedText.Intern("HullPoints"u8), s_hullMost = EnbInternedText.Intern("MaxHullPoints"u8);

    private static readonly Vector3 s_blue = new(0.33f, 0.33f, 0.99f), s_red = new(0.66f, 0f, 0f), s_green = new(0f, 1f, 0f);

    /// <summary>+0: the client, not counted; +4: the model of the window.</summary>
    private IEnbInterfaceClient? _client00;
    private EnbRenderObjClass? _model04;
    /// <summary>+8: the texts of the numbers; +0x44: the marks beside them ("ud00".."ud14").</summary>
    private readonly EnbInterfaceTextElementRenderObj?[] _texts08 = new EnbInterfaceTextElementRenderObj?[Fields];
    private readonly EnbRenderObjClass?[] _marks44 = new EnbRenderObjClass?[Fields];
    /// <summary>+0x80: the texture a mark comes with; +0x84: more; +0x88: less.</summary>
    private EnbTextureClass? _none80, _more84, _less88;
    /// <summary>+0x8C: the numbers the marks compare with.</summary>
    private readonly int[] _before8C = new int[Fields];
    /// <summary>+0xC8: the numbers as they are next are those to compare with.</summary>
    private bool _anewC8 = true;

    /// <summary>The text and the mark of a number, by its place.</summary>
    public EnbInterfaceTextElementRenderObj? GetText(int field) => _texts08[field];
    public EnbRenderObjClass? GetMark(int field) => _marks44[field];

    /// <summary>006A2ED0(client, model) (RET 8). No model is reported ("!Display" 00B9122C, line 0x71), and so is a mark that is not there (00B911E0, line 0x80); no client is asserted (line 0x72).</summary>
    public EnbShipStatsDisplay(IEnbInterfaceClient? client, EnbRenderObjClass? model)
    {
        _client00 = client;
        _model04 = model;
        if (model is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9122C, File, 0x71);
            return;
        }
        model.AddRef();
        if (client is null) EnbRetailReport.ReportAssertionFailure(0x00B80D74, File, 0x72);
        for (int i = 0; i < Fields; i++)
        {
            _texts08[i] = EnbAttachedTexts.Instance!.Hold(Encoding.ASCII.GetBytes(s_fields[i] + "\0"), model);
            _marks44[i] = model.GetSubObjectByName($"ud{i:00}");
            if (_marks44[i] is not { } mark) EnbRetailReport.ReportFailIfTriggered(0x00B911E0, File, 0x80);
            else _none80 ??= EnbRenderObjFunctions.GetTexture(mark, 0);
        }
        _none80?.AddRef();
        var assets = EnbW3DAssetManager.Instance!;
        _more84 = assets.GetTexture("if_check_up.tga", 1, 0, true);
        _less88 = assets.GetTexture("if_check_dn.tga", 1, 0, true);
    }

    /// <summary>006A33B0.</summary>
    public void Destroy()
    {
        _client00 = null;
        _less88?.ReleaseRef();
        _more84?.ReleaseRef();
        _none80?.ReleaseRef();
        _none80 = _more84 = _less88 = null;
        for (int i = Fields - 1; i >= 0; i--)
        {
            _marks44[i]?.ReleaseRef();
            _marks44[i] = null;
        }
        for (int i = Fields - 1; i >= 0; i--)
        {
            _texts08[i]?.ReleaseRef();
            _texts08[i] = null;
        }
        _model04?.ReleaseRef();
        _model04 = null;
    }

    /// <summary>006A3C10.</summary>
    public void OnClick() => _anewC8 = true;

    /// <summary>006A34E0(all) (RET 4), once a frame: what came with the last update, or all. The hull, whole points of so many, then the others; a number without a valid value stays as it is written. No ship: reported ("!ship" 00B91268, line 0x9B).</summary>
    public void Refresh(bool anew)
    {
        if (_model04 is null || _client00 is not { } client) return;
        if (client.GetObject1130() is not { } ship)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B91268, File, 0x9B);
            return;
        }
        anew |= _anewC8;
        var tree = ship.AuxDataTree;
        Span<byte> text = stackalloc byte[0x40];
        var hull = Find<float>(tree, s_hull);
        var most = Find<float>(tree, s_hullMost);
        if (hull != null && most != null && (hull->Property.State > 1 || most->Property.State > 1 || anew) && _texts08[Hull] is { } first)
        {
            int now = unchecked((int)EnbX87.Ftol(hull->Value)), all = unchecked((int)EnbX87.Ftol(most->Value));
            text.Clear();
            var line = new EnbCrtSnprintf(text, "%d/%d"u8);
            line.Int(now);
            line.Int(all);
            line.End();
            first.SetTextWidgetText(text, 0);
            SetColour(first, now >= all / 2 ? s_blue : s_red);
            Mark(Hull, all);
        }
        for (int i = Hull + 1; i < Fields; i++)
        {
            var made = Find<int>(tree, s_names[i].Base);
            var current = Find<int>(tree, s_names[i].Current);
            if (made == null || current == null || !anew && made->Property.State <= 1 && current->Property.State <= 1) continue;
            int value = current->Value;
            if (_texts08[i] is not { } element)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00B76DB0, File, 0xD9);
                continue;
            }
            SetColour(element, value == made->Value ? s_blue : value > made->Value == (i != Visibility) ? s_green : s_red);
            text.Clear();
            var line = new EnbCrtSnprintf(text, i is ScanRange or Visibility ? "%.1fk"u8 : "%d"u8);
            if (i is ScanRange or Visibility) line.Float(value * 0.001f);
            else line.Int(value);
            line.End();
            element.SetTextWidgetText(text, 0);
            Mark(i, value);
        }
        _anewC8 = false;
    }

    private static EnbAuxDataValue<T>* Find<T>(EnbAuxDataObject* tree, byte* name) where T : unmanaged
    {
        if (tree == null) return null;
        EnbAuxDataName key = default;
        key.Construct(name);
        return EnbAuxDataTrees.FindValidValue<T>(tree, &key);
    }

    /// <summary>For Next's own window of the equipment: a number as it is, and as the ship is made; of the hull: how many points, and of how many. False: one of them has not come.</summary>
    internal static bool Read(EnbAuxDataObject* tree, int field, out int now, out int made)
    {
        now = made = 0;
        if (field == Hull)
        {
            var hull = Find<float>(tree, s_hull);
            var most = Find<float>(tree, s_hullMost);
            if (hull == null || most == null) return false;
            (now, made) = (unchecked((int)EnbX87.Ftol(hull->Value)), unchecked((int)EnbX87.Ftol(most->Value)));
            return true;
        }
        var first = Find<int>(tree, s_names[field].Base);
        var current = Find<int>(tree, s_names[field].Current);
        if (first == null || current == null) return false;
        (now, made) = (current->Value, first->Value);
        return true;
    }

    // In line, twice.
    private void Mark(int field, int value)
    {
        if (_anewC8) _before8C[field] = value;
        if (_marks44[field] is not { } mark) return;
        int before = _before8C[field];
        EnbClientAvatarObject.ReplaceMaterialTexture(mark, before == value ? _none80 : before < value ? _more84 : _less88, 0);
    }

    private static void SetColour(EnbInterfaceTextElementRenderObj text, Vector3 colour)
    {
        text.Colour494 = new Vector4(colour, text.Colour494.W);
        text.Colour4A4 = text.Colour494;
    }
}
