using System.Numerics;
using System.Reflection;
using System.Text;
using EnbNext.Assets;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using EnbNext.Rendering;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The action bar of the Modern UI on the ported client beside the earlier client's (EnbCockpitUi and EnbModernHud): the same shortcuts, weapons, skills and targets give the same pictures, signs, texts and places, and the mouse does the
/// same.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe class NextModernActionBarTests : IDisposable
{
    private readonly NextModernInventoryTests _globals = new(); // the font, the keys, the faults, the sounds
    public void Dispose() => _globals.Dispose();

    private const BindingFlags Own = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    private sealed class Things(EnbItemsTestWorld world, EnbInventoryWindowKind kind) : EnbInventoryWindow(world, kind, 0xE0);

    private readonly record struct Shown(string Kind, EnbUiRect Bounds, EnbTextureImage? Image = null)
    {
        public override string ToString() => FormattableString.Invariant($"{Kind} {Bounds.X:F2},{Bounds.Y:F2} {Bounds.Width:F2}x{Bounds.Height:F2} {Image?.Width}x{Image?.Height}");
    }

    private sealed class Twin : IDisposable
    {
        public readonly EnbShortcutBarTests.Stage S;
        public readonly EnbInventoryWindow Ship, Hold;
        public readonly EnbSkillWindow Skills;
        public readonly EnbOwnDesk Desk;
        public readonly EnbOwnActionBar Bar;
        public readonly NextModernChatTests.Mouse Mouse = new();
        public readonly List<string> Heard = [];
        private readonly EnbMouseHandler? _mouse = EnbInputHandlers.Mouse;
        private readonly double _scale;
        private uint _time = 5000;
        public int Compared;

        public EnbItemsTestWorld World => S.World;

        public Twin(EnbShortcutBarTests.Stage s, double scale)
        {
            (S, _scale) = (s, scale);
            World.Now = 100_000;
            World.AddItem(81, 2, World.Icon2, "Shield Sapper", 3);
            World.AddItem(82, 0xB, World.Icon2, "Cloak", 4);
            World.AddItem(83, 0xD, World.Icon2, "Scrap", 1);
            World.AddItem(84, 0xC, World.Icon1, "Coolant", 5, 25);
            EnbItemPropertyBuilderTests.Insert(World, new EnbPacketTestFrame().Net(85).Int(1, 2, 0xE).Byte(1).Append(new EnbPacketTestFrame().Int(4).Int(50)).Append(new EnbPacketTestFrame().Net(0, 0)).NetShort(0, (short)World.Icon2, 9).Net(5, 100, 0).Int(0)
                .Shared("Great Beam").Shared("").Shared("").Make<EnbNext.Engine.Packets.EnbItemBasePacket>(0x25));
            for (int i = 0; i < 40; i++) EnbItemsTestWorld.Set(&World.Cargo(i)->ItemTemplateID, i < 20 ? -1 : -2);
            for (int i = 0; i < 61; i++)
            {
                var skill = (EnbSkillAuxData*)World.Rpg->Skills.Begin[i];
                EnbItemsTestWorld.Set(&skill->Availability, new EnbSkillAvailability { Value0 = 2 });
                EnbItemsTestWorld.Set(&skill->Level, 5);
            }
            EnbItemsTestWorld.Set(&World.Rpg->SkillPowerupAbilityNumber, -1);
            World.Gadgets1278 = s.View.Gadgets2C;
            // Somebody who had shortcuts before: none comes by itself.
            s.Disk.Text = string.Concat(new[] { "SHIP_EQUIP", "SHIP_CARGO", "Skills" }.Select(n => $"[0_{n}]\r\nShortcutBeenCreated=yes\r\nNum=0\r\n\r\n"));
            s.Bars.Open();
            Ship = Make(() => new Things(World, EnbInventoryWindowKind.ShipEquip));
            Hold = Make(() => new Things(World, EnbInventoryWindowKind.ShipCargo));
            Skills = Make(() => new EnbSkillWindow(World));
            EnbInputHandlers.Mouse = Mouse;
            Desk = new(s.Rig.Assets.Dx8!) { Scale = scale, Clock = () => _time, Sound = Heard.Add };
            Bar = new(Desk, () => World, () => S.Bars);
            Assert.True(Bar.Open());

            Update();
            Update();
        }

        private T Make<T>(Func<T> make) where T : EnbSlotWindow
        {
            T? window = null;
            World.MakeShortcuts = section => new EnbSlotShortcuts(window, Encoding.ASCII.GetBytes(section), World);
            window = make();
            window.Load();
            window.SetView(S.View, false);
            return window;
        }

        public void Dispose()
        {
            Desk.Dispose();
            foreach (var window in new EnbSlotWindow[] { Ship, Hold, Skills })
            {
                window.SetView(null, false);
                window.Release();
            }
            World.MakeShortcuts = null;
            World.Gadgets1278 = null;
            EnbInputHandlers.Mouse = _mouse;
            S.Rig.Said.Clear();
        }

        // ---- what lies in the bars

        private sealed class Into(EnbShortcutBar bar, int group) : IEnbShortcutBar
        {
            public void SetActiveShortcut(EnbShortcutGadget? shortcut) { }
            public void SetGadgetAtGroupButton(EnbRenderObjectGadget? gadget, int button, int any, bool tell) => bar.Set(gadget, button, group, false);
        }

        /// <summary>A shortcut into a place of the twelve; of a skill with one of its abilities.</summary>
        public void Put(int place, EnbSlotWindow window, int slot, int? ability = null)
        {
            var layer = new EnbRenderLayer();
            var at = new EnbShortcutGadget(new Into(S.Bars.BarsAC[place % 6 / 3], place / 6), null, in layer, 0, place % 3);
            layer.Release();
            window.Shortcuts84!.AddAndSave(slot, at);
            EnbGadget.Destroy(at);
            if (ability is { } number) ((EnbSkillRender)Slot(place)!.Render64!).SetAbility(number, true);
            S.Sounds.Clear();
        }

        public EnbSlotGadget? Slot(int place) => S.Bars.BarsAC[place % 6 / 3].GetContents(place / 6, place % 3) as EnbSlotGadget;

        /// <summary>The twelve places, as text.</summary>
        public string All => string.Join(" ", Enumerable.Range(0, 12).Select(i => Slot(i) is not { } g ? "-" : g.Render64 is EnbSkillRender skill ? $"s{skill.Slot20}/{skill.Ability34}" : (g.GetData() == Ship.Data98 ? "e" : "c") + g.GetSlot()));

        private int IconOf(int id) => id is 80 or 84 ? World.Icon1 : World.Icon2;

        /// <summary>A frame of both.</summary>
        public void Update(uint passed = 20)
        {
            S.Rig.Pass(passed);
            World.Now += passed;
            _time += passed;
            S.Step();
            Desk.Step();
            EnbOwnInterface.Draw(null!);
            NextModernChatTests.NoFault();
            S.Rig.Said.Clear();
        }

        public bool Station;

        private static string Model(EnbUiRect? design, bool lit, bool runs, float? filled, int? ring, float angle)
            => FormattableString.Invariant($"model {design!.Value.X:F2},{design.Value.Y:F2} {design.Value.Width:F2}x{design.Value.Height:F2}{(lit ? " lit" : "")}{(runs ? " runs" : "")} {(filled is { } v ? MathF.Round(v, 5) : -1)} {ring ?? -1} {(ring is null ? 0 : MathF.Round(angle, 4))}");

        private IEnumerable<Shown> LookHere() => Bar.Elements.Select(e => e switch
        {
            EnbInterfaceTextElement text => new Shown("text", text.Bounds, text.Texture),
            EnbOwnFrame frame => new("frame", frame.Bounds),
            EnbOwnIcon icon => new("icon", icon.Bounds),
            EnbOwnModel model => new(Model(model.Design, model.Lit, model.Runs, model.Filled is { } value ? Math.Clamp(value, 0, 1) * .46f : null, model.Range?.Picture, model.Range?.Angle ?? 0), model.Bounds),
            _ => throw new InvalidOperationException(e.ToString()),
        });

        public void Compare(string what, uint passed = 20)
        {
            Update(passed);
            Shown[] here = [.. LookHere()];
            NextFixed.Window(what, Bar);
            NextFixed.Is(here.Length);
            Compared += here.Length;
            Assert.Equal(Station ? 0 : 12, Bar.Hits.Count);
            foreach (var hit in Bar.Hits) NextFixed.Is(hit.Bounds);
        }

        // ---- the mouse on both

        public void Point(EnbUiPoint at)
        {
            (Mouse.X, Mouse.Y) = ((float)(at.X / Desk.Size.Width), (float)(at.Y / Desk.Size.Height));
            at = Desk.Pointer;
            Update(0);
            Update(0);
        }

        public EnbUiPoint Middle(int place) => Bar.Hits.First(h => h.Index == place).Bounds.Center;

        public void Press(ushort button, bool up = false)
        {
            EnbOwnInterface.Take(new EnbInputEvent { Key = button, Flags = up ? (ushort)0x1000 : (ushort)0, X = Mouse.X, Y = Mouse.Y });
            NextModernChatTests.NoFault();
            Update(0);
        }

        /// <summary>What was sent since the last time.</summary>
        public string Sent()
        {
            var here = World.AbilitiesUsed.Select(a => "ability " + a).Concat(World.Uses.Select(u => $"item {u.Inventory} {u.Slot}")).Concat(World.Chat).ToList();
            World.AbilitiesUsed.Clear();
            World.Uses.Clear();
            World.Chat.Clear();
            return string.Join("; ", here);
        }
    }

    private static void With(Action<Twin> body, double scale = 1) => EnbShortcutBarTests.On(s =>
    {
        EnbControlKeysManager.Add(s.World, s.Rig.Files);
        try
        {
            using var twin = new Twin(s, scale);
            body(twin);
        }
        finally { EnbControlKeysManager.Remove(s.World); }
        s.Rig.Said.Clear();
    });

    private static EnbEquippedItemAuxData* Gun(Twin t, int slot) => t.World.Equipped(slot);

    private static void Time(EnbAuxDataTime* to, long value) => (to->Value, to->Property.State) = (value, 2);

    // Skills that can be used, with how many abilities.
    private static int[] Skills => [.. Enumerable.Range(0, EnbSkillNames.Count).Where(i => EnbSkillAbilities.OfSkill(i).ActivatedCount10 > 1).Take(3)];

    private static void Fill(Twin t)
    {
        for (int i = 5; i < 9; i++) EnbItemsTestWorld.Set(&Gun(t, i)->Item.ItemTemplateID, i switch { 5 => 81, 6 => 82, 7 => 84, _ => 81 });
        EnbItemsTestWorld.Set(&t.World.Cargo(3)->ItemTemplateID, 84);
        EnbItemsTestWorld.Set(&t.World.Cargo(3)->StackCount, 4);
        for (int i = 0; i < 20; i++) EnbItemsTestWorld.Set(&Gun(t, i)->Item.StackCount, 1);
        foreach (var window in new EnbSlotWindow[] { t.Ship, t.Hold, t.Skills }) window.Data98!.Refresh();
        int[] skills = Skills;
        t.Put(0, t.Ship, 0);
        t.Put(1, t.Ship, 5);
        t.Put(2, t.Skills, skills[0]);
        t.Put(4, t.Ship, 6);
        t.Put(5, t.Skills, skills[1]);
        t.Put(6, t.Ship, 1);
        t.Put(7, t.Hold, 3);
        t.Put(9, t.Skills, skills[2]);
        t.Put(11, t.Ship, 7);
        foreach (var bar in t.S.Bars.BarsAC) bar.SetGroup(0);
        t.S.Sounds.Clear();
    }

    private static void Aim(Twin t, float? distance, byte type = 0)
    {
        t.World.Player ??= new EnbClientGameObject(t.World.World, 1, 7);
        t.World.Target?.Destroy();
        t.World.Target = null;
        if (distance is not { } far) return;
        t.World.Target = new EnbClientGameObject(t.World.World, type, 9);
        foreach (var (obj, at) in new[] { (t.World.Player, 0f), (t.World.Target, far) })
        {
            var update = new EnbSimplePositionalData { Time = 1000, Position = new(at, 0, 0), Orientation = Quaternion.Identity };
            EnbPositionState.Delete(obj!.PositionState);
            obj.PositionState = EnbSimplePositionState.New(&update);
        }
    }

    // (The client breaks the lines of an ability by 00815400, the earlier client's a little otherwise.)
    private static string Words(string? text) => string.Join(' ', (text ?? "").Split([' ', '\n'], StringSplitOptions.RemoveEmptyEntries));

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1)]
    [InlineData(1.25)]
    public void EachPlaceLooksAsToday(double scale) => With(t =>
    {
        t.Compare("empty");
        Fill(t);
        t.Compare("filled");
        EnbItemsTestWorld.Set(&Gun(t, 9)->Item.ItemTemplateID, 85);
        t.Ship.Data98!.Refresh();
        t.Put(3, t.Ship, 9);
        t.S.Bars.BarsAC[1].SetGroup(0);
        t.Compare("with one he cannot use");
        Assert.True(((EnbInventoryRender)t.Slot(3)!.Render64!).CannotUse40!.GetContainer() is not null);
        t.S.Bars.BarsAC[1].Set(null, 0, 0, false);
        t.S.Bars.BarsAC[0].Set(null, 2, 1, false); // (what the ship did not have before goes to a free place by itself)
        t.Compare("without it");
        Assert.Equal(9, t.Bar.Elements.OfType<EnbOwnIcon>().Count());
        // Weapons and devices: what they are, on whom they work, how far they reach, and when they are ready.
        for (int i = 0; i < 8; i++)
        {
            EnbItemsTestWorld.Set(&Gun(t, i)->TargetRange, 1000f);
            EnbItemsTestWorld.Set(&Gun(t, i)->Effects.Range, 800f);
            EnbItemsTestWorld.Set(&Gun(t, i)->Effects.Usage, (EnbAbilityUsage)1);
            EnbItemsTestWorld.Set(&Gun(t, i)->Effects.Targets, (EnbAbilityTargets)0x44);
            EnbItemsTestWorld.Set(&Gun(t, i)->Effects.Validity, (EnbAbilityValidity)0);
        }
        foreach (float? far in new float?[] { null, 500, 1200, 1999, 5000 })
        {
            Aim(t, far);
            foreach (uint state in new uint[] { 0, 1, 2, 8, 0x80, 0x801, 0x10 })
            {
                for (int i = 0; i < 8; i++) EnbItemsTestWorld.Set(&Gun(t, i)->ItemState, (EnbItemState)state);
                foreach (uint validity in new uint[] { 0, 0x10, 0x100, 8 })
                {
                    for (int i = 0; i < 8; i++) EnbItemsTestWorld.Set(&Gun(t, i)->Effects.Validity, (EnbAbilityValidity)validity);
                    foreach (int skill in Skills)
                        foreach (var ability in EnbSkillAbilities.OfSkill(skill).Abilities)
                        {
                            var aux = (EnbSkillAbilityAuxData*)t.World.Rpg->SkillAbilities.Begin[ability.Id10];
                            EnbItemsTestWorld.Set(&aux->Validity, (EnbAbilityValidity)validity);
                            EnbItemsTestWorld.Set(&aux->Targets, (EnbAbilityTargets)0x34);
                            EnbItemsTestWorld.Set(&aux->Range, 900);
                        }
                    t.Compare($"{far}, state {state:X}, validity {validity:X}");
                }
            }
        }
        // Not ready yet: a weapon in the bank that is not shown, a skill.
        Time(&Gun(t, 1)->ReadyTime, t.World.Now + 300);
        var recycled = (EnbSkillAuxData*)t.World.Rpg->Skills.Begin[Skills[0]];
        Time(&recycled->LastActivation, t.World.Now);
        EnbItemsTestWorld.Set(&recycled->RecycleTime, 200);
        for (int i = 0; i < 20; i++) t.Compare("ready in a while " + i);
        // One is not there any more.
        EnbItemsTestWorld.Set(&Gun(t, 5)->Item.ItemTemplateID, -1);
        t.Ship.Data98!.Step();
        t.Compare("one is gone");
        for (int i = 0; i < 12; i++)
        {
            t.Point(t.Middle(i));
            t.Compare("on " + i, 0);
            // (Of the place whose item is gone the client says what fits there, the earlier client with the ship's mounts, which are not made here.)
            NextFixed.Is(t.Slot(i) is null || i == 1 && t.Bar.Tip!.StartsWith("Empty Slot\n", StringComparison.Ordinal), Words(t.Bar.Tip));
            Assert.Equal(t.Slot(i) is not null && i != 1, t.Bar.CardNow is not null);
        }
        // The colour of an ability, and none under the mouse.
        t.Point(t.Middle(2));
        var icons = t.Bar.Elements.OfType<EnbOwnIcon>().Where(i => EnbSkillAbilities.Get(((EnbSkillRender)t.Slot(2)!.Render64!).Ability34).Colour20 is var c && i.Fill == new EnbRgb(c.X, c.Y, c.Z)).ToArray();
        Assert.NotEmpty(icons);
        Assert.True(t.Compared > 5000, t.Compared.ToString());
    }, scale);

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatIsPreparedHasItsBar() => With(t =>
    {
        Fill(t);
        int ability = ((EnbSkillRender)t.Slot(2)!.Render64!).Ability34;
        foreach (int number in new[] { ability, 169, 500 })
        {
            Time(&t.World.Rpg->SkillPowerupStart, t.World.Now + 10);
            Time(&t.World.Rpg->SkillPowerupEnd, t.World.Now + 1510);
            EnbItemsTestWorld.Set(&t.World.Rpg->SkillPowerupAbilityNumber, number);
            int bars = 0;
            for (int i = 0; i < 20; i++)
            {
                t.Compare($"{number}: {i}", 97);
                bars += t.Bar.Elements.OfType<EnbOwnFrame>().Count();
            }
            Assert.InRange(bars, 12, 18);
        }
        EnbItemsTestWorld.Set(&t.World.Rpg->SkillPowerupAbilityNumber, -1);
        t.Compare("over");
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AClickUsesWhatLiesThere() => With(t =>
    {
        Fill(t);
        t.Update();
        string all = t.All;
        int used = 0;
        for (int round = 0; round < 2; round++)
        {
            t.World.Incapacitated = round == 1;
            // One ability can be used all the same.
            if (round == 1) EnbItemsTestWorld.Set(&((EnbSkillAbilityAuxData*)t.World.Rpg->SkillAbilities.Begin[((EnbSkillRender)t.Slot(9)!.Render64!).Ability34])->CanBeUsedWhileIncapacitated, (byte)1);
            for (int i = 0; i < 12; i++)
            {
                t.Heard.Clear();
                t.Point(t.Middle(i));
                t.Press(1);
                t.Compare($"held {round} {i}", 0);
                t.Press(1, true);
                string here = t.Sent();
                if (round == 1 && t.Slot(i) is { Render64: EnbInventoryRender }) Assert.Equal("17 Cannot perform action while incapacitated.", here); // retail says it of an item too, 005A0740
                else NextFixed.Is(here);
                NextFixed.Is((object)t.Heard);
                Assert.Equal(t.Slot(i) is null ? 0 : 1, t.Heard.Count);
                if (here.Length > 0) used++;
            }
        }
        Assert.Equal(18, used);
        t.World.Incapacitated = false;
        EnbItemsTestWorld.Set(&Gun(t, 5)->Item.ItemTemplateID, -1);
        t.Ship.Data98!.Step();
        t.Heard.Clear();
        t.Point(t.Middle(1));
        foreach (ushort button in new ushort[] { 1, 2 })
        {
            t.Press(button);
            t.Press(button, true);
        }
        Assert.Equal("", t.Sent());
        Assert.Empty(t.Heard);
        Assert.False(t.Desk.Details.IsOpen);
        Assert.Equal(all, t.All);
    });

    /// <summary>What an ability can do goes by the level: with another one the same line says the new thing at once.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void BehindANewLevelAnAbilitySaysTheNewThing() => With(t =>
    {
        Fill(t);
        t.Update();
        var menu = t.Desk.Abilities;
        string? Reads(int row)
        {
            t.Point(menu.Hits.First(h => h.Index == row).Bounds.Center);
            return menu.Tip;
        }
        void Opens(int place)
        {
            t.Point(t.Middle(place));
            t.Press(2);
            t.Press(2, true);
            t.Update();
            Assert.True(menu.IsOpen);
        }
        void Closes()
        {
            menu.Close();
        }
        int others = 0;
        foreach (int place in new[] { 2, 5, 9 })
        {
            var aux = (EnbSkillAuxData*)t.World.Rpg->Skills.Begin[((EnbSkillRender)t.Slot(place)!.Render64!).Slot20];
            int level = aux->Level.Value;
            Opens(place);
            string? before = Reads(0);
            Closes();
            EnbItemsTestWorld.Set(&aux->Level, 7);
            t.Update();
            Opens(place);
            string? now = Reads(0);
            _ = Reads(1);
            Assert.Equal(Reads(0), now);
            if (now != before) others++;
            Closes();
            EnbItemsTestWorld.Set(&aux->Level, level);
            t.Update();
        }

        Assert.True(others > 0, "no text goes by the level");
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheRightButtonExaminesOrOpensTheAbilities() => With(t =>
    {
        Fill(t);
        t.Update();
        for (int i = 0; i < 12; i++)
        {
            t.Point(t.Middle(i));
            t.World.Triggers.Clear();
            t.Heard.Clear();
            t.Press(2);
            NextFixed.Is((object)t.Heard);
            t.Press(2, true);
            string here = t.Sent();
            Assert.Equal("", here);
            bool skill = t.Slot(i)?.Render64 is EnbSkillRender, item = t.Slot(i) is not null && !skill;
            Assert.Equal((item, item ? 1 : 0), (t.Desk.Details.IsOpen, t.World.Triggers.Count));
            Assert.Equal(skill, t.Desk.Abilities.IsOpen);
            t.Desk.Details.Close();
            t.Desk.Abilities.Close();
        }
        // The rows stand in their places.
        foreach (int place in new[] { 2, 5, 9 })
        {
            t.Point(t.Middle(place));
            t.Press(2);
            t.Press(2, true);
            t.Update();
            var menu = t.Desk.Abilities;
            Assert.True(menu.IsOpen && menu.Abilities.Count > 1);
            var here = menu.Elements.OfType<EnbOwnModel>().ToArray();
            NextFixed.Is(here.Select(static m => m.Bounds));
            // Another ability, chosen; it is written, and the menu is gone.
            int before = ((EnbSkillRender)t.Slot(place)!.Render64!).Ability34, row = menu.Abilities.ToList().FindIndex(a => a != before), other = menu.Abilities[row];
            var at = menu.Hits.First(h => h.Index == row).Bounds.Center;
            t.Point(at);
            Assert.Equal((EnbOwnAbilities.Row, row), menu.Hover);
            Assert.Contains(Encoding.Latin1.GetString(EnbSkillAbilities.Get(other).Name00.Span), menu.Tip);
            Assert.Same(menu.Tip, menu.Tip);
            int written = t.S.Disk.Written;
            t.Press(1);
            t.Press(1, true);
            Assert.Equal((other, false, written + 1), (((EnbSkillRender)t.Slot(place)!.Render64!).Ability34, menu.IsOpen, t.S.Disk.Written));
            Assert.Contains($"><{Encoding.Latin1.GetString(EnbSkillAbilities.Get(other).Name00.Span)}/>", t.S.Disk.Text);
        }
        // It goes a second after the mouse has left it, not while that is on its place, and with a press elsewhere.
        foreach (bool pressed in new[] { false, true })
        {
            t.Point(t.Middle(2));
            t.Press(2);
            t.Press(2, true);
            for (int i = 0; i < 10; i++) t.Update(300);
            Assert.True(t.Desk.Abilities.IsOpen);
            t.Point(new(5, 5));
            t.Update(900);
            Assert.True(t.Desk.Abilities.IsOpen);
            if (pressed)
            {
                t.Point(t.Middle(3));
                t.Press(1);
                t.Press(1, true);
            }
            else t.Update(200);
            t.Update(0);
            Assert.False(t.Desk.Abilities.IsOpen);
        }
        t.Sent();
    });

    // As large as a map: all of the screen above the bar.
    private sealed class Large(EnbOwnDesk desk, double height) : EnbOwnWindow(desk)
    {
        public readonly List<string> Heard = [];
        public override string Name => "Large";
        protected override void Build()
        {
            Bounds = new(0, 0, Desk.Size.Width, height);
            Place(Body, 0, Bounds);
            Place(1, 0, Bounds);
        }

        protected override void Down(int part, int index, bool right) => Heard.Add("down");
        protected override void Click(int part, int index, bool right) => Heard.Add("click");
        protected override void Hovers(int part, int index) => Heard.Add("under the mouse");
    }

    /// <summary>The menu that the action bar opens lies over every window, also over one that came to the front last, and has its own mouse.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheAbilitiesOverAnOpenWindowTakeTheirOwnClicks() => With(t =>
    {
        Fill(t);
        t.Update();
        var large = new Large(t.Desk, t.Middle(2).Y - 25);
        Assert.True(large.Open());
        t.Update();
        for (int round = 0; round < 2; round++)
        {
            // It is the one in front.
            t.Point(new(5, 5));
            t.Press(1);
            t.Press(1, true);
            Assert.Contains("click", large.Heard);
            t.Point(t.Middle(2));
            t.Press(2);
            t.Press(2, true);
            t.Update();
            var menu = t.Desk.Abilities;
            Assert.True(menu.IsOpen && menu.Abilities.Count > 1);
            large.Heard.Clear();
            int before = ((EnbSkillRender)t.Slot(2)!.Render64!).Ability34, row = menu.Abilities.ToList().FindIndex(a => a != before), other = menu.Abilities[row];
            var at = menu.Hits.First(h => h.Index == row).Bounds.Center;
            Assert.True(large.Bounds.Contains(at), $"{at} {large.Bounds}");
            t.Point(at);
            Assert.Equal((EnbOwnAbilities.Row, row), menu.Hover);
            t.Press(1);
            t.Press(1, true);
            Assert.Equal((other, false, true), (((EnbSkillRender)t.Slot(2)!.Render64!).Ability34, menu.IsOpen, large.IsOpen));
            Assert.DoesNotContain("down", large.Heard);
            Assert.DoesNotContain("click", large.Heard);
        }

        large.Close();
        t.Sent();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AShortcutIsDraggedToAnotherPlaceOrOut() => With(t =>
    {
        Fill(t);
        t.Update();
        var pointer = (EnbItemsTestWorld.Pointer)t.World.Mouse!;
        ((EnbSkillRender)t.Slot(2)!.Render64!).SetAbility(EnbSkillAbilities.OfSkill(Skills[0]).Abilities[0].Id10, true);
        void Pictures()
        {
            t.Point(new(200, 200));
            var expected = new List<EnbTextureClass?>();
            for (int i = 0; i < 12; i++)
            {
                if (t.Slot(i) is not { } gadget) continue;
                var icon = gadget.Render64 is EnbSkillRender skill ? EnbSkillNames.GetIcon(skill.Slot20) : t.World.FindItem((uint)((EnbInventoryData)gadget.GetData()!).Items54.GetItemId(gadget.GetSlot()))!.GetIconTexture();
                icon!.ReleaseRef();
                expected.Add(icon);
            }
            Assert.Equal(expected, t.Bar.Elements.OfType<EnbOwnIcon>().Select(e => e.Texture));
        }
        Pictures();
        foreach (var (from, to) in new (int, int?)[] { (0, 3), (3, 8), (8, 0), (2, 5), (5, 5), (9, 1), (11, 10), (7, 6), (6, null), (5, null) })
        {
            string[] before = t.All.Split(' ');
            t.Heard.Clear();
            t.S.Sounds.Clear();
            var at = t.Middle(from);
            t.Point(at);
            t.Press(1);
            t.Point(new(at.X + 1.5, at.Y + 2));
            Assert.False(t.Desk.DraggedShortcut.IsOpen);
            t.Point(new(at.X + 3, at.Y + 3));
            NextFixed.Is(t.Desk.DraggedShortcut.IsOpen && pointer.Hidden);
            t.Compare($"{from} on its way", 0);
            var target = to is { } place ? t.Middle(place) : new EnbUiPoint(t.Desk.Size.Width / 2, 30);
            t.Point(target);
            t.Compare($"{from} over {to}", 0);
            var here = Assert.Single(t.Desk.DraggedShortcut.Elements.OfType<EnbOwnIcon>()).Bounds;
            NextFixed.Is(here.X, here.Y, here.Width, here.Height);
            int written = t.S.Disk.Written;
            t.Press(1, true);
            Assert.False(t.Desk.DraggedShortcut.IsOpen || pointer.Hidden);
            string moved = before[from];
            before[from] = "-";
            if (to is { } into) before[into] = moved;
            Assert.Equal(string.Join(" ", before), t.All);
            Assert.Equal(written + 1, t.S.Disk.Written);
            NextFixed.Is(t.Heard.ToArray(), t.S.Sounds.Count(static s => s == "shortcut_created_sn_1.wav"));
            Assert.Equal("", t.Sent());
            t.Compare($"{from} at {to}");
            Pictures();
        }
        // As the file has them, they come again.
        string all = t.All;
        foreach (var window in new EnbSlotWindow[] { t.Ship, t.Hold, t.Skills }) window.SetView(null, false);
        Assert.Equal(string.Join(" ", Enumerable.Repeat("-", 12)), t.All);
        foreach (var window in new EnbSlotWindow[] { t.Ship, t.Hold, t.Skills })
        {
            window.SetView(t.S.View, false);
            window.Data98!.Refresh();
        }
        Assert.Equal(all, t.All);
        // An empty place is not dragged, the right button drags nothing, and what is not there any more is not moved.
        int free = Array.IndexOf(all.Split(' '), "-"), full = Array.FindIndex(all.Split(' '), s => s[0] == 'e');
        foreach (var (place, button) in new[] { (free, (ushort)1), (full, (ushort)2) })
        {
            t.Point(t.Middle(place));
            t.Press(button);
            t.Point(new(200, 200));
            Assert.False(t.Desk.DraggedShortcut.IsOpen);
            t.Press(button, true);
        }
        Assert.Equal(all, t.All);
        t.Point(t.Middle(full));
        t.Press(1);
        t.Point(new(200, 200));
        Assert.True(t.Desk.DraggedShortcut.IsOpen);
        t.S.Bars.BarsAC[full % 6 / 3].Set(null, full % 3, full / 6, false);
        t.Press(1, true);
        Assert.Equal("-", t.All.Split(' ')[full]);
        // Closed with one at the mouse: that has its picture again.
        int skill = Array.FindIndex(t.All.Split(' '), s => s[0] is 's' or 'c' or 'e');
        t.Point(t.Middle(skill));
        t.Press(1);
        t.Point(new(200, 200));
        Assert.True(pointer.Hidden);
        t.Bar.Close();
        Assert.False(t.Desk.DraggedShortcut.IsOpen || pointer.Hidden);
        t.Bar.Open();
        t.Press(1, true);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AnItemOfTheHoldOrTheShipBecomesAShortcut() => With(t =>
    {
        Fill(t);
        t.Update();
        // The place that is lit while the item is over it: only where the client makes a shortcut of it.
        Assert.Equal((EnbOwnActionBar.Shortcut, 3), t.Bar.ShortcutPlace(t.Ship, 2, t.Middle(3)));
        Assert.Null(t.Bar.ShortcutPlace(t.Ship, 2, new(5, 5)));
        Assert.Null(t.Bar.ShortcutPlace(t.Ship, -1, t.Middle(3)));
        Assert.True(((EnbOwnWindow)t.Bar).TakeShortcut(t.Ship, 2, null, t.Middle(3)));
        Assert.True(t.Bar.TakeShortcut(t.Hold, 3, null, t.Middle(10)));
        Assert.True(t.Bar.TakeShortcut(t.Skills, Skills[0], (EnbSkillRender)t.Slot(2)!.Render64!, t.Middle(8)));
        string[] now = t.All.Split(' ');
        Assert.Equal(("e2", "c3", now[2]), (now[3], now[10], now[8]));
        Assert.Equal((0, 0), (t.S.Bars.BarsAC[0].Group4C, t.S.Bars.BarsAC[1].Group4C)); // no other bank is shown
        Assert.False(t.Bar.TakeShortcut(t.Ship, 2, null, new(5, 5)));
        t.Compare("with them");
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ItStandsWhereThePlayerHasIt() => With(t =>
    {
        Fill(t);
        string folder = Path.Combine(Path.GetTempPath(), "enbnext-bar-" + Guid.NewGuid().ToString("N"));
        var layout = new EnbUiLayoutProfiles(Path.Combine(folder, "layouts.json"));
        bool rail = EnbModernMeasures.EdgeRailHidden;
        try
        {
            layout.SetContext(false, t.Desk.Size);
            layout.Begin();
            layout.Create("Mine", false);
            Assert.True(layout.Save(), layout.Error);
            t.Desk.Layout = layout;
            foreach (string option in new[] { EnbOwnHud.OneRow, EnbOwnHud.TwoRows })
            {
                layout.Begin();
                layout.SetOption(option, true);
                Assert.True(layout.Save(), layout.Error);
                t.Compare(option);
                layout.Begin();
                layout.SetOption(option, false);
                Assert.True(layout.Save(), layout.Error);
            }
            EnbModernMeasures.EdgeRailHidden = !rail;
            t.Compare("the other rail");
        }
        finally
        {
            EnbModernMeasures.EdgeRailHidden = rail;
            Directory.Delete(folder, true);
        }
        // In a station there is none.
        t.World.View1350 = (EnbStationView)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(EnbStationView));
        t.Station = true;
        t.Compare("in a station");
        Assert.Empty(t.Bar.Elements);
        t.World.View1350 = t.S.View;
        t.Station = false;
        t.Compare("outside");
        // Hears of what is used, by the mouse and by a key.
        t.Bar.Gave = new(_ => 0);
        t.Point(t.Middle(2));
        t.Press(1);
        t.Press(1, true);
        int ability = ((EnbSkillRender)t.Slot(2)!.Render64!).Ability34;
        var used = typeof(EnbOwnBuffGivers).GetField("_ability", Own)!;
        Assert.Equal((ability, (long)t.World.Now), ((int, long))used.GetValue(t.Bar.Gave)!);
        used.SetValue(t.Bar.Gave, null);
        var bar = t.S.Bars.BarsAC[0];
        bar.OnAction(bar.PressNumber50 + 2);
        Assert.Null(used.GetValue(t.Bar.Gave));
        bar.OnAction(bar.ReleaseNumber54 + 2);
        Assert.NotNull(used.GetValue(t.Bar.Gave));
        // Frames without a change make nothing, with the mouse on a place, and with a ring that turns.
        Aim(t, 300);
        EnbItemsTestWorld.Set(&Gun(t, 0)->TargetRange, 1000f);
        t.Update();
        t.Point(t.Middle(0));
        t.World.Known();
        t.World.Tree->Property.Vt->NormalizeUpdatedState(&t.World.Tree->Property);
        void Frame()
        {
            t.S.Rig.Pass(20);
            t.Desk.Step();
            EnbOwnInterface.Draw(null!);
        }
        for (int i = 0; i < 900; i++) Frame();
        EnbAllocations.None(300, Frame);
        NextModernChatTests.NoFault();
        uint heap = 0;
        for (int i = 0; i < 100; i++)
        {
            t.Bar.Close();
            Assert.True(t.Bar.Open());
            Frame();
            Assert.NotEmpty(t.Bar.Elements);
            if (i == 5) heap = EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;
        }
        Assert.Equal(heap, EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal);
        Assert.All(t.S.Bars.BarsAC, b => Assert.NotNull(b.Used));
        t.Bar.Close();
        Assert.All(t.S.Bars.BarsAC, b => Assert.Null(b.Used));
    });
}
