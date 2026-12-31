using System.Numerics;
using EnbNext.Engine;
using EnbNext.Presentation;
using EnbNext.RetailRender;
using SDL;

namespace EnbNext.Net7.Tests;

/// <summary>Next's buttons in the original windows, clicked as the player does it: the mouse and its button come as events of Windows into the whole client (the round buttons did nothing with real events).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class NextClassicClicksTests : IDisposable
{
    private const SDL_EventType Down = SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, Up = SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP;
    private readonly NextHideInterfaceTests _around = new();
    public void Dispose() => _around.Dispose();

    // Pressed on it and let go beside it: nothing. Then a click: it has done it.
    private static void Click(NextHideInterfaceTests.Play play, EnbGadget button, Vector2 at, Func<int> done, string what)
    {
        int before = done();
        play.Point(at);
        play.Press(Down);
        Assert.True(EnbGadget.StickyLeft == button, what + ": it is held");
        play.Point(at + new Vector2(60f, 60f));
        play.Press(Up);
        Assert.True(EnbGadget.StickyLeft is null && done() == before, what + ": let go beside it");
        play.Point(at);
        play.Press(Down);
        Assert.True(done() == before, what + ": only pressed");
        play.Press(Up);
        Assert.True(EnbGadget.StickyLeft is null && done() == before + 1, what + ": clicked");
    }

    // Buttons of the kind retail has do it at the press, as all in these windows, wherever they are let go.
    private static void Press(NextHideInterfaceTests.Play play, EnbGadget button, Vector2 at, Vector2 beside, Func<int> done, string what)
    {
        int before = done();
        play.Point(at + beside);
        play.Press(Down);
        play.Press(Up);
        Assert.True(done() == before, what + ": beside it");
        play.Point(at);
        play.Press(Down);
        Assert.True(done() == before + 1, what + ": pressed");
        play.Point(at + beside);
        play.Press(Up);
        Assert.True(EnbGadget.StickyLeft is null && done() == before + 1, what + ": let go beside it");
    }

    private static Vector2 MiddleOf(EnbGadget button) => ((EnbUiButtonGadget)button).Object30!.GetBoundingBox().Center is var at ? new(at.X, at.Y) : default;

    [InstalledRetailFact(windowsOnly: true)]
    public void MultiboxAndEditMode() => _around.In(null, play =>
    {
        var (options, menu) = (play.Session.OwnOptions!, play.Things.Multibox);
        Assert.Null(play.Windows.Multibox); // he plays with one client
        options.Keep(options.Kept with { Multibox = options.Kept.Multibox with { Enabled = true } });
        play.Turns(3);
        var five = play.Windows.Multibox!;
        Press(play, five, MiddleOf(five), new(0f, -30f), () => menu.IsOpen ? 1 : 0, "multibox");
        // It stands over the button, wherever the screen has that; the next press on the button closes it, and one beside it too.
        var place = five.Object30!.GetBoundingBox();
        double across = play.Things.Desk.Size.Width / 640;
        Assert.InRange((320 + place.Center.X) * across, menu.Bounds.X, menu.Bounds.Right);
        play.Turns(2);
        Assert.NotEqual(0, five.Flags5C & 1);
        play.Point(MiddleOf(five));
        play.Press(Down);
        play.Press(Up);
        play.Turns(2);
        Assert.True(!menu.IsOpen && (five.Flags5C & 1) == 0);
        play.Press(Down);
        play.Press(Up);
        Assert.True(menu.IsOpen);
        options.Keep(options.Kept with { Multibox = options.Kept.Multibox with { Enabled = false } });
        play.Turns(3);
        Assert.True(!menu.IsOpen && five.Object30.IsHidden());

        var editor = play.Things.Editor;
        var chat = (EnbChatPanel)play.Session.ChatPanel!;
        chat.SetNextOptionsPage(2);
        play.Until(() => chat.Page104 is EnbQuitWindow { Open7C: true }, "the way out");
        play.Turns(3);
        var button = ((EnbQuitWindow)chat.Page104!).OwnEdit!;
        Press(play, button, MiddleOf(button), new(200f, 0f), () => editor.IsOpen ? 1 : 0, "Edit mode");
        play.Until(() => chat.Page104 is null, "it is closed");
        editor.Editor.Cancel();
        play.Turns(2);
        Assert.False(editor.IsOpen);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheRoundButtonsOfTheCockpit() => _around.In(null, play =>
    {
        var cockpit = (EnbCockpitWindow)play.Session.MainView1354!.Interface1D0!;
        var pilot = new NextClassicAutopilotTests.Pilot { IsAllowed = true, CanStart = true };
        play.Session.OwnPilot = pilot;
        var damage = play.Things.Play.Damage;
        damage.Options = damage.Options with { EnableDamageMeter = true, ShowDamageMeter = false };
        play.Turns(3);
        Click(play, cockpit.NextAutopilot!, cockpit.NextAutopilot!.Place.Middle, () => pilot.Did.Count(d => d == "start"), "A");
        Assert.True(pilot.IsOn);
        // It stops at the press, and the release starts it not again.
        play.Press(Down);
        Assert.Equal(["start", "stop"], pilot.Did);
        play.Press(Up);
        Assert.Equal(2, pilot.Did.Count);

        int toggled = 0;
        damage.Changed = _ => toggled++;
        Click(play, cockpit.NextMeter!, cockpit.NextMeter!.Place.Middle, () => toggled, "D");
        Assert.True(damage.IsShown);
        play.Press(Down);
        play.Press(Up);
        Assert.True(toggled == 2 && !damage.IsShown);

        // The option goes while it is held: nobody holds it any more.
        pilot.Did.Clear();
        play.Point(cockpit.NextAutopilot.Place.Middle);
        play.Press(Down);
        Assert.Same(cockpit.NextAutopilot, EnbGadget.StickyLeft);
        pilot.IsAllowed = false;
        play.Turns(2);
        Assert.Null(EnbGadget.StickyLeft);
        play.Press(Up);
        Assert.Empty(pilot.Did);
        play.Session.OwnPilot = play.Things.Play.Autopilot;
    });
}
