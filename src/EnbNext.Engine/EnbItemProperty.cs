using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What a property of an item is: which slot of a visitor its vt+0x10 calls.</summary>
public enum EnbItemPropertyKind
{
    /// <summary>+0: something the player can switch on and off.</summary>
    Option = 0,
    /// <summary>+4: a line of its own: a requirement, a restriction, an effect, who made it.</summary>
    Special = 4,
    /// <summary>+8: a name with a value.</summary>
    Attribute = 8,
    Description = 0xC, Level = 0x10, Category = 0x14, Icon = 0x18, Name = 0x1C,
}

/// <summary>How a value compares to that of other items of the kind (+0x40 of an attribute).</summary>
public enum EnbItemGrade
{
    Worse = 0, Same = 1, Better = 2,
}

/// <summary>A part of the text of a special property (0x14 bytes).</summary>
public unsafe struct EnbItemPropertyText
{
    public EnbHeapString Text00;
    /// <summary>+0x10: it stands out.</summary>
    public bool Bright10;

    /// <summary>0052BF00.</summary>
    public static void Destruct(EnbItemPropertyText* self) => self->Text00.Destruct();
}

/// <summary>The slots of the properties' vtables (00AEDC08..00AEE1EC).</summary>
public unsafe struct EnbItemPropertyVt
{
    /// <summary>+0, +4.</summary>
    public EnbHeapRefCountClassVt Counted;
    /// <summary>+0x10, for retail's call of the visitor.</summary>
    public EnbItemPropertyKind Kind10;
    /// <summary>+0x14 of an attribute: its value as a text, constructed here.</summary>
    public delegate*<EnbItemProperty*, EnbHeapString*, void> GetValue14;
    /// <summary>+0x14 of a special property: what it says, constructed here.</summary>
    public delegate*<EnbItemProperty*, EnbHeapVector<EnbItemPropertyText>*, void> GetTexts14;
    /// <summary>+0x18 of a special property: the player meets it.</summary>
    public delegate*<EnbItemProperty*, bool> IsMet18;
}

/// <summary>A property of an item (item\client_item_property_*.cpp, over RefCountClass, constructor 0051F900): what the examination of an item shows line by line, and what decides whether the player can use it. On the retail heap: about
/// twenty are made each time a slot is shown anew. Retail has a class for each; here one struct holds the fields of all, and the table says which it is. Five fields name classes that are managed.</summary>
public unsafe struct EnbItemProperty
{
    private const uint False = 0x00B6E944, NoLabel = 0x00B77070, NoUnits = 0x00B770E4, NoTooltip = 0x00B7705C;

    public EnbHeapRefCountClass Counted;
    /// <summary>+8 of an attribute, a special property and an option: its place among the others; of the level: the level; of the category: the category.</summary>
    public int Order08;
    /// <summary>+0xC of the level: the kind of item it is (9 without the field 6); +0x10: its category.</summary>
    public int Field0C, Category10;
    /// <summary>The name of an attribute (+0xC) and of an option (+0xC); the text of the name and of the description (+8); what an effect does, who made it and what a restriction is called (+0x24, +0x28).</summary>
    public EnbHeapString Text;
    /// <summary>+0x1C of an attribute: the unit.</summary>
    public EnbHeapString Units;
    /// <summary>+0x2C of an attribute, +0xC of a special property, +0x1C of an option.</summary>
    public EnbHeapString Tooltip;
    /// <summary>+0x3C, +0x1C, +0x2C: what vt+8 answers; 1 for a range or a duration of an effect.</summary>
    public int Mark08;
    /// <summary>+0x40 of an attribute.</summary>
    public EnbItemGrade Grade40;
    /// <summary>+0x44: the value of the kind of item; +0x48: that of this one. A whole number or the bits of a float.</summary>
    public int Base44, Value48;
    /// <summary>+0x44 of an attribute that is a text.</summary>
    public EnbHeapString TextValue44;
    /// <summary>+0x2C / +0x38 of a requirement: the level or the classes; +0x28 of a level: which one, 3 all together.</summary>
    public int Needed, Which28;
    /// <summary>+8 of the icon: its texture, counted.</summary>
    public EnbManagedRef Texture08;
    /// <summary>+0x24 of a requirement, +0x30 of an option: the client, not counted; +0x34 of an option: the list the item is in, not counted; +0x38: its slot.</summary>
    public EnbManagedPointer Client24, Data34;
    public int Slot38;

    /// <summary>+0x10.</summary>
    public readonly EnbItemPropertyKind Kind => ((EnbItemPropertyVt*)Counted.Vt)->Kind10;

