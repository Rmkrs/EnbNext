using System.Text;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The vault (ui_vault.cpp), with the installed model VAULT00, its texts and styles.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbInventoryInterfaceTests : IDisposable
{
    private static readonly List<string> s_sounds = [];
    private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _soundsBefore = EnbRslSoundSystem.LoadAudioResource;
    private readonly IEnbFileFactory? _writingBefore = EnbIniClass.WritingFiles;
    private readonly IEnbInputHost? _hostBefore = EnbInputHandlers.Host;

    public EnbInventoryInterfaceTests()
    {
        EnbInputHandlers.Host = new EnbInputGadgetTests.Window();
        s_sounds.Clear();
        EnbRslSoundSystem.LoadAudioResource = static (name, kind) =>
        {
            s_sounds.Add(EnbRslSoundSystem.Text(name));
            return null;
        };
    }

    public void Dispose()
    {
        EnbRslSoundSystem.LoadAudioResource = _soundsBefore;
        EnbIniClass.WritingFiles = _writingBefore;
        EnbInputHandlers.Host = _hostBefore;
    }

    private static EnbItemAuxData* Kept(EnbItemsTestWorld world, int slot) => (EnbItemAuxData*)((EnbLocalPlayerAuxData*)world.Tree)->SecureInventory.Begin[slot];

    private static void With(Action<Rig, EnbItemsTestWorld, EnbSlotWindowTests.View> body) => EnbSlotWindowTests.With((rig, world, view) =>
    {
        EnbSlotWindowTests.Fill(world, 0);
        int slots = (int)(((EnbLocalPlayerAuxData*)world.Tree)->SecureInventory.End - ((EnbLocalPlayerAuxData*)world.Tree)->SecureInventory.Begin);
        for (int i = 0; i < slots; i++)
        {
            EnbItemsTestWorld.Set(&Kept(world, i)->ItemTemplateID, i >= 60 ? -2 : i % 3 == 2 ? -1 : 70);
            EnbItemsTestWorld.Set(&Kept(world, i)->StackCount, i + 1);
        }
        world.Gadgets1278 = view.Gadgets2C;
        world.IsStationShown = true; // in space the vault is only looked at
        world.OptionsManager = EnbOptionsManager.Load(9, default, new EnbControlKeysTests.Disk());
        rig.Said.Clear();
        s_sounds.Clear();
        body(rig, world, view);
        world.OptionsManager?.Destroy();
    });

    private static void Close(EnbInterfaceWindow window)
    {
        window.SetView(null, false);
        window.Release();
    }

    private static void Frame(Rig rig, EnbUiView view, uint milliseconds = 20)
    {
        rig.Pass(milliseconds);
        view.UpdateView();
    }

    private static string Tooltip(EnbGadget gadget) => Encoding.Latin1.GetString(EnbGadget.TextOf(gadget.GetTooltip()));
    private static int[] Slots(EnbSlotWindow window) => [.. Enumerable.Range(0, window.GadgetCount).Select(i => window.GetGadget(i)!.GetSlot())];
    private static string KindOf(EnbSlotWindow window, int place) => ((EnbInventoryRender)window.GetGadget(place)!.Render64!).Kind44.ToString();

    private static EnbVaultWindow Vault(EnbItemsTestWorld world, EnbUiView? view)
    {
        var window = new EnbVaultWindow(world);
        window.Load();
        if (view is not null) window.SetView(view, true);
        return window;
    }

    private static string TextOption(EnbOptionsManager options, string name)
    {
        EnbHeapString text = default;
        text.Construct();
        options.GetString(Encoding.ASCII.GetBytes(name), ref text);
        string s = text.ToString();
        text.Destruct();
        return s;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void TheVaultHasItsPartsInTheInstalledModel() => With((rig, world, view) =>
    {
        var window = Vault(world, view);
        Assert.Empty(rig.Said);
        var model = window.ModelD0!;
        Assert.Equal((36, EnbInventoryWindowKind.PlayerVault, 3), (window.GadgetCount, window.KindBC, window.InventoryC0));
        Assert.Equal(Enumerable.Range(0, 36), Slots(window));
        // What the installed file says for a name, through a button of its own.
        string TipOf(string name)
        {
            var other = new EnbUiButtonGadget(null, 0x55, 3);
            other.SetLocalizedTooltip("UI_VAULT\0"u8, Encoding.ASCII.GetBytes(name + "\0"));
            string tip = Tooltip(other);
            EnbGadget.Destroy(other);
            return tip;
        }
        Assert.NotEqual(TipOf("BUTTON01"), TipOf(""));
        string[] parts = ["EXIT", "BUTTON01", "BUTTON01"];
        uint[] events = [0x55, 5, 0x50];
        for (int i = 0; i < 3; i++)
        {
            var part = model.GetSubObjectByName(parts[i]);
            var button = window.GetButton(i)!;
            Assert.NotNull(part);
            Assert.Same(part, button.Object30);
            Assert.Equal((events[i], 3u, window.GetGadget(0)!.Sort0C), (button.EventMask10, button.Looks60, button.Sort0C));
            Assert.NotEmpty(Tooltip(button));
            Assert.Equal(TipOf(i == 0 ? "EXIT" : "BUTTON01"), Tooltip(button));
            part.ReleaseRef();
        }
        Assert.NotEqual(0, model.GetBoneIndex("filter"));
        Assert.Equal((false, 6, 6, window.GetGadget(0)!.Sort0C), (window.Slider!.Horizontal84, window.Slider.VisibleNotches134, window.Slider.SlotsPerNotch130, window.Slider.Sort0C));
        Assert.Same(model, window.Slider.Slider60);
        var filter = window.FilterE0!;
        Assert.Same(window, filter.Local78);
        Assert.Equal((12, true, 0, "All", "Filter"), (filter.Count, filter.IsMenu114, filter.SelectedE0, Encoding.ASCII.GetString(window.KindEC), Rig.TextOf(filter.TitleD4.Text68)));
        Assert.True(filter.Open7C);
        var gadgets = new List<EnbGadget>();
        for (var all = new EnbGadgetIterator(view.Gadgets2C); all.Current() is { } gadget; all.Next()) if (gadget.Group08 == window.Key) gadgets.Add(gadget);
        Assert.Same(model, Assert.IsType<EnbWindowBackGadget>(gadgets[^1]).Object30);
        // Further down.
        Frame(rig, view);
        window.Slider.HitTest(0f, 0f); // which counts the slots
        window.Slider.SetValue(1f, false);
        Assert.Equal((6, 6), (window.FirstA8, Slots(window)[0]));
        window.Slider.SetValue(0f, false);
        // To the same view nothing; closed with its list.
        window.Close();
        Assert.False(window.Open7C || filter.Open7C);
        window.SetView(view, true);
        Assert.False(window.Open7C);
        window.Open();
        Assert.True(window.Open7C && filter.Open7C);
        window.Open();
        // Opened it stands in front of the others; open already it stays where it is.
        var second = Vault(world, view);
        window.Close();
        window.Open();
        Assert.False(view.Gadgets2C!.BringToFront(window.Key));
        Assert.True(view.Gadgets2C.BringToFront(second.Key));
        window.Open();
        Assert.True(view.Gadgets2C.BringToFront(window.Key));
        Close(second);
        s_sounds.Clear();
        Assert.True(window.OnAction(0x25));
        Assert.False(window.Open7C);
        Assert.Empty(s_sounds);
        Close(window);
        Assert.Null(EnbInterfaceLayoutMap.Instance!.Files.Find("fa_vault00a.ini"));
        Assert.Empty(rig.Said);

        // Never loaded: reported when it is to open.
        window = new EnbVaultWindow(world);
        window.Open();
        Assert.Equal([$"{0xB0}"], rig.Said);
        window.Release();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheVaultIsSortedAndAKindIsChosen() => With((rig, world, view) =>
    {
        var options = world.OptionsManager!;
        var disk = new EnbControlKeysTests.Disk();
        var window = Vault(world, view);
        Assert.Equal((0, false), (window.SortE4, window.ReverseE8));
        window.GetButton(1)!.StartFlash(false, view);
        window.GetButton(2)!.StartFlash(false, view);
        Assert.True(window.OnAction(0x26));
        Assert.Equal((false, true), (window.GetButton(1)!.Flash20.Present, window.GetButton(2)!.Flash20.Present));
        Assert.True(window.OnAction(0x27));
        Assert.False(window.GetButton(2)!.Flash20.Present);
        Assert.Equal([(3, 1, 4, 8, false), (3, 1, 4, 8, true)], world.Sorts);
        Assert.Equal(["0 Sorting Vault by name", "0 Reverse Sorting Vault by name"], world.Chat);
        Assert.Equal((1, true), (options.GetInteger("Inv_Sort_Vault"u8), options.GetBoolean("Inv_Sort_Vault_Reverse"u8)));
        // The hold has its own.
        Assert.Equal((0, false), (options.GetInteger("Inv_Sort_Cargo"u8), options.GetBoolean("Inv_Sort_Cargo_Reverse"u8)));
        window.OnAction(0x26);
        window.OnAction(0x26);
        window.OnAction(0x27);
        Assert.Equal((false, false), (window.ReverseE8, options.GetBoolean("Inv_Sort_Vault_Reverse"u8)));
        window.OnAction(0x27);
        Assert.Equal((0, 7), (window.SortE4, s_sounds.Count(s => s == "Roll_Select02b.wav") + 1));

        Assert.Equal(("All", "All"), (KindOf(window, 0), KindOf(window, 35)));
        // An item of another kind is masked at once.
        world.AddItem(71, 0xA, world.Icon1, "Rounds");
        EnbItemsTestWorld.Set(&Kept(world, 0)->ItemTemplateID, 71);
        Frame(rig, view);
        world.Tree->Property.Vt->NormalizeUpdatedState(&world.Tree->Property);
        bool Masked() => ((EnbInventoryRender)window.GetGadget(0)!.Render64!).Mask14!.GetContainer() is not null;
        Assert.False(Masked());
        s_sounds.Clear();
        var sort = new EnbLocalInterfaceSort(window);
        window.FilterE0!.Select(1); // which comes back as 0x2B
        sort.Close();
        Assert.True(Masked());
        Assert.True(window.OnAction(0x2A));
        Assert.Equal(["TextClick03.wav", "TextClick03.wav"], s_sounds);
        Assert.Equal(("Beams", "Beams", "Beams"), (KindOf(window, 0), KindOf(window, 35), Encoding.ASCII.GetString(window.KindEC)));
        Assert.Equal(("Beams", "All"), (TextOption(options, "Inv_Filter_Vault"), TextOption(options, "Inv_Filter_Cargo")));
        // The list moves twice as fast as another one, as in the hold.
        sort = new EnbLocalInterfaceSort(window);
        window.FilterE0.OnAction(1);
        sort.Close();
        Frame(rig, view);
        Assert.Equal(2f, MathF.Round(window.FilterE0.OutCC, 3));
        window.FilterE0.Shut();
        EnbIniClass.WritingFiles = disk;
        window.Close();
        Assert.Contains("Inv_Filter_Vault", Encoding.Latin1.GetString(Assert.Single(disk.Files).Value));
        disk.Files.Clear();
        window.Close();
        Assert.Empty(disk.Files);
        EnbIniClass.WritingFiles = null;
        Close(window);
        window = Vault(world, view);
        Assert.Equal(("Beams", 1, true), (KindOf(window, 3), window.FilterE0!.SelectedE0, window.ReverseE8));
        Assert.True(window.OnAction(1) && window.OnAction(0xFFF));
        Close(window);
        // The way it was sorted is kept as a number and looked for among the yes and no, where it is not: it begins with the first way.
        options.FindInteger("Inv_Sort_Vault"u8)->Value = 2;
        window = Vault(world, view);
        Assert.Equal(0, window.SortE4);
        Close(window);
        // Without options.
        world.OptionsManager = null;
        world.Sorts.Clear();
        window = Vault(world, view);
        window.OnAction(0x26);
        Assert.Equal((0, 0), (world.Sorts.Count, window.SortE4));
        Close(window);
        world.OptionsManager = options;
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheNumberBarNeverGetsLessThanOneAndKeepsWhatIsTypedInItsRoom() => With((rig, world, view) =>
    {
        var move = new EnbInventoryTransaction();
        move.SetView(view);
        var bar = move.Quantity08!;
        // A pile the packet says is below 0: refused before the bar is there, whose count of digits and whose typed number would not end.
        foreach (int count in new[] { -1, int.MinValue })
        {
            Assert.False(move.Start(1, 2, count, false, 3, -1));
            Assert.Equal((0, false, $"{0x7C}"), (move.State00, bar.IsEnabled(), Assert.Single(rig.Said)));
            rig.Said.Clear();
        }
        string Typed(string keys)
        {
            foreach (char key in keys)
            {
                var e = new EnbInputEvent { Key = key };
                bar.OnEvent(ref e, 0f, 0f, 0x100);
            }
            return bar.Count48.ToString();
        }
        // Each digit too many goes again.
        Assert.True(move.Start(1, 2, 250, false, 3, -1));
        Assert.Equal("30", Typed("300"));
        Assert.Equal("30", Typed("0000000"));
        move.Cancel();
        // As in retail more than 2^31 is a number below 0 (atoi), which only a pile of more than 300000000 lets in; the server is told so.
        Assert.True(move.Start(1, 2, int.MaxValue, false, 3, -1));
        Assert.Equal("-1294967296", Typed("3000000000"));
        bar.Done40 = true;
        move.Continue();
        Assert.Equal([(1, 2, 3, -1, -1294967296)], world.SentMoves);
        move.Destroy();
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheVaultLeavesNothingBehindAndAFrameMakesNoGarbage() => With((rig, world, view) =>
    {
        static uint Used() => EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;
        void Round(int i)
        {
            var window = Vault(world, view);
            if (i % 2 == 0) window.FilterE0!.Select(i % 12);
            Frame(rig, view);
            Close(window);
            s_sounds.Clear();
        }
        // The name of the kind is shared with the options: the count before its characters says who has it.
        byte* kind = world.OptionsManager!.FindString("Inv_Filter_Vault"u8)->Value.Ptr;
        byte shared = kind[-1];
        var first = Vault(world, view);
        Assert.Equal(shared + 1, kind[-1]);
        Close(first);
        Assert.Equal(shared, kind[-1]);
        for (int i = 0; i < 24; i++) Round(i);
        var before = (Used(), EnbManagedHandles.Live, EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, view.Gadgets2C!.GroupCount);
        for (int i = 0; i < 48; i++) Round(i);
        Assert.Equal(before, (Used(), EnbManagedHandles.Live, EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, view.Gadgets2C.GroupCount));
        world.Tree->Property.Vt->NormalizeUpdatedState(&world.Tree->Property);
        var open = Vault(world, view);
        for (int i = 0; i < 6; i++) Frame(rig, view);
        EnbAllocations.None(300, () => Frame(rig, view));
        Close(open);
        Assert.Empty(rig.Said);
    });
}
