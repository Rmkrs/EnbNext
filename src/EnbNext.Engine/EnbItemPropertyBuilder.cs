using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Who is given the properties of an item, one after the other (vt+4 of the visitors of 00521BD0).</summary>
public unsafe interface IEnbItemPropertyVisitor
{
    /// <summary>The property is let go after the call: who keeps it counts it. Null when it could not be made.</summary>
    void Take(EnbItemProperty* property);
}

/// <summary>An item in a slot, and what makes its properties (item\client_item_property_builder.cpp; retail's context of four words, 00521B80). A stack object.</summary>
public unsafe ref struct EnbItemPropertyBuilder
{
    /// <summary>00B77B40: client_item_property_builder.cpp.</summary>
    private const uint File = 0x00B77B40, False = 0x00B6E944, Ok = 0x00B70180, NoInfo = 0x00B77B2C;

    /// <summary>+0, +4, +8, +0xC.</summary>
    private readonly IEnbInterfaceClient? _client00;
    private readonly EnbItemDefinition _item04;
    private readonly EnbInventoryData _data08;
    private readonly int _slot0C;

    /// <summary>00521B80(client, item, list, slot) (RET 0x10).</summary>
    public EnbItemPropertyBuilder(IEnbInterfaceClient? client, EnbItemDefinition item, EnbInventoryData data, int slot) => (_client00, _item04, _data08, _slot0C) = (client, item, data, slot);

    /// <summary>Not in the original client: who only wants the words of the item. Its picture is not looked for then, which may not even be loaded.</summary>
    internal bool WithoutIcon { get; init; }

    /// <summary>Not in the original client: the item is the ammunition in that slot, not the weapon.</summary>
    internal bool OfAmmunition { get; init; }
    private readonly ref EnbInventoryPeek Items => ref OfAmmunition ? ref _data08.AmmoD8 : ref _data08.Items54;

    /// <summary>EnumerateItemInformation 00521BD0(visitor): every property of the item, made, given and let go.</summary>
    public readonly void Enumerate<T>(ref T visitor) where T : IEnbItemPropertyVisitor, allows ref struct
    {
        Core(ref visitor);
        Fields(ref visitor);
        Effects(ref visitor);
        Restrictions(ref visitor);
    }

    private static void Give<T>(ref T visitor, EnbItemProperty* property) where T : IEnbItemPropertyVisitor, allows ref struct
    {
        try { visitor.Take(property); }
        finally { EnbItemProperty.Release(property); }
    }

    /// <summary>EmitItemCoreInfoRows 00521C10 (decompile): name, category, icon, level, description; quality and structure (neither with a quality or a structure of -1); who made it.</summary>
    private readonly void Core<T>(ref T visitor) where T : IEnbItemPropertyVisitor, allows ref struct
    {
        var item = _item04;
        Give(ref visitor, EnbItemProperty.Name(in item.Name14));
        Give(ref visitor, EnbItemProperty.Category(item.Subcategory08));
        if (!WithoutIcon)
        {
            var texture = item.GetIconTexture();
            var icon = EnbItemProperty.Icon(texture);
            texture?.ReleaseRef();
            Give(ref visitor, icon);
        }

        int field6 = 9;
        EnbItemInfo.TryGetNumber(item.Info5C, 6, ref field6);
        Give(ref visitor, EnbItemProperty.Level(item.TechLevel48, field6, item.Subcategory08));
        Give(ref visitor, EnbItemProperty.Description(in item.Text24));

        ref var items = ref Items;
        float quality = items.GetQuality(_slot0C);
        if (quality != -1f)
        {
            Give(ref visitor, EnbItemProperty.Percent(0, "Quality"u8, "Quality of this item compared to others of its kind"u8, 0, 1f, quality, quality < 1f ? EnbItemGrade.Worse : quality <= 1f ? EnbItemGrade.Same : EnbItemGrade.Better));
            float structure = items.GetStructure(_slot0C);
            if (structure != -1f)
            {
                var (grade, tooltip) = (EnbItemGrade.Worse, 0);
                if (structure < 1f)
                {
                    if (!(structure <= 0.5f)) (grade, tooltip) = (EnbItemGrade.Same, 1);
                    else if (!(structure <= 0f)) tooltip = 2;
                    else tooltip = 3;
                }
                else grade = EnbItemGrade.Better;
                Give(ref visitor, EnbItemProperty.Percent(6, "Structure"u8, tooltip switch
                {
                    0 => "This item is functioning perfectly."u8,
                    1 => "This item has taken damage but is still functioning."u8,
                    2 => "This item has been severely damaged but is still functioning."u8,
                    _ => "This item is no longer operational and must be repaired."u8,
                }, 0, 1f, structure, grade));
            }
        }
        EnbHeapString builder = default;
        items.GetBuilderName(&builder, _slot0C);
        if (builder.Length != 0) Give(ref visitor, EnbItemProperty.Maker(in builder, 0));
        else if (item.Text34.Length != 0) Give(ref visitor, EnbItemProperty.Maker(in item.Text34, 1));
        builder.Destruct();
    }

    /// <summary>EmitItemFinalInfoRows 005285A0 (decompile): a line for each of the flags 1, 2, 4, 8, 0x10 and 0x80 of the item.</summary>
    private readonly void Restrictions<T>(ref T visitor) where T : IEnbItemPropertyVisitor, allows ref struct
    {
        int flags = _item04.Flags58;
        if ((flags & 1) != 0) Give(ref visitor, EnbItemProperty.Restriction(3, "Not Tradable"u8, "This item cannot be traded or sold."u8));
        if ((flags & 2) != 0) Give(ref visitor, EnbItemProperty.Restriction(3, "Temporary"u8, "This item will disappear when player logs out."u8));
        if ((flags & 4) != 0) Give(ref visitor, EnbItemProperty.Restriction(3, "Unique"u8, "Player cannot have more than one of this item."u8));
        if ((flags & 8) != 0) Give(ref visitor, EnbItemProperty.Restriction(3, "Not Storable"u8, "This item cannot be placed in storage."u8));
        if ((flags & 0x10) != 0) Give(ref visitor, EnbItemProperty.Restriction(3, "Not Destroyable"u8, "This item cannot be destroyed."u8));
        if ((flags & 0x80) != 0) Give(ref visitor, EnbItemProperty.Restriction(3, "Not Manufacturable"u8, "This item cannot be analyzed or manufactured."u8));
    }

    /// <summary>EmitItemAdditionalInfoRows 00527F40 (decompile): what the item does when it is used, then what it does on the ship, with the numbers of this one in place of those of its kind.</summary>
    private readonly void Effects<T>(ref T visitor) where T : IEnbItemPropertyVisitor, allows ref struct
    {
        var info = _item04.Info5C;
        if (info == null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoInfo, File, 0x332);
            return;
        }
        ref var items = ref Items;
        EnbHeapString own = default;
        items.GetActivatedEffectInfo(&own, _slot0C);
        List(ref visitor, ref info->Effects40.Effects, ref own);
        own.Destruct();
        items.GetEquipEffectInfo(&own, _slot0C);
        List(ref visitor, ref info->Effects68.Effects, ref own);
        own.Destruct();
    }

    // Retail copies the whole list (00528F70); here one effect at a time.
    private static void List<T>(ref T visitor, ref EnbHeapVector<EnbItemEffect> effects, ref EnbHeapString own) where T : IEnbItemPropertyVisitor, allows ref struct
    {
        EnbItemEffectValues.Check(effects.Count, own.Span);
        for (int i = 0; i < effects.Count; i++)
        {
            EnbItemEffect effect = default;
            EnbItemEffect.Copy(&effect, effects.First + i);
            EnbItemEffectValues.Apply(&effect, i, own.Span);
            var property = EnbItemProperty.Effect(&effect);
            EnbItemEffect.Destruct(&effect);
            Give(ref visitor, property);
        }
    }

    // ---- the fields ----

    /// <summary>How the value of this one is graded against that of its kind: a larger one is better; the same with nothing in between (0x13: the same counts as better); a smaller one is better.</summary>
    private enum Order
    {
        LargerIsBetter, SameIsBetter, SmallerIsBetter,
    }

    private static EnbItemGrade Grade(double ofKind, double value, Order order)
    {
        if (order == Order.SameIsBetter) return value < ofKind ? EnbItemGrade.Worse : EnbItemGrade.Better;
        if (value < ofKind) return order == Order.LargerIsBetter ? EnbItemGrade.Worse : EnbItemGrade.Better;
        if (value > ofKind) return order == Order.LargerIsBetter ? EnbItemGrade.Better : EnbItemGrade.Worse;
        return EnbItemGrade.Same;
    }

    // The value of the kind, that of this one when it has one of its own, and its grade. A field that is no such number is asserted ("ok"), where retail does (line not 0).
    private static (int OfKind, int Value, EnbItemGrade Grade) Number(EnbItemInfo* info, EnbItemInfo* own, int field, Order order, int line, int ownLine)
    {
        int ofKind = 0;
        if (!EnbItemInfo.TryGetNumber(info, field, ref ofKind) && line != 0) EnbRetailReport.ReportAssertionFailure(Ok, File, line);
        int value = ofKind;
        if (!EnbItemInfo.Has(own, field)) return (ofKind, value, EnbItemGrade.Same);
        if (!EnbItemInfo.TryGetNumber(own, field, ref value) && ownLine != 0) EnbRetailReport.ReportAssertionFailure(Ok, File, ownLine);
        return (ofKind, value, Grade(ofKind, value, order));
    }

    private static (float OfKind, float Value, EnbItemGrade Grade) Real(EnbItemInfo* info, EnbItemInfo* own, int field, Order order, int line, int ownLine)
    {
        float ofKind = 0f;
        if (!EnbItemInfo.TryGetReal(info, field, ref ofKind) && line != 0) EnbRetailReport.ReportAssertionFailure(Ok, File, line);
        float value = ofKind;
        if (!EnbItemInfo.Has(own, field)) return (ofKind, value, EnbItemGrade.Same);
        if (!EnbItemInfo.TryGetReal(own, field, ref value) && ownLine != 0) EnbRetailReport.ReportAssertionFailure(Ok, File, ownLine);
        return (ofKind, value, Grade(ofKind, value, order));
    }

    private static ReadOnlySpan<byte> Units => "units"u8;
    private static ReadOnlySpan<byte> PerSecond => "units/sec"u8;

    /// <summary>EmitItemTemplateAttributeInformation 00522860 (decompile; raw: every order, mark and grade): a property for each field of the kind of item, with the value of this one when its own text has the field too.</summary>
    private readonly void Fields<T>(ref T visitor) where T : IEnbItemPropertyVisitor, allows ref struct
    {
        var info = _item04.Info5C;
        if (info == null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoInfo, File, 0x9B);
            return;
        }
        var own = EnbItemInfo.Create();
        EnbHeapString text = default;
        Items.GetInstanceInfo(&text, _slot0C);
        EnbItemInfo.ApplyDelta(own, text.Span);
        text.Destruct();
        int count = info->Fields.Count;
        for (int i = 0; i < count; i++)
        {
            var property = Field(info, own, info->Fields[i], out bool none);
            if (!none) Give(ref visitor, property);
        }
        EnbHeapRefCountClass.ReleaseRef(&own->Counted);
    }

    private readonly EnbItemProperty* Field(EnbItemInfo* info, EnbItemInfo* own, EnbItemField field, out bool none)
    {
        none = false;
        int number = 0;
        switch (field.Field)
        {
            case 0:
                EnbRetailReport.ReportAssertionFailure(False, File, 0xA8);
                break;
            case 1:
                if (field.Text == null) EnbRetailReport.ReportAssertionFailure(Ok, File, 0xAF);
                return EnbItemProperty.TextRow(10, "Ammo"u8, default, "Ammunition required for this weapon"u8, 0, TextOf(field.Text));
            case 2:
                if (_data08.Kind50 == EnbInventoryKind.Equipped && !OfAmmunition) return EnbItemProperty.AutoFire(_client00, _data08, _slot0C);
                break;
            case 3:
                EnbItemInfo.TryGetNumber(info, 3, ref number);
                if (number != 0) return EnbItemProperty.Profession(_client00, number);
                break;
            case 4:
                return Level(info, 4, 0, 0x00B77AD8, 0xD2, out none);
            case 5:
            {
                var (a, b, grade) = Number(info, own, 5, Order.LargerIsBetter, 0xDC, 0xE2);
                return EnbItemProperty.Integer(5, "Damage"u8, Units, "Base damage inflicted by weapon"u8, 0, a, b, grade);
            }
            case 7:
            {
                var (a, b, grade) = Number(info, own, 7, Order.SameIsBetter, 0, 0);
                return EnbItemProperty.Distance(10, "Effect Range"u8, "Range of effect."u8, 1, a, b, grade);
            }
            case 8:
            {
                var (a, b, grade) = Number(info, own, 8, Order.SameIsBetter, 0, 0);
                return EnbItemProperty.Distance(10, "Effect Radius"u8, "Radius of effect."u8, 1, a, b, grade);
            }
            case 9:
            {
                var (a, b, grade) = Real(info, own, 9, Order.SmallerIsBetter, 0x120, 0x126);
                return EnbItemProperty.Float(6, "Energy Use"u8, Units, "Energy required to activate item"u8, 0, a, b, grade);
            }
            case 0xA:
            {
                var (a, b, grade) = Real(info, own, 0xA, Order.SmallerIsBetter, 0x137, 0x13D);
                return EnbItemProperty.Float(6, "Energy Drain"u8, PerSecond, "Energy required to activate item"u8, 0, a, b, grade);
            }
            case 0xB:
                // The level is that of the item itself.
                return EnbItemProperty.Skill(_client00, TextOf(EnbItemInfo.FindText(info, 0xB)), _item04.TechLevel48, 0);
            case 0xC:
                return Level(info, 0xC, 1, 0x00B779E4, 0x15A, out none);
            case 0xE:
                return Level(info, 0xE, 3, 0x00B779C4, 0x16A, out none);
            case 0xF:
            {
                var (a, b, grade) = Number(info, own, 0xF, Order.LargerIsBetter, 0x174, 0x17A);
                return EnbItemProperty.Float(6, "Maneuverability"u8, Units, "Ability to defeat anti-missile systems"u8, 0, a, b, grade);
            }
            case 0x10:
            {
                var (a, b, grade) = Number(info, own, 0x10, Order.LargerIsBetter, 0x18B, 0x191);
                return EnbItemProperty.Float(6, "Max Power"u8, Units, "Maximum amount of power this reactor can hold"u8, 0, a, b, grade);
            }
            case 0x12:
            {
                int lore = 0;
                EnbItemInfo.TryGetNumber(info, 0x12, ref number);
                EnbItemInfo.TryGetNumber(info, 0x11, ref lore);
                if (number != 0) return EnbItemProperty.Race(_client00, number, lore);
                break;
            }
            case 0x13:
            {
                var (a, b, grade) = Number(info, own, 0x13, Order.SameIsBetter, 0, 0);
                return EnbItemProperty.Distance(6, "Range"u8, "The maximum targeting range of the item."u8, 0, a, b, grade);
            }
            case 0x14:
            {
                var (a, b, grade) = Real(info, own, 0x14, Order.SameIsBetter, 0, 0);
                return EnbItemProperty.Float(6, "Recharge"u8, PerSecond, "The amount of energy regenerated per second."u8, 0, a, b, grade);
            }
            case 0x15:
            {
                // As in retail a longer time is the better one.
                var (a, b, grade) = Real(info, own, 0x15, Order.SameIsBetter, 0, 0);
                return EnbItemProperty.Seconds(6, "Reload Time"u8, "The number of seconds that must elapse between activations."u8, 0, a, b, grade);
            }
            case 0x16:
            {
                var (a, b, grade) = Number(info, own, 0x16, Order.SameIsBetter, 0, 0);
                return EnbItemProperty.Integer(6, "Rounds Fired"u8, "rounds"u8, "The number of rounds fired per burst."u8, 1, a, b, grade);
            }
            case 0x17:
            {
                var (a, b, grade) = Real(info, own, 0x17, Order.SmallerIsBetter, 0x209, 0x20F);
                return EnbItemProperty.Float(6, "Shield Use"u8, Units, "Shield energy required to activate item"u8, 0, a, b, grade);
            }
            case 0x18:
            {
                var (a, b, grade) = Number(info, own, 0x18, Order.LargerIsBetter, 0x220, 0x226);
                return EnbItemProperty.Integer(6, "Capacity"u8, Units, "Maximum amount of damage this shield can absorb when fully charged."u8, 0, a, b, grade);
            }
            case 0x19:
            {
                var (a, b, grade) = Real(info, own, 0x19, Order.SmallerIsBetter, 0x237, 0x23D);
                return EnbItemProperty.Float(6, "Shield Drain"u8, PerSecond, "Shield energy required to activate item"u8, 0, a, b, grade);
            }
            case 0x1A:
            {
                var (a, b, grade) = Real(info, own, 0x1A, Order.SameIsBetter, 0, 0);
                return EnbItemProperty.Float(6, "Recharge"u8, PerSecond, "The amount of shield energy regenerated per second."u8, 0, a, b, grade);
            }
            case 0x1C:
                number = 1;
                EnbItemInfo.TryGetNumber(info, 0x1C, ref number);
                return EnbItemProperty.Skill(_client00, TextOf(EnbItemInfo.FindText(info, 0x1B)), number, 1);
            case 0x1D:
            {
                var (a, b, grade) = Number(info, own, 0x1D, Order.SmallerIsBetter, 0x274, 0x27A);
                return EnbItemProperty.Distance(6, "Signature"u8, "Specifies an increased distance that an NPC will notice the player when engine is equipped."u8, 0, a, b, grade);
            }
            case 0x1F:
            {
                var (a, b, grade) = Number(info, own, 0x1F, Order.LargerIsBetter, 0x28F, 0x295);
                return EnbItemProperty.Integer(6, "Thrust"u8, Units, "Higher thrust values will increase the ship's maximum speed."u8, 0, a, b, grade);
            }
            case 0x20:
                return Level(info, 0x20, 2, 0x00B7763C, 0x2A8, out none);
            case 0x21:
            {
                var (a, b, grade) = Number(info, own, 0x21, Order.LargerIsBetter, 0x2B2, 0x2B8);
                return EnbItemProperty.Integer(6, "Warp"u8, default, "Shows how fast the ship will travel while warping with this engine equipped."u8, 0, a, b, grade);
            }
            case 0x22:
            {
                // As in retail more of it is the better one.
                var (a, b, grade) = Real(info, own, 0x22, Order.LargerIsBetter, 0x2C9, 0x2CF);
                return EnbItemProperty.Float(6, "Warp Drain"u8, PerSecond, "How fast engine will drain reactor when in free warp (warping with no target.)"u8, 0, a, b, grade);
            }
            case 0x23:
                return Modes(info, out none);
            case 0x24:
            {
                var (a, b, grade) = Real(info, own, 0x24, Order.LargerIsBetter, 0x2FF, 0x305);
                return EnbItemProperty.Float(7, "Build Value"u8, "levels"u8, "Improvement in Build/Refine ability when used."u8, 0, a, b, grade);
            }
            case 0x25:
            {
                var (a, b, grade) = Real(info, own, 0x25, Order.LargerIsBetter, 0x316, 0x31C);
                return EnbItemProperty.Percent(8, "Critical"u8, "Improvement in chances for a Critical Success when used."u8, 0, a, b, grade);
            }
        }
        none = true;
        return null;
    }

    private static ReadOnlySpan<byte> TextOf(byte* text) => text == null ? default : EnbGadget.TextOf(text);

    private readonly EnbItemProperty* Level(EnbItemInfo* info, int field, int which, uint report, int line, out bool none)
    {
        int level = 0;
        EnbItemInfo.TryGetNumber(info, field, ref level);
        none = level < 1;
        if (!none) return EnbItemProperty.RequiredLevel(_client00, which, level);
        EnbRetailReport.ReportFailIfTriggered(report, File, line);
        return null;
    }

    // The case 0x23: what an override is for, with ", " between.
    private static EnbItemProperty* Modes(EnbItemInfo* info, out bool none)
    {
        int modes = 0;
        if (!EnbItemInfo.TryGetNumber(info, 0x23, ref modes)) EnbRetailReport.ReportAssertionFailure(Ok, File, 0x2E0);
        none = modes == 0;
        if (none)
        {
            EnbRetailReport.ReportAssertionFailure(0x00B77548, File, 0x2E1);
            return null;
        }
        Span<byte> text = stackalloc byte[0x40];
        int length = 0;
        for (int i = 0; i < 4; i++)
        {
            if ((modes & 1 << i) == 0) continue;
            if (length != 0)
            {
                ", "u8.CopyTo(text[length..]);
                length += 2;
            }
            var mode = i switch { 0 => "Manufacturing"u8, 1 => "Analyze"u8, 2 => "Dismantle"u8, _ => "Refining"u8 };
            mode.CopyTo(text[length..]);
            length += mode.Length;
        }
        return EnbItemProperty.TextRow(6, "Mode"u8, default, "Which activities this Override item benefits"u8, 0, text[..length]);
    }
}