    private static readonly EnbItemPropertyVt* s_distance = MakeTable("distance", EnbItemPropertyKind.Attribute, value: &GetDistance), s_float = MakeTable("float", EnbItemPropertyKind.Attribute, value: &GetFloat),
        s_integer = MakeTable("integer", EnbItemPropertyKind.Attribute, value: &GetInteger), s_percent = MakeTable("percent", EnbItemPropertyKind.Attribute, value: &GetPercent),
        s_seconds = MakeTable("seconds", EnbItemPropertyKind.Attribute, value: &GetSeconds), s_text = MakeTable("string", EnbItemPropertyKind.Attribute, value: &GetTextValue),
        s_category = MakeTable("category", EnbItemPropertyKind.Category), s_description = MakeTable("description", EnbItemPropertyKind.Description), s_icon = MakeTable("icon", EnbItemPropertyKind.Icon),
        s_name = MakeTable("name", EnbItemPropertyKind.Name), s_level = MakeTable("level", EnbItemPropertyKind.Level), s_option = MakeTable("option", EnbItemPropertyKind.Option),
        s_effect = MakeTable("effect", EnbItemPropertyKind.Special, texts: &GetEffectTexts, met: &IsAlwaysMet), s_maker = MakeTable("maker", EnbItemPropertyKind.Special, texts: &GetMakerTexts, met: &IsAlwaysMet),
        s_restriction = MakeTable("restriction", EnbItemPropertyKind.Special, texts: &GetOneText, met: &IsAlwaysMet), s_profession = MakeTable("profession", EnbItemPropertyKind.Special, texts: &GetOneText, met: &IsProfessionMet),
        s_race = MakeTable("race", EnbItemPropertyKind.Special, texts: &GetOneText, met: &IsRaceMet), s_skill = MakeTable("skill", EnbItemPropertyKind.Special, texts: &GetSkillTexts, met: &IsSkillMet),
        s_requiredLevel = MakeTable("required level", EnbItemPropertyKind.Special, texts: &GetLevelTexts, met: &IsLevelMet);

    private static EnbItemPropertyVt* MakeTable(string name, EnbItemPropertyKind kind, delegate*<EnbItemProperty*, EnbHeapString*, void> value = null, delegate*<EnbItemProperty*, EnbHeapVector<EnbItemPropertyText>*, void> texts = null,
        delegate*<EnbItemProperty*, bool> met = null)
    {
        _ = name;
        var table = EnbRetailHeap.StaticTable<EnbItemPropertyVt>(typeof(EnbItemProperty));
        table->Counted.DeleteThis = &EnbHeapRefCountClass.DeleteThis;
        table->Counted.ScalarDeletingDestructor = &Delete;
        table->Kind10 = kind;
        table->GetValue14 = value;
        table->GetTexts14 = texts;
        table->IsMet18 = met;
        return table;
    }

    // 0051F900 and the fields; one reference, the caller's.
    private static EnbItemProperty* Make(EnbItemPropertyVt* table, int order)
    {
        var self = EnbRetailHeap.AllocateMemory<EnbItemProperty>();
        *self = default;
        self->Counted.RefCount = 1;
        self->Counted.Vt = (EnbHeapRefCountClassVt*)table;
        self->Order08 = order;
        self->Text.Construct();
        self->Units.Construct();
        self->Tooltip.Construct();
        self->TextValue44.Construct();
        self->Texture08.Construct();
        self->Client24.Construct();
        self->Data34.Construct();
        return self;
    }

    private static void* Delete(EnbHeapRefCountClass* counted, byte flags)
    {
        var self = (EnbItemProperty*)counted;
        self->Data34.Clear();
        self->Client24.Clear();
        self->Texture08.Release();
        self->TextValue44.Destruct();
        self->Tooltip.Destruct();
        self->Units.Destruct();
        self->Text.Destruct();
        if ((flags & 1) != 0) EnbRetailHeap.FreeMemory(self);
        return self;
    }

    public static void Release(EnbItemProperty* self)
    {
        if (self != null) EnbHeapRefCountClass.ReleaseRef(&self->Counted);
    }

    private static void Put(ref EnbHeapString to, ReadOnlySpan<byte> text)
    {
        fixed (byte* p = text) to.Assign(p, (uint)text.Length);
    }

    /// <summary>vt+0xC: the text of its tooltip, constructed here. The icon and the category have "category tooltip", as in retail.</summary>
    public static void GetTooltip(EnbItemProperty* self, EnbHeapString* into)
    {
        into->Construct();
        switch (self->Kind)
        {
            case EnbItemPropertyKind.Category:
            case EnbItemPropertyKind.Icon:
                Put(ref *into, "category tooltip"u8);
                break;
            case EnbItemPropertyKind.Description:
                Put(ref *into, "description"u8);
                break;
            case EnbItemPropertyKind.Name:
                Put(ref *into, "name tooltip"u8);
                break;
            case EnbItemPropertyKind.Level:
                Put(ref *into, "type tooltip"u8);
                break;
            default:
                into->Assign(in self->Tooltip);
                break;
        }
    }

