using EnbNext.Engine;
using EnbNext.Net7;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using EnbNext.RetailMath;
using SDL;
using Whole = EnbNext.Net7.Tests.EnbHostLoopTests.Client;

namespace EnbNext.Net7.Tests;

public sealed unsafe partial class NextPanelsKeysTests
{
    private static void Mouse(Whole client, Hands hands, SDL_EventType type, EnbUiPoint at)
    {
        (client.Surface.X, client.Surface.Y) = ((float)(at.X / 640 * client.Surface.PixelWidth), (float)(at.Y / 480 * client.Surface.PixelHeight));
        SDL_Event e = default;
        e.type = (uint)type;
        if (type == SDL_EventType.SDL_EVENT_MOUSE_MOTION) (e.motion.x, e.motion.y) = (client.Surface.X, client.Surface.Y);
        else (e.button.button, e.button.x, e.button.y) = (1, client.Surface.X, client.Surface.Y);
        client.Surface.Events.Enqueue(e);
        hands.Heard();
    }

    /// <summary>"Loot all" in the original window, as the player has it by his option, and clicked by events of Windows.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void LootAllInTheOriginalWindow() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: new(ModernUi: false), options: server.Options with { ProxyFeatures = Net7FeatureFlags.None });
        var session = Enters(client, false);
        var hands = new Hands(client);
        var cockpit = (EnbCockpitWindow)session.MainView1354!.Interface1D0!;
        var (hulk, harvest) = (cockpit.HulkC8!, cockpit.HarvestCC!);
        var wreck = EnbClientGameObject.Create(session, 0x19, 50);
        session.AddGameObject(wreck);
        for (int i = 0; i < 4; i++) EnbItemsTestWorld.Set(&((EnbItemAuxData*)((EnbHulkAuxData*)wreck.AuxDataTree)->Cargo.Begin[i])->ItemTemplateID, i < 2 ? 570 + i : -1);
        void Chooses(bool all, bool modern)
        {
            client.Host.Window.Change(p => p with { QualityOfLife = p.QualityOfLife! with { LootAll = all, ModernUi = modern } });
            for (int i = 0; i < 5; i++) Assert.True(client.Host.Turn());
        }

        var places = new List<(bool Folds, float X)>();
        void Opens()
        {
            cockpit.ScannerD4!.SetTarget(wreck);
            cockpit.LootTarget();
            cockpit.AllowLoot(wreck);
            places.Clear();
            client.Until(() =>
            {
                if (hulk.LootAll is { } b) places.Add((hulk.FoldsE1, b.Object30!.GetBoundingBox().Center.X));
                return hulk.Open7C && !hulk.FoldsE1;
            }, "the wreck");
            hands.Heard();
        }

        Chooses(false, false);
        Assert.True(hulk.LootAllOf is null && harvest.LootAllOf is null);
        Opens();
        Assert.Null(hulk.LootAll);
        cockpit.LootTarget();
        Chooses(true, true); // the Modern UI has its own
        Assert.True(hulk.LootAllOf is null && harvest.LootAllOf is null);
        Chooses(true, false);
        Assert.Equal((0u, 0u), (hulk.LootAllOf!(), harvest.LootAllOf!()));
        Opens();
        Assert.Equal((50u, 0u), (hulk.LootAllOf!(), harvest.LootAllOf!()));
        var button = hulk.LootAll!;
        Assert.True(button.IsEnabled() && !button.Object30!.IsHidden());
        // It goes with the window while that folds out.
        Assert.True(places.Where(p => p.Folds).Select(p => p.X).Distinct().Count() > 5, string.Join(" ", places));
        var box = button.Object30.GetBoundingBox();
        var at = new EnbUiPoint(320 + box.Center.X, 240 - box.Center.Y);
        var beside = new EnbUiPoint(at.X, at.Y - 40);
        // Pressed beside it and let go on it: nothing. Then a click, which does it at the press, as each button of these windows.
        Mouse(client, hands, SDL_EventType.SDL_EVENT_MOUSE_MOTION, beside);
        Mouse(client, hands, SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, beside);
        Mouse(client, hands, SDL_EventType.SDL_EVENT_MOUSE_MOTION, at);
        Mouse(client, hands, SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP, at);
        Assert.False(hulk.TakesAll);
        Mouse(client, hands, SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, at);
        Assert.True(hulk.TakesAll && !button.IsEnabled());
        Mouse(client, hands, SDL_EventType.SDL_EVENT_MOUSE_MOTION, beside);
        Mouse(client, hands, SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP, beside);
        Assert.True(hulk.TakesAll && hulk.Open7C && EnbGadget.StickyLeft is null);
        // The player ends it.
        cockpit.LootTarget();
        hands.Heard();
        Assert.False(hulk.TakesAll || hulk.Open7C);
        Assert.DoesNotContain(client.Told, static line => line.Contains("FAULT", StringComparison.Ordinal));
    });
}
