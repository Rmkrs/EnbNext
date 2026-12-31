using System.Numerics;
using System.Text;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>A skill in the list of the window of skills (gd_attrb_skills.cpp) on the installed models TSI12D and TSI12B.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbAttributeSkillTests
{
    private const uint Pressed = 1;

    private static uint Used => EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;
    private static string Text(byte* text) => text == null ? "-" : Encoding.Latin1.GetString(EnbGadget.TextOf(text));
    private static string? TextureOn(EnbRenderObjClass? robj) => EnbRenderObjFunctions.GetTexture(robj, 0)?.Name.ToString().ToLowerInvariant();
    private static EnbSkillAuxData* Skill(EnbItemsTestWorld world, int skill) => (EnbSkillAuxData*)world.Rpg->Skills.Begin[skill];

    /// <summary>A window of skills that is asked for slots.</summary>
    private sealed class Window(EnbItemsTestWorld world, bool skills = true) : EnbSlotWindow(world, 0xBC)
    {
        public readonly List<string> Told = [];
        public bool Gives = true;
        public override bool HasSkills94 => skills;
        public override EnbInventoryWindowKind ItemsKind90 => skills ? EnbInventoryWindowKind.None : EnbInventoryWindowKind.PdaCargo;
        protected override EnbSlotDataBase MakeData88() => skills ? new EnbSkillData(Client40) : new EnbInventoryData(EnbInventoryKind.Cargo, Client40);
        protected override ReadOnlySpan<byte> ShortcutSectionA8 => "SKILLS"u8;
        protected override void GetSlotName(ref EnbHeapString text, int slot, int place) { }
        public override EnbSlotGadget? AddSlot(EnbRenderObjClass? robj, int? slot) => Gives ? base.AddSlot(robj, slot) : null;
        protected override bool HandleSlotEvent(EnbSlotGadget gadget, ref EnbInputEvent e, uint events)
        {
            Told.Add(gadget.GetSlot() + " " + ((EnbSkillRender)gadget.Render64!).Ability34);
            return true;
        }
    }

    private sealed class Stage(Rig rig, EnbItemsTestWorld world, EnbSlotWindowTests.View view)
    {
        public readonly Rig Rig = rig;
        public readonly EnbItemsTestWorld World = world;
        public readonly EnbSlotWindowTests.View View = view;
        public Window Window = null!;
        public EnbRenderObjClass List = null!;
        public EnbRenderLayer Layer = new();

        public void Open()
        {
            Window = new Window(World);
            Window.Load();
            Window.Data98!.Step();
            Window.SetView(View, true);
            List = EnbW3DAssetManager.Instance!.CreateRenderObj("TSI12B")!; // 00549AC4
            List.AddToScene(View.GetScene()!);
            Layer.SetScene(View.GetScene());
            Layer.SetCamera(View.GetUiCamera());
            Rig.Said.Clear();
        }

        public void Close()
        {
            List.RemoveFromScene();
            List.ReleaseRef();
            Layer.Release();
            Window.SetView(null, false);
            Window.Release();
        }

        public EnbAttributeSkillGadget Make()
        {
            var gadget = new EnbAttributeSkillGadget();
            gadget.SetView(in Layer);
            return gadget;
        }

        public void Set(int skill, int level, int most, uint a = 2, uint b = 0)
        {
            EnbItemsTestWorld.Set(&Skill(World, skill)->Level, level);
            EnbItemsTestWorld.Set(&Skill(World, skill)->MaxSkillLevels, most);
            EnbItemsTestWorld.Set(&Skill(World, skill)->Availability, new EnbSkillAvailability { Value0 = a, Value4 = b });
        }

        public void Seen() => World.Tree->Property.Vt->NormalizeUpdatedState(&World.Tree->Property);

        /// <summary>The middle of a part as the mouse has it.</summary>
        public static (float X, float Y) PlaceOf(EnbRenderObjClass part)
        {
            var box = part.GetBoundingBox();
            return ((box.Center.X + 320f) / 640f, (240f - box.Center.Y) / 480f);
        }
    }

    private static void On(Action<Stage> body) => EnbSlotWindowTests.With((rig, world, view) =>
    {
        // The texts of the skills are in the layout the window of skills loads (00549956).
        EnbInterfaceLayoutMap.Instance!.Load(rig.Files, "fa_att.ini\0"u8);
        EnbItemsTestWorld.Set(&world.Rpg->SkillPowerupAbilityNumber, -1);
        for (int i = 0; i < 64; i++) EnbItemsTestWorld.Set(&Skill(world, i)->Availability, new EnbSkillAvailability { Value0 = 2 });
        _ = EnbSkillAbilities.Count;
        var stage = new Stage(rig, world, view);
        stage.Open();
        stage.Seen();
        body(stage);
        Assert.Empty(rig.Said);
        stage.Close();
        rig.Said.Clear();
    });

    // A skill with three abilities that are used and more, the first at level 1, and what kind of player reaches all of them.
    private static (int Skill, EnbSkillAbility[] Abilities, uint Kind) FindSkill()
    {
        for (int i = 0; ; i++)
        {
            var used = EnbSkillAbilities.OfSkill(i).Abilities.ToArray().Where(a => a.IsActivated1C).ToArray();
            if (used.Length < 3 || used[0].MinLevel18 != 1 || used[^1].MinLevel18 <= used[1].MinLevel18) continue;
            for (uint kind = 0; kind < 9; kind++) if (EnbSkillNames.GetMostLevel(i, kind) >= used[^1].MinLevel18) return (i, used, kind);
        }
    }

    private static string Dots(EnbAttributeSkillGadget gadget) => string.Concat(gadget.Dots8C.Select(dot => dot!.IsHidden() ? '.' : TextureOn(dot) == "if_dot01.tga" ? 'O' : TextureOn(dot) == "if_dot00.tga" ? 'o' : '?'));
    private static (bool, bool, bool, bool, bool) Hidden(EnbAttributeSkillGadget g) => (g.LargeBttn74!.IsHidden(), g.SmallBttn78!.IsHidden(), g.LargeDarken7C!.IsHidden(), g.SmallDarken80!.IsHidden(), g.UpgradeRObj84!.IsHidden());
    private static string Boxes(EnbAttributeSkillGadget g) => string.Concat(g.BoxesD4.Select(box => box!.IsHidden() ? '.' : 'X'));

    private static string TooltipOf(int skill, string first)
    {
        // Lines of 40 letters: the same words, none longer than that, nothing lost.
        var lines = new List<string>();
        var wrap = new EnbTextWrap();
        wrap.Wrap(EnbSkillNames.GetDescription(skill), 40f, 0);
        for (int i = 0; i < wrap.LineCount; i++) lines.Add(Text(wrap.Line(i)));
        wrap.Destruct();
        Assert.All(lines, line => Assert.True(line.Length <= 40));
        return first + "\n\n" + string.Concat(lines.Select(line => line + "\n")) + "\nClick for description";
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void ThePartsAreThoseOfTheInstalledModels() => On(s =>
    {
        var gadget = s.Make();
        string Name(EnbRenderObjClass? part) => part!.GetName()!.Split('.')[^1].ToLowerInvariant();
        Assert.Empty(s.Rig.Said);
        Assert.Equal(["highlight01", "highlight00", "darken01", "darken00", "up00"], new[] { gadget.LargeBttn74, gadget.SmallBttn78, gadget.LargeDarken7C, gadget.SmallDarken80, gadget.UpgradeRObj84 }.Select(Name));
        Assert.Equal(Enumerable.Range(0, 11).Select(i => $"dot00_{i:00}"), gadget.Dots8C.Select(Name));
        Assert.Equal(Enumerable.Range(0, 7).Select(i => $"skill_box{i:00}"), gadget.BoxesD4.Select(Name));
        Assert.Equal(Enumerable.Range(0, 7).Select(i => $"icon_box{i:00}"), gadget.IconsB8.Select(Name));
        Assert.Equal("tsi12d", gadget.Model70.GetName()!.ToLowerInvariant());
        Assert.True(gadget.Model70.GetBoneIndex("DESC00") > 0);
        Assert.Same(gadget.Model70, gadget.Name100.GetContainer());
        var style = EnbTextStyleManager.Instance!.FindStyle("SKILL_NAME_ATT\0"u8)!;
        static string Of(EnbTextStyle s) => string.Join(" ", Encoding.Latin1.GetString(s.FontNames[0].Text), Encoding.Latin1.GetString(s.ColourNames[0].Text), s.F34, s.F38, s.Dword14, s.Dword18, s.Dword2C, s.Dword30);
        Assert.Equal(Of(style), Of(gadget.Name100.Style));
        Assert.Equal((5u, 3u, -1, -1, 0, 11), (gadget.EventMask10, gadget.Looks60, gadget.Skill6C, gadget.Dot88, gadget.Level104, gadget.MostLevel108));
        Assert.Equal((false, false, 0, 0), (gadget.CanUpgrade10C, gadget.Large10D, gadget.Abilities110, gadget.Slots.Length));
        Assert.Same(gadget.SmallBttn78, gadget.Object30);
        int level = gadget.Name100.GetStaticSortLevel();
        Assert.Equal((level - 1, level - 1), (gadget.LargeDarken7C!.GetStaticSortLevel(), gadget.SmallDarken80!.GetStaticSortLevel()));
        // The list has a place for each.
        var places = Enumerable.Range(0, 11).Select(i => s.List.GetBoneIndex($"FILL_BONE{i:00}")).ToArray();
        Assert.True(places[..10].All(bone => bone > 0) && places[..10].Distinct().Count() == 10 && places[10] <= 0);

        // Its colours are its own: another one stays as it is.
        var other = s.Make();
        gadget.Dim();
        Assert.NotSame(MaterialOf(gadget.SmallBttn78!), MaterialOf(other.SmallBttn78!));
        EnbGadget.Destroy(other);
        EnbGadget.Destroy(gadget);
    });

    private static int RefsOf(string texture)
    {
        var found = EnbW3DAssetManager.Instance!.GetTexture(texture, 0, 0, true)!;
        int refs = found.RefCount - 1;
        found.ReleaseRef();
        return refs;
    }

    private static Vector3 EmissiveOf(EnbRenderObjClass robj)
    {
        var info = robj.GetMaterialInfo();
        var emissive = info.VertexMaterials[0]!.GetEmissive();
        info.ReleaseRef();
        return emissive;
    }

    private static object MaterialOf(EnbRenderObjClass robj)
    {
        var info = robj.GetMaterialInfo();
        object material = info.VertexMaterials[0]!;
        info.ReleaseRef();
        return material;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void ASkillWithAbilitiesIsLargeAndHasThemInIt() => On(s =>
    {
        var (skill, used, kind) = FindSkill();
        var gadget = s.Make();
        s.Set(skill, (int)used[1].MinLevel18, 7);
        s.Seen();
        Assert.Equal(used.Length, gadget.Attach(s.Window, s.List, skill, kind));
        Assert.Equal((skill, used.Length, used.Length, used.Length), (gadget.Skill6C, gadget.Abilities110, gadget.Slots.Length, s.Window.GadgetCount));
        Assert.Equal(Text(EnbSkillNames.GetName(skill)), Rig.TextOf(gadget.Name100));
        Assert.Same(s.List, gadget.AttachTo64);
        Assert.Same(s.Window.Data98, gadget.SkillData68);
        for (int i = 0; i < used.Length; i++)
        {
            var render = Assert.IsType<EnbSkillRender>(gadget.Slots[i].Render64);
            Assert.Equal((skill, used[i].Id10), (render.Slot20, render.Ability34));
            Assert.Same(gadget.IconsB8[i], gadget.Slots[i].Object30);
        }
        Assert.Equal(".......", Boxes(gadget));
        Assert.All(gadget.IconsB8, icon => Assert.True(icon!.IsHidden()));
        // Its slots are in the layer of their gadget.
        gadget.SetView(in s.Layer);
        Assert.All(gadget.Slots.ToArray(), slot => Assert.Same(s.Layer.Camera20, slot.Layer38.Camera20));
        // The window hides all of them before it shows a page (0054A900).
        gadget.Hide();

        // In the second place, with its abilities.
        Assert.Equal(used.Length, gadget.Show(1, true));
        Assert.Same(s.List, gadget.Model70.GetContainer());
        Assert.Equal(s.List.GetBoneIndex("FILL_BONE01"), s.List.GetSubObjectBoneIndex(gadget.Model70));
        Assert.Equal((false, true, true, true, true), Hidden(gadget));
        Assert.Same(gadget.LargeBttn74, gadget.Object30);
        Assert.Equal("co0101.tga", TextureOn(gadget.LargeBttn74));
        Assert.Equal((true, true), (gadget.Large10D, gadget.IsEnabled()));
        Assert.Equal(new string('X', used.Length).PadRight(7, '.'), Boxes(gadget));
        Assert.All(gadget.Slots.ToArray(), slot => Assert.True(slot.IsEnabled() && !slot.Object30!.IsHidden()));
        Assert.Equal(used.Select(a => a.MinLevel18 <= used[1].MinLevel18), gadget.Slots.ToArray().Select(slot => slot.Tells68));
        Assert.Equal((int)used[1].MinLevel18, gadget.Level104);
        Assert.Equal(new string('O', gadget.Level104).PadRight(7, 'o').PadRight(11, '.'), Dots(gadget));
        Assert.Equal(TooltipOf(skill, $"Level {gadget.Level104} Activated Skill"), Text(gadget.GetTooltip()));

        // A press on one he can use goes to the window, on one he cannot it does not.
        var e = new EnbInputEvent();
        foreach (var slot in gadget.Slots)
        {
            slot.OnEvent(ref e, 0f, 0f, Pressed);
            EnbGadget.ReleaseCaptures();
            slot.Undim();
        }
        Assert.Equal(used.Where(a => a.MinLevel18 <= used[1].MinLevel18).Select(a => $"{skill} {a.Id10}"), s.Window.Told);

        // The next level: seen when the server says so, and the slots when the window asks.
        gadget.Step(false);
        s.Set(skill, 9, 9, 4);
        gadget.Step(false);
        Assert.Equal((9, 9, "OOOOOOOOO..", true, false), (gadget.Level104, gadget.MostLevel108, Dots(gadget), gadget.CanUpgrade10C, gadget.UpgradeRObj84!.IsHidden()));
        Assert.StartsWith("Level 9 Activated Skill\n\n", Text(gadget.GetTooltip()));
        Assert.False(gadget.Slots[^1].Tells68);
        gadget.Slots[0].SetEnabled(false);
        gadget.Slots[0].Tells68 = false;
        gadget.StepSlots();
        Assert.Equal((false, true), (gadget.Slots[0].Tells68, gadget.Slots[^1].Tells68));
        Assert.True(Vector3.Distance(used[^1].Colour20, EmissiveOf(gadget.Slots[^1].Object30!)) < 0.001f); // it has its colour at once
        // Nothing new: as it was.
        s.Seen();
        Skill(s.World, skill)->Level.Value = 3;
        gadget.Step(false);
        Assert.Equal(9, gadget.Level104);
        gadget.Step(true);
        Assert.Equal(3, gadget.Level104);
        gadget.StepSlots();
        Assert.Equal(used[^1].MinLevel18 <= 3, gadget.Slots[^1].Tells68);

        // He can learn it: only the first number 4 with the second 0.
        foreach (var (a, b) in ((uint, uint)[])[(4, 1), (3, 0), (5, 0)])
        {
            s.Set(skill, 1, 7, a, b);
            gadget.Step(false);
            Assert.Equal((false, true), (gadget.CanUpgrade10C, gadget.UpgradeRObj84.IsHidden()));
            Assert.StartsWith("Level 1 ", Text(gadget.GetTooltip()));
        }
        // A level above the highest shows no dot more.
        s.Set(skill, 6, 4);
        gadget.Step(false);
        Assert.Equal("OOOO.......", Dots(gadget));
        // Not learnt yet: dark, and every dot is empty.
        s.Set(skill, 0, 7);
        gadget.Step(false);
        Assert.Equal((false, true, false, true, true), Hidden(gadget));
        Assert.Equal("ooooooo....", Dots(gadget));
        Assert.Equal(TooltipOf(skill, "Unavailable Activated Skill"), Text(gadget.GetTooltip()));

        // Chosen, and not any more.
        gadget.SetSelected(true);
        Assert.Equal("i_blank_sel.tga", TextureOn(gadget.LargeBttn74));
        gadget.SetSelected(false);
        Assert.Equal("co0101.tga", TextureOn(gadget.LargeBttn74));
        // Each picture is counted by who shows it only.
        var before = (RefsOf("co0101.tga"), RefsOf("IF_DOT00.tga"), RefsOf("IF_DOT01.tga"));
        for (int i = 0; i < 5; i++)
        {
            gadget.SetSelected(false);
            gadget.Step(true);
        }
        Assert.Equal(before, (RefsOf("co0101.tga"), RefsOf("IF_DOT00.tga"), RefsOf("IF_DOT01.tga")));

        // Out of the list with its slots; once is enough.
        gadget.Hide();
        Assert.Null(gadget.Model70.GetContainer());
        Assert.Equal((false, "......."), (gadget.IsEnabled(), Boxes(gadget)));
        Assert.All(gadget.Slots.ToArray(), slot => Assert.True(!slot.IsEnabled() && slot.Object30!.IsHidden() && !slot.Tells68));
        // Shown anew it is not the chosen one.
        gadget.SetSelected(true);
        gadget.Show(0, true);
        Assert.Equal("co0101.tga", TextureOn(gadget.LargeBttn74));
        gadget.Hide();
        gadget.Slots[0].Tells68 = true;
        gadget.Hide();
        Assert.True(gadget.Slots[0].Tells68);

        // Without its abilities it is small, and they stay away.
        s.Set(skill, 0, 7);
        Assert.Equal(used.Length, gadget.Show(0, false));
        Assert.Equal((true, false, true, false, true), Hidden(gadget));
        Assert.Same(gadget.SmallBttn78, gadget.Object30);
        Assert.Equal((false, "......."), (gadget.Large10D, Boxes(gadget)));
        Assert.All(gadget.Slots.ToArray(), slot => Assert.False(slot.IsEnabled()));
        Assert.Equal(s.List.GetBoneIndex("FILL_BONE00"), s.List.GetSubObjectBoneIndex(gadget.Model70));

        // Another skill in it: one that is never used has no slots and is small.
        int lists = s.List.RefCount, data = s.Window.Data98!.RefCount;
        gadget.Detach();
        Assert.Equal((-1, 0, 0, true, true, false), (gadget.Skill6C, gadget.Abilities110, gadget.Slots.Length, gadget.AttachTo64 is null, gadget.SkillData68 is null, gadget.IsEnabled()));
        Assert.Equal((lists - 1, data - 1), (s.List.RefCount, s.Window.Data98.RefCount));
        int passive = Enumerable.Range(0, EnbSkillNames.Count).First(i => EnbSkillAbilities.OfSkill(i) is { ActivatedCount10: 0 } list && list.Abilities.Length > 0);
        s.Set(passive, 2, 5);
        Assert.Equal(0, gadget.Attach(s.Window, s.List, passive, kind));
        Assert.Equal(0, gadget.Show(0, true));
        Assert.Equal((true, false, true, true, true), Hidden(gadget));
        Assert.Equal(("OOooo......", TooltipOf(passive, "Level 2 Passive Skill")), (Dots(gadget), Text(gadget.GetTooltip())));
        Assert.Empty(s.Rig.Said);
        EnbGadget.Destroy(gadget);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AKindOfPlayerHasTheAbilitiesHeCanReach() => On(s =>
    {
        int less = 0, all = 0;
        for (int skill = 0; skill < EnbSkillNames.Count; skill++)
        {
            var used = EnbSkillAbilities.OfSkill(skill).Abilities.ToArray().Where(a => a.IsActivated1C).ToArray();
            for (uint kind = 0; kind < 9 && used.Length > 0; kind++)
            {
                uint most = (uint)EnbSkillNames.GetMostLevel(skill, kind);
                var gadget = s.Make();
                int count = gadget.Attach(s.Window, s.List, skill, kind);
                Assert.Equal(used.Where(a => a.MinLevel18 <= most).Select(a => a.Id10), gadget.Slots.ToArray().Select(slot => ((EnbSkillRender)slot.Render64!).Ability34));
                Assert.Equal((count, count), (gadget.Slots.Length, gadget.Abilities110));
                if (count < used.Length) less++;
                else all++;
                if (kind == 0)
                {
                    gadget.Show(0, false);
                    Assert.Equal(TooltipOf(skill, count == 0 ? "Unavailable Passive Skill" : "Unavailable Activated Skill"), Text(gadget.GetTooltip()));
                }
                gadget.Detach();
                EnbGadget.Destroy(gadget);
            }
        }
        Assert.True(less > 5 && all > 5, $"{less} {all}");
        // No skill of the files has more abilities than there are places.
        Assert.Empty(s.Rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheDotUnderTheMouseSaysWhatItsLevelBrings() => On(s =>
    {
        var (skill, _, kind) = FindSkill();
        var gadget = s.Make();
        s.Set(skill, 2, 5);
        gadget.Attach(s.Window, s.List, skill, kind);
        gadget.Show(0, true);
        s.List.ValidateTransform();
        string own = Text(gadget.GetTooltip());
        string Level(int level) => Encoding.Latin1.GetString(EnbSkillNames.GetLevelText(skill, (uint)level));
        bool Hit((float X, float Y) at) => gadget.HitTest(at.X, at.Y);
        for (int i = 0; i < 5; i++)
        {
            Assert.True(Hit(Stage.PlaceOf(gadget.Dots8C[i]!)));
            Assert.Equal((i, Level(i + 1)), (gadget.Dot88, Text(gadget.GetTooltip())));
        }
        // It flashes instead of the button.
        Vector3 place = default;
        float frame = 0f;
        var dot = gadget.Dots8C[4]!;
        Assert.Same(dot, gadget.GetFlashObject(ref place, ref frame, false));
        Assert.Equal(new Vector3(dot.Transform.M14, dot.Transform.M24, dot.Transform.M34), place);
        // Still there: the tooltip is not made anew.
        gadget.SetTooltip("as it was"u8);
        Assert.True(Hit(Stage.PlaceOf(dot)));
        Assert.Equal("as it was", Text(gadget.GetTooltip()));
        // On the button beside them: its own tooltip again. A level he can never have is no dot.
        Assert.True(Hit(Stage.PlaceOf(gadget.Dots8C[5]!)));
        Assert.Equal((-1, own), (gadget.Dot88, Text(gadget.GetTooltip())));
        Assert.Same(gadget.Object30, gadget.GetFlashObject(ref place, ref frame, false));
        // Outside of the button.
        Hit(Stage.PlaceOf(dot));
        Assert.Equal(4, gadget.Dot88);
        Assert.False(gadget.HitTest(0.001f, 0.999f));
        Assert.Equal((-1, own), (gadget.Dot88, Text(gadget.GetTooltip())));
        // Shown anew, no dot is under the mouse.
        Hit(Stage.PlaceOf(dot));
        gadget.Show(0, true);
        Assert.Equal((-1, own), (gadget.Dot88, Text(gadget.GetTooltip())));

        // More levels than dots are reported, when none is hit before.
        s.Set(skill, 2, 12);
        gadget.Step(false);
        Assert.Equal("OOooooooooo", Dots(gadget));
        Assert.True(Hit(Stage.PlaceOf(gadget.Dots8C[10]!)));
        Assert.Equal((10, "Invalid Skill Level"), (gadget.Dot88, Text(gadget.GetTooltip())));
        Assert.Equal([$"{0x7B}"], s.Rig.Said); // of the texts, which have ten levels
        s.Rig.Said.Clear();
        var beside = Stage.PlaceOf(gadget.LargeBttn74!);
        Assert.True(Hit(beside));
        Assert.Equal((-1, $"{0x88}"), (gadget.Dot88, Assert.Single(s.Rig.Said)));
        s.Rig.Said.Clear();

        // A frame in which nothing happens makes nothing.
        s.Set(skill, 2, 5);
        gadget.Step(false);
        s.Seen();
        var on = Stage.PlaceOf(dot);
        Hit(on);
        gadget.StepSlots();
        EnbAllocations.None(300, () =>
        {
            gadget.HitTest(on.X, on.Y);
            gadget.Step(false);
            gadget.StepSlots();
        });
        // The tooltip is made anew when the mouse leaves the dot.
        long before = GC.GetAllocatedBytesForCurrentThread();
        Hit(beside);
        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 64);
        EnbAllocations.None(300, () => gadget.HitTest(beside.X, beside.Y));
        gadget.Detach();
        EnbGadget.Destroy(gadget);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatCannotBeIsReported() => On(s =>
    {
        var (skill, used, kind) = FindSkill();
        s.Set(skill, 1, 7);
        var gadget = s.Make();
        void Says(params int[] lines)
        {
            Assert.Equal(lines.Select(l => l.ToString()), s.Rig.Said);
            s.Rig.Said.Clear();
        }
        gadget.Step(true);
        Says(0xAB);
        Assert.Equal(0, gadget.Show(0, true));
        Says(0x168);
        Assert.Equal(-1, gadget.Attach(null, s.List, skill, kind));
        Says(0xE4);
        Assert.Equal(-1, gadget.Attach(s.Window, null, skill, kind));
        Says(0xF0);
        gadget.Attach(s.Window, s.List, skill, kind);
        Assert.Equal(-1, gadget.Attach(s.Window, s.List, skill, kind));
        Says(0xE7);
        gadget.Detach();

        // A window that gives no slots.
        s.Window.Gives = false;
        Assert.Equal(0, gadget.Attach(s.Window, s.List, skill, kind));
        Says([.. Enumerable.Repeat(0x124, used.Length)]);
        Assert.Equal(0, gadget.Abilities110);
        gadget.Detach();

        // One that has no skills: its slots draw items.
        var hold = new Window(s.World, false);
        hold.Load();
        hold.SetView(s.View, true);
        s.Rig.Said.Clear();
        Assert.Equal(used.Length, gadget.Attach(hold, s.List, skill, kind));
        Says([.. Enumerable.Repeat(0x121, used.Length)]);
        gadget.Show(0, true);
        Says([0x164, .. Enumerable.Repeat(0x187, used.Length)]);
        gadget.Detach();
        EnbGadget.Destroy(gadget);
        hold.SetView(null, false);
        hold.Release();
        s.Rig.Said.Clear();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AHundredOfThemLeaveNothingBehind() => On(s =>
    {
        var (skill, _, kind) = FindSkill();
        s.Set(skill, 2, 7);
        s.Seen();
        uint used = 0;
        int handles = 0, list = s.List.RefCount;
        long made = 0, shown = 0;
        s.Close();
        for (int i = 0; i < 103; i++)
        {
            if (i == 3) (used, handles) = (Used, EnbRuntimeHeap.LiveOfThread);
            s.Open();
            long before = GC.GetAllocatedBytesForCurrentThread();
            var gadget = s.Make();
            made = GC.GetAllocatedBytesForCurrentThread() - before;
            gadget.Attach(s.Window, s.List, skill, kind);
            gadget.Show(0, true);
            before = GC.GetAllocatedBytesForCurrentThread();
            gadget.Hide();
            gadget.Show(1, true);
            shown = GC.GetAllocatedBytesForCurrentThread() - before;
            // Every other one goes while it is still shown.
            if ((i & 1) == 0) gadget.Detach();
            // The name leaves the model, which stays in the list when nobody took it out.
            var model = gadget.Model70;
            model.AddRef();
            int parts = model.GetNumSubObjects();
            EnbGadget.Destroy(gadget);
            Assert.Equal(parts - 1, model.GetNumSubObjects());
            model.ReleaseRef();
            Assert.Equal(list, s.List.RefCount);
            s.Close();
        }
        Assert.Equal((used, handles), (Used, EnbRuntimeHeap.LiveOfThread));
        s.Open();
        Assert.True(made is > 0 and < 34000 && shown is > 0 and < 220, $"{made} {shown}");
    });
}