    // ---- a name with a value ----

    // 0051F9C0; the makers report what is missing and give none.
    private static EnbItemProperty* Attribute(EnbItemPropertyVt* table, uint file, int line, bool needsUnits, int order, ReadOnlySpan<byte> label, ReadOnlySpan<byte> units, ReadOnlySpan<byte> tooltip, int mark, int ofKind, int value, EnbItemGrade grade)
    {
        if (label.IsEmpty) EnbRetailReport.ReportFailIfTriggered(NoLabel, file, line);
        else if (needsUnits && units.IsEmpty) EnbRetailReport.ReportFailIfTriggered(NoUnits, file, line + 1);
        else if (tooltip.IsEmpty) EnbRetailReport.ReportFailIfTriggered(NoTooltip, file, line + (needsUnits ? 2 : 1));
        else
        {
            var self = Make(table, order);
            Put(ref self->Text, label);
            Put(ref self->Units, units);
            Put(ref self->Tooltip, tooltip);
            self->Mark08 = mark;
            self->Grade40 = grade;
            self->Base44 = ofKind;
            self->Value48 = value;
            return self;
        }
        return null;
    }

    private static int Bits(float value) => BitConverter.SingleToInt32Bits(value);

    /// <summary>CreateIntegerItemTooltipRow 0051FEA0 (cdecl): a way in the world, "%1.1fK".</summary>
    public static EnbItemProperty* Distance(int order, ReadOnlySpan<byte> label, ReadOnlySpan<byte> tooltip, int mark, int ofKind, int value, EnbItemGrade grade)
        => Attribute(s_distance, 0x00B77080, 0x1E, false, order, label, "units"u8, tooltip, mark, ofKind, value, grade);

    /// <summary>CreateFloatItemTooltipRow 005203D0: "%0.1f".</summary>
    public static EnbItemProperty* Float(int order, ReadOnlySpan<byte> label, ReadOnlySpan<byte> units, ReadOnlySpan<byte> tooltip, int mark, float ofKind, float value, EnbItemGrade grade)
        => Attribute(s_float, 0x00B770F4, 0x1E, true, order, label, units, tooltip, mark, Bits(ofKind), Bits(value), grade);

    /// <summary>CreateFormattedIntegerItemTooltipRow 00520790.</summary>
    public static EnbItemProperty* Integer(int order, ReadOnlySpan<byte> label, ReadOnlySpan<byte> units, ReadOnlySpan<byte> tooltip, int mark, int ofKind, int value, EnbItemGrade grade)
        => Attribute(s_integer, 0x00B77154, 0x1F, false, order, label, units, tooltip, mark, ofKind, value, grade);

    /// <summary>CreatePercentageItemTooltipRow 00520B20: "%0.0f%%" of a hundred times the value.</summary>
    public static EnbItemProperty* Percent(int order, ReadOnlySpan<byte> label, ReadOnlySpan<byte> tooltip, int mark, float ofKind, float value, EnbItemGrade grade)
        => Attribute(s_percent, 0x00B771B0, 0x1E, false, order, label, default, tooltip, mark, Bits(ofKind), Bits(value), grade);

    /// <summary>CreateDurationItemTooltipRow 00521050: "%2.1f".</summary>
    public static EnbItemProperty* Seconds(int order, ReadOnlySpan<byte> label, ReadOnlySpan<byte> tooltip, int mark, float ofKind, float value, EnbItemGrade grade)
        => Attribute(s_seconds, 0x00B77224, 0x1E, false, order, label, "seconds"u8, tooltip, mark, Bits(ofKind), Bits(value), grade);

    /// <summary>CreateTextItemTooltipRow 00521560.</summary>
    public static EnbItemProperty* TextRow(int order, ReadOnlySpan<byte> label, ReadOnlySpan<byte> units, ReadOnlySpan<byte> tooltip, int mark, ReadOnlySpan<byte> value)
    {
        var self = Attribute(s_text, 0x00B77288, 0x1D, false, order, label, units, tooltip, mark, 0, 0, EnbItemGrade.Same);
        if (self != null) Put(ref self->TextValue44, value);
        return self;
    }

    /// <summary>vt+0x14 of an attribute: its value as a text, constructed here.</summary>
    public static void GetValue(EnbItemProperty* self, EnbHeapString* into) => ((EnbItemPropertyVt*)self->Counted.Vt)->GetValue14(self, into);

