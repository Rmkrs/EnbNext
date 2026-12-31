using System.Buffers.Binary;
using System.Collections.Immutable;
using EnbNext.Assets;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The equipment of the Modern UI on the ported client beside the earlier client's (EnbInventoryUi.ModernEquipment), with the hold and the vault beside it.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe class NextModernEquipmentTests : IDisposable
{
    private static readonly List<string> s_sounds = [];
    private readonly NextModernChatTests _globals = new(); // the font, the host of the keys, the faults
    private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _soundsBefore = EnbRslSoundSystem.LoadAudioResource;

    public NextModernEquipmentTests()
    {
        s_sounds.Clear();
        EnbRslSoundSystem.LoadAudioResource = static (name, _) =>
        {
            s_sounds.Add(EnbRslSoundSystem.Text(name));
            return null;
        };
    }

    public void Dispose()
    {
        EnbRslSoundSystem.LoadAudioResource = _soundsBefore;
        _globals.Dispose();
        EnbOwnWords.Forget();
    }

    private static readonly (int Id, int Type, string Name, int Level)[] s_things =
    [
        (470, 0xE, "Beam", 1), (471, 0xF, "Launcher", 2), (472, 0x10, "Gun", 3), (473, 0xA, "Rounds", 4), (474, 0xA, "Rockets", 5), (475, 2, "Shield", 6), (476, 7, "Reactor", 7), (477, 6, "Engine", 8), (478, 0xB, "Cloak", 9),
    ];

    // A shield, an engine, a power, four for weapons, three for devices, one that is none.
    private static readonly int[] s_mounts = [4, 0x40, 0x80, 2, 0x4000, 1, 0, 0x20000, 0x10, 2, 0x10000];
    private const int FirstWeapon = 3;

    // The names in the client's tree, and in the earlier client's session.
    private static readonly string[] s_stats = ["", "Defense", "MissileDefense", "Speed", "WarpSpeed", "TurnRate", "ScanRange", "Visibility", "ResistImpact", "ResistExplosive", "ResistPlasma", "ResistEnergy", "ResistEMP", "ResistChemical", "ResistPsionic"];

    private sealed class Both : IDisposable
    {
        public readonly NextModernInventoryTests.Pair Pair;
        public readonly EnbOwnEquipment Equipment;
        public readonly EnbOwnVault Vault;
        public int Compared;

        public Both(NextModernInventoryTests.Pair pair)
        {
            Pair = pair;
            foreach (var t in s_things) pair.World.AddItem((uint)t.Id, t.Type, pair.World.Icon1, t.Name, t.Level, 1000);
            var mounts = EnbItemsTestWorld.InventoryOf(pair.World.Ship!)->Mounts;
            for (int i = 0; i < 20; i++)
            {
                int kind = i < s_mounts.Length ? s_mounts[i] : 0;
                EnbItemsTestWorld.Set((EnbAuxDataValue<EnbShipMount>*)EnbItemsTestWorld.InventoryOf(pair.World.Ship!)->Mounts.Begin[i], new EnbShipMount { Value0 = kind });
                byte[] raw = new byte[12];
                BinaryPrimitives.WriteInt32LittleEndian(raw, kind);
                Mounted(i, i < s_mounts.Length ? -1 : -2);
                Rounds(i, -1, 0);
            }
            EnbItemsTestWorld.Set(&EnbItemsTestWorld.InventoryOf(pair.World.Ship!)->FutureWeapons, 6);
            EnbItemsTestWorld.Set(&EnbItemsTestWorld.InventoryOf(pair.World.Ship!)->FutureDevices, 4);
            pair.World.Ship!.Text0D8.AssignManaged("Far Star");
            Vault = new(pair.Desk, () => pair.Windows, pair.Here);
            Equipment = new(pair.Desk, () => pair.Windows, pair.Here);
            pair.Desk.Followers.Add(Vault);
            pair.Desk.Followers.Add(Equipment);
            pair.World.IsStationShown = true;
        }

        public EnbEquipmentWindow Theirs => Pair.Windows.Equipment98!;

        public void Dispose()
        {
            foreach (EnbOwnPage window in new EnbOwnPage[] { Equipment, Vault })
            {
                window.Leave();
                Pair.Desk.Followers.Remove(window);
            }
        }

        /// <summary>What is on a mount in both, -1 nothing, -2 no mount.</summary>
        public void Mounted(int slot, int id)
        {
            var item = (EnbItemAuxData*)Pair.World.Equipped(slot);
            Fill(item, id, id < 0 ? 0 : 1);
        }

        public void Rounds(int slot, int id, int count)
        {
            if (id < 0) count = 0;
            Fill(Pair.World.Ammo(slot), id, count);
        }

        private static void Fill(EnbItemAuxData* item, int id, int count)
        {
            EnbItemsTestWorld.Set(&item->ItemTemplateID, id);
            EnbItemsTestWorld.Set(&item->StackCount, count);
            EnbItemsTestWorld.Set(&item->Structure, -1f);
            EnbItemsTestWorld.Set(&item->Quality, -1f);
        }

        /// <summary>The numbers of the ship: the points of its hull, and the others as it is made and as they are.</summary>
        public void Numbers(int hull, int most, Func<int, (int Made, int Now)> of)
        {
            var tree = Pair.World.Ship!.AuxDataTree;
            var stats = ImmutableDictionary.CreateBuilder<string, string>();
            Put("HullPoints", (float)hull);
            Put("MaxHullPoints", (float)most);
            (stats["HullPoints"], stats["MaxHullPoints"]) = (hull.ToString(), most.ToString());
            for (int i = 1; i < s_stats.Length; i++)
            {
                var (made, now) = of(i);
                Put("BaseStats." + s_stats[i], made);
                Put("CurrentStats." + s_stats[i], now);
                (stats["Base." + s_stats[i]], stats[s_stats[i]]) = (made.ToString(), now.ToString());
            }

            void Put<T>(string name, T value) where T : unmanaged
            {
                fixed (byte* text = System.Text.Encoding.ASCII.GetBytes(name + "\0"))
                {
                    EnbAuxDataName key = default;
                    key.Construct(text);
                    EnbItemsTestWorld.Set(EnbAuxDataTrees.FindValue<T>(tree, &key), value);
                }
            }
        }

        public void Frames(int count = 4)
        {
            for (int i = 0; i < count; i++) Pair.Frame();
        }

        public void Open(bool hold = false, bool vault = false)
        {
            Frames();
            if (vault)
            {
                Assert.True(Pair.Windows.OnAction(9));
            }
            else if (hold)
            {
                Assert.True(Pair.Windows.OnAction(8));
            }
            Assert.True(Pair.Windows.OnAction(7));
            Frames();
            NextFixed.Is(Equipment.IsOpen);
            foreach (var list in (List<string>[])[Pair.Asked, Pair.Sounds, s_sounds]) list.Clear();
        }

        public string? IdOf(EnbOwnWindow window, int part, int index)
        {
            if (window != Equipment) return "?";
            int slot = part == EnbOwnItemWindow.ItemSlot ? Theirs.Data98!.GetKey(index & 0xFFFF) : -1, place = Enumerable.Range(0, 15).FirstOrDefault(i => slot >= 0 && Theirs.GetGadget(i)!.GetSlot() == slot);
            return part switch
            {
                EnbOwnWindow.Body => "mequip/frame",
                EnbOwnWindow.CloseButton => "mequip/close",
                EnbOwnEquipment.Ship => "shipPreview",
                EnbOwnEquipment.Later => Place(index),
                EnbOwnEquipment.Number => index < 8 ? "mequip/stat/" + (index == 0 ? "HullPoints" : s_stats[index]) : "mequip/resist/" + s_stats[index][6..],
                EnbOwnItemWindow.ItemSlot => index >> 16 == 0 ? Place(place) : "mequip/ammo" + place,
                _ => $"?{part}/{index}",
            };
        }

        private static string Place(int place) => "mequip/" + (place < 6 ? "weapon" + place : place < 12 ? "device" + (place - 6) : place == 12 ? "Shields" : place == 13 ? "Reactor" : "Engines");

        public void Compare(string what) => Compared += NextModernSame.Compare(Pair.Desk, Equipment.IsOpen ? [Equipment] : [], what);

        public void CompareAll(string what)
        {
            Compare(what);
            foreach (var hit in Equipment.Hits.ToArray())
            {
                Pair.Point(new(1, 1));
                Pair.Point(hit.Bounds.Center);
                Compare($"{what}, mouse on {IdOf(Equipment, hit.Part, hit.Index)}");
            }
            Pair.Point(new(1, 1));
        }

        /// <summary>The index of what is on that mount, or of the ammunition in it.</summary>
        public int IndexOf(int slot, bool rounds = false) => (rounds ? 1 << 16 : 0) | Enumerable.Range(0, 20).First(i => Theirs.Data98!.GetKey(i) == slot);

        public void SameDeeds(string what)
        {
            foreach (var window in new EnbInventoryWindow[] { Theirs, Pair.Windows.VaultA0! })
            {
                var way = window.TransactionC4!;
                if (way.State00 == 1)
                {
                    NextFixed.Is(way.Quantity08!.Most44);
                }
                if (way.State00 != 0 && !Pair.World.Question34!.Open7C) way.Cancel();
            }
            Pair.Sounds.AddRange(s_sounds);
            s_sounds.Clear();
            Pair.SameDeeds(what);
            Theirs.TransactionC4!.Cancel();
        }
    }

    private static void With(Action<Both> body, double scale = 1) => EnbSlotWindowTests.With((rig, world, view) =>
    {
        using var jets = EnbTestJets.Make();
        using var files = new EnbReadFiles();
        EnbReadFiles.Radii = EnbRetailIniDocument.Parse("");
        world.MakeShip = () => new EnbShipEquipPip(world);
        using var pair = new NextModernInventoryTests.Pair(rig, world, view, scale);
        world.Ship!.SetRenderObj(rig.Assets.CreateRenderObj("TSI04A"), -1, 1f); // any model stands for the ship
        rig.Said.Clear();
        var icon = world.FindItem(70)!.GetIconTexture()!;
        string name = icon.Name.ToString();
        icon.ReleaseRef();
        for (int i = 0; i < 28; i++) pair.Put(i, i % 3 == 0 ? 70 + i % 4 : -1, i % 3 == 0 ? 1 + i : 0);
        using (var both = new Both(pair)) body(both);
        Assert.Empty(rig.Said);
    });

    private static void Arm(Both both)
    {
        both.Mounted(0, 475);
        both.Mounted(2, 476);
        both.Mounted(3, 470);
        both.Mounted(4, 471);
        both.Rounds(4, 474, 37);
        both.Mounted(9, 472);
        both.Mounted(7, 478);
        both.Numbers(700, 1000, i => (100 * i, 100 * i + (i % 3 - 1) * 7));
    }

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1)]
    [InlineData(1.25)]
    public void TheEquipmentLooksAsTodays(double scale) => With(both =>
    {
        both.Numbers(10, 10, i => (i, i));
        both.Open();
        both.CompareAll("nothing on it");
        Arm(both);
        both.Frames();
        both.CompareAll("armed");
        // A hull below its half, all numbers as they are made, large ones, ones below nothing.
        both.Numbers(499, 1000, i => (50, 50));
        both.Frames();
        both.CompareAll("a weak hull");
        both.Numbers(1234567, 1234568, i => (123456, 98765));
        both.Frames();
        both.CompareAll("large numbers");
        both.Numbers(1, 1, i => (-20, 1500 * i));
        both.Frames();
        both.CompareAll("below nothing");
        // Another name, or none.
        foreach (string name in new[] { "Another", "" })
        {
            both.Pair.World.Ship!.Text0D8.AssignManaged(name);
            both.Frames();
            both.Compare("the ship is \"" + name + "\"");
        }
        Assert.True(both.Compared > 1000, both.Compared.ToString());
    }, scale);

    [InstalledRetailFact(windowsOnly: true)]
    public void TheShipIsInNextsWindowAloneAndIsTurnedAndBroughtNearer() => With(both =>
    {
        var pair = both.Pair;
        both.Open();
        var ship = (EnbShipEquipPip)both.Theirs.ShipD4!;
        var view = Assert.Single(both.Equipment.Elements.OfType<EnbOwnView>());
        Assert.Same(ship.Scene08, view.Scene);
        Assert.Null(ship.View10); // the client's view does not draw it too
        Assert.InRange(view.Bounds.Width / view.Bounds.Height, 1.2, 1.5);
        float far = ship.Distance44;
        pair.PointAt(both.Equipment, EnbOwnEquipment.Ship, 0);
        pair.Put(0x101);
        Assert.Equal(far + 75 * .05f, ship.Distance44, 3);
        // The left button turns it, and it stays as far; the right one brings it nearer and further.
        var eye = ship.Camera0C!.Transform;
        var middle = pair.Pointer;
        pair.Put(1);
        pair.Point(new(middle.X + 10, middle.Y));
        Assert.Equal(eye, ship.Camera0C.Transform); // the first step only says where the mouse is
        pair.Point(new(middle.X + 40, middle.Y + 5));
        Assert.NotEqual(eye, ship.Camera0C.Transform);
        Assert.Equal(far + 75 * .05f, ship.Distance44, 3);
        pair.Put(1, 0x1000);
        eye = ship.Camera0C.Transform;
        pair.Point(middle);
        Assert.Equal(eye, ship.Camera0C.Transform);
        pair.Put(2);
        pair.Point(new(middle.X, middle.Y + 5));
        float now = ship.Distance44;
        pair.Point(new(middle.X, middle.Y + 25));
        Assert.True(ship.Distance44 > now);
        now = ship.Distance44;
        pair.Point(new(middle.X, middle.Y - 5));
        Assert.True(ship.Distance44 < now);
        pair.Put(2, 0x1000);
        Assert.True(both.Equipment.IsOpen);
        // Without Next's window the client's shows it again.
        both.Equipment.Leave();
        pair.Desk.Followers.Remove(both.Equipment);
        pair.Frame();
        pair.Frame();
        Assert.Equal(!both.Theirs.Open7C, ship.View10 is null);
        pair.Desk.Followers.Add(both.Equipment);
    });

    /// <summary>Edit mode moves and scales the equipment as a whole, its icons and the ship too; the mouse finds each place where it is seen; and the vault, which has no part of its own, stands beside the hold where the layout has that.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1.2, .02, .03)]
    [InlineData(.6, .3, .2)]
    public void EditModeScalesTheEquipmentWithTheShip(double larger, double x, double y) => With(both =>
    {
        string folder = Path.Combine(Path.GetTempPath(), "enbnext-scaled-" + Guid.NewGuid().ToString("N"));
        var layout = new EnbUiLayoutProfiles(Path.Combine(folder, "layouts.json"));
        try
        {
            var pair = both.Pair;
            var desk = pair.Desk;
            both.Mounted(0, s_things[0].Id);
            both.Open(vault: true);
            var (equipment, vault, hold) = (both.Equipment, both.Vault, pair.Here);
            Assert.True(vault.IsOpen && hold.IsOpen);
            int things = equipment.Elements.Count(), icons = equipment.Elements.OfType<EnbOwnIcon>().Count();
            Assert.True(icons > 0);

            // How much nearer the ship comes by the same way on its picture.
            var ship = (EnbShipEquipPip)both.Theirs.ShipD4!;
            float Nearer(double scale)
            {
                pair.PointAt(equipment, EnbOwnEquipment.Ship, 0);
                var picture = equipment.Hits.Last(static h => h.Part == EnbOwnEquipment.Ship).Bounds;
                var middle = desk.Layout is null ? picture.Center : layout.Placement(EnbUiGroup.ModernEquipment).Apply(picture.Center, desk.Size);
                pair.Point(middle);
                Assert.Same(equipment, desk.WindowAt(middle));
                pair.Put(2);
                pair.Point(new(middle.X, middle.Y + 5 * scale));
                pair.Point(new(middle.X, middle.Y + 25 * scale));
                float before = ship.Distance44;
                pair.Point(new(middle.X, middle.Y + 5 * scale));
                float way = before - ship.Distance44;
                pair.Put(2, 0x1000);
                return way * (float)picture.Height; // the same part of the picture
            }

            float usual = Nearer(1);
            Assert.True(usual > 0);

            layout.SetContext(false, desk.Size);
            layout.Begin();
            layout.Create("Mine", false);
            var placement = new EnbUiPlacement(x, y, larger);
            var ofHold = new EnbUiPlacement(-.05, -.02, .9);
            layout.Set(EnbUiGroup.ModernEquipment, placement);
            layout.Set(EnbUiGroup.ModernInventory, ofHold);
            Assert.True(layout.Save(), layout.Error);
            desk.Layout = layout;
            both.Frames();
            Assert.Equal((EnbUiGroup.ModernEquipment, EnbUiGroup.None), (equipment.AsAWhole, vault.AsAWhole));
            Assert.Equal((things, icons), (equipment.Elements.Count(), equipment.Elements.OfType<EnbOwnIcon>().Count()));
            var items = (System.Collections.IList)typeof(EnbOwnWindow).GetField("_items", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(equipment)!;
            foreach (object item in items) Assert.Equal(EnbUiGroup.ModernEquipment, item.GetType().GetProperty("Group")!.GetValue(item));
            Assert.All(equipment.Hits, static h => Assert.Equal(EnbUiGroup.ModernEquipment, h.Group));

            // The ship is drawn where its ground is seen.
            var there = placement.Apply(equipment.Elements.OfType<EnbOwnView>().Single().Bounds, desk.Size);
            Assert.True(there is { X: >= 0, Y: >= 0 } && there.Right <= desk.Size.Width && there.Bottom <= desk.Size.Height, there.ToString());
            var (least, most) = (ship.Camera0C!.ViewportMin, ship.Camera0C.ViewportMax);
            Assert.True(Math.Abs(least.X * desk.Size.Width - there.X) <= 1 && Math.Abs(least.Y * desk.Size.Height - there.Y) <= 1 && Math.Abs(most.X * desk.Size.Width - there.Right) <= 1 && Math.Abs(most.Y * desk.Size.Height - there.Bottom) <= 1, $"{least} {most} {there}");
            Assert.Equal(usual, Nearer(larger), usual * .02f);

            // A weapon is taken where it is seen.
            var slot = placement.Apply(equipment.Hits.First(static h => h.Part == EnbOwnItemWindow.ItemSlot).Bounds, desk.Size);
            pair.Point(slot.Center);
            Assert.Equal(EnbOwnItemWindow.ItemSlot, equipment.Hover.Part);
            pair.Point(new(slot.Center.X, slot.Y - 1));
            Assert.NotEqual(EnbOwnItemWindow.ItemSlot, equipment.Hover.Part);

            var seen = ofHold.Apply(hold.Bounds, desk.Size);
            double beside = seen.X - vault.Bounds.Width - 10 * desk.Unit;
            Assert.True(beside > 0, beside.ToString());
            Assert.True(Math.Abs(vault.Bounds.X - beside) <= 1 && Math.Abs(vault.Bounds.Bottom - seen.Bottom) <= 1, $"{vault.Bounds} {seen} {hold.Bounds}");
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    });

    /// <summary>In a station nothing but this window draws the ship: a hull begins at a level without a polygon, and the window alone brings it up, as the client's own does.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AShipThatNothingElseDrawsIsThere() => With(both =>
    {
        var model = EnbW3DAssetManager.Instance!.CreateRenderObj("PVS06")!;
        Assert.Equal((0, 0), (model.GetLodLevel(), model.GetNumPolys()));
        var place = EnbMatrix3D.Identity;
        (place.M14, place.M24, place.M34) = (500f, 600f, 700f);
        both.Pair.World.Ship!.SetRenderObj(model, -1, 1f);
        model.SetTransform(in place);
        both.Open();
        for (int i = 0; i < 3; i++)
        {
            both.Frames(1);
            EnbWW3D.BeginRender(true, true, System.Numerics.Vector3.Zero, null);
            EnbOwnInterface.Draw(null!);
            EnbWW3D.EndRender(false);
        }
        Assert.Same(model, ((EnbShipEquipPip)both.Theirs.ShipD4!).Proxy38!.Wrapped);
        Assert.True(model.GetLodLevel() > 0 && model.GetNumPolys() > 0, model.GetLodLevel() + " " + model.GetNumPolys());
        Assert.InRange(model.GetNumPolys(), 1, 0x9C4);
        model.ValidateTransform();
        Assert.Equal(place, model.Transform); // it stands where it stood in the world
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheSameClicksAndDragsDoTheSame() => With(both =>
    {
        Arm(both);
        both.Open(vault: true);
        var pair = both.Pair;
        var random = new Random(5);
        int moved = 0, sent = 0;
        for (int step = 0; step < 250; step++)
        {
            string what = "step " + step;
            if (random.Next(6) == 0)
            {
                int mount = random.Next(2) == 0 ? 4 : 9;
                both.Rounds(mount, random.Next(3) == 0 ? -1 : 473 + random.Next(2), 1 + random.Next(60));
            }
            both.Frames(1);
            EnbOwnItemWindow from = random.Next(3) == 0 ? pair.Here : both.Equipment;
            var slots = from.Hits.Where(h => h.Part == EnbOwnItemWindow.ItemSlot).ToArray();
            var hit = slots[random.Next(slots.Length)];
            pair.Point(hit.Bounds.Center);
            if (pair.Desk.Hovered != from) continue; // it lies under another one
            byte button = (byte)(random.Next(5) == 0 ? 2 : 1);
            ushort flags = (ushort)(random.Next(5) switch { 0 => 0x100, 1 => 0x200, _ => 0 });
            pair.Press(button, flags);
            both.Frames(1);
            if (from == both.Equipment) both.Compare(what + " pressed");
            string on = "beside it";
            // A loaded weapon into the hold or the vault goes in two steps, which have their own test.
            bool loaded = from == both.Equipment && hit.Index >> 16 == 0 && both.Theirs.Items.AmmoD8.GetStackCount(both.Theirs.Items.GetKey(hit.Index)) > 0;
            if (random.Next(4) != 0)
            {
                EnbOwnItemWindow to = loaded || random.Next(2) == 0 ? both.Equipment : pair.Here;
                var places = to.Hits.Where(h => h.Part == EnbOwnItemWindow.ItemSlot).ToArray();
                var place = places[random.Next(places.Length)];
                bool outside = random.Next(8) == 0;
                pair.Point(outside ? new EnbUiPoint(3, 3) : place.Bounds.Center);
                on = outside ? "nothing" : to.Name + " " + place.Index.ToString("X");
                NextFixed.Is(pair.Desk.Dragged.IsOpen);
                moved++;
            }
            pair.Release();
            both.Frames(1);
            sent += pair.World.SentMoves.Count;
            both.SameDeeds($"{what} from {from.Name} {hit.Index:X} to {on}, {button} {flags:X}");
            both.Frames(1);
            both.Compare(what + " let go");
        }
        Assert.True(moved > 60 && sent > 10, $"{moved} {sent}");
    });

    /// <summary>A weapon that is taken off brings its ammunition along: first that, then the weapon, when the server has moved it.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1)]
    [InlineData(3)]
    public void ALoadedWeaponBringsItsAmmunitionAlong(int inventory) => With(both =>
    {
        Arm(both);
        both.Open(vault: true);
        var pair = both.Pair;
        for (int i = 0; i < 36; i++) EnbItemsTestWorld.Set(&((EnbItemAuxData*)((EnbLocalPlayerAuxData*)pair.World.Tree)->SecureInventory.Begin[i])->ItemTemplateID, -1);
        both.Frames();
        EnbOwnItemWindow into = inventory == 1 ? pair.Here : both.Vault;
        void Drag(int to)
        {
            pair.PointAt(both.Equipment, EnbOwnItemWindow.ItemSlot, both.IndexOf(4));
            pair.Put(1);
            pair.Point(into.Hits.First(h => (h.Part, h.Index) == (EnbOwnItemWindow.ItemSlot, to)).Bounds.Center);
            Assert.True(pair.Desk.Dragged.IsOpen);
            pair.Put(1, 0x1000);
            both.Frames(2);
        }

        string Sent()
        {
            string sent = string.Join(" ; ", pair.World.SentMoves.Select(m => $"{m.From}/{m.FromSlot} to {m.To}/{m.ToSlot} x{m.Count}"));
            pair.World.SentMoves.Clear();
            return sent;
        }

        Drag(1);
        Assert.Equal($"2/4 to {inventory}/1 x37", Sent());
        both.Frames(5);
        Assert.Equal("", Sent()); // the server has not moved it yet
        // It lies there now, so the weapon goes into the next empty slot.
        if (inventory == 1) pair.Put(1, 70, 37);
        else EnbItemsTestWorld.Set(&((EnbItemAuxData*)((EnbLocalPlayerAuxData*)pair.World.Tree)->SecureInventory.Begin[1])->ItemTemplateID, 474);
        both.Rounds(4, -1, 0);
        both.Theirs.TransactionC4!.Cancel();
        both.Frames(3);
        Assert.Equal($"2/4 to {inventory}/{(inventory == 1 ? 2 : 0)} x1", Sent());
        both.Theirs.TransactionC4.Cancel();
        both.Frames(3);
        Assert.Equal("", Sent());
        // Another weapon came there meanwhile: nothing follows.
        both.Rounds(4, 474, 5);
        both.Frames();
        Drag(5);
        Assert.Equal($"2/4 to {inventory}/5 x5", Sent());
        both.Mounted(4, 472);
        both.Rounds(4, -1, 0);
        both.Theirs.TransactionC4.Cancel();
        both.Frames(3);
        Assert.Equal("", Sent());
        // An empty one goes at once.
        Drag(5);
        Assert.Equal($"2/4 to {inventory}/5 x1", Sent());
        both.Theirs.TransactionC4.Cancel();
        // Onto something else nothing goes, neither the ammunition nor, when that is shot, the weapon behind it.
        both.Rounds(4, 474, 5);
        if (inventory == 1) pair.Put(6, 70, 1);
        else EnbItemsTestWorld.Set(&((EnbItemAuxData*)((EnbLocalPlayerAuxData*)pair.World.Tree)->SecureInventory.Begin[6])->ItemTemplateID, 70);
        both.Frames(3);
        Drag(6);
        Assert.Equal("", Sent());
        both.Theirs.TransactionC4.Cancel();
        both.Rounds(4, -1, 0);
        both.Frames(3);
        Assert.Equal("", Sent());
    });

    /// <summary>The right button on the ammunition shows that and on the weapon the weapon; it closes when the last round is gone.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheAmmunitionIsExaminedByItself() => With(both =>
    {
        Arm(both);
        EnbItemsTestWorld.Set(&both.Pair.World.Ammo(4)->Quality, 1.5f);
        both.Open();
        var details = both.Pair.Desk.Details;
        void Examine(bool rounds)
        {
            both.Pair.PointAt(both.Equipment, EnbOwnItemWindow.ItemSlot, both.IndexOf(4, rounds));
            both.Pair.Put(2);
            both.Pair.Put(2, 0x1000);
            both.Frames();
        }

        string? Name() => details.IsOpen ? details.FactsNow.Name : null;
        Examine(true);
        Assert.Equal("Rockets", Name());
        Assert.Contains(details.FactsNow.Attributes, static a => a.Name == "Quality"); // its own, the weapon has none
        details.Close();
        both.Frames();
        Examine(false);
        Assert.Equal("Launcher", Name());
        Assert.DoesNotContain(details.FactsNow.Attributes, static a => a.Name == "Quality");
        details.Close();
        both.Frames();
        Examine(true);
        both.Rounds(4, -1, 0);
        both.Frames();
        Assert.Null(Name());
        NextModernChatTests.NoFault();
    });

    /// <summary>A weapon and its ammunition have one mount: only the one that is dragged is dark meanwhile.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void WhatIsDraggedIsDarkAlone(bool ammunition) => With(both =>
    {
        Arm(both);
        both.Rounds(4, 474, 5);
        both.Open(vault: true);
        for (int i = 0; i < 36; i++) EnbItemsTestWorld.Set(&((EnbItemAuxData*)((EnbLocalPlayerAuxData*)both.Pair.World.Tree)->SecureInventory.Begin[i])->ItemTemplateID, -1);
        both.Frames();
        int weapon = both.IndexOf(4), rounds = weapon | 1 << 16;
        float Bright(int index)
        {
            var place = both.Equipment.Hits.First(h => (h.Part, h.Index) == (EnbOwnItemWindow.ItemSlot, index)).Bounds;
            return both.Equipment.Elements.OfType<EnbOwnIcon>().Where(i => place.Contains(i.Bounds.Center)).Last().Brightness;
        }

        Assert.Equal((1f, 1f), (Bright(weapon), Bright(rounds)));
        both.Pair.PointAt(both.Equipment, EnbOwnItemWindow.ItemSlot, ammunition ? rounds : weapon);
        both.Pair.Put(1, 0x100); // all of them, without a question
        both.Pair.Point(new EnbUiPoint(3, 3));
        both.Frames(1);
        Assert.True(both.Pair.Desk.Dragged.IsOpen);
        Assert.Equal(ammunition ? (1f, .35f) : (.35f, 1f), (Bright(weapon), Bright(rounds)));
        // As many of another kind lie there when it is let go: nothing goes.
        both.Pair.Point(both.Vault.Hits.First(h => (h.Part, h.Index) == (EnbOwnItemWindow.ItemSlot, 1)).Bounds.Center);
        if (ammunition) both.Rounds(4, 473, 5);
        else both.Mounted(4, 472);
        both.Frames(1);
        both.Pair.Put(1, 0x1100);
        both.Frames(3);
        Assert.Empty(both.Pair.World.SentMoves);
        // And what was not changed does.
        both.Pair.PointAt(both.Equipment, EnbOwnItemWindow.ItemSlot, rounds);
        both.Pair.Put(1, 0x100);
        both.Pair.Point(both.Vault.Hits.First(h => (h.Part, h.Index) == (EnbOwnItemWindow.ItemSlot, 1)).Bounds.Center);
        both.Pair.Put(1, 0x1100);
        both.Frames(3);
        Assert.Single(both.Pair.World.SentMoves);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheClientOpensIt() => With(both =>
    {
        var pair = both.Pair;
        Assert.True(pair.Windows.OnAction(7));
        both.Frames();
        Assert.True(both.Equipment.IsOpen && !pair.Here.IsOpen && EnbOwnInterface.Replaces(both.Theirs.Key));
        Assert.True(pair.Windows.OnAction(7));
        both.Frames();
        Assert.False(both.Equipment.IsOpen || both.Theirs.Open7C);
        foreach (int way in new[] { 0, 1 })
        {
            pair.Windows.OnAction(7);
            both.Frames();
            pair.Sounds.Clear();
            s_sounds.Clear();
            if (way == 0)
            {
                pair.PointAt(both.Equipment, EnbOwnWindow.CloseButton, 0);
                pair.Put(1);
                pair.Put(1, 0x1000);
                Assert.Equal((IEnumerable<string>)["TextClick01.wav"], pair.Sounds.Concat(s_sounds));
            }
            else Assert.True(pair.Put(0x1B));
            both.Frames();
            Assert.False(both.Equipment.IsOpen || both.Theirs.Open7C);
        }
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AQuietFrameMakesNothingAndNothingIsLeft() => With(both =>
    {
        Arm(both);
        both.Open();
        var pair = both.Pair;
        pair.PointAt(both.Equipment, EnbOwnItemWindow.ItemSlot, both.IndexOf(4, true));
        both.Frames();
        void Quiet()
        {
            pair.Desk.Step();
            EnbOwnInterface.Draw(pair.View);
            EnbPredictiveLodOptimizer.Clear(); // as at the beginning of each frame
        }

        for (int i = 0; i < 300; i++) Quiet();
        int layouts = both.Equipment.Layouts;
        EnbAllocations.None(300, Quiet);
        Assert.Equal(layouts, both.Equipment.Layouts);
        NextModernChatTests.NoFault();
        uint heap = 0;
        var icon = pair.World.FindItem(470)!.GetIconTexture()!;
        int references = 0;
        for (int i = 0; i < 100; i++)
        {
            Assert.True(pair.Windows.OnAction(7));
            both.Frames();
            Assert.False(both.Equipment.IsOpen);
            Assert.True(pair.Windows.OnAction(7));
            both.Frames();
            Assert.True(both.Equipment.IsOpen && both.Equipment.Elements.OfType<EnbOwnIcon>().Any());
            if (i == 5) (heap, references) = (EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal, icon.RefCount);
        }
        Assert.Equal((heap, references), (EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal, icon.RefCount));
        icon.ReleaseRef();
    });
}