/// <summary>The numbers of the effects of one item, as its AuxData has them: for each effect "a,b^c,d" (those of its name, those of its tooltip), "#" between the effects (ItemEffectDescriptionVector_ApplySummaryStrings 0083E5F0, 008342A0).</summary>
public static unsafe class EnbItemEffectValues
{
    private const uint File = 0x00BA946C;

    /// <summary>004FC2F0: the next part of the text, and what follows its separator; a separator at the end has no part behind it. False: no more.</summary>
    internal static bool Next(scoped ref ReadOnlySpan<byte> rest, byte separator, out ReadOnlySpan<byte> part)
    {
        part = rest;
        if (rest.IsEmpty) return false;
        int at = rest.IndexOf(separator);
        if (at < 0) rest = default;
        else
        {
            part = rest[..at];
            rest = rest[(at + 1)..];
        }
        return true;
    }

    private static int Count(ReadOnlySpan<byte> text, byte separator)
    {
        int count = 0;
        while (Next(ref text, separator, out _)) count++;
        return count;
    }

    /// <summary>0083E5F0: as many as there are effects, else asserted (item_info.cpp, line 0xCC). No text at all: the numbers of the kind.</summary>
    public static void Check(int effects, ReadOnlySpan<byte> own)
    {
        if (!own.IsEmpty && Count(own, (byte)'#') != effects) EnbRetailReport.ReportAssertionFailure(0x00BAE184, 0x00BAE220, 0xCC);
    }