    // Retail cuts at 0x80 bytes and reads on without a 0; a float of 39 digits fits.
    private static void Write(EnbHeapString* into, ReadOnlySpan<byte> format, float value)
    {
        Span<byte> text = stackalloc byte[0x80];
        var line = new EnbCrtSnprintf(text, format);
        line.Float(value);
        int length = line.End();
        into->Construct();
        Put(ref *into, text[..(length < 0 ? text.Length : length)]);
    }

    private static float Real(EnbItemProperty* self) => BitConverter.Int32BitsToSingle(self->Value48);

    /// <summary>00520210 (raw).</summary>
    private static void GetDistance(EnbItemProperty* self, EnbHeapString* into) => Write(into, "%1.1fK"u8, EnbX87.MulI32(self->Value48, 0.001f));
    /// <summary>005205F0 (raw).</summary>
    private static void GetFloat(EnbItemProperty* self, EnbHeapString* into) => Write(into, "%0.1f"u8, Real(self));
    /// <summary>00520E90 (raw).</summary>
    private static void GetPercent(EnbItemProperty* self, EnbHeapString* into) => Write(into, "%0.0f%%"u8, Real(self) * 100f);
    /// <summary>005213C0 (raw).</summary>
    private static void GetSeconds(EnbItemProperty* self, EnbHeapString* into) => Write(into, "%2.1f"u8, Real(self));
    /// <summary>00520980 (raw).</summary>
    private static void GetInteger(EnbItemProperty* self, EnbHeapString* into)
    {
        into->Construct();
        AppendNumber(ref *into, self->Value48);
    }
    /// <summary>00521950.</summary>
    private static void GetTextValue(EnbItemProperty* self, EnbHeapString* into) => into->ConstructCopy(in self->TextValue44);

    private static void AppendNumber(ref EnbHeapString text, int number)
    {
        Span<byte> digits = stackalloc byte[12];
        number.TryFormat(digits, out int length, default, System.Globalization.CultureInfo.InvariantCulture);
        EnbInventoryRender.Append(ref text, digits[..length]);
    }

    // ---- the head of the examination ----

    /// <summary>00529810.</summary>
    public static EnbItemProperty* Category(int category) => Make(s_category, category);

    /// <summary>00529AE0.</summary>
    public static EnbItemProperty* Description(ref readonly EnbHeapString text)
    {
        var self = Make(s_description, 0);
        self->Text.Assign(in text);
        return self;
    }

    /// <summary>0052A360.</summary>
    public static EnbItemProperty* Name(ref readonly EnbHeapString text)
    {
        var self = Make(s_name, 0);
        self->Text.Assign(in text);
        return self;
    }

