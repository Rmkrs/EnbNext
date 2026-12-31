using System.Text;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The properties of an item (item\client_item_property_*.cpp).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbItemPropertyTests
{
    private static uint Used => EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;

    internal static void With(Action<Rig, EnbItemsTestWorld> body) => Rig.With(rig =>
    {
        EnbItemsTestWorld.ForgetBasset();
        EnbSkillNames.Forget();
        var world = new EnbItemsTestWorld();
        rig.Said.Clear();
        world.Ship = world.NewShip();
        body(rig, world);
        rig.Said.Clear();
        world.Dispose();
        EnbSkillNames.Forget();
    });

    internal static string Tooltip(EnbItemProperty* property)
    {
        EnbHeapString text = default;
        EnbItemProperty.GetTooltip(property, &text);
        string s = text.ToString();
        text.Destruct();
        return s;
    }

    /// <summary>The value of an attribute; the parts of a special property, those that stand out between stars.</summary>
    internal static string Say(EnbItemProperty* property)
    {
        if (property->Kind == EnbItemPropertyKind.Attribute)
        {
            EnbHeapString text = default;
            EnbItemProperty.GetValue(property, &text);
            string s = text.ToString();
            text.Destruct();
            return s;
        }
        EnbHeapVector<EnbItemPropertyText> parts = default;
        EnbItemProperty.GetTexts(property, &parts);
        var all = new StringBuilder();
        for (int i = 0; i < parts.Count; i++) all.Append(parts[i].Bright10 ? "*" + parts[i].Text00 + "*" : parts[i].Text00.ToString());
        EnbItemProperty.FreeTexts(&parts);
        return all.ToString();
    }

    private static (int, string, string, string, string, int, EnbItemGrade) Attribute(EnbItemProperty* p)
    {
        Assert.Equal(EnbItemPropertyKind.Attribute, p->Kind);
        var all = (p->Order08, p->Text.ToString(), p->Units.ToString(), Tooltip(p), Say(p), p->Mark08, p->Grade40);
        EnbItemProperty.Release(p);
        return all;
    }

    private static (int, string, string, bool) Special(EnbItemProperty* p, bool keep = false)
    {
        Assert.Equal(EnbItemPropertyKind.Special, p->Kind);
        var all = (p->Order08, Say(p), Tooltip(p), EnbItemProperty.IsMet(p));
        if (!keep) EnbItemProperty.Release(p);
        return all;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void AnAttributeHasANameAUnitAndAValue() => With((rig, world) =>
    {
        uint before = Used;
        Assert.Equal((5, "Range", "units", "how far", "12.3K", 1, EnbItemGrade.Better), Attribute(EnbItemProperty.Distance(5, "Range"u8, "how far"u8, 1, 10000, 12345, EnbItemGrade.Better)));
        Assert.Equal((6, "Use", "per go", "energy", "12.4", 0, EnbItemGrade.Worse), Attribute(EnbItemProperty.Float(6, "Use"u8, "per go"u8, "energy"u8, 0, 1f, 12.36f, EnbItemGrade.Worse)));
        Assert.Equal((7, "Damage", "", "hurts", "-12", 2, EnbItemGrade.Same), Attribute(EnbItemProperty.Integer(7, "Damage"u8, default, "hurts"u8, 2, 1, -12, EnbItemGrade.Same)));
        Assert.Equal((8, "Quality", "", "good", "126%", 0, EnbItemGrade.Same), Attribute(EnbItemProperty.Percent(8, "Quality"u8, "good"u8, 0, 1f, 1.256f, EnbItemGrade.Same)));
        Assert.Equal((9, "Reload", "seconds", "wait", "2.5", 0, EnbItemGrade.Same), Attribute(EnbItemProperty.Seconds(9, "Reload"u8, "wait"u8, 0, 1f, 2.5f, EnbItemGrade.Same)));
        Assert.Equal((10, "Ammo", "", "needs", "Beam cells", 0, EnbItemGrade.Same), Attribute(EnbItemProperty.TextRow(10, "Ammo"u8, default, "needs"u8, 0, "Beam cells"u8)));
        // A float of any size.
        Assert.Equal("340282346638528860000000000000000000000.0", Attribute(EnbItemProperty.Float(6, "Use"u8, "u"u8, "t"u8, 0, 1f, float.MaxValue, EnbItemGrade.Same)).Item5);
        Assert.Empty(rig.Said);

        // Without a name, a unit where one is asked for, or a tooltip there is none.
        Assert.True(EnbItemProperty.Distance(5, default, "t"u8, 0, 0, 0, default) == null && EnbItemProperty.Distance(5, "l"u8, default, 0, 0, 0, default) == null);
        Assert.True(EnbItemProperty.Float(5, default, "u"u8, "t"u8, 0, 0, 0, default) == null && EnbItemProperty.Float(5, "l"u8, default, "t"u8, 0, 0, 0, default) == null && EnbItemProperty.Float(5, "l"u8, "u"u8, default, 0, 0, 0, default) == null);
        Assert.True(EnbItemProperty.Integer(5, default, default, "t"u8, 0, 0, 0, default) == null && EnbItemProperty.Integer(5, "l"u8, default, default, 0, 0, 0, default) == null);
        Assert.True(EnbItemProperty.TextRow(5, default, default, "t"u8, 0, "x"u8) == null && EnbItemProperty.TextRow(5, "l"u8, default, default, 0, "x"u8) == null);
        Assert.Equal(["30", "31", "30", "31", "32", "31", "32", "29", "30"], rig.Said);
        Assert.Equal(before, Used);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheHeadOfAnItem() => With((rig, world) =>
    {
        var item = world.AddItem(70, 0xB, world.Icon1, "Coolant");
        var (used, handles) = (Used, EnbManagedHandles.Live);
        var name = EnbItemProperty.Name(in item.Name14);
        Assert.Equal((EnbItemPropertyKind.Name, "Coolant", "name tooltip", 0), (name->Kind, name->Text.ToString(), Tooltip(name), name->Mark08));
        EnbItemProperty.Release(name);
        var text = EnbItemProperty.Description(in item.Name14);
        Assert.Equal((EnbItemPropertyKind.Description, "Coolant", "description"), (text->Kind, text->Text.ToString(), Tooltip(text)));
        EnbItemProperty.Release(text);
        var category = EnbItemProperty.Category(-5);
        Assert.Equal((EnbItemPropertyKind.Category, -5, "category tooltip"), (category->Kind, category->Order08, Tooltip(category)));
        EnbItemProperty.Release(category);
        var level = EnbItemProperty.Level(7, 3, 100);
        Assert.Equal((EnbItemPropertyKind.Level, 7, 3, 100, "type tooltip"), (level->Kind, level->Order08, level->Field0C, level->Category10, Tooltip(level)));
        EnbItemProperty.Release(level);
        var texture = item.GetIconTexture()!;
        int held = texture.RefCount;
        var icon = EnbItemProperty.Icon(texture);
        Assert.Equal((EnbItemPropertyKind.Icon, held + 1, "category tooltip"), (icon->Kind, texture.RefCount, Tooltip(icon)));
        Assert.Same(texture, icon->Texture08.Get<EnbTextureClass>());
        EnbItemProperty.Release(icon);
        Assert.Equal(held, texture.RefCount);
        texture.ReleaseRef();
        Assert.Empty(rig.Said);
        Assert.True(EnbItemProperty.Icon(null) == null);
        Assert.Equal(["28"], rig.Said);
        Assert.Equal((used, handles), (Used, EnbManagedHandles.Live));
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ALineOfItsOwn() => With((rig, world) =>
    {
        world.AddPlayer();
        var item = world.AddItem(70, 0xB, world.Icon1, "Ann");
        var (used, handles) = (Used, EnbManagedHandles.Live);
        Assert.Equal((0x6E, "Manufactured by: *Ann*", "This item was manufactured by a player.", true), Special(EnbItemProperty.Maker(in item.Name14, 0)));
        Assert.Equal((0x6E, "Manufactured by: *Ann*", "This item was manufactured by a corporation.", true), Special(EnbItemProperty.Maker(in item.Name14, 1)));
        Assert.Equal((3, "Unique", "only one", true), Special(EnbItemProperty.Restriction(3, "Unique"u8, "only one"u8)));

        var rpg = world.Rpg;
        (string, string)[] professions = [("Warriors Restricted", "May not be used by Warriors."), ("Trader Restricted", "May not be used by Tradesmen."), ("Explorers Only", "May only be used by Explorers."), ("Explorers Restricted", "May not be used by Explorers."),
            ("Tradesmen Only", "May only be used by Tradesmen."), ("Warriors Only", "May only be used by Warriors."), ("Profession Restricted", "Players cannot use.")];
        (string, string)[] races = [("Terran Restricted", "May not be equipped on Terran ships."), ("Jenquai Restricted", "May not be equipped on Jenquai ships."), ("Progen Only", "May only be equipped on Progen ships."),
            ("Progen Restricted", "May not be equipped on Progen ships."), ("Jenquai Only", "May only be equipped on Jenquai ships."), ("Terran Only", "May only be equipped on Terran ships."), ("Race Restricted", "Players cannot equip.")];
        // All nine classes.
        for (int race = 0; race < 3; race++)
        {
            for (int profession = 0; profession < 3; profession++)
            {
                EnbItemsTestWorld.Set(&rpg->Race, (EnbPlayerRace)race);
                EnbItemsTestWorld.Set(&rpg->Profession, (EnbPlayerProfession)profession);
                for (int barred = 1; barred < 8; barred++)
                {
                    Assert.Equal((4, professions[barred - 1].Item1, professions[barred - 1].Item2, (barred >> profession & 1) == 0), Special(EnbItemProperty.Profession(world, barred)));
                    Assert.Equal((4, races[barred - 1].Item1, races[barred - 1].Item2, (barred >> race & 1) == 0), Special(EnbItemProperty.Race(world, barred, 0)));
                }
            }
        }
        Assert.Equal("Jenquai Only", Special(EnbItemProperty.Race(world, 1, 1)).Item2);
        Assert.Equal("Progen Only", Special(EnbItemProperty.Race(world, 1, 2)).Item2);
        Assert.Equal("Terran Restricted", Special(EnbItemProperty.Race(world, 1, 3)).Item2);

        // The levels.
        EnbItemsTestWorld.Set(&rpg->CombatLevel, 10);
        EnbItemsTestWorld.Set(&rpg->ExploreLevel, 20);
        EnbItemsTestWorld.Set(&rpg->TradeLevel, 30);
        Assert.Equal((4, "Requires *Combat* level *10*", "You must have this level of Combat to use this item.", true), Special(EnbItemProperty.RequiredLevel(world, 0, 10)));
        Assert.Equal((4, "Requires *Explore* level *21*", "You must have this level of Explore to use this item.", false), Special(EnbItemProperty.RequiredLevel(world, 1, 21)));
        Assert.Equal((4, "Requires *Trade* level *30*", "You must have this level of Trade to use this item.", true), Special(EnbItemProperty.RequiredLevel(world, 2, 30)));
        Assert.False(Special(EnbItemProperty.RequiredLevel(world, 2, 31)).Item4);
        // As in retail nobody looks at the level of all together.
        Assert.Equal((4, "Requires level *150*", "You must be this level to use.", true), Special(EnbItemProperty.RequiredLevel(world, 3, 150)));

        // The skills by the names of the installed list, whatever the case.
        EnbHeapString first = default;
        fixed (byte* p = "beam weapon\0"u8) first.Construct(p);
        int beams = EnbSkillNames.Find(first.CStr());
        first.Destruct();
        Assert.True(beams >= 0);
        (used, handles) = (Used, EnbManagedHandles.Live);
        EnbItemsTestWorld.Set(&((EnbSkillAuxData*)rpg->Skills.Begin[beams])->Level, 4);
        Assert.Equal((0, "Requires *Beam Weapon* level *4*", "You must have this skill level to equip this item.", true), Special(EnbItemProperty.Skill(world, "Beam Weapon"u8, 4, 0)));
        Assert.Equal((1, "Requires *Beam Weapon* level *5*", "You must have this skill level to activate this item.", false), Special(EnbItemProperty.Skill(world, "Beam Weapon"u8, 5, 1)));
        Assert.Empty(rig.Said);

        // What is no such thing.
        Assert.False(Special(EnbItemProperty.Skill(world, "Knitting"u8, 0, 0)).Item4);
        Assert.Equal(["98"], rig.Said);
        rig.Said.Clear();
        Assert.True(EnbItemProperty.Skill(world, "Beam Weapon"u8, 1, 2) == null && EnbItemProperty.Profession(world, 8) == null && EnbItemProperty.Race(world, 0, 0) == null && EnbItemProperty.Maker(in item.Name14, 2) == null);
        Assert.Equal(["48", "37", "43", "35"], rig.Said);
        rig.Said.Clear();
        Assert.Equal(("Requires *Unknown* level *1*", false), (Special(EnbItemProperty.RequiredLevel(world, 4, 1)) is var (_, says, _, met) ? (says, met) : default));
        Assert.Equal(["43", "43", "43", "113"], rig.Said);
        rig.Said.Clear();

        // Data that is not there yet: not met, and reported.
        rpg->Race.Property.State = rpg->Profession.Property.State = rpg->CombatLevel.Property.State = rpg->Skills.Property.State = 0;
        Assert.False(Special(EnbItemProperty.Race(world, 1, 0)).Item4 || Special(EnbItemProperty.Profession(world, 1)).Item4 || Special(EnbItemProperty.RequiredLevel(world, 0, 0)).Item4 || Special(EnbItemProperty.Skill(world, "Beam Weapon"u8, 0, 0)).Item4);
        Assert.Equal(["115", "109", "113", "95"], rig.Said);
        rig.Said.Clear();
        rpg->Object.Property.State = 0;
        Assert.False(Special(EnbItemProperty.RequiredLevel(world, 3, 1)).Item4);
        Assert.Equal(["101"], rig.Said);
        rig.Said.Clear();
        var tree = world.Tree;
        world.Tree = null;
        Assert.False(Special(EnbItemProperty.Race(world, 1, 0)).Item4 || Special(EnbItemProperty.Profession(world, 1)).Item4 || Special(EnbItemProperty.RequiredLevel(world, 3, 0)).Item4 || Special(EnbItemProperty.Skill(world, "Beam Weapon"u8, 0, 0)).Item4);
        Assert.Equal(["112", "106", "95", "92"], rig.Said);
        world.Tree = tree;
        Assert.Equal((used, handles), (Used, EnbManagedHandles.Live));
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AWeaponCanFireByItself() => With((rig, world) =>
    {
        EnbItemsTestWorld.InventoryOf(world.Ship!)->Mounts.Property.State = 1;
        var data = new EnbInventoryData(EnbInventoryKind.Equipped, world);
        data.Step();
        var (used, handles, held) = (Used, EnbManagedHandles.Live, data.RefCount);
        var p = EnbItemProperty.AutoFire(world, data, 3);
        Assert.Equal((EnbItemPropertyKind.Option, 1, "Auto Fire", "When selected, weapon will fire automatically.", held), (p->Kind, p->Order08, p->Text.ToString(), Tooltip(p), data.RefCount));
        Assert.False(EnbItemProperty.IsOn(p));
        EnbItemsTestWorld.Set(&world.Equipped(3)->ItemState, (EnbItemState)0x2001);
        Assert.True(EnbItemProperty.IsOn(p));
        EnbItemsTestWorld.Set(&world.Equipped(3)->ItemState, (EnbItemState)0x1FFF);
        Assert.False(EnbItemProperty.IsOn(p));
        EnbItemProperty.SetOn(p, true);
        EnbItemProperty.SetOn(p, false);
        Assert.Equal([(2, 3, 0x2000u, true), (2, 3, 0x2000u, false)], world.SentStates);
        EnbItemProperty.Release(p);
        Assert.Equal((used, handles), (Used, EnbManagedHandles.Live));
        data.ReleaseRef();
    });

    private static string Written(string text, params float[] numbers)
    {
        EnbHeapString from = default, into = default;
        fixed (byte* p = Encoding.Latin1.GetBytes(text + "\0")) from.Construct(p);
        into.Construct();
        EnbHeapVector<float> values = default;
        values.Construct();
        foreach (float number in numbers) values.Append(number);
        EnbItemEffectText.Append(ref into, ref from, ref values);
        string s = into.ToString();
        from.Destruct();
        into.Destruct();
        values.Destruct();
        return s;
    }

    [Fact]
    public void TheNumbersOfAnEffectStandInItsText()
    {
        var before = EnbRetailReport.DiagnosticManager;
        List<int> lines = [];
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => lines.Add(line);
        try
        {
            uint used = Used;
            Assert.Equal("", Written(""));
            Assert.Equal("nothing 5%", Written("nothing 5%"));
            Assert.Equal("a 12.3, 7 of", Written("a %value0.1f%, %value0.0f% of", 12.34f, 7f));
            Assert.Equal("-1.50%", Written("%value.2f%%", -1.5f));
            Assert.Equal("[   3][3   ][0003]", Written("[%value4.0f%][%value-4.0f%][%value04.0f%]", 3f, 3f, 3f));
            Assert.Empty(lines);
            // Among the installed items: with a place for the sign, and without a letter or with one that is none, which prints nothing.
            Assert.Equal("[ 5][ 15][-5][ 5.0]", Written("[%value 2.0f%][%value 2.0f%][%value 0.0f%][%value 1.1f%]", 5f, 15f, -5f, 5f));
            Assert.Equal("[][][]5", Written("[%value2.2%][%value2.2F%][%value%]%value0.0f%", 1f, 2f, 3f, 5f));
            Assert.Empty(lines);
            // More numbers than places, more places than numbers.
            Assert.Equal("1", Written("%value0.0f%", 1f, 2f));
            Assert.Equal("1 0", Written("%value0.0f% %value0.0f%", 1f));
            Assert.Equal([0x10A, 0x10F], lines);
            lines.Clear();
            // A place without its end, and formats without sense: the rest stays as it is.
            Assert.Equal("1 %value0.1f", Written("%value0.0f% %value0.1f", 1f, 2f));
            Assert.Equal([0xE7], lines);
            lines.Clear();
            foreach (string bad in (string[])["s", "n", " d", "+1f", "2 ", "999999999f", "0.999999f", "d", "ff", "00000000000000000000f", "*f", ".1.1f", "123f", "0.123f", "000000000000f"])
                Assert.Equal("x %value" + bad + "% y", Written("x %value" + bad + "% y", 1f));
            Assert.Equal(Enumerable.Repeat(0x114, 15), lines);
            Assert.Equal(used, Used);
        }
        finally { EnbRetailReport.DiagnosticManager = before; }
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void AListOfSkillsWithoutSenseIsReportedAndEmpty() => With((rig, world) =>
    {
        var files = EnbClientGameObject.Files;
        try
        {
            foreach (var (text, says) in ((string, int[])[])[("[Other]\r\n0=Knitting\r\n", [0xBF]), ("[All Skills]\r\n", [0xBC]), ("[All Skills]\r\n0=Knitting\r\n5=Weaving\r\n", [0xCA])])
            {
                EnbClientGameObject.Files = new EnbIniTestDocs.TextFiles(text);
                EnbSkillNames.Forget();
                rig.Said.Clear();
                fixed (byte* knitting = "knitting\0"u8, weaving = "Weaving\0"u8)
                {
                    bool there = says[0] == 0xCA;
                    Assert.Equal((there ? 0 : -1, there ? 1 : -1), (EnbSkillNames.Find(knitting), EnbSkillNames.Find(weaving)));
                }
                Assert.Equal(says.Select(line => line.ToString()), rig.Said);
            }
        }
        finally
        {
            EnbClientGameObject.Files = files;
            EnbSkillNames.Forget();
            rig.Said.Clear();
        }
    });
}