    /// <summary>008342A0 (decompile) for the effect at that place: a part that is not two is reported (line 0x150) and left out; other counts of numbers are asserted (0x15B, 0x15C, 0x13E); those there are take their places.</summary>
    public static void Apply(EnbItemEffect* effect, int place, ReadOnlySpan<byte> own)
    {
        ReadOnlySpan<byte> part = default;
        for (int i = 0; i <= place; i++) if (!Next(ref own, (byte)'#', out part)) return;
        if (Count(part, (byte)'^') != 2)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00BA95AC, File, 0x150);
            return;
        }
        Next(ref part, (byte)'^', out var name);
        Next(ref part, (byte)'^', out var description);
        bool badName = Count(name, (byte)',') != effect->Values30.Count, badDescription = Count(description, (byte)',') != effect->Values40.Count;
        if (badName) EnbRetailReport.ReportAssertionFailure(0x00BA9574, File, 0x15B);
        if (badDescription) EnbRetailReport.ReportAssertionFailure(0x00BA9528, File, 0x15C);
        Put(ref effect->Values30, name, badName);
        Put(ref effect->Values40, description, badDescription);
    }

    private static void Put(ref EnbHeapVector<float> values, ReadOnlySpan<byte> numbers, bool bad)
    {
        if (bad) EnbRetailReport.ReportAssertionFailure(0x00BA9500, File, 0x13E);
        for (int i = 0; i < values.Count && Next(ref numbers, (byte)',', out var number); i++) values[i] = EnbItemInfo.ToReal(number);
    }
}