    /// <summary>00529FC0: the texture is counted here; none is reported (line 0x1C) and gives none.</summary>
    public static EnbItemProperty* Icon(EnbTextureClass? texture)
    {
        if (texture is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B77D40, 0x00B77D50, 0x1C);
            return null;
        }
        var self = Make(s_icon, 0);
        self->Texture08.Take(texture);
        return self;
    }

    /// <summary>0052FFB0, and 00530070 for an item without the field 6: <paramref name="field6"/> 9.</summary>
    public static EnbItemProperty* Level(int level, int field6, int category)
    {
        var self = Make(s_level, level);
        self->Field0C = field6;
        self->Category10 = category;
        return self;
    }

    // ---- the option ----

    /// <summary>CreateAutoFireItemInfoRow 0052AD00: a weapon that fires by itself.</summary>
    public static EnbItemProperty* AutoFire(IEnbInterfaceClient? client, EnbInventoryData data, int slot)
    {
        var self = Make(s_option, 1);
        Put(ref self->Text, "Auto Fire"u8);
        Put(ref self->Tooltip, "When selected, weapon will fire automatically."u8);
        self->Client24.Set(client);
        self->Data34.Set(data);
        self->Slot38 = slot;
        return self;
    }

    private const uint AutoFireBit = 0x2000;

    /// <summary>vt+0x14 of the option 0052B120 (raw): it is on.</summary>
    public static bool IsOn(EnbItemProperty* self) => self->Data34.Get<EnbInventoryData>() is { } data && ((uint)data.Items54.GetItemState(self->Slot38) & AutoFireBit) != 0;

    /// <summary>vt+0x18 of the option 0052B160(on) (RET 4; raw): the server is asked.</summary>
    public static void SetOn(EnbItemProperty* self, bool on) => self->Client24.Get<IEnbInterfaceClient>()?.SendItemState(2, (byte)self->Slot38, AutoFireBit, on);

    // ---- a line of its own ----

    // 0052B3E0.
    private static EnbItemProperty* Special(EnbItemPropertyVt* table, int order, ReadOnlySpan<byte> tooltip, ReadOnlySpan<byte> text = default)
    {
        var self = Make(table, order);
        Put(ref self->Tooltip, tooltip);
        Put(ref self->Text, text);
        return self;
    }

    /// <summary>vt+0x14 of a special property: what it says, constructed here; <see cref="FreeTexts"/> frees it.</summary>
    public static void GetTexts(EnbItemProperty* self, EnbHeapVector<EnbItemPropertyText>* into)
    {
        into->Construct();
        ((EnbItemPropertyVt*)self->Counted.Vt)->GetTexts14(self, into);
    }

    /// <summary>0052BFA0.</summary>
    public static void FreeTexts(EnbHeapVector<EnbItemPropertyText>* texts) => texts->Destruct(&EnbItemPropertyText.Destruct);

    /// <summary>It is what the item does.</summary>
    internal static bool IsEffect(EnbItemProperty* self) => (EnbItemPropertyVt*)self->Counted.Vt == s_effect;

    /// <summary>vt+0x18 of a special property.</summary>
    public static bool IsMet(EnbItemProperty* self) => ((EnbItemPropertyVt*)self->Counted.Vt)->IsMet18(self);

    // The part goes into the list with its block.
    private static void Say(EnbHeapVector<EnbItemPropertyText>* into, ReadOnlySpan<byte> text, bool bright)
    {
        EnbItemPropertyText part = default;
        part.Text00.Construct();
        Put(ref part.Text00, text);
        part.Bright10 = bright;
        into->Append(&part);
    }

    private static void Say(EnbHeapVector<EnbItemPropertyText>* into, int number)
    {
        EnbItemPropertyText part = default;
        part.Text00.Construct();
        AppendNumber(ref part.Text00, number);
        part.Bright10 = true;
        into->Append(&part);
    }

    private static bool IsAlwaysMet(EnbItemProperty* self) => true;

    /// <summary>0052D700, 0052E300, 0052FD30.</summary>
    private static void GetOneText(EnbItemProperty* self, EnbHeapVector<EnbItemPropertyText>* into) => Say(into, self->Text.Span, false);

    /// <summary>CreateItemEffectDescriptionRow 0052B840: an effect with its numbers in its texts (00833D00, 00833D40).</summary>
    public static EnbItemProperty* Effect(EnbItemEffect* effect)
    {
        var self = Make(s_effect, 100);
        EnbItemEffectText.Append(ref self->Text, ref effect->Text10, ref effect->Values30);
        EnbItemEffectText.Append(ref self->Tooltip, ref effect->Text20, ref effect->Values40);
        return self;
    }

    /// <summary>0052BC30 (decompile).</summary>
    private static void GetEffectTexts(EnbItemProperty* self, EnbHeapVector<EnbItemPropertyText>* into)
    {
        Say(into, "Effect: "u8, true);
        Say(into, self->Text.Span, false);
    }

    /// <summary>0052C770(name, 0 a player or 1 a corporation) (cdecl): another kind is asserted (line 0x23) and gives none.</summary>
    public static EnbItemProperty* Maker(ref readonly EnbHeapString name, int kind)
    {
        if (kind is not (0 or 1))
        {
            EnbRetailReport.ReportAssertionFailure(False, 0x00B77EA8, 0x23);
            return null;
        }
        return Special(s_maker, 0x6E, kind == 0 ? "This item was manufactured by a player."u8 : "This item was manufactured by a corporation."u8, name.Span);
    }

    /// <summary>0052CBF0 (decompile).</summary>
    private static void GetMakerTexts(EnbItemProperty* self, EnbHeapVector<EnbItemPropertyText>* into)
    {
        Say(into, "Manufactured by: "u8, false);
        Say(into, self->Text.Span, true);
    }

    /// <summary>0052F9E0(order, text, tooltip) (cdecl): what the player cannot do with it.</summary>
    public static EnbItemProperty* Restriction(int order, ReadOnlySpan<byte> text, ReadOnlySpan<byte> tooltip) => Special(s_restriction, order, tooltip, text);

    private static EnbItemProperty* Requirement(EnbItemPropertyVt* table, int order, IEnbInterfaceClient? client, ReadOnlySpan<byte> tooltip, ReadOnlySpan<byte> text, int needed)
    {
        var self = Special(table, order, tooltip, text);
        self->Client24.Set(client);
        self->Needed = needed;
        return self;
    }

    /// <summary>CreateProfessionRestrictionItemInfoRow 0052CF90: the professions that may not use it, a bit for each: warriors 1, tradesmen 2, explorers 4. None of them is asserted (line 0x25) and gives none.</summary>
    public static EnbItemProperty* Profession(IEnbInterfaceClient? client, int barred)
    {
        ReadOnlySpan<byte> text, tooltip;
        switch (barred & 7)
        {
            case 0:
                EnbRetailReport.ReportAssertionFailure(False, 0x00B780B4, 0x25);
                return null;
            case 1:
                text = "Warriors Restricted"u8;
                tooltip = "May not be used by Warriors."u8;
                break;
            case 2:
                text = "Trader Restricted"u8;
                tooltip = "May not be used by Tradesmen."u8;
                break;
            case 3:
                text = "Explorers Only"u8;
                tooltip = "May only be used by Explorers."u8;
                break;
            case 4:
                text = "Explorers Restricted"u8;
                tooltip = "May not be used by Explorers."u8;
                break;
            case 5:
                text = "Tradesmen Only"u8;
                tooltip = "May only be used by Tradesmen."u8;
                break;
            case 6:
                text = "Warriors Only"u8;
                tooltip = "May only be used by Warriors."u8;
                break;
            default:
                text = "Profession Restricted"u8;
                tooltip = "Players cannot use."u8;
                break;
        }
        return Requirement(s_profession, 4, client, tooltip, text, barred);
    }

    /// <summary>CreateRaceRestrictionItemInfoRow 0052DB60: the races that may not use it: Terran 1, Jenquai 2, Progen 4. A lore of 1 bars the Progen too, one of 2 the Jenquai. None of them is asserted (line 0x2B) and gives none.</summary>
    public static EnbItemProperty* Race(IEnbInterfaceClient? client, int barred, int lore)
    {
        if (lore == 1) barred |= 4;
        else if (lore == 2) barred |= 2;
        ReadOnlySpan<byte> text, tooltip;
        switch (barred & 7)
        {
            case 0:
                EnbRetailReport.ReportAssertionFailure(False, 0x00B78324, 0x2B);
                return null;
            case 1:
                text = "Terran Restricted"u8;
                tooltip = "May not be equipped on Terran ships."u8;
                break;
            case 2:
                text = "Jenquai Restricted"u8;
                tooltip = "May not be equipped on Jenquai ships."u8;
                break;
            case 3:
                text = "Progen Only"u8;
                tooltip = "May only be equipped on Progen ships."u8;
                break;
            case 4:
                text = "Progen Restricted"u8;
                tooltip = "May not be equipped on Progen ships."u8;
                break;
            case 5:
                text = "Jenquai Only"u8;
                tooltip = "May only be equipped on Jenquai ships."u8;
                break;
            case 6:
                text = "Terran Only"u8;
                tooltip = "May only be equipped on Terran ships."u8;
                break;
            default:
                text = "Race Restricted"u8;
                tooltip = "Players cannot equip."u8;
                break;
        }
        return Requirement(s_race, 4, client, tooltip, text, barred);
    }

    /// <summary>CreateSkillRequirementItemInfoRow 0052E760: a skill of that level, 0 to put it on the ship, 1 to use it; another kind is asserted (line 0x30) and gives none.</summary>
    public static EnbItemProperty* Skill(IEnbInterfaceClient? client, ReadOnlySpan<byte> skill, int level, int kind)
    {
        if (kind is not (0 or 1))
        {
            EnbRetailReport.ReportAssertionFailure(False, SkillFile, 0x30);
            return null;
        }
        return Requirement(s_skill, kind, client, kind == 0 ? "You must have this skill level to equip this item."u8 : "You must have this skill level to activate this item."u8, skill, level);
    }

    /// <summary>0052EC50 (decompile).</summary>
    private static void GetSkillTexts(EnbItemProperty* self, EnbHeapVector<EnbItemPropertyText>* into)
    {
        Say(into, "Requires "u8, false);
        Say(into, self->Text.Span, true);
        Say(into, " level "u8, false);
        Say(into, self->Needed);
    }

    // 00530820: 0 combat, 1 explore, 2 trade, 3 all together; another one is asserted (line 0x2B).
    private static ReadOnlySpan<byte> NameOfLevel(int which)
    {
        switch (which)
        {
            case 0: return "Combat"u8;
            case 1: return "Explore"u8;
            case 2: return "Trade"u8;
            case 3: return default;
            default:
                EnbRetailReport.ReportAssertionFailure(False, LevelFile, 0x2B);
                return "Unknown"u8;
        }
    }

    /// <summary>CreateLevelRequirementItemInfoRow 00530530: the level of that kind, 3 for all together.</summary>
    public static EnbItemProperty* RequiredLevel(IEnbInterfaceClient? client, int which, int level)
    {
        var self = Requirement(s_requiredLevel, 4, client, default, default, level);
        self->Which28 = which;
        if (which == 3) Put(ref self->Tooltip, "You must be this level to use."u8);
        else
        {
            Put(ref self->Tooltip, "You must have this level of "u8);
            EnbInventoryRender.Append(ref self->Tooltip, NameOfLevel(which));
            EnbInventoryRender.Append(ref self->Tooltip, " to use this item."u8);
        }
        return self;
    }

    /// <summary>00530AA0 (decompile).</summary>
    private static void GetLevelTexts(EnbItemProperty* self, EnbHeapVector<EnbItemPropertyText>* into)
    {
        if (self->Which28 == 3) Say(into, "Requires level "u8, false);
        else
        {
            Say(into, "Requires "u8, false);
            Say(into, NameOfLevel(self->Which28), true);
            Say(into, " level "u8, false);
        }
        Say(into, self->Needed);
    }

    // ---- does the player meet it ----

    private const uint NoTree = 0x00B78154, ProfessionFile = 0x00B780B4, RaceFile = 0x00B78324, SkillFile = 0x00B78430, LevelFile = 0x00B785C0;

    private static readonly byte* s_rpg = EnbInternedText.Intern("RPGInfo"u8), s_professionName = EnbInternedText.Intern("RPGInfo.Profession"u8), s_raceName = EnbInternedText.Intern("RPGInfo.Race"u8),
        s_skills = EnbInternedText.Intern("RPGInfo.Skills"u8), s_combat = EnbInternedText.Intern("RPGInfo.CombatLevel"u8), s_explore = EnbInternedText.Intern("RPGInfo.ExploreLevel"u8), s_trade = EnbInternedText.Intern("RPGInfo.TradeLevel"u8),
        s_unknown = EnbInternedText.Intern("RPGInfo.UnknownLevel"u8);

    // The player's own tree (+0x12C0 of the sclient); none is reported.
    private static EnbAuxDataObject* TreeOf(EnbItemProperty* self, uint file, int line)
    {
        var client = self->Client24.Get<IEnbInterfaceClient>();
        var tree = client == null ? null : client.PlayerTree12C0;
        if (tree == null) EnbRetailReport.ReportFailIfTriggered(NoTree, file, line);
        return tree;
    }

    /// <summary>0052D900 (decompile): not one of the professions that are barred. Reported, and not met: no tree (line 0x6A), no profession in it (0x6D).</summary>
    private static bool IsProfessionMet(EnbItemProperty* self)
    {
        var tree = TreeOf(self, ProfessionFile, 0x6A);
        if (tree == null) return false;
        EnbAuxDataName name = default;
        name.Construct(s_professionName);
        var profession = EnbAuxDataTrees.FindValidValue<EnbPlayerProfession>(tree, &name);
        if (profession != null) return (self->Needed & 1 << (int)profession->Value) == 0;
        EnbRetailReport.ReportFailIfTriggered(0x00B78120, ProfessionFile, 0x6D);
        return false;
    }

    /// <summary>0052E500 (decompile): the same of the races (lines 0x70, 0x73).</summary>
    private static bool IsRaceMet(EnbItemProperty* self)
    {
        var tree = TreeOf(self, RaceFile, 0x70);
        if (tree == null) return false;
        EnbAuxDataName name = default;
        name.Construct(s_raceName);
        var race = EnbAuxDataTrees.FindValidValue<EnbPlayerRace>(tree, &name);
        if (race != null) return (self->Needed & 1 << (int)race->Value) == 0;
        EnbRetailReport.ReportFailIfTriggered(0x00B78388, RaceFile, 0x73);
        return false;
    }

    /// <summary>0052F010 (decompile): the player has that skill at that level. Reported, and not met: no tree (line 0x5C), no skills in it (0x5F), a skill that does not exist (0x62) or is not in the list (0x63).</summary>
    private static bool IsSkillMet(EnbItemProperty* self)
    {
        var tree = TreeOf(self, SkillFile, 0x5C);
        if (tree == null) return false;
        EnbAuxDataName name = default;
        name.Construct(s_skills);
        var skills = EnbAuxDataTrees.FindArray<EnbSkillAuxData>(tree, &name);
        if (skills == null || skills->Property.State == 0)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B784FC, SkillFile, 0x5F);
            return false;
        }
        int skill = self->Client24.Get<IEnbInterfaceClient>()!.FindSkill(self->Text.CStr());
        if (skill < 0)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B784E8, SkillFile, 0x62);
            return false;
        }
        if (skill >= (int)(skills->End - skills->Begin))
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B784AC, SkillFile, 0x63);
            return false;
        }
        return self->Needed <= ((EnbSkillAuxData*)skills->Begin[skill])->Level.Value;
    }

    /// <summary>00531080 (raw at the start): the player has that level. Reported, and not met: no tree (line 0x5F), no such level in it (0x71). For all levels together (3) it is met by every player whose data is there (none: line 0x65):
    /// retail does not look at the level.</summary>
    private static bool IsLevelMet(EnbItemProperty* self)
    {
        var tree = TreeOf(self, LevelFile, 0x5F);
        if (tree == null) return false;
        EnbAuxDataName name = default;
        if (self->Which28 == 3)
        {
            name.Construct(s_rpg);
            var rpg = EnbAuxDataTrees.FindObject(tree, &name);
            if (rpg != null && rpg->Property.State != 0) return true;
            EnbRetailReport.ReportFailIfTriggered(0x00B7867C, LevelFile, 0x65);
            return false;
        }
        _ = NameOfLevel(self->Which28);
        name.Construct(self->Which28 switch { 0 => s_combat, 1 => s_explore, 2 => s_trade, _ => s_unknown });
        var level = EnbAuxDataTrees.FindValidValue<int>(tree, &name);
        if (level != null) return level->Value >= self->Needed;
        EnbRetailReport.ReportFailIfTriggered(0x00B78654, LevelFile, 0x71);
        return false;
    }
}

