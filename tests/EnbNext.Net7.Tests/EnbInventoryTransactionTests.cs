using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The wares of a vendor in their slots (inv_trade_render.cpp) and items on their way (inv_transaction.cpp).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbInventoryTransactionTests
{
    private sealed class View : EnbClientView;

    private sealed class Question : IEnbQuestion
    {
        public bool Open7C { get; set; }
        public string Name = "";
        public int Answer, Asked, Closed;
        public ReadOnlySpan<byte> Name18C => Encoding.ASCII.GetBytes(Name);
        public void Ask(ReadOnlySpan<byte> name) => (Open7C, Name, Asked) = (true, Encoding.ASCII.GetString(name), Asked + 1);
        public int TakeAnswer(ReadOnlySpan<byte> name) => Answer;
        public void Close() => (Open7C, Closed) = (false, Closed + 1);
    }

    private static uint Used => EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;

    private static void With(Action<Rig, EnbItemsTestWorld, View> body) => EnbItemPropertyTests.With((rig, world) =>
    {
        world.AddPlayer();
        var view = new View { Client4C = world };
        view.InitializeClientViewRenderResources();
        rig.Said.Clear();
        try { body(rig, world, view); }
        finally { view.ReleaseClientViewRenderResources(); }
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ItemsGoWhereTheyShall() => With((rig, world, view) =>
    {
        var question = new Question();
        world.Question34 = question;
        var move = new EnbInventoryTransaction();
        Assert.False(move.Start(1, 2, 3, true, 2, 4)); // no view
        move.SetView(view);
        Assert.Equal((0, false), (move.State00, move.Quantity08!.IsEnabled()));
        Assert.Same(view, move.View04);
        // The same view once more changes nothing; the bar stands in the front group.
        var made = move.Quantity08;
        move.SetView(view);
        Assert.Same(made, move.Quantity08);
        Assert.Equal(0x1000u, made.Flags2C & 0x3000u);

        // One, and all of a pile: at once.
        Assert.True(move.Start(1, 2, 1, false, 2, 4) && move.Start(1, 2, 30, true, 2, 4) && move.Start(5, 0, -1, true, 1, -1));
        Assert.Equal([(1, 2, 2, 4, 1), (1, 2, 2, 4, 30), (5, 0, 1, -1, -1)], world.SentMoves);
        world.SentMoves.Clear();

        // Some of a pile: the bar asks. Meanwhile nothing else starts.
        Assert.True(move.Start(1, 2, 30, false, 2, 4));
        var bar = move.Quantity08!;
        Assert.Equal((1, true, 30, 30), (move.State00, bar.IsEnabled(), bar.Most44, bar.Count48));
        // The bar was made in the base layer, and the layer of before is the current one again.
        move.Cancel();
        var layers = view.GetSortList()!;
        object other = new();
        layers.PushInterface(other);
        layers.SetCurrentInterface(other);
        Assert.True(move.Start(1, 2, 30, false, 2, 4));
        Assert.Same(other, layers.Current!.Interface);
        layers.PopInterface(other);
        layers.SetCurrentInterface(null);
        Assert.False(move.Start(1, 3, 1, false, 2, 5));
        move.Continue();
        Assert.Empty(world.SentMoves);
        (bar.Count48, bar.Done40) = (12, true);
        move.Continue();
        Assert.Equal((0, false), (move.State00, bar.IsEnabled()));
        Assert.Equal([(1, 2, 2, 4, 12)], world.SentMoves);
        world.SentMoves.Clear();
        // None of them after all.
        move.Start(1, 2, 30, false, 2, 4);
        (bar.Count48, bar.Done40) = (0, true);
        move.Continue();
        Assert.Equal((0, false), (move.State00, bar.IsEnabled()));

        // Away with it: the question first; no, yes, and neither.
        Assert.True(move.Start(1, 2, 1, false, 0xB, -1));
        Assert.Equal((2, 1, "UI_TRANSACTION_DUMP_ITEM", true), (move.State00, question.Asked, question.Name, move.IsQuestionOpen()));
        move.Continue();
        Assert.Equal((2, 1), (move.State00, question.Asked));
        question.Answer = 1;
        move.Continue();
        Assert.Equal((0, 1, false), (move.State00, question.Closed, move.IsQuestionOpen()));
        move.Start(1, 2, 1, false, 0xB, -1);
        Assert.Empty(world.SentMoves);
        Assert.Empty(rig.Said);
        question.Answer = 3;
        move.Continue();
        Assert.Equal((0, "219"), (move.State00, string.Join(' ', rig.Said)));
        rig.Said.Clear();
        question.Answer = 2;
        move.Start(1, 2, 1, false, 0xB, -1);
        move.Continue();
        Assert.Equal([(1, 2, 0xB, -1, 1)], world.SentMoves);
        world.SentMoves.Clear();
        // From these two it goes to the hold, unasked.
        move.Start(0xC, 2, 1, false, 0xB, -1);
        move.Start(0xE, 2, 1, false, 0xB, -1);
        Assert.Equal([(0xC, 2, 1, -1, 1), (0xE, 2, 1, -1, 1)], world.SentMoves);
        world.SentMoves.Clear();
        // Another question stands there: nothing is thrown away. The own one of before: nothing starts.
        int asked = question.Asked;
        (question.Open7C, question.Name) = (true, "OTHER");
        Assert.True(move.Start(1, 2, 1, false, 0xB, -1));
        Assert.Equal((0, asked), (move.State00, question.Asked));
        question.Name = "UI_TRANSACTION_DUMP_ITEM";
        Assert.False(move.Start(1, 2, 1, false, 2, 4));
        question.Open7C = false;
        Assert.Empty(world.SentMoves);

        // Taken back, with the bar and with the question.
        move.Start(1, 2, 30, false, 2, 4);
        move.Cancel();
        Assert.Equal((0, false), (move.State00, bar.IsEnabled()));
        question.Answer = 0;
        int closed = question.Closed;
        move.Start(1, 2, 1, false, 0xB, -1);
        move.Cancel();
        Assert.Equal((0, closed + 1, false), (move.State00, question.Closed, question.Open7C));
        Assert.Empty(rig.Said);

        // Another view, or none: what is asked is taken back.
        move.Start(1, 2, 1, false, 0xB, -1);
        Assert.True(question.Open7C);
        move.SetView(null);
        Assert.Equal((0, false), (move.State00, question.Open7C));
        move.SetView(view);
        move.Start(1, 2, 30, false, 2, 4);
        move.SetView(null);
        Assert.Equal(0, move.State00);
        move.SetView(view);
        Assert.Empty(rig.Said);

        // Without sense.
        Assert.False(move.Start(1, 2, 0, true, 2, 4) || move.Start(1, 2, -1, false, 2, 4) || move.Start(1, 2, int.MinValue, false, 2, 4) || move.Start(0, 2, 1, false, 2, 4) || move.Start(1, -1, 1, false, 2, 4));
        Assert.Equal([$"{0x7B}", $"{0x7C}", $"{0x7C}", $"{0x7D}", $"{0x7E}"], rig.Said);
        rig.Said.Clear();
        move.SetView(null);
        Assert.Null(move.Quantity08);
        move.Continue();
        Assert.Equal([$"{0xAE}"], rig.Said);
        rig.Said.Clear();
        // No question window at all: nothing is thrown away.
        world.Question34 = null;
        move.SetView(view);
        Assert.True(move.Start(1, 2, 1, false, 0xB, -1));
        Assert.Equal(0, move.State00);
        Assert.Empty(world.SentMoves);
        EnbAllocations.None(100, move.Continue);
        move.Destroy();
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AHundredOfThemLeaveNothingBehind() => With((rig, world, view) =>
    {
        world.Question34 = new Question();
        void Round(int i)
        {
            var move = new EnbInventoryTransaction();
            move.SetView(view);
            move.Start(1, 2, 30, false, i % 2 == 0 ? 2 : 0xB, 4);
            if (i % 3 == 0) (move.Quantity08!.Count48, move.Quantity08.Done40) = (3, true);
            move.Continue();
            move.Destroy();
        }
        for (int i = 0; i < 6; i++) Round(i);
        var before = (Used, EnbManagedHandles.Live, EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, view.Gadgets2C!.GroupCount);
        for (int i = 0; i < 100; i++) Round(i);
        Assert.Equal(before, (Used, EnbManagedHandles.Live, EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, view.Gadgets2C.GroupCount));
        Assert.Empty(rig.Said);
    });

    private static string Text(EnbRenderObjClass model, string name)
    {
        var element = EnbAttachedTexts.Instance!.Peek(model)!.Find(Encoding.ASCII.GetBytes(name))!;
        return (element.IsHidden() ? "(" : "") + Rig.TextOf(element) + (element.IsHidden() ? ")" : "");
    }

    private static string[] Texts(EnbRenderObjClass model, int slot) => [.. new[] { "WRAP_text", "WRAP_BODY", "cost", "stack", "owned_title", "owned" }.Select(kind => Text(model, $"{kind}{slot:00}_ce02a"))];

    [InstalledRetailFact(windowsOnly: true)]
    public void AWareHasItsNameItsPriceAndWhatThePlayerHas() => With((rig, world, view) =>
    {
        world.AddItem(70, 0xB, world.Icon1, "Coolant", 2, 25);
        world.AddItem(71, 0xB, world.Icon2, "Ore", 0, 1);
        for (int i = 0; i < 3; i++)
        {
            EnbItemsTestWorld.Set(&world.Cargo(i)->ItemTemplateID, i == 2 ? -1 : 70 + i);
            world.Cargo(i)->Price.Value = i == 0 ? 1234567ul : 5ul;
            world.Cargo(i)->Price.Property.State = 2;
        }
        world.Owned = kind => kind == 70 ? (12, 3) : (4, 1);
        var data = new EnbInventoryData(EnbInventoryKind.Cargo, world);
        data.Step();
        var render = new EnbInventoryTradeRender();
        var model = rig.Assets.CreateRenderObj("ce02a")!;
        EnbAttachedTexts.Instance!.Add(model);
        rig.Said.Clear();
        Assert.True(render.Init(data, null));
        // Every text the code asks for is in the window's model, for each of its slots.
        int slots = 0;
        var texts = EnbAttachedTexts.Instance.Peek(model)!;
        while (texts.Find(Encoding.ASCII.GetBytes($"cost{slots:00}_ce02a")) is not null) slots++;
        Assert.True(slots > 1, slots.ToString());
        for (int i = 0; i < slots; i++)
        {
            foreach (string kind in (string[])["WRAP_text", "WRAP_BODY", "cost", "stack", "owned_title", "owned"]) Assert.NotNull(texts.Find(Encoding.ASCII.GetBytes($"{kind}{i:00}_ce02a")));
            render.SetTexts(model, i, "ce02a"u8);
        }
        render.SetTexts(model, 1, "ce02a"u8);
        Assert.Empty(rig.Said);
        // Hidden until there is an item, and the lines below the name are emptied with it.
        Assert.All(Texts(model, 1)[2..], text => Assert.StartsWith("(", text));
        texts.SetLines("WRAP_BODY01_ce02a\0"u8, "of before\0"u8);
        string title = Text(model, "owned_title01_ce02a").Trim('(', ')');
        render.SetSlot(0);
        Assert.Equal(["Coolant", " ", "Cost: 1,234,567 each", "25 per stack", title, "Owned: 12 in 3 slots"], Texts(model, 1));
        render.SetSlot(1);
        Assert.Equal(["Ore", " ", "Cost: 5 each", " ", title, "Owned: 4"], Texts(model, 1));
        world.Owned = null;
        render.Step(true);
        Assert.Equal(" ", Texts(model, 1)[5]);
        // Only what came with an update is shown.
        world.Known();
        world.Cargo(1)->Price.Value = 6;
        render.Step(false);
        Assert.Equal("Cost: 5 each", Texts(model, 1)[2]);
        EnbItemsTestWorld.Set(&world.Cargo(1)->StackCount, 2);
        render.Step(false);
        Assert.Equal("Cost: 6 each", Texts(model, 1)[2]);
        // A frame shows nothing that was hidden, and hiding goes by the name.
        texts.SetHidden("cost01_ce02a\0"u8, true);
        Assert.Equal([false, false, true, false, false, false], Texts(model, 1).Select(text => text.StartsWith('(')));
        EnbItemsTestWorld.Set(&world.Cargo(1)->StackCount, 3);
        render.Step(false);
        Assert.StartsWith("(", Texts(model, 1)[2]);
        texts.SetHidden("cost01_ce02a\0"u8, false);
        Assert.All(Texts(model, 1), text => Assert.DoesNotContain("(", text));
        // None: they are away.
        render.SetSlot(-1);
        Assert.All(Texts(model, 1), text => Assert.StartsWith("(", text));
        render.SetSlot(0);
        Assert.All(Texts(model, 1), text => Assert.DoesNotContain("(", text));
        Assert.Empty(rig.Said);

        // No model, one without texts, and a slot the window has no texts for.
        render.SetTexts(null, 1, "ce02a"u8);
        Assert.Equal([$"{0x98}"], rig.Said);
        rig.Said.Clear();
        var bare = rig.Assets.CreateRenderObj("InvItem")!;
        render.SetTexts(bare, 1, "ce02a"u8);
        Assert.Equal($"{0xA3}", rig.Said[0]);
        render.Step(true);
        bare.ReleaseRef();
        render.ReleaseRef();
        EnbAttachedTexts.Instance.Remove(model);
        model.ReleaseRef();
        data.ReleaseRef();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AHundredWaresLeaveNothingBehindAndAFrameTakesNothing() => With((rig, world, view) =>
    {
        world.AddItem(70, 0xB, world.Icon1, "Coolant with a long name of many words", 2, 25);
        EnbItemsTestWorld.Set(&world.Cargo(0)->ItemTemplateID, 70);
        EnbItemsTestWorld.Set(&world.Cargo(1)->ItemTemplateID, -1);
        var data = new EnbInventoryData(EnbInventoryKind.Cargo, world);
        data.Step();
        void Round(bool frame)
        {
            var render = new EnbInventoryTradeRender();
            var model = rig.Assets.CreateRenderObj("ce02a")!;
            EnbAttachedTexts.Instance!.Add(model);
            render.Init(data, null);
            render.SetTexts(model, 1, "ce02a"u8);
            render.SetTexts(model, 0, "ce02a"u8);
            render.SetSlot(0);
            render.SetSlot(-1);
            render.SetSlot(0);
            if (frame)
            {
                world.Known();
                render.Step(false);
                EnbAllocations.None(200, () => render.Step(false));
            }
            render.ReleaseRef();
            EnbAttachedTexts.Instance.Remove(model);
            model.ReleaseRef();
        }
        Round(true);
        Round(false);
        Assert.Null(EnbInterfaceLayoutMap.Instance!.Files.Find("fa_ce02a.ini")); // the last one lets the layout go
        var before = (Used, EnbManagedHandles.Live, EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, EnbAttachedTexts.Instance!.Count);
        for (int i = 0; i < 100; i++) Round(false);
        Assert.Equal(before, (Used, EnbManagedHandles.Live, EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, EnbAttachedTexts.Instance.Count));
        Assert.Empty(rig.Said);
        data.ReleaseRef();
    });
}
