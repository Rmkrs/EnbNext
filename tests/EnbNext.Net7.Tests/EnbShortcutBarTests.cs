using System.Text;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The shortcuts of the player (ui_scut.cpp), what a window has in them (ui_scut_gadgets.cpp) and what a window with slots does with them (ui_slot_scut.cpp), with the installed model and a shortcut.ini in memory.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbShortcutBarTests
{
    /// <summary>The installed files; shortcut.ini is in memory, read and written.</summary>
    internal sealed class Disk(IEnbFileFactory rest) : IEnbFileFactory
    {
        public byte[]? Shortcuts;
        public int Written;
        public string Text
        {
            get => Shortcuts is null ? "" : Encoding.Latin1.GetString(Shortcuts);
            set => Shortcuts = Encoding.Latin1.GetBytes(value);
        }
        public IEnbFileClass? GetFile(string name) => name == "shortcut.ini" ? new Item(this) : rest.GetFile(name);
        public void ReturnFile(IEnbFileClass file)
        {
            if (file is not Item) rest.ReturnFile(file);
        }

        private sealed class Item(Disk disk) : IEnbFileClass
        {
            private int _at;
            public string FileName() => "shortcut.ini";
            public bool IsAvailable(int forced) => disk.Shortcuts is not null;
            public bool IsOpen { get; private set; }
            public int Open(int mode)
            {
                if (mode == 2)
                {
                    disk.Shortcuts = [];
                    disk.Written++;
                }
                else if (disk.Shortcuts is null) return 0;
                IsOpen = true;
                return 1;
            }
            public int Read(Span<byte> buffer)
            {
                int count = Math.Min(buffer.Length, disk.Shortcuts!.Length - _at);
                disk.Shortcuts.AsSpan(_at, count).CopyTo(buffer);
                _at += count;
                return count;
            }
            public int Seek(int position, int direction) => _at = direction switch { 0 => position, 1 => _at + position, _ => disk.Shortcuts!.Length + position };
            public int Size() => disk.Shortcuts?.Length ?? 0;
            public int Write(ReadOnlySpan<byte> buffer)
            {
                disk.Shortcuts = [.. disk.Shortcuts!, .. buffer];
                return buffer.Length;
            }
            public void Close() => IsOpen = false;
            public int Tell() => _at;
            public uint GetDateTime() => 0;
            public int Create()
            {
                disk.Shortcuts = [];
                return 1;
            }
            public int Delete()
            {
                disk.Shortcuts = null;
                return 1;
            }
            public void Error(int error, int canRetry, string? name) { }
            public bool SetDateTime(uint stamp) => true;
            public void Bias(int start, int length) { }
        }
    }

    private sealed class View : EnbClientView;

    /// <summary>A window of the hold or of the skills whose slots can have shortcuts.</summary>
    internal sealed class Window(EnbItemsTestWorld world, bool skills = false) : EnbSlotWindow(world, 0xBC)
    {
        /// <summary>Of the ship those that hold something, as its window has it.</summary>
        public Func<int, bool> Can = slot => skills || world.Equipped(slot)->Item.ItemTemplateID.Value > 0;
        public readonly List<int> Pressed = [];
        public override EnbInventoryWindowKind ItemsKind90 => skills ? EnbInventoryWindowKind.None : EnbInventoryWindowKind.ShipEquip;
        public override bool HasSkills94 => skills;
        protected override EnbSlotDataBase MakeData88() => skills ? new EnbSkillData(Client40) : new EnbInventoryData(EnbInventoryKind.Equipped, Client40);
        protected override ReadOnlySpan<byte> ShortcutSectionA8 => skills ? "SKILLS"u8 : "EQUIP"u8;
        protected override void GetSlotName(ref EnbHeapString text, int slot, int place) { }
        public override bool CanHaveShortcut9C(int slot, bool byPlayer) => Can(slot);
        public void MakeBar() => MakeShortcuts();
        public EnbSlotShortcuts Shortcuts => (EnbSlotShortcuts)Shortcuts84!;
        public int[] InBar => [.. Enumerable.Range(0, Shortcuts.GadgetCount).Select(i => Shortcuts.GetGadget(i).GetSlot())];
    }

    internal sealed class Stage : IDisposable
    {
        private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _soundBefore = EnbRslSoundSystem.LoadAudioResource;
        private readonly IEnbFileFactory? _writing = EnbIniClass.WritingFiles;
        private readonly IEnbFileFactory? _factory, _files = EnbClientGameObject.Files;
        public readonly Rig Rig;
        public readonly EnbItemsTestWorld World;
        public readonly EnbSlotWindowTests.View View;
        public readonly Disk Disk;
        public readonly List<string> Sounds = [];
        public EnbShortcutBarWindow Bars = null!;

        public Stage(Rig rig, EnbItemsTestWorld world, EnbSlotWindowTests.View view)
        {
            (Rig, World, View) = (rig, world, view);
            _factory = rig.Assets.FileFactory;
            Disk = new Disk(rig.Files);
            rig.Assets.FileFactory = Disk;
            EnbClientGameObject.Files = Disk;
            EnbIniClass.WritingFiles = Disk;
            EnbRslSoundSystem.LoadAudioResource = (name, _) =>
            {
                Sounds.Add(EnbRslSoundSystem.Text(name));
                return null;
            };
            world.MainView = view;
            MakeBars();
        }

        public void MakeBars()
        {
            var layer = new EnbRenderLayer();
            layer.SetScene(View.GetScene());
            layer.SetCamera(View.GetUiCamera());
            Bars = new EnbShortcutBarWindow(View, in layer);
            layer.Release();
            Bars.Load();
            View.Attach(Bars);
            World.Bar = Bars;
        }

        public Window Make(bool skills = false)
        {
            var window = new Window(World, skills);
            World.MakeShortcuts = section => new EnbSlotShortcuts(window, Encoding.ASCII.GetBytes(section), World);
            window.Load();
            window.MakeBar();
            return window;
        }

        /// <summary>The slots in the places of a bar's bank, "-" for none.</summary>
        public string Places(int bar, int group) => string.Join(" ", Enumerable.Range(0, 3).Select(i => Bars.BarsAC[bar].GetContents(group, i) is EnbSlotGadget gadget ? gadget.GetSlot().ToString() : "-"));
        public string All => string.Join(" | ", Enumerable.Range(0, 4).Select(i => Places(i / 2, i % 2)));

        public void Step()
        {
            var sort = new EnbLocalInterfaceSort(Bars);
            Bars.Step();
            sort.Close();
        }

        public void Dispose()
        {
            World.Bar = null;
            Bars.SetView(null, false);
            Bars.Release();
            Rig.Assets.FileFactory = _factory;
            EnbClientGameObject.Files = _files;
            EnbIniClass.WritingFiles = _writing;
            EnbRslSoundSystem.LoadAudioResource = _soundBefore;
        }
    }

    internal static void On(Action<Stage> body) => EnbSlotWindowTests.With((rig, world, view) =>
    {
        world.AddItem(80, 0xE, world.Icon1, "Beam", 2);
        world.AddItem(uint.MaxValue, 0, -1, "Null Item");
        for (int i = 0; i < 20; i++) EnbItemsTestWorld.Set(&world.Equipped(i)->Item.ItemTemplateID, i < 5 ? 80 : i < 14 ? -1 : -2);
        rig.Said.Clear();
        var stage = new Stage(rig, world, view);
        Assert.Empty(rig.Said);
        try { body(stage); }
        finally { stage.Dispose(); }
        Assert.Empty(rig.Said);
        rig.Said.Clear();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ThePlacesAreThoseOfTheInstalledModel() => On(s =>
    {
        // bttn_0_00 to bttn_1_02, bank_0, bank_1 and bank_0_0 to bank_1_1.
        var numbers = new List<int>();
        for (int i = 0; i < 2; i++)
        {
            var bar = s.Bars.BarsAC[i];
            Assert.All(bar.Places10, p => Assert.True(p.Object30 is not null && p.Target64 is null));
            Assert.Equal(new[] { 0, 1, 2 }.Select(p => $"bttn_{i}_0{p}"), bar.Places10.Select(p => p.Object30!.GetName()!.Split('.')[^1].ToLowerInvariant()));
            Assert.Equal($"bank_{i}", bar.Toggle40.Object30!.GetName()!.Split('.')[^1].ToLowerInvariant());
            numbers.AddRange([bar.PressNumber50, bar.ReleaseNumber54, bar.ToggleNumber44]);
        }
        Assert.Equal([2, 5, 8, 9, 12, 15], numbers);
        Assert.All(s.Bars.BarsAC.SelectMany(bar => bar.Places10), p => Assert.NotEmpty(Encoding.Latin1.GetString(EnbGadget.TextOf(p.GetTooltip()))));
        Assert.False(s.Bars.BarsAC[0].Toggle40.IsEnabled());
        Assert.False(s.Bars.Open7C);
        s.Bars.Open();
        Assert.True(s.Bars.Open7C && s.Bars.Mesh84.Model1C!.PeekScene() is not null);
        s.Bars.Close();
        Assert.Null(s.Bars.Mesh84.Model1C.PeekScene());
        Assert.Empty(s.Sounds);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatTheShipHasComesIntoTheBarsByItself() => On(s =>
    {
        var window = s.Make();
        s.Bars.Open();
        window.SetView(s.View, false);
        // Five weapons: the first bar's two banks, in their order; each is heard. Written at once.
        Assert.Equal("0 1 2 | 3 4 - | - - - | - - -", s.All);
        Assert.Equal(5, s.Sounds.Count(n => n == "shortcut_created_sn_1.wav"));
        Assert.Equal((5, true), (window.Shortcuts.GadgetCount, window.Shortcuts.HasBeenCreated));
        // Only its gadget has what draws one.
        int[] Refs() => [.. Enumerable.Range(0, window.Shortcuts.GadgetCount).Select(i => ((EnbSlotRenderBase)window.Shortcuts.GetGadget(i).Render64!).RefCount).Distinct()];
        Assert.Equal([1], Refs());
        string saved = s.Disk.Text;
        Assert.Contains("[0_EQUIP]", saved);
        Assert.Contains("0_Bar=0\r\n0_Group=0\r\n0_Button=0\r\n0_Key=<0/>\r\n", saved);
        Assert.Contains("4_Bar=0\r\n4_Group=1\r\n4_Button=1\r\n4_Key=<4/>\r\nNum=5\r\nShortcutBeenCreated=yes\r\n", saved);
        // The last one came into the second bank, which is shown then.
        Assert.Equal((1, true), (s.Bars.BarsAC[0].Group4C, s.Bars.BarsAC[0].Toggle40.IsEnabled()));

        // What comes later comes to the first free place; what the player took out does not come back.
        s.Bars.BarsAC[0].Set(null, 1, 0, false);
        window.Data98!.Refresh();
        Assert.Equal("0 - 2 | 3 4 - | - - - | - - -", s.All);
        EnbItemsTestWorld.Set(&s.World.Equipped(14)->Item.ItemTemplateID, 80);
        window.Data98.Step();
        Assert.Equal("0 - 2 | 3 4 14 | - - - | - - -", s.All);
        Assert.Equal([0, 2, 3, 4, 14], window.InBar);
        // The first bar is full but for one: that one, then the second.
        EnbItemsTestWorld.Set(&s.World.Equipped(15)->Item.ItemTemplateID, 80);
        EnbItemsTestWorld.Set(&s.World.Equipped(16)->Item.ItemTemplateID, 80);
        window.Data98.Step();
        Assert.Equal("0 15 2 | 3 4 14 | 16 - - | - - -", s.All);

        // Another window on the same bars after the client was away: the same as before, without a sound.
        window.SetView(null, false);
        Assert.Equal("- - - | - - - | - - - | - - -", s.All);
        window.Release();
        s.Sounds.Clear();
        window = s.Make();
        window.SetView(s.View, false);
        Assert.Equal("0 15 2 | 3 4 14 | 16 - - | - - -", s.All);
        Assert.DoesNotContain("shortcut_created_sn_1.wav", s.Sounds);
        Assert.Equal([1], Refs());

        // Another item in a slot: its picture is another at once, in the bank that is not shown too.
        s.World.AddItem(81, 0xE, s.World.Icon2, "Lance", 2);
        s.Rig.Said.Clear();
        EnbTextureClass Icon(int gadget) => EnbRenderObjFunctions.GetTexture(((EnbSlotRenderBase)window.Shortcuts.GetGadget(gadget).Render64!).Mesh0C, 0)!;
        int[] slots = window.InBar;
        EnbTextureClass[] before = [.. slots.Select((_, i) => Icon(i))];
        Assert.Single(before.Distinct());
        foreach (int slot in slots) EnbItemsTestWorld.Set(&s.World.Equipped(slot)->Item.ItemTemplateID, 81);
        window.Data98!.Step();
        Assert.Equal(slots, window.InBar);
        Assert.All(slots.Select((_, i) => (before[i], Icon(i))), x => Assert.NotSame(x.Item1, x.Item2));
        window.SetView(null, false);
        window.Release();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WhoHadShortcutsBeforeGetsNoneByItself() => On(s =>
    {
        s.Disk.Text = "[7_OTHER]\r\nNum=0\r\n\r\n[0_EQUIP]\r\nShortcutBeenCreated=yes\r\nNum=5\r\n0_Bar=1\r\n0_Group=1\r\n0_Button=2\r\n0_Key=<3/>\r\n1_Group=0\r\n1_Button=0\r\n1_Key=<1/>\r\n2_Bar=0\r\n2_Button=0\r\n3_Bar=0\r\n3_Group=0\r\n4_Bar=0\r\n4_Group=0\r\n4_Button=1\r\n4_Key=<2/>\r\n";
        var window = s.Make();
        Assert.Equal([$"{0x14E}", $"{0x152}", $"{0x156}"], s.Rig.Said);
        s.Rig.Said.Clear();
        // Nothing before the bars are open.
        window.SetView(s.View, false);
        Assert.Equal("- - - | - - - | - - - | - - -", s.All);
        s.Bars.Open();
        window.Data98!.Refresh();
        Assert.Equal("- 2 - | - - - | - - - | - - 3", s.All);
        // The bank that is shown stays: they are put there without showing them.
        Assert.Equal((0, 0), (s.Bars.BarsAC[0].Group4C, s.Bars.BarsAC[1].Group4C));
        Assert.True(s.Bars.BarsAC[1].Toggle40.IsEnabled());
        window.SetView(null, false);
        window.Release();
        // The section of somebody else is still there.
        Assert.Contains("[7_OTHER]\r\nNum=0\r\n", s.Disk.Text);
        Assert.Contains("Num=2\r\nShortcutBeenCreated=yes", s.Disk.Text);
        // Nothing of the five that were there before.
        Assert.DoesNotContain("4_Bar", s.Disk.Text);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void IntoClosedBarsNothingIsHeard() => On(s =>
    {
        var window = s.Make();
        window.SetView(s.View, false);
        window.SetView(null, false);
        Assert.Contains("Num=0\r\nShortcutBeenCreated=no\r\n", s.Disk.Text);
        window.SetView(s.View, false);
        window.Shortcuts.AddAndSave(1, s.Bars.BarsAC[0].Places10[0]);
        Assert.Equal("1 - - | - - - | - - - | - - -", s.All);
        Assert.DoesNotContain("shortcut_created_sn_1.wav", s.Sounds);
        Assert.Equal(["0"], s.Rig.Said); // the place is in no scene (00B821B8)
        s.Rig.Said.Clear();
        Assert.Contains("Num=1\r\nShortcutBeenCreated=yes\r\n", s.Disk.Text);
        window.SetView(null, false);
        window.Release();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatLiesInNoPlaceGoesWithTheNextWriting() => On(s =>
    {
        var window = s.Make();
        s.Bars.Open();
        window.SetView(s.View, false);
        var bar = s.Bars.BarsAC[0];
        // Two that stood beside each other.
        bar.Set(null, 0, 0, false);
        bar.Set(null, 1, 0, false);
        window.Shortcuts.AddAndSave(0, s.Bars.BarsAC[1].Places10[2]);
        Assert.Equal([2, 3, 4, 0], window.InBar);
        Assert.Equal("- - 2 | 3 4 - | - - 0 | - - -", s.All);
        // One that the mouse holds stays, and is in no bar (line 0x19B).
        EnbGadget? before = EnbGadget.StickyLeft;
        EnbGadget.StickyLeft = window.Shortcuts.GetGadget(0);
        bar.Set(null, 2, 0, false);
        window.Shortcuts.AddAndSave(1, s.Bars.BarsAC[1].Places10[1]);
        Assert.Equal([2, 3, 4, 0, 1], window.InBar);
        Assert.Equal([$"{0x19B}"], s.Rig.Said);
        s.Rig.Said.Clear();
        EnbGadget.StickyLeft = before;
        window.Shortcuts.AddAndSave(2, s.Bars.BarsAC[1].Places10[0]);
        Assert.Equal([3, 4, 0, 1, 2], window.InBar);
        window.SetView(null, false);
        window.Release();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatHasNoRoomLeavesNothing() => On(s =>
    {
        for (int i = 0; i < 20; i++) EnbItemsTestWorld.Set(&s.World.Equipped(i)->Item.ItemTemplateID, 80);
        s.Bars.Open();
        (uint, int, int) Once()
        {
            s.Disk.Shortcuts = null;
            foreach (var bar in s.Bars.BarsAC) bar.SetGroup(0);
            var window = s.Make();
            window.SetView(s.View, false);
            Assert.Equal("0 1 2 | 3 4 5 | 6 7 8 | 9 10 11", s.All);
            Assert.Equal(12, window.Shortcuts.GadgetCount);
            window.SetView(null, false);
            window.Release();
            return (EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks(), (int)EnbManagedHandles.Live, EnbMaterialBlocks.LiveOfThread);
        }
        Once();
        Once();
        var before = Once();
        Assert.Equal(before, Once());
        for (int i = 14; i < 20; i++) EnbItemsTestWorld.Set(&s.World.Equipped(i)->Item.ItemTemplateID, -2);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ASlotThatIsNewButLiesInTheBarsAlreadyIsOnlyWritten() => On(s =>
    {
        s.Disk.Text = "[0_EQUIP]\r\nShortcutBeenCreated=yes\r\nNum=1\r\n0_Bar=0\r\n0_Group=0\r\n0_Button=0\r\n0_Key=<2/>\r\n";
        var window = s.Make();
        window.Can = slot => slot == 3;
        s.Bars.Open();
        window.SetView(s.View, false);
        Assert.Equal("2 - - | - - - | - - - | - - -", s.All);
        // The bank behind the last one with something in it is shown too, empty.
        var bar = s.Bars.BarsAC[0];
        s.Bars.OnAction(bar.ToggleNumber44);
        Assert.Equal((1, true), (bar.Group4C, bar.Toggle40.IsEnabled()));
        s.Bars.OnAction(bar.ToggleNumber44);
        Assert.Equal((0, true), (bar.Group4C, bar.Toggle40.IsEnabled()));
        int written = s.Disk.Written;
        window.Data98!.Refresh();
        Assert.Equal(written, s.Disk.Written);
        window.Can = slot => slot is 2 or 3;
        window.Data98.Refresh();
        Assert.Equal(("2 - - | - - - | - - - | - - -", written + 1), (s.All, s.Disk.Written));
        // One that can have none loses nothing, and is new when it can again.
        window.Can = _ => false;
        window.Data98.Refresh();
        window.Can = slot => slot == 4;
        window.Data98.Refresh();
        Assert.Equal(("2 4 - | - - - | - - - | - - -", written + 2), (s.All, s.Disk.Written));
        window.SetView(null, false);
        window.Release();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatCannotBeMadeAnyMoreIsLeftOut() => On(s =>
    {
        s.Disk.Text = "[0_EQUIP]\r\nShortcutBeenCreated=yes\r\nNum=4\r\n3_Bar=1\r\n3_Group=0\r\n3_Button=0\r\n3_Key=x\r\n0_Bar=0\r\n0_Group=0\r\n0_Button=0\r\n0_Key=x\r\n1_Bar=0\r\n1_Group=0\r\n1_Button=1\r\n1_Key=<2/>\r\n2_Bar=0\r\n2_Group=0\r\n2_Button=2\r\n2_Key=x\r\n";
        var window = s.Make();
        s.Bars.Open();
        s.Rig.Said.Clear();
        window.SetView(s.View, false);
        Assert.Equal("- 2 - | - - - | - - - | - - -", s.All);
        // Asserted behind one that could be made, not before it.
        Assert.Equal([$"{0xA6}", $"{0xA6}"], s.Rig.Said.Where(line => line == $"{0xA6}"));
        s.Rig.Said.Clear();
        window.SetView(null, false);
        window.Release();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheFileSaysWhoseTheyAre() => On(s =>
    {
        var name = &((EnbShipAuxData*)s.World.Ship!.AuxDataTree)->Name;
        EnbRuntimeHeap.Free(name->Value);
        fixed (byte* text = "Ada\0"u8) name->Value = EnbRuntimeHeap.StrDup(text);
        name->Property.State = 1;
        s.World.Player = s.World.Ship;
        var window = s.Make();
        s.Bars.Open();
        window.SetView(s.View, false);
        Assert.Contains("[0_EQUIP]\r\nName=Ada\r\n0_Bar=0\r\n", s.Disk.Text);
        window.SetView(null, false);
        window.Release();
        s.World.Player = null;
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheNameIsTakenWhenTheWindowIsMade() => On(s =>
    {
        var name = &((EnbShipAuxData*)s.World.Ship!.AuxDataTree)->Name;
        EnbRuntimeHeap.Free(name->Value);
        fixed (byte* text = "Ada\0"u8) name->Value = EnbRuntimeHeap.StrDup(text);
        name->Property.State = 1;
        s.World.Player = s.World.Ship;
        var window = s.Make();
        s.World.Player = null;              // later there is none
        window.SetView(s.View, false);
        window.SetView(null, false);
        window.Release();
        Assert.Contains("[0_EQUIP]\r\nName=Ada\r\n", s.Disk.Text);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void OnlyTheSlotsThereAreAreAsked() => On(s =>
    {
        var window = s.Make();
        List<int> asked = [];
        window.Can = slot =>
        {
            asked.Add(slot);
            return false;
        };
        s.Bars.Open();
        window.SetView(s.View, false);
        int slots = window.Data98!.GetSlotCount();
        Assert.True(slots > 1 && asked.Count >= slots && asked.Count % slots == 0, asked.Count.ToString());
        Assert.Equal(asked.Select((_, i) => i % slots), asked);      // each of them once in every round
        window.SetView(null, false);
        window.Release();
    });

    /// <summary>What was read and never came into the bars, for these were not open, is lost with the next writing (as in retail).</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhatNeverCameIntoTheBarsIsLost() => On(s =>
    {
        s.Disk.Text = "[0_EQUIP]\r\nShortcutBeenCreated=yes\r\nNum=1\r\n0_Bar=0\r\n0_Group=0\r\n0_Button=0\r\n0_Key=<2/>\r\n";
        var window = s.Make();
        Assert.Equal(1, window.Shortcuts.Entries.Length);
        window.SetView(s.View, false);
        window.SetView(null, false);
        Assert.Contains("Num=0\r\n", s.Disk.Text);
        Assert.DoesNotContain("0_Key", s.Disk.Text);
        window.Shortcuts.Attach(null);      // into no bars, without a name: nothing
        Assert.Empty(s.Rig.Said);
        window.Release();
    });

    /// <summary>A place no bar has (lines 0x150 and 0xA0): nothing of the gadget stays behind. And the gadgets that are made are drawn with the camera of the interface.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AShortcutForNoPlaceIsFreed() => On(s =>
    {
        s.Bars.Open();
        (uint, int, int, int, int) before = default;
        for (int i = 0; i < 12; i++)
        {
            foreach (var bar in s.Bars.BarsAC) bar.SetGroup(0);
            s.Disk.Text = "[0_EQUIP]\r\nShortcutBeenCreated=yes\r\nNum=2\r\n0_Bar=7\r\n0_Group=0\r\n0_Button=0\r\n0_Key=<2/>\r\n1_Bar=0\r\n1_Group=0\r\n1_Button=1\r\n1_Key=<3/>\r\n";
            var window = s.Make();
            window.SetView(s.View, false);
            Assert.Equal("- 3 - | - - - | - - - | - - -", s.All);
            Assert.Equal([$"{0x150}", $"{0xA0}"], s.Rig.Said);
            s.Rig.Said.Clear();
            var layer = window.Shortcuts.GetGadget(0).Layer38;
            Assert.Same(s.View.GetUiCamera(), layer.Camera20);
            Assert.Same(s.View.GetScene(), layer.Scene1C);
            window.SetView(null, false);
            window.Release();
            var now = (EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks(), EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, (int)EnbSignalMap.Interface.Count, (int)EnbManagedHandles.Live);
            if (i == 5) before = now;
            else if (i > 5) Assert.Equal(before, now);
        }
    });

    /// <summary>The number 1, which nothing sends: the place under the mouse is emptied, in the bank that is shown, and nothing is reported.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ThePlaceUnderTheMouseIsEmptied() => On(s =>
    {
        var window = s.Make();
        s.Bars.Open();
        window.SetView(s.View, false);
        s.World.Gadgets1278 = s.View.Gadgets2C;
        var under = s.View.Gadgets2C!.UnderMouse3C;
        under.Erase(0, under.Count);
        Assert.False(s.Bars.OnAction(1));
        Assert.Equal("0 1 2 | 3 4 - | - - - | - - -", s.All);
        var place = s.Bars.BarsAC[0].Places10[1];
        place.Flags2C |= 0x34u;
        under.PushBack(place);
        Assert.False(s.Bars.OnAction(1));
        Assert.Equal("0 1 2 | 3 - - | - - - | - - -", s.All);
        Assert.Empty(s.Rig.Said);
        under.Erase(0, under.Count);
        s.World.Gadgets1278 = null;
        window.SetView(null, false);
        window.Release();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void SkillsComeIntoTheSecondBar() => On(s =>
    {
        for (int i = 0; i < 61; i++) EnbItemsTestWorld.Set(&((EnbSkillAuxData*)s.World.Rpg->Skills.Begin[i])->Availability, new EnbSkillAvailability { Value0 = 2 });
        for (int i = 0; i < 61; i++) EnbItemsTestWorld.Set(&((EnbSkillAuxData*)s.World.Rpg->Skills.Begin[i])->Level, 9);
        EnbItemsTestWorld.Set(&s.World.Rpg->SkillPowerupAbilityNumber, -1);
        int[] used = [.. Enumerable.Range(0, EnbSkillNames.Count).Where(i => EnbSkillAbilities.OfSkill(i).ActivatedCount10 > 0).Take(2)];
        s.Rig.Said.Clear();
        s.Bars.Open();
        var window = s.Make(true);
        window.Can = used.Contains;
        window.SetView(s.View, false);
        Assert.Equal($"- - - | - - - | {used[0]} {used[1]} - | - - -", s.All);
        string name = Encoding.Latin1.GetString(EnbGadget.TextOf(EnbSkillNames.GetName(used[1])));
        Assert.Contains($"1_Key=<{used[1]}/><{name}/><", s.Disk.Text);
        // The ability is kept too.
        var render = (EnbSkillRender)window.Shortcuts.GetGadget(0).Render64!;
        int first = EnbSkillAbilities.OfSkill(used[0]).Abilities[0].Id10;
        render.SetAbility(first, true);
        window.SetView(null, false);
        window.Release();
        window = s.Make(true);
        window.Can = used.Contains;
        window.SetView(s.View, false);
        Assert.Equal((used[0], first), (window.Shortcuts.GetGadget(0).GetSlot(), ((EnbSkillRender)window.Shortcuts.GetGadget(0).Render64!).Ability34));
        window.SetView(null, false);
        window.Release();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheBanksGoRound() => On(s =>
    {
        var window = s.Make();
        s.Bars.Open();
        window.SetView(s.View, false);
        var bar = s.Bars.BarsAC[0];
        s.Sounds.Clear();
        Assert.Equal(1, bar.Group4C);
        Assert.Equal([3, 4, -1], bar.Places10.Select(p => p.Target64 is EnbSlotGadget g ? g.GetSlot() : -1));
        // The places of the model are worked out anew with another bank.
        var model = s.Bars.Mesh84.Model1C!;
        var part = bar.Places10[0].Object30!;
        model.ValidateTransform();
        part.ValidateTransform();
        var at = part.Transform;
        part.Transform.M14 += 100f;
        model.Bits &= ~EnbRenderObjBits.SubObjectTransformsDirty;
        bar.SetGroup(1);
        part.ValidateTransform();
        Assert.NotEqual(at, part.Transform);
        Assert.True(s.Bars.OnAction(bar.ToggleNumber44));
        model.ValidateTransform();
        part.ValidateTransform();
        Assert.Equal(at, part.Transform);
        Assert.Equal((0, 0), (bar.Group4C, bar.Toggle40.Group6C));
        bool IsHidden(string name)
        {
            var picture = s.Bars.Mesh84.FindSubObject(name)!;
            bool hidden = picture.IsHidden();
            picture.ReleaseRef();
            return hidden;
        }
        Assert.Equal((false, true), (IsHidden("bank_0_0"), IsHidden("bank_0_1")));
        var said = new EnbUiButtonGadget(null, 0, 0);
        said.SetLocalizedTooltip("UI_SCUT\0"u8, "GROUP_0\0"u8);
        Assert.Equal(Encoding.Latin1.GetString(EnbGadget.TextOf(said.GetTooltip())), Encoding.Latin1.GetString(EnbGadget.TextOf(bar.Toggle40.GetTooltip())));
        said.SetLocalizedTooltip("UI_SCUT\0"u8, "GROUP_1\0"u8);
        Assert.NotEqual(Encoding.Latin1.GetString(EnbGadget.TextOf(said.GetTooltip())), Encoding.Latin1.GetString(EnbGadget.TextOf(bar.Toggle40.GetTooltip())));
        EnbGadget.Destroy(said);
        Assert.Equal([0, 1, 2], bar.Places10.Select(p => ((EnbSlotGadget)p.Target64!).GetSlot()));
        // By the event of the button, as the view gives it to the window.
        EnbInputEvent press = new() { Key = (ushort)bar.Toggle40.GetNumber() };
        Assert.True(s.View.Dispatcher04.Dispatch(ref press));
        Assert.Equal(1, bar.Group4C);
        Assert.Equal(["SR_generalclick04.wav", "bank_toggle_b_sn_1.wav", "SR_generalclick04.wav", "bank_toggle_a_sn_1.wav"], s.Sounds);
        // The other bar has one bank as long as nothing lies in it.
        var second = s.Bars.BarsAC[1];
        s.Bars.OnAction(second.ToggleNumber44);
        Assert.Equal((0, false), (second.Group4C, second.Toggle40.IsEnabled()));

        // As long as Alt is held the others are shown.
        var keyboard = EnbInputHandlers.Keyboard;
        try
        {
            var keys = new Keys();
            EnbInputHandlers.Keyboard = keys;
            s.Step();
            Assert.Equal(1, bar.Group4C);
            keys.Alt = true;
            s.Step();
            s.Step();
            Assert.Equal((0, 0), (bar.Group4C, second.Group4C));
            keys.Alt = false;
            s.Step();
            s.Step();
            Assert.Equal((1, 0), (bar.Group4C, second.Group4C));
        }
        finally { EnbInputHandlers.Keyboard = keyboard; }
        bar.SetGroup(-1);
        Assert.Equal(1, bar.Group4C);
        bar.SetGroup(-4);
        Assert.Equal(0, bar.Group4C);
        window.SetView(null, false);
        window.Release();
        // Nothing is left: one bank.
        bar.SetGroup(1);
        Assert.Equal((0, false), (bar.Group4C, bar.Toggle40.IsEnabled()));
    });

    /// <summary>The player's keys: which names a window asks for.</summary>
    private sealed class PlayerKeys : IEnbControlKeys, IEnbClientKeys
    {
        public readonly List<string> Has = [];
        public nuint SignalKey { get; } = EnbSignalMap.NewKey(0x10);
        public bool SetKeyId(ref readonly EnbHeapString module, ref readonly EnbHeapString name, int id) => false;
        public int FindKeyId(IEnbInterfaceClient of, ref readonly EnbHeapString module, ref EnbInputEvent e) => -1;
        public IEnbClientKeys? GetClientKeys(IEnbInterfaceClient? of) => this;
        public int AddKeys(EnbWindowKeys list, ReadOnlySpan<byte> name, int id, ushort flags = 0)
        {
            Has.Add($"{Encoding.ASCII.GetString(name)}|{flags:X} {id}");
            return 1;
        }
        public int RemoveKeys(EnbWindowKeys list, ReadOnlySpan<byte> name, ushort flags = 0)
        {
            string start = $"{Encoding.ASCII.GetString(name)}|{flags:X} ";
            Assert.Equal(1, Has.RemoveAll(line => line.StartsWith(start)));
            return 1;
        }
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void SixKeysPressThePlacesAloneAndWithAlt() => On(s =>
    {
        var before = EnbChatGadget.Keys;
        var keys = new PlayerKeys();
        EnbChatGadget.Keys = keys;
        try
        {
            s.Bars.Open();
            var expected = new List<string>();
            for (int i = 0; i < 6; i++)
            {
                int press = i < 3 ? 2 + i : 9 + i - 3;
                foreach (int alt in (int[])[0, 0x400]) expected.AddRange([$"Use Slot {i + 1}|{alt:X} {press}", $"Use Slot {i + 1}|{alt | 0x1000:X} {press + 3}"]);
            }
            Assert.Equal(expected.Order(), keys.Has.Order());
            s.Bars.Close();
            Assert.Empty(keys.Has);
        }
        finally { EnbChatGadget.Keys = before; }
    });

    private sealed class Keys : EnbKeyboardHandler
    {
        public bool Alt;
        public override bool Query(int key, int withModifiers) => key == 0x12 && withModifiers == 0 && Alt;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void AKeyPressesTheContentsOfAPlace() => On(s =>
    {
        var window = s.Make();
        s.Bars.Open();
        window.SetView(s.View, false);
        var bar = s.Bars.BarsAC[0];
        bar.SetGroup(0);
        var place = bar.Places10[1];
        EnbGadget? before = EnbGadget.StickyLeft;
        Assert.True(s.Bars.OnAction(bar.PressNumber50 + 1));
        Assert.True(place.KeyHeld6C);
        Assert.Same(before, EnbGadget.StickyLeft);
        // Held already, and a place without contents: nothing more, but it is used up.
        Assert.True(s.Bars.OnAction(bar.PressNumber50 + 1));
        Assert.True(s.Bars.OnAction(s.Bars.BarsAC[1].PressNumber50));
        Assert.False(s.Bars.BarsAC[1].Places10[0].KeyHeld6C);
        Assert.True(s.Bars.OnAction(bar.ReleaseNumber54 + 1));
        Assert.False(place.KeyHeld6C);
        Assert.False(s.Bars.OnAction(bar.ReleaseNumber54 + 1));
        Assert.False(s.Bars.OnAction(99));
        Assert.False(s.Bars.OnAction(1));
        // Not while he cannot act.
        s.World.Incapacitated = true;
        Assert.True(s.Bars.OnAction(bar.PressNumber50 + 1));
        Assert.False(place.KeyHeld6C);
        Assert.Equal(["17 Cannot perform action while incapacitated."], s.World.Chat);
        s.World.Incapacitated = false;
        window.SetView(null, false);
        window.Release();
    });

    /// <summary>Contents that say what they are told.</summary>
    private sealed class Contents(EnbRenderObjClass? robj, in EnbRenderLayer layer) : EnbRenderObjectGadget(robj, in layer, 5)
    {
        public readonly List<uint> Told = [];
        /// <summary>Who held the left button meanwhile.</summary>
        public readonly List<EnbGadget?> Held = [];
        public override bool OnEvent(ref EnbInputEvent e, float x, float y, uint events)
        {
            Told.Add(events);
            Held.Add(StickyLeft);
            return true;
        }
    }

    private sealed class Drag(IEnbInterfaceMouse mouse) : EnbMouseDrag(mouse)
    {
        public override bool Step(float x, float y) => StepHere(x, y);
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void AKeyIsAPressAndARelease() => On(s =>
    {
        s.Bars.Open();
        var bar = s.Bars.BarsAC[0];
        var layer = new EnbRenderLayer();
        layer.SetScene(s.View.GetScene());
        layer.SetCamera(s.View.GetUiCamera());
        var contents = new Contents(bar.Places10[1].Object30, in layer);
        layer.Release();
        Assert.True(bar.Set(contents, 1, 0, false));
        // Somebody else holds the left button: put aside for the while, nobody at the press, the contents at the release.
        var before = EnbGadget.StickyLeft;
        EnbGadget.StickyLeft = bar.Toggle40;
        s.Bars.OnAction(bar.PressNumber50 + 1);
        s.Bars.OnAction(bar.PressNumber50 + 1); // held already
        Assert.Same(bar.Toggle40, EnbGadget.StickyLeft);
        Assert.Equal([0x1001u], contents.Told);
        s.Bars.OnAction(bar.ReleaseNumber54 + 1);
        s.Bars.OnAction(bar.ReleaseNumber54 + 1);
        Assert.Equal([0x1001u, 0x1004u], contents.Told);
        Assert.Equal([null, contents], contents.Held);
        Assert.Same(bar.Toggle40, EnbGadget.StickyLeft);
        EnbGadget.StickyLeft = before;
        Assert.True(bar.Set(null, 1, 0, false));
        EnbGadget.Destroy(contents);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatIsDraggedAwayLeavesItsPlace() => On(s =>
    {
        var window = s.Make();
        s.Bars.Open();
        window.SetView(s.View, false);
        var bar = s.Bars.BarsAC[0];
        bar.SetGroup(0);
        var place = bar.Places10[1];
        // Pressed, and nothing is dragged: he holds it no more.
        bar.SetActiveShortcut(place);
        s.Step();
        Assert.Null(bar.Active48);
        Assert.Equal("0 1 2 | 3 4 - | - - - | - - -", s.All);
        // It stays until the drag moves.
        s.World.Mouse ??= new EnbItemsTestWorld.Pointer();
        var drag = new Drag(s.World.Mouse);
        drag.Begin();
        bar.SetActiveShortcut(place);
        s.Step();
        Assert.Same(place, bar.Active48);
        Assert.Equal("0 1 2 | 3 4 - | - - - | - - -", s.All);
        Assert.True(drag.Step(s.World.Mouse.Place14.X + 0.5f, 0f));
        s.Step();
        Assert.Null(bar.Active48);
        Assert.Equal("0 - 2 | 3 4 - | - - - | - - -", s.All);
        drag.Cancel();
        drag.Destroy();
        window.SetView(null, false);
        window.Release();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatDoesNotFitIsRefused() => On(s =>
    {
        var window = s.Make();
        s.Bars.Open();
        window.SetView(s.View, false);
        var gadget = window.Shortcuts.GetGadget(0);
        var bar = s.Bars.BarsAC[0];
        Assert.False(s.Bars.AddToBar(gadget, 2));
        Assert.False(s.Bars.Put(gadget, -1, 0, 0));
        Assert.Equal([$"{0x145}", $"{0x150}"], s.Rig.Said);
        s.Rig.Said.Clear();
        Assert.True(s.Bars.Find(gadget, out int where, out int group, out int place));
        Assert.Equal((0, 0, 0), (where, group, place));
        Assert.True(s.Bars.Find(window.Shortcuts.GetGadget(4), out where, out group, out place));
        Assert.Equal((0, 1, 1), (where, group, place));
        // Both bars have a free place in their first bank: the first bar's.
        bar.SetGroup(0);
        bar.Set(null, 0, 0, false);
        Assert.True(s.Bars.AddAnywhere(gadget));
        Assert.Equal("0 1 2 | 3 4 - | - - - | - - -", s.All);
        bar.SetGroup(1);
        // Out of its place, and into another: the place the player shows the bar.
        bar.Places10[2].PutHere(null);
        window.Shortcuts.AddAndSave(1, bar.Places10[2]);
        Assert.Equal("0 1 2 | 3 4 1 | - - - | - - -", s.All);
        Assert.Contains("5_Bar=0\r\n5_Group=1\r\n5_Button=2\r\n5_Key=<1/>", s.Disk.Text);
        // One that may have none gets none.
        window.Can = slot => slot != 5;
        window.Shortcuts.AddAndSave(5, bar.Places10[0]);
        Assert.Equal("0 1 2 | 3 4 1 | - - - | - - -", s.All);
        bar.Toggle40.SetGroup(-1);
        bar.Toggle40.SetGroup(2);
        Assert.Equal([$"{0x3EC}", $"{0x3ED}"], s.Rig.Said);
        s.Rig.Said.Clear();
        window.SetView(null, false);
        window.Release();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AHundredTimesNothingIsLeftBehind() => On(s =>
    {
        (uint, int, int, int, int) before = default;
        for (int i = 0; i < 104; i++)
        {
            var window = s.Make();
            s.Bars.Open();
            window.SetView(s.View, false);
            s.Step();
            window.SetView(null, false);
            window.Release();
            s.World.Bar = null;
            s.Bars.SetView(null, false);
            s.Bars.Release();
            s.MakeBars();
            var now = (EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks(), EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, (int)EnbSignalMap.Interface.Count, (int)EnbManagedHandles.Live);
            if (i == 7) before = now;
            else if (i > 7) Assert.Equal(before, now);
        }
        var last = s.Make();
        s.Bars.Open();
        last.SetView(s.View, false);
        s.World.Known();
        s.Step();
        last.Data98!.Step();
        EnbAllocations.None(300, () =>
        {
            s.World.Now++;
            s.Step();
            last.Data98.Step();
        });
        last.SetView(null, false);
        last.Release();
    });
}