/// <summary>The texts of an effect of an item (item_effect_description.cpp): a value stands in them as "%value0.1f%", what is behind "%value" is the format.</summary>
public static unsafe class EnbItemEffectText
{
    private const uint File = 0x00BA946C;

    /// <summary>008335D0 with 00833880 (decompile): the text with its values to the end of <paramref name="into"/>. More values than places are asserted (line 0x10A), so is a place without one (0x10F), which is 0. A place without its end is
    /// reported (0xE7) and ends it. Not as in retail: a format that is none for a number, or is wider than 99, is reported and ends it, where retail prints with whatever the server sent.</summary>
    public static void Append(ref EnbHeapString into, ref EnbHeapString text, ref EnbHeapVector<float> values)
    {
        var rest = text.Span;
        int used = 0;
        Span<byte> number = stackalloc byte[0x100], format = stackalloc byte[0x10];
        while (true)
        {
            int start = rest.IndexOf("%value"u8);
            if (start < 0)
            {
                if (used < values.Count) EnbRetailReport.ReportAssertionFailure(0x00BA94A8, File, 0x10A);
                break;
            }
            int length = rest[(start + 1)..].IndexOf((byte)'%');
            if (length < 0)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00BA941C, File, 0xE7);
                break;
            }
            var spec = rest.Slice(start + 6, length - 5);
            float value = 0f;
            if (used < values.Count) value = values[used++];
            else EnbRetailReport.ReportAssertionFailure(0x00BA94D0, File, 0x10F);
            var kind = KindOf(spec, out bool space);
            if (kind == Spec.Bad)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00B6F5E0, File, 0x114);
                break;
            }
            EnbInventoryRender.Append(ref into, rest[..start]);
            if (kind == Spec.Number)
            {
                format[0] = (byte)'%';
                spec[(space ? 1 : 0)..].CopyTo(format[1..]);
                var line = new EnbCrtSnprintf(number, format[..(1 + spec.Length - (space ? 1 : 0))]);
                line.Float(value);
                int written = line.End();
                var shown = number[..(written < 0 ? number.Length : written)];
                if (space && !shown.IsEmpty && shown[0] is not ((byte)' ' or (byte)'-')) EnbInventoryRender.Append(ref into, " "u8);
                EnbInventoryRender.Append(ref into, shown);
            }
            rest = rest[(start + 1 + length + 1)..];
        }
        EnbInventoryRender.Append(ref into, rest);
    }

    private enum Spec
    {
        Bad, Nothing, Number,
    }

    // " "?[-0]*[0-9]{0,2}(.[0-9]{0,2})?f. The runtime prints nothing for one that ends without its letter or with a letter that is none ("2.2", "2.2F": both are among the installed items).
    private static Spec KindOf(ReadOnlySpan<byte> spec, out bool space)
    {
        space = !spec.IsEmpty && spec[0] == ' ';
        int at = space ? 1 : 0;
        if (spec.Length > 12) return Spec.Bad;
        while (!space && at < spec.Length && spec[at] is ((byte)'-' or (byte)'0')) at++;
        if (!SkipTwoDigits(spec, ref at)) return Spec.Bad;
        if (at < spec.Length && spec[at] == '.')
        {
            at++;
            if (!SkipTwoDigits(spec, ref at)) return Spec.Bad;
        }
        if (at == spec.Length) return Spec.Nothing;
        if (at != spec.Length - 1 || "diuoxXcCsSnpZeEgGhlLIw+#- "u8.Contains(spec[at])) return Spec.Bad;
        return spec[at] == 'f' ? Spec.Number : Spec.Nothing;
    }

    private static bool SkipTwoDigits(ReadOnlySpan<byte> spec, ref int at)
    {
        int from = at;
        while (at < spec.Length && spec[at] is >= (byte)'0' and <= (byte)'9') at++;
        return at - from <= 2;
    }
}
