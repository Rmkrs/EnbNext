using EnbNext.Presentation;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

// What NextClassicLootTests asks, with the wreck, the asteroid and the earlier client that are made here.
public sealed unsafe partial class NextModernLootTests
{
    private static EnbUiRect RectOf(in EnbAABoxClass box) => new(320 + box.Center.X - box.Extent.X, 240 - box.Center.Y - box.Extent.Y, 2 * box.Extent.X, 2 * box.Extent.Y);

    // The windows of the client alone, with the button or without it.
    private static void Classic(Both both, bool offers)
    {
        both.Pair.Desk.Followers.Remove(both.Loot);
        both.Loot.Leave();
        both.Hulk.LootAllOf = offers ? static () => Wreck : null;
        both.Harvest.LootAllOf = offers ? static () => Rock : null;
    }

    private static void ClassicFrames(Both both, int count, uint passed = 20)
    {
        for (int i = 0; i < count; i++)
        {
            both.Pair.Rig.Pass(passed);
            both.Pair.View.UpdateView();
        }
    }

    private static void ClassicOpens(Both both, bool mined)
    {
        both.Pair.World.Target = mined ? both.RockHere : both.WreckHere;
        (mined ? both.Harvest : both.Hulk).Open();
        ClassicFrames(both, 200);
        both.Forget();
    }

    // The mouse as events of the input; the buttons of these windows do it at the press.
    private static void ClassicEvent(Both both, EnbUiPoint at, bool up)
    {
        var e = new EnbInputEvent { Key = 1, Flags = (ushort)(up ? 0x1000 : 0), X = (float)(at.X / 640), Y = (float)(at.Y / 480) };
        EnbInputHandlers.Mouse = new EnbInterfaceTextTestSetup.Pointer(e.X, e.Y);
        EnbInputHandlers.PutEvent(ref e);
        var heard = EnbGadget.RunInput(both.Pair.View.Gadgets2C!);
        both.Pair.View.Dispatcher04.Dispatch(ref heard);
    }

    internal static void TheClassicButtonIsWhereTodayHasIt() => With(both =>
    {
        both.Named("Wreck");
        foreach (bool mined in new[] { false, true })
        {
            var window = mined ? both.Harvest : both.Hulk;
            both.Fill(mined, 3, 3);
            Classic(both, false);
            ClassicOpens(both, mined);
            Assert.Null(window.LootAll);
            both.Closes();

            Classic(both, true);
            ClassicOpens(both, mined);
            var button = window.LootAll!;
            Assert.True(button.IsEnabled() && !button.Object30!.IsHidden() && button.Object30.PeekScene() == both.Pair.View.GetScene());
            var size = both.Pair.Desk.Size;
            var here = RectOf(button.Object30.GetBoundingBox());
            NextFixed.Is(here.Center.X, here.Center.Y);
            NextFixed.Is(here.Width);
            Assert.Equal("Loot all", EnbGadget.TextOf(button.GetTooltip()).ToArray().Aggregate("", static (s, b) => s + (char)b));

            // Nothing in it: no button.
            both.Fill(mined, 3, 0);
            ClassicFrames(both, 2);
            Assert.True(button.Object30.IsHidden() && !button.IsEnabled());
            both.Fill(mined, 3, 2);
            ClassicFrames(both, 2);
            Assert.True(!button.Object30.IsHidden() && button.IsEnabled());
            window.LootAllOf = null; // the option is switched off while it is open
            ClassicFrames(both, 2);
            Assert.True(button.Object30.IsHidden() && !button.IsEnabled());
            both.Closes();
        }
    });

    internal static void TheClassicButtonTakesOneAfterTheOther() => With(both =>
    {
        both.Fill(false, 5, 3);
        Classic(both, true);
        ClassicOpens(both, false);
        var (window, button, sent) = (both.Hulk, both.Hulk.LootAll!, both.Pair.World.SentMoves);
        var at = RectOf(button.Object30!.GetBoundingBox()).Center;
        void After(uint passed)
        {
            both.Pair.World.Known();
            ClassicFrames(both, 1, passed);
        }

        ClassicEvent(both, new(at.X, at.Y - 40), false);
        ClassicEvent(both, new(at.X, at.Y - 40), true);
        Assert.False(window.TakesAll);
        ClassicEvent(both, at, false);
        ClassicEvent(both, new(at.X, at.Y - 40), true); // let go beside it
        Assert.Null(EnbGadget.StickyLeft);
        Assert.Equal((1, 6, 0, true), (sent.Count, sent[0].From, sent[0].FromSlot, window.TakesAll));
        After(20);
        Assert.False(button.IsEnabled());
        ClassicEvent(both, at, false); // dim: nothing
        ClassicEvent(both, at, true);
        Assert.Single(sent);
        both.TakeFirst(false);
        After(50);
        both.Pair.Put(1, 70, 4);
        After(20);
        After(200);
        Assert.Single(sent);
        After(60);
        Assert.Equal((2, 0), (sent.Count, sent[1].FromSlot));
        // The window closes: that is the end of it.
        both.Closes();
        Assert.False(window.TakesAll);
        both.TakeFirst(false);
        both.Pair.Put(2, 71, 4);
        ClassicOpens(both, false);
        After(300);
        Assert.False(window.TakesAll);
        Assert.Empty(sent);
        Assert.True(button.IsEnabled());
        // The button of the client's own is still what it was.
        var end = RectOf(both.Hulk.ButtonD8!.Object30!.GetBoundingBox()).Center;
        ClassicEvent(both, end, false);
        ClassicEvent(both, end, true);
        Assert.False(window.TakesAll);
        Assert.Equal(["close 50"], both.Here);
        for (int i = 0; i < 20; i++) ClassicFrames(both, 1);
        EnbAllocations.None(100, window.Step);
    });
}
