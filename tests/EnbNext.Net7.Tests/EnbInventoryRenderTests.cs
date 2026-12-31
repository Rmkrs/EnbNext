using System.Numerics;
using System.Text;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>What draws an item in a slot (inv_render.cpp, inv_manu_render.cpp), with the installed models and basset.ini.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbInventoryRenderTests : IDisposable
{
    private static readonly List<string> s_sounds = [];
    private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _soundsBefore = EnbRslSoundSystem.LoadAudioResource;

    public EnbInventoryRenderTests()
    {
        s_sounds.Clear();
        EnbRslSoundSystem.LoadAudioResource = static (name, kind) =>
        {
            s_sounds.Add(EnbRslSoundSystem.Text(name) + " " + kind);
            return null;
        };
    }

    public void Dispose() => EnbRslSoundSystem.LoadAudioResource = _soundsBefore;

    private sealed class Placed(EnbItemsTestWorld world, byte type) : EnbClientGameObject(world.World, type, 9)
    {
        public override float GetDistanceRadius() => 100f;
        public override Vector3 GetPosition() => new(3000f, 0f, 0f);
    }

    private static uint Used => EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;

    private static void With(Action<Rig, EnbItemsTestWorld> body) => Rig.With(rig =>
    {
        EnbItemsTestWorld.ForgetBasset();
        var world = new EnbItemsTestWorld();
        rig.Said.Clear();
        world.Ship = world.NewShip();
        body(rig, world);
        rig.Said.Clear();
        world.Dispose();
    });

    private static T Make<T>(EnbInventoryData data, T render) where T : EnbSlotRenderBase
    {
        Assert.True(render.Init(data, null));
        data.Step();
        return render;
    }

    // A model of parts keeps none of its own.
    private static int LevelOf(EnbRenderObjClass robj)
    {
        if (robj.GetNumSubObjects() == 0) return robj.GetStaticSortLevel();
        var part = robj.GetSubObject(0)!;
        int level = part.GetStaticSortLevel();
        part.ReleaseRef();
        return level;
    }

    private static bool Has(EnbSlotRenderBase render, EnbRenderObjClass? part) => part!.GetContainer() == render.Container18;
    private static string? TextureOf(EnbRenderObjClass? robj) => EnbRenderObjFunctions.GetTexture(robj, 0)?.Name.ToString().ToLowerInvariant();

    private static (string Key, string Text) Tooltip(EnbSlotRenderBase render)
    {
        EnbHeapString text = default;
        fixed (byte* old = "of before\0"u8) text.Construct(old);
        byte* key = render.GetTooltip(ref text);
        string s = text.ToString();
        text.Destruct();
        return (key == null ? "" : Encoding.Latin1.GetString(EnbGadget.TextOf(key)), s);
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void EveryIconOfTheInstalledItemsHasASizeAndAPicture() => With((rig, world) =>
    {
        var ini = new EnbIniClass();
        ini.LoadFile(rig.Files, "basset.ini");
        var slot = rig.Assets.CreateRenderObj("InvItem")!;
        Assert.True(slot.GetNumSubObjects() > 0);
        slot.ReleaseRef();
        int icons = 0;
        rig.Said.Clear();
        for (int i = 0; i < 6000; i++)
        {
            if (ini.FindEntry(Encoding.ASCII.GetBytes("BASE-" + i), "Icon"u8) is null) continue;
            var item = world.AddItem((uint)i, 0, i);
            var texture = item.GetIconTexture();
            Assert.NotNull(texture);
            texture.ReleaseRef();
            var size = item.Icon10!.GetBoundingBox().Extent;
            Assert.True(size.X > 0f && size.Y > 0f && size.X <= 128f && size.Y <= 128f, i + " " + size);
            icons++;
        }
        Assert.Equal(1010, icons);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AnItemShowsItsLevelItsNumberAndItsIcon() => With((rig, world) =>
    {
        var item = world.AddItem(70, 0xB, world.Icon1, "Shield Booster", 7);
        world.AddItem(71, 0xB, world.Icon1, "One", 0);
        EnbItemsTestWorld.Set(&world.Cargo(0)->ItemTemplateID, 70);
        EnbItemsTestWorld.Set(&world.Cargo(0)->StackCount, 25);
        EnbItemsTestWorld.Set(&world.Cargo(1)->ItemTemplateID, 71);
        EnbItemsTestWorld.Set(&world.Cargo(1)->StackCount, 1);
        EnbItemsTestWorld.Set(&world.Cargo(2)->ItemTemplateID, -1);
        var data = new EnbInventoryData(EnbInventoryKind.Cargo, world);
        var render = Make(data, new EnbInventoryRender());
        Assert.Empty(rig.Said);
        render.SetSlot(0);
        Assert.Equal((true, true, false, "VII", "25"), (Has(render, render.Level2C), Has(render, render.Count30), Has(render, render.CannotUse40), Rig.TextOf(render.Level2C!), Rig.TextOf(render.Count30!)));
        var icon = item.GetIconTexture()!;
        Assert.Same(icon, EnbRenderObjFunctions.GetTexture(render.Mesh0C, 0));
        icon.ReleaseRef();
        Assert.Equal(render.Mesh0C!.GetStaticSortLevel() - 1, render.Level2C!.GetStaticSortLevel());

        // Level 0 and a single one: neither is shown. An empty slot, and none.
        render.SetSlot(1);
        Assert.Equal((false, false), (Has(render, render.Level2C), Has(render, render.Count30)));
        render.SetSlot(0);
        Assert.True(Has(render, render.Level2C) && Has(render, render.Count30));
        render.SetSlot(2);
        Assert.Equal((false, false, false), (Has(render, render.Level2C), Has(render, render.Count30), Has(render, render.Ring10)));
        Assert.Same(render.Blank24, EnbRenderObjFunctions.GetTexture(render.Mesh0C, 0));
        render.SetSlot(0);
        render.SetSlot(-1);
        Assert.Equal((false, false, "item_dark.tga"), (Has(render, render.Level2C), Has(render, render.Count30), TextureOf(render.Mesh0C)));

        // Another number is shown when it came with an update, and only then.
        render.SetSlot(0);
        world.Known();
        world.Cargo(0)->StackCount.Value = 30;
        render.Step(false);
        Assert.Equal("25", Rig.TextOf(render.Count30!));
        EnbItemsTestWorld.Set(&world.Cargo(0)->StackCount, 31);
        render.Step(false);
        Assert.Equal("31", Rig.TextOf(render.Count30!));
        world.Known();
        EnbItemsTestWorld.Set(&world.Cargo(0)->ItemTemplateID, 71);
        render.Step(false);
        Assert.False(Has(render, render.Level2C));

        // The order of drawing.
        render.Slot30(6);
        Assert.Equal((5, 5, 5, 5), (render.Mesh0C.GetStaticSortLevel(), render.Level2C.GetStaticSortLevel(), render.Count30!.GetStaticSortLevel(), LevelOf(render.CannotUse40!)));
        render.Slot30(0);
        Assert.Equal((0, 0), (render.Level2C.GetStaticSortLevel(), render.Count30.GetStaticSortLevel()));
        Assert.Empty(rig.Said);

        // Made without a level; without a list, and with one of something else.
        var plain = Make(data, new EnbInventoryRender(false));
        plain.SetSlot(0);
        Assert.Equal((null, "31"), (plain.Level2C, Rig.TextOf(plain.Count30!)));
        plain.ReleaseRef();
        var none = new EnbInventoryRender();
        Assert.False(none.Init(null, null));
        none.Step(true);
        Assert.Contains("348", rig.Said);
        none.ReleaseRef();
        rig.Said.Clear();
        var lost = new EnbInventoryData(EnbInventoryKind.Cargo, null);
        none = Make(lost, new EnbInventoryRender());
        none.Step(true);
        Assert.Equal(["182"], rig.Said);
        none.ReleaseRef();
        lost.ReleaseRef();
        render.ReleaseRef();
        data.ReleaseRef();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatThePlayerCannotUseIsMarkedAndAmmunitionStandsForItsWeapon() => With((rig, world) =>
    {
        var launcher = world.AddItem(70, 0xF, world.Icon1, "Launcher", 3);
        EnbItemInfo.ApplyDelta(launcher.Info5C, "3:1"u8); // not for warriors
        world.AddPlayer();
        var rockets = world.AddItem(71, 0xA, world.Icon2, "Rockets", 5);
        EnbItemsTestWorld.Set(&world.Equipped(3)->Item.ItemTemplateID, 70);
        EnbItemsTestWorld.Set(&world.Equipped(3)->Item.StackCount, 1);
        EnbItemsTestWorld.InventoryOf(world.Ship!)->Mounts.Property.State = 1;
        var data = new EnbInventoryData(EnbInventoryKind.Equipped, world);
        var render = Make(data, new EnbInventoryRender());
        render.SetSlot(3);
        Assert.Equal((true, false), (Has(render, render.CannotUse40), Has(render, render.Count30)));
        world.Known();
        // He is a tradesman now; that alone shows nothing anew.
        world.Rpg->Profession.Value = (EnbPlayerProfession)1;
        for (int i = 0; i < 5; i++) render.Step(false);
        Assert.True(Has(render, render.CannotUse40));
        EnbItemsTestWorld.Set(&world.Ammo(3)->ItemTemplateID, 71);
        EnbItemsTestWorld.Set(&world.Ammo(3)->StackCount, 400);
        render.Step(false);
        Assert.Equal((false, "400", "III"), (Has(render, render.CannotUse40), Rig.TextOf(render.Count30!), Rig.TextOf(render.Level2C!)));
        var icon = rockets.GetIconTexture()!;
        Assert.Same(icon, EnbRenderObjFunctions.GetTexture(render.Mesh0C, 0));
        icon.ReleaseRef();
        world.Known();
        EnbItemsTestWorld.Set(&world.Ammo(3)->StackCount, 399);
        render.Step(false);
        Assert.Equal("399", Rig.TextOf(render.Count30!));
        world.Known();
        EnbItemsTestWorld.Set(&world.Ammo(3)->ItemTemplateID, -1);
        render.Step(false);
        Assert.NotSame(icon, EnbRenderObjFunctions.GetTexture(render.Mesh0C, 0));
        Assert.False(Has(render, render.Count30));
        Assert.Empty(rig.Said);
        render.ReleaseRef();
        data.ReleaseRef();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void EachKindOfItemHasItsRingAndIsMaskedWhenTheWindowShowsAnother() => With((rig, world) =>
    {
        (int Type, int Flags, int Category, int Sub, string? Ring, string Kind)[] all =
        [
            (2, 0, 1, 2, "icon_grey.tga", "Shields"), (6, 0, 1, 2, "icon_grey.tga", "Engines"), (7, 0, 1, 2, "icon_grey.tga", "Reactors"), (0xA, 0, 1, 2, "icon_red.tga", "Ammo"), (0xB, 0, 1, 2, "icon_grey.tga", "Devices"),
            (0xD, 0x88, 1, 2, "icon_green.tga", "Trade Goods"), (0xD, 0x80, 0x50, 2, "icon_yellow.tga", "Resources"), (0xD, 0x80, -1, -1, "icon_yellow.tga", "Resources"), (0xD, 0x80, -1, 2, "icon_brown.tga", "Components"),
            (0xD, 0x80, 0x51, 2, "icon_brown.tga", "Components"), (0xD, 0, 0x50, 2, "icon_brown.tga", "Components"), (0xE, 0, 1, 2, "icon_red.tga", "Beams"), (0xF, 0, 1, 2, "icon_red.tga", "Missile Launchers"),
            (0x10, 0, 1, 2, "icon_red.tga", "Projectile Launchers"), (0x12, 0, 1, 2, "icon_blue.tga", "Overrides"), (0, 0, 1, 2, null, "All"), (1, 0, 1, 2, null, "All"), (0x11, 0, 1, 2, null, "All"), (0x13, 0, 1, 2, null, "All"),
        ];
        var data = new EnbInventoryData(EnbInventoryKind.Cargo, world);
        var render = Make(data, new EnbInventoryRender());
        for (int i = 0; i < all.Length; i++)
        {
            var (type, flags, category, sub, ring, kind) = all[i];
            world.AddItem((uint)(100 + i), type, world.Icon1, "x", 1, 1, flags, category, sub);
            EnbItemsTestWorld.Set(&world.Cargo(i)->ItemTemplateID, 100 + i);
            foreach (string shown in (string[])["All", kind, "Turrets"])
            {
                fixed (byte* p = Encoding.ASCII.GetBytes(shown + "\0")) render.Kind44.Assign(p);
                render.SetSlot(i);
                Assert.Equal((i, shown, ring), (i, shown, Has(render, render.Ring10) ? TextureOf(render.Ring10) : null));
                Assert.Equal((i, shown, ring is not null && shown == "Turrets"), (i, shown, Has(render, render.Mask14)));
            }
        }
        render.SetSlot(-1);
        Assert.Equal((false, false), (Has(render, render.Ring10), Has(render, render.Mask14)));
        Assert.Empty(rig.Said);
        render.ReleaseRef();
        data.ReleaseRef();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheTooltipOfAnItemAndOfAnEmptySlot() => With((rig, world) =>
    {
        world.AddItem(70, 0xB, world.Icon1, "Coolant");
        world.AddItem(71, 0xD, world.Icon1, "Ore");
        var slot = world.Equipped(3);
        EnbItemsTestWorld.Set(&slot->Item.ItemTemplateID, 70);
        EnbItemsTestWorld.Set(&slot->Item.Structure, 0.504f);
        EnbItemsTestWorld.Set(&slot->Item.Quality, 1.256f);
        slot->Item.Price.Value = ulong.MaxValue;
        slot->Item.AveCost.Value = 12.34f;
        for (int i = 0; i < 20; i++) if (i != 3) EnbItemsTestWorld.Set(&world.Equipped(i)->Item.ItemTemplateID, -1);
        EnbItemsTestWorld.Set(&world.Equipped(12)->Item.ItemTemplateID, -2);
        int[] mounts = [4, 0x40, 0x80, 0, 2, 0x20, 0x4000, 0x8000, 0x10000, 1, 8, 0x800, 0x20000, 0x100, -1];
        for (int i = 0; i < mounts.Length; i++) EnbItemsTestWorld.Set((EnbAuxDataValue<EnbShipMount>*)EnbItemsTestWorld.InventoryOf(world.Ship!)->Mounts.Begin[i + 4], new EnbShipMount { Value0 = mounts[i] });
        EnbItemsTestWorld.InventoryOf(world.Ship!)->Mounts.Property.State = 1;
        var data = new EnbInventoryData(EnbInventoryKind.Equipped, world);
        var render = Make(data, new EnbInventoryRender());
        render.SetSlot(3);
        Assert.Equal(("NORMAL_SLOT", "Coolant\nStructure 50%\nQuality 126%\n"), Tooltip(render));
        slot->Item.Price.Value = 1234567;
        slot->Item.Price.Property.State = 1;
        Assert.Equal("Coolant\nStructure 50%\nQuality 126%\nPrice 1,234,567\n", Tooltip(render).Text);
        slot->Item.Structure.Value = -1f;
        slot->Item.Price.Value = 0;
        Assert.Equal("Coolant\n", Tooltip(render).Text);
        EnbItemsTestWorld.Set(&slot->Item.ItemTemplateID, 71);
        Assert.Equal("Ore\nAvg. Cost 12.3\n", Tooltip(render).Text);
        slot->Item.AveCost.Value = 0f;
        Assert.Equal("Ore\n", Tooltip(render).Text);
        // Numbers without sense.
        slot->Item.Structure.Value = 1e30f;
        slot->Item.Quality.Value = float.NaN;
        slot->Item.AveCost.Value = float.MaxValue;
        slot->Item.Price.Value = 0x8000000000000000;
        Assert.Contains("Price -9223372036854775808\n", Tooltip(render).Text);

        string[] texts = ["Shields", "Engine", "Reactor", "Unused", "Weapon", "Weapon", "Weapon", "Weapon", "Weapon", "Device", "Device", "Device", "Device", "Empty", "Empty"];
        for (int i = 0; i < mounts.Length; i++)
        {
            render.SetSlot(i + 4);
            Assert.Equal((i, ("NORMAL_SLOT", texts[i] + " Slot\n")), (i, Tooltip(render)));
        }
        Assert.Empty(rig.Said);
        render.ReleaseRef();
        data.ReleaseRef();
    });

    [Fact]
    public void ALargeNumberHasCommas()
    {
        string Of(long number, bool commas = true)
        {
            Span<byte> into = stackalloc byte[EnbNumberText.Size];
            into.Fill(0x7F);
            int length = EnbNumberText.Write(number, commas, into);
            Assert.Equal(0, into[length]);
            return Encoding.ASCII.GetString(into[..length]);
        }
        Assert.Equal(["0", "999", "1,000", "12,345", "123,456", "1,234,567", "9,223,372,036,854,775,807"], ((long[])[0, 999, 1000, 12345, 123456, 1234567, long.MaxValue]).Select(n => Of(n)));
        Assert.Equal(("-1234", "1234567"), (Of(-1234), Of(1234567, false)));
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void AnItemOfTheHoldStandsForAllItsSlots() => With((rig, world) =>
    {
        world.AddItem(70, 0xA, world.Icon1, "Rounds", 2);
        world.AddItem(71, 0xA, world.Icon1, "Others", 2);
        for (int i = 0; i < 6; i++)
        {
            EnbItemsTestWorld.Set(&world.Cargo(i)->ItemTemplateID, i == 2 ? 71 : 70);
            EnbItemsTestWorld.Set(&world.Cargo(i)->StackCount, 10 + i);
        }
        var data = new EnbInventoryData(EnbInventoryKind.Cargo, world);
        var render = Make(data, new EnbInventoryTotalRender());
        // Before it has an item it looks at nothing.
        render.Step(true);
        Assert.Equal((-1, 0, -1), (render.Item5C, render.Total58, render.Slot20));
        render.SetSlot(1);
        Assert.Equal((70, 10 + 11 + 13 + 14 + 15, 5, "63"), (render.Item5C, render.Total58, render.Slot20, Rig.TextOf(render.Count30!)));
        world.Known();
        world.Cargo(0)->StackCount.Value = 1;
        render.Step(false);
        Assert.Equal(63, render.Total58);
        EnbItemsTestWorld.Set(&world.Cargo(5)->ItemTemplateID, -1);
        render.Step(false);
        Assert.Equal((39, 4, "39"), (render.Total58, render.Slot20, Rig.TextOf(render.Count30!)));
        // One is left, then none: the slot is none, and the item is remembered until there is some again.
        foreach (int i in (int[])[0, 1, 3]) EnbItemsTestWorld.Set(&world.Cargo(i)->ItemTemplateID, -1);
        EnbItemsTestWorld.Set(&world.Cargo(4)->StackCount, 1);
        render.Step(false);
        Assert.Equal((1, 4, false), (render.Total58, render.Slot20, Has(render, render.Count30)));
        EnbItemsTestWorld.Set(&world.Cargo(4)->ItemTemplateID, -1);
        render.Step(false);
        Assert.Equal((0, -1, 70, "item_dark.tga"), (render.Total58, render.Slot20, render.Item5C, TextureOf(render.Mesh0C)));
        EnbItemsTestWorld.Set(&world.Cargo(2)->ItemTemplateID, 70);
        render.Step(false);
        Assert.Equal((12, 2, "12"), (render.Total58, render.Slot20, Rig.TextOf(render.Count30!)));
        Assert.Empty(rig.Said);
        render.ReleaseRef();
        data.ReleaseRef();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AWeaponInTheCockpitShowsItsState() => With((rig, world) =>
    {
        world.AddItem(70, 0xE, world.Icon1, "Beam", 2);
        world.AddItem(71, 0xB, world.Icon1, "Device", 2);
        world.AddItem(72, 0xD, world.Icon1, "Ore", 2);
        world.AddItem(73, 0, world.Icon1, "Ability", 2);
        world.AddItem(74, 2, world.Icon1, "Shield", 2);
        EnbItemsTestWorld.InventoryOf(world.Ship!)->Mounts.Property.State = 1;
        for (int i = 0; i < 5; i++) EnbItemsTestWorld.Set(&world.Equipped(i)->Item.ItemTemplateID, 70 + i);
        EnbItemsTestWorld.Set(&world.Equipped(5)->Item.ItemTemplateID, -1);
        world.Now = 5000;
        var data = new EnbInventoryData(EnbInventoryKind.Equipped, world);
        var render = Make(data, new EnbInventoryActionRender());
        Assert.Empty(rig.Said);
        Assert.Null(render.Level2C);
        (bool On, bool NoAmmo, bool Dark, bool Wrong, bool Timer) Shown() => (Has(render, render.On58), Has(render, render.NoAmmo5C), Has(render, render.Dark60), Has(render, render.Wrong64), Has(render, render.Timer68));
        render.SetSlot(0);
        var weapon = world.Equipped(0);
        Assert.Equal((false, false, false, false, false), Shown());
        Assert.Empty(s_sounds);

        // Switched on: heard once, until it is pressed again.
        void State(uint state)
        {
            EnbItemsTestWorld.Set(&world.Equipped(0)->ItemState, (EnbItemState)state);
            render.Step(false);
            world.Known();
        }
        State(1);
        Assert.Equal((true, false, false, false, false), Shown());
        State(0);
        Assert.Equal(["shortcut_activate_weapon.wav 2"], s_sounds);
        render.OnPress();
        render.Step(true);
        State(1);
        State(8);
        Assert.Equal(["shortcut_activate_weapon.wav 2", "shortcut_activate_weapon.wav 2"], s_sounds);
        Assert.Equal((false, true, false, false, false), Shown());
        render.OnPress();
        State(2);
        Assert.Equal((false, false, false, true, false), Shown());
        foreach (uint state in (uint[])[0x80, 0x200, 0x400])
        {
            State(state);
            Assert.Equal((false, false, true, false, false), Shown());
        }
        State(1);
        render.OnPress();
        State(0);
        Assert.Equal(["shortcut_activate_weapon.wav 2", "shortcut_deactivate_weapon.wav 2"], s_sounds[2..]);
        s_sounds.Clear();

        // Not ready yet.
        weapon->ReadyTime.Value = 5001;
        render.Step(false);
        Assert.Equal((1L, (false, false, false, false, true)), (render.Ready78, Shown()));
        world.Now = 5001;
        render.Step(false);
        Assert.Equal((0L, (false, false, false, false, false)), (render.Ready78, Shown()));
        weapon->ReadyTime.Value = -5;
        render.Step(false);
        Assert.Equal(0L, render.Ready78);

        // How far the target is, and the ring of the range.
        EnbItemsTestWorld.Set(&weapon->TargetRange, 4000f);
        world.Target = new Placed(world, 0);
        world.Player = world.Ship;
        float far = EnbClientDistance.BetweenSurfaces(world.Target, world.Ship);
        Assert.True(far is > 0f and <= 3000f);
        render.Step(false);
        Assert.Equal((far, 4000f, 15), (render.Distance74, render.Range70, render.Gauge6C!.Picture08));
        Assert.Equal(["weapon_range_green_1.wav 1"], s_sounds);
        State(0x800);
        Assert.Equal(14, render.Gauge6C.Picture08);
        State(0x10);
        Assert.True(render.Gauge6C.Ring00!.IsHidden());
        world.Player = null;
        State(0);
        Assert.Equal(-1f, render.Distance74);
        world.Player = world.Ship;
        s_sounds.Clear();
        world.Target.Destroy();
        rig.Said.RemoveAll(line => line == "635"); // a ship without bones
        world.Target = new Placed(world, 1); // a player: the range is not told
        render.SetSlot(0);
        render.Step(false);
        Assert.True(render.Distance74 > 0f);
        Assert.Empty(s_sounds);

        // A device: usable by what is said of its use.
        render.SetSlot(1);
        var device = world.Equipped(1);
        Assert.Equal((false, false, true, false, false), Shown()); // of no use: neither usable nor told why
        EnbItemsTestWorld.Set(&device->Effects.Usage, (EnbAbilityUsage)4);
        EnbItemsTestWorld.Set(&device->Effects.Targets, (EnbAbilityTargets)0x44);
        EnbItemsTestWorld.Set(&device->Effects.Range, 700f);
        EnbItemsTestWorld.Set(&device->Effects.Validity, (EnbAbilityValidity)0x10);
        render.Step(false);
        Assert.Equal((700f, 0x10u, (false, false, true, true, false)), (render.Range70, render.Validity84, Shown()));
        Assert.True(render.Gauge6C.Ring00.IsHidden());
        world.Known();
        device->Effects.Validity.Value = 0;
        render.Step(false);
        Assert.Equal((false, false, false, false, false), Shown());
        Assert.False(render.Gauge6C.Ring00.IsHidden());
        device->ReadyTime.Value = 9000;
        render.Step(false);
        Assert.Equal((false, false, true, false, true), Shown());
        device->ReadyTime.Value = 0;
        render.Step(false);
        device->Effects.Targets.Value = (EnbAbilityTargets)0x40;
        render.Step(false);
        Assert.True(render.Gauge6C.Ring00.IsHidden());

        // An ability has sounds of its own, a shield none, goods are no such thing.
        s_sounds.Clear();
        foreach (var (slot, sounds) in ((int, string[])[])[(3, ["shortcut_activate_ability_sn_1.wav 2", "shortcut_deactivate_ability.wav 2"]), (4, [])])
        {
            render.SetSlot(slot);
            foreach (uint state in (uint[])[1, 0])
            {
                render.OnPress();
                EnbItemsTestWorld.Set(&world.Equipped(slot)->ItemState, (EnbItemState)state);
                render.Step(false);
                Assert.False(render.Sounds88);
            }
            Assert.Equal(sounds, s_sounds);
            s_sounds.Clear();
        }
        Assert.Empty(rig.Said);
        render.SetSlot(2);
        Assert.Equal(["733"], rig.Said);
        rig.Said.Clear();

        // An empty slot, and none: nothing on it.
        EnbItemsTestWorld.Set(&world.Equipped(0)->ItemState, (EnbItemState)0xB);
        render.SetSlot(5);
        Assert.Empty(rig.Said);
        render.SetSlot(0);
        Assert.Equal((true, true, false, true, false), Shown());
        render.SetSlot(-1);
        Assert.Equal((false, false, false, false, false), Shown());
        render.Step(false);
        Assert.Empty(rig.Said);
        render.ReleaseRef();
        data.ReleaseRef();
        world.Player = null;
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatIsShownComesAndGoesWithItsReason() => With((rig, world) =>
    {
        int[] types = [0xE, 0xB, 0xE, 1, 5, 0x11, 0xC, 8, 6, 7];
        EnbItemsTestWorld.InventoryOf(world.Ship!)->Mounts.Property.State = 1;
        for (int i = 0; i < types.Length; i++)
        {
            world.AddItem((uint)(70 + i), types[i], world.Icon1, "x", 2);
            EnbItemsTestWorld.Set(&world.Equipped(i)->Item.ItemTemplateID, 70 + i);
            EnbItemsTestWorld.Set(&world.Equipped(i)->Item.StackCount, 3);
            EnbItemsTestWorld.Set(&world.Equipped(i)->TargetRange, 4000f);
            EnbItemsTestWorld.Set(&world.Equipped(i)->Effects.Range, 300f);
            EnbItemsTestWorld.Set(&world.Equipped(i)->Effects.Usage, (EnbAbilityUsage)1);
            EnbItemsTestWorld.Set(&world.Equipped(i)->Effects.Targets, (EnbAbilityTargets)0x40);
            EnbItemsTestWorld.Set(&world.Equipped(i)->Effects.Validity, (EnbAbilityValidity)0);
        }
        world.Now = 5000;
        var data = new EnbInventoryData(EnbInventoryKind.Equipped, world);
        var render = Make(data, new EnbInventoryActionRender());

        // Weapons and devices, each with its range.
        for (int i = 0; i < types.Length; i++)
        {
            render.Range70 = -1f;
            render.SetSlot(i);
            bool weapon = types[i] is 0xE or 1 or 5 or 0x11;
            Assert.Equal((types[i], weapon ? 4000f : 300f, false), (types[i], render.Range70, Has(render, render.Dark60)));
        }
        Assert.Empty(rig.Said);

        // The last one is gone: it is a weapon all the same.
        EnbItemsTestWorld.Set(&world.Equipped(0)->Item.StackCount, 0);
        render.SetSlot(0);
        Assert.False(Has(render, render.Dark60));

        // From a slot with everything on it to none.
        EnbItemsTestWorld.Set(&world.Equipped(1)->Effects.Validity, (EnbAbilityValidity)0x10);
        EnbItemsTestWorld.Set(&world.Equipped(1)->ItemState, (EnbItemState)9);
        world.Equipped(1)->ReadyTime.Value = 9000;
        render.SetSlot(1);
        EnbRenderObjClass[] all = [render.On58!, render.NoAmmo5C!, render.Dark60!, render.Wrong64!, render.Timer68!, render.Count30!];
        Assert.All(all, part => Assert.True(Has(render, part)));
        render.SetSlot(-1);
        Assert.All(all, part => Assert.False(Has(render, part)));

        // Something that is no ship: how far it is, and no sound of it.
        world.Player = world.Ship;
        world.Target = new Placed(world, 5);
        s_sounds.Clear();
        render.SetSlot(2);
        for (int i = 0; i < 3; i++) render.Step(false);
        Assert.True(render.Distance74 > 0f && !render.Gauge6C!.Ring00!.IsHidden());
        Assert.Empty(s_sounds);
        world.Player = null;

        // All anew puts back what is not there, though nothing came.
        world.Known();
        render.SetSlot(2);
        render.Count30!.GetContainer()!.RemoveSubObject(render.Count30);
        render.Step(false);
        Assert.False(Has(render, render.Count30));
        render.Step(true);
        Assert.True(Has(render, render.Count30));

        // Made twice: the pictures of the first time are let go.
        render.SetSlot(-1);
        EnbRenderObjClass[] first = [render.CannotUse40!, render.On58!, render.Timer68!];
        Assert.True(render.Init(data, null));
        Assert.All(first, part => Assert.True(part.Freed));

        var nothing = new EnbInventoryActionRender();
        Assert.False(nothing.Init(null, null));
        nothing.ReleaseRef();
        rig.Said.Clear();

        // Somebody else still holds the slot's model: the render takes its pictures out of it.
        render.SetSlot(1);
        all = [render.On58!, render.NoAmmo5C!, render.Dark60!, render.Wrong64!, render.Timer68!, render.Count30!];
        var container = render.Container18!;
        container.AddRef();
        render.ReleaseRef();
        Assert.All(all, part => Assert.True(part.Freed));
        container.ReleaseRef();
        Assert.True(container.Freed);
        data.ReleaseRef();
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatIsUsableAndWhatIsHeard() => With((rig, world) =>
    {
        EnbItemsTestWorld.InventoryOf(world.Ship!)->Mounts.Property.State = 1;
        int[] types = [0xE, 0xB, 0xC];
        for (int i = 0; i < types.Length; i++)
        {
            world.AddItem((uint)(70 + i), types[i], world.Icon1, "x", 2);
            EnbItemsTestWorld.Set(&world.Equipped(i)->Item.ItemTemplateID, 70 + i);
            EnbItemsTestWorld.Set(&world.Equipped(i)->Effects.Usage, (EnbAbilityUsage)1);
            EnbItemsTestWorld.Set(&world.Equipped(i)->Effects.Targets, (EnbAbilityTargets)0x44);
            EnbItemsTestWorld.Set(&world.Equipped(i)->Effects.Range, 5000f);
            EnbItemsTestWorld.Set(&world.Equipped(i)->Effects.Validity, (EnbAbilityValidity)0);
        }
        world.Target = new Placed(world, 5);
        world.Player = world.Ship;
        world.Now = 5000;
        var data = new EnbInventoryData(EnbInventoryKind.Equipped, world);
        var render = Make(data, new EnbInventoryActionRender());

        // A device: the ring of its range is there, until its use is another one or something (8) is against it.
        render.SetSlot(1);
        Assert.Equal((false, false), (render.Gauge6C!.Ring00!.IsHidden(), Has(render, render.Dark60)));
        EnbItemsTestWorld.Set(&world.Equipped(1)->Effects.Validity, (EnbAbilityValidity)8);
        render.Step(false);
        Assert.Equal((true, true, false), (render.Gauge6C.Ring00!.IsHidden(), Has(render, render.Dark60), Has(render, render.Wrong64)));
        EnbItemsTestWorld.Set(&world.Equipped(1)->Effects.Validity, (EnbAbilityValidity)0);
        EnbItemsTestWorld.Set(&world.Equipped(1)->Effects.Usage, (EnbAbilityUsage)0xA);
        render.Range70 = -1f;
        render.Step(true);
        Assert.Equal((-1f, true, true), (render.Range70, render.Gauge6C.Ring00!.IsHidden(), Has(render, render.Dark60)));

        // What a weapon is good for shows nothing anew.
        EnbItemsTestWorld.Set(&world.Equipped(0)->ItemState, (EnbItemState)1);
        render.SetSlot(0);
        world.Known();
        uint before = render.Validity84;
        render.On58!.GetContainer()!.RemoveSubObject(render.On58);
        world.Equipped(0)->Effects.Validity.Value = (EnbAbilityValidity)0x10;
        render.Step(false);
        Assert.Equal((before, false, false), (render.Validity84, Has(render, render.On58), Has(render, render.Wrong64)));

        // The other kind of ability is heard like the first.
        render.SetSlot(2);
        s_sounds.Clear();
        render.OnPress();
        EnbItemsTestWorld.Set(&world.Equipped(2)->ItemState, (EnbItemState)1);
        render.Step(false);
        Assert.Equal(["shortcut_activate_ability_sn_1.wav 2"], s_sounds);

        // The ring's picture is held once, however often it comes and goes.
        var picture = EnbRenderObjFunctions.GetTexture(render.Ring10, 0)!;
        int held = picture.RefCount;
        for (int i = 0; i < 20; i++)
        {
            render.SetSlot(-1);
            render.SetSlot(2);
        }
        Assert.Same(picture, EnbRenderObjFunctions.GetTexture(render.Ring10, 0));
        Assert.Equal(held, picture.RefCount);

        // Without a list there is no kind of item.
        var total = new EnbInventoryTotalRender { Item5C = 5 };
        total.SetSlot(3);
        Assert.Equal(-1, total.Item5C);
        total.ReleaseRef();
        rig.Said.Clear();
        render.ReleaseRef();
        data.ReleaseRef();
        world.Player = null;
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheTotalFollowsTheLastSlotOfItsItem() => With((rig, world) =>
    {
        world.AddItem(70, 0xA, world.Icon1, "Rounds", 2);
        EnbItemsTestWorld.Set(&world.Cargo(1)->ItemTemplateID, 70);
        EnbItemsTestWorld.Set(&world.Cargo(1)->StackCount, 5);
        var data = new EnbInventoryData(EnbInventoryKind.Cargo, world);
        var render = Make(data, new EnbInventoryTotalRender());
        render.SetSlot(1);
        Assert.Equal((5, 1), (render.Total58, render.Slot20));
        // The same number in another slot.
        EnbItemsTestWorld.Set(&world.Cargo(1)->ItemTemplateID, -1);
        EnbItemsTestWorld.Set(&world.Cargo(4)->ItemTemplateID, 70);
        EnbItemsTestWorld.Set(&world.Cargo(4)->StackCount, 5);
        render.Step(false);
        Assert.Equal((5, 4), (render.Total58, render.Slot20));
        // All anew, though the number is the same.
        world.Known();
        render.Count30!.GetContainer()!.RemoveSubObject(render.Count30);
        render.Step(true);
        Assert.True(Has(render, render.Count30));
        Assert.Empty(rig.Said);
        render.ReleaseRef();
        data.ReleaseRef();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheTooltipOfAWeaponTellsRangeAndTime() => With((rig, world) =>
    {
        world.AddItem(70, 0xE, world.Icon1, "Beam");
        EnbItemsTestWorld.InventoryOf(world.Ship!)->Mounts.Property.State = 1;
        EnbItemsTestWorld.Set(&world.Equipped(0)->Item.ItemTemplateID, 70);
        world.Equipped(0)->Item.Structure.Value = -1f;
        var data = new EnbInventoryData(EnbInventoryKind.Equipped, world);
        var render = Make(data, new EnbInventoryActionRender());
        render.SetSlot(0);
        Assert.Equal(("WEAPON_ON", "Beam\n"), Tooltip(render));
        (render.Distance74, render.Range70) = (1234f, 4000f);
        Assert.Equal("Beam\nRange: 1.23k / 4.00k\n", Tooltip(render).Text);
        render.Distance74 = 0f;
        foreach (var (time, text) in ((long, string)[])[(1, "1 second"), (999, "1 second"), (1999, "1 second"), (2000, "2 seconds"), (59999, "59 seconds"), (60000, "1:020"), (330000, "5:0230"), (3600000, "1:020:020"), (7384999, "2:023:024"),
            (-4, "1 second")])
        {
            render.Ready78 = time;
            Assert.Equal((time, "Beam\nTime: " + text + "\n"), (time, Tooltip(render).Text));
        }
        Assert.Empty(rig.Said);
        render.Ready78 = long.MaxValue;
        Assert.StartsWith("Beam\nTime: 2147483647:02", Tooltip(render).Text);
        Assert.Equal(["190"], rig.Said.Select(l => l.Split(' ')[0]));
        render.ReleaseRef();
        data.ReleaseRef();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ASlotOfTheManufacturingWindowIsDarkWithoutItsItem() => With((rig, world) =>
    {
        world.AddItem(70, 0xD, world.Icon1, "Alloy", 9);
        world.AddItem(71, 0xD, world.Icon1, "Dust", 0);
        EnbItemsTestWorld.Set(&world.Cargo(0)->ItemTemplateID, 70);
        EnbItemsTestWorld.Set(&world.Cargo(0)->StackCount, 3);
        EnbItemsTestWorld.Set(&world.Cargo(0)->Quality, 1f);
        EnbItemsTestWorld.Set(&world.Cargo(0)->Structure, 0.5f);
        EnbItemsTestWorld.Set(&world.Cargo(1)->ItemTemplateID, 71);
        EnbItemsTestWorld.Set(&world.Cargo(1)->StackCount, 3);
        EnbItemsTestWorld.Set(&world.Cargo(2)->ItemTemplateID, -1);
        var data = new EnbInventoryData(EnbInventoryKind.Cargo, world);
        var render = Make(data, new EnbManufacturingSlotRender());
        Vector3 Light()
        {
            var info = render.Mesh0C!.GetMaterialInfo()!;
            var colour = info.VertexMaterials[0]!.GetEmissive();
            info.ReleaseRef();
            return colour;
        }
        render.SetSlot(0);
        Assert.Equal((true, "IX", Vector3.One), (Has(render, render.Level2C), Rig.TextOf(render.Level2C!), Light()));
        Assert.Equal(("NORMAL_SLOT", "Alloy\nQuality 100%\n"), Tooltip(render));
        world.Known();
        world.Cargo(0)->StackCount.Value = 0;
        render.Step(false);
        Assert.Equal(new Vector3(0.5f), Light());
        world.Cargo(0)->Structure.Value = -1f;
        Assert.Equal("Alloy\n", Tooltip(render).Text);
        render.SetSlot(1);
        Assert.Equal((false, Vector3.One), (Has(render, render.Level2C), Light()));
        render.SetSlot(0);
        Assert.True(Has(render, render.Level2C));
        render.SetSlot(2);
        Assert.False(Has(render, render.Level2C));
        Assert.Equal(("NORMAL_SLOT", "Empty Slot\n"), Tooltip(render));
        render.SetSlot(0);
        render.SetSlot(-1);
        Assert.False(Has(render, render.Level2C));
        render.Slot30(6);
        Assert.Equal((5, 5), (render.Mesh0C!.GetStaticSortLevel(), render.Level2C!.GetStaticSortLevel()));
        Assert.Empty(rig.Said);

        // Another item in the same slot, with its picture.
        var ice = world.AddItem(72, 0xD, world.Icon2, "Ice", 4);
        render.SetSlot(1);
        world.Known();
        EnbItemsTestWorld.Set(&world.Cargo(1)->ItemTemplateID, 72);
        render.Step(false);
        var picture = ice.GetIconTexture()!;
        Assert.Equal((true, "IV"), (Has(render, render.Level2C), Rig.TextOf(render.Level2C!)));
        Assert.Same(picture, EnbRenderObjFunctions.GetTexture(render.Mesh0C, 0));
        picture.ReleaseRef();

        // With ammunition its number counts.
        world.AddItem(73, 0xF, world.Icon1, "Launcher", 2);
        EnbItemsTestWorld.InventoryOf(world.Ship!)->Mounts.Property.State = 1;
        EnbItemsTestWorld.Set(&world.Equipped(2)->Item.ItemTemplateID, 73);
        EnbItemsTestWorld.Set(&world.Equipped(2)->Item.StackCount, 1);
        EnbItemsTestWorld.Set(&world.Ammo(2)->ItemTemplateID, 72);
        EnbItemsTestWorld.Set(&world.Ammo(2)->StackCount, 5);
        var equipment = new EnbInventoryData(EnbInventoryKind.Equipped, world);
        render.ReleaseRef();
        render = Make(equipment, new EnbManufacturingSlotRender());
        render.SetSlot(2);
        Assert.Equal(Vector3.One, Light());
        EnbItemsTestWorld.Set(&world.Ammo(2)->StackCount, 0);
        render.Step(false);
        Assert.Equal(new Vector3(0.5f), Light());
        Assert.Empty(rig.Said);
        equipment.ReleaseRef();
        var none = new EnbManufacturingSlotRender();
        Assert.False(none.Init(null, null));
        none.SetSlot(4);
        Assert.Contains("157", rig.Said);
        none.ReleaseRef();
        render.ReleaseRef();
        data.ReleaseRef();
    });

    [Fact]
    public void ALevelIsARomanNumber()
    {
        var before = EnbRetailReport.DiagnosticManager;
        List<int> lines = [];
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => lines.Add(line);
        try
        {
            string Of(int number)
            {
                var text = EnbInventoryRender.ToRoman(number);
                Assert.Equal(0, text[^1]);
                return Encoding.ASCII.GetString(text[..^1]);
            }
            Assert.Equal([" ", "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X", "XI", "XII", "XIII", "XIV", "XV", "XVI", "XVII", "XVIII", "XIX", "XX"], Enumerable.Range(0, 21).Select(Of));
            Assert.Empty(lines);
            Assert.Equal(("?", "?"), (Of(-1), Of(21)));
            Assert.Equal([0x452, 0x453], lines);
        }
        finally { EnbRetailReport.DiagnosticManager = before; }
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void AFrameTakesNothingAndAHundredSlotsLeaveNothingBehind() => With((rig, world) =>
    {
        world.AddItem(70, 0xE, world.Icon1, "Beam", 2);
        world.AddItem(71, 0xA, world.Icon2, "Cells", 3);
        EnbItemsTestWorld.InventoryOf(world.Ship!)->Mounts.Property.State = 1;
        for (int i = 0; i < 20; i++) EnbItemsTestWorld.Set(&world.Equipped(i)->Item.ItemTemplateID, 70);
        EnbItemsTestWorld.Set(&world.Ammo(0)->ItemTemplateID, 71);
        EnbItemsTestWorld.Set(&world.Ammo(0)->StackCount, 12);
        EnbItemsTestWorld.Set(&world.Equipped(0)->TargetRange, 4000f);
        world.Target = new Placed(world, 0);
        world.Player = world.Ship;
        EnbRslSoundSystem.LoadAudioResource = static (_, _) => null;
        var data = new EnbInventoryData(EnbInventoryKind.Equipped, world);
        EnbSlotRenderBase[] renders = [Make(data, new EnbInventoryRender()), Make(data, new EnbInventoryTotalRender()), Make(data, new EnbInventoryActionRender()), Make(data, new EnbManufacturingSlotRender())];
        foreach (var render in renders) render.SetSlot(0);
        EnbHeapString text = default;
        text.Construct();
        text.Reserve(200, false);
        void Frame()
        {
            data.Step();
            foreach (var render in renders)
            {
                render.Step(false);
                render.GetTooltip(ref text);
            }
        }
        // With the item new in each frame, and with nothing new.
        for (int i = 0; i < 3; i++) Frame();
        EnbAllocations.None(200, Frame);
        world.Known();
        for (int i = 0; i < 3; i++) Frame();
        EnbAllocations.None(200, Frame);
        text.Destruct();
        foreach (var render in renders) render.ReleaseRef();

        var scene = new EnbSimpleSceneClass();
        List<EnbRenderObjClass> made = [];
        void Round()
        {
            made.Clear();
            var own = new EnbInventoryData(EnbInventoryKind.Equipped, world);
            foreach (var render in (EnbSlotRenderBase[])[new EnbInventoryRender(), new EnbInventoryTotalRender(), new EnbInventoryActionRender(), new EnbManufacturingSlotRender()])
            {
                Make(own, render);
                made.Add(render.Container18!);
                if (render is EnbInventoryActionRender a) made.AddRange([a.On58!, a.NoAmmo5C!, a.Dark60!, a.Wrong64!, a.Timer68!, a.CannotUse40!, a.Count30!, a.Gauge6C!.Ring00!]);
                render.AddToScene(scene);
                render.SetSlot(0);
                render.SetSlot(5);
                render.RemoveFromScene();
                render.ReleaseRef();
            }
            own.ReleaseRef();
        }
        Round();
        Assert.All(made, robj => Assert.True(robj.Freed, robj.GetType().Name));
        var (used, handles) = (Used, EnbManagedHandles.Live);
        for (int i = 0; i < 100; i++) Round();
        Assert.Equal((used, handles), (Used, EnbManagedHandles.Live));
        data.ReleaseRef();
        world.Player = null;
        Assert.Empty(rig.Said);
    });
}
