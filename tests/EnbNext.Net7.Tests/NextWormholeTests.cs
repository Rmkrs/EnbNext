using Chat = EnbNext.Net7.Tests.EnbSClientChatLineTests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The wormholes of a route on the ported client: opened by the ability's own command, and the server's question answered by the client itself while one is expected.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class NextWormholeTests : IDisposable
{
    private readonly Chat _client = new();
    public void Dispose() => _client.Dispose();

    private const string Question = "Ann has opened a Wormhole to Aragoth. Do you want to enter?";

    [InstalledRetailFact(windowsOnly: true)]
    public void TheExpectedQuestionIsAnsweredAndNoOther() => _client.With(client =>
    {
        var holes = new EnbNextWormholes(client);
        client.QuestionListener = holes;
        Chat.Offer(client, 0, 5, Question);
        Assert.Equal("CONFIRMED_ACTION_DIALOG open", Chat.Says(client)); // nobody expects it: the player's
        Chat.End(client, 0, 5);
        Assert.Empty(client.Sent);
        holes.Expect();
        Chat.Offer(client, 0, 6, "Bo invites you to join a group.");
        Assert.Equal("CONFIRMED_ACTION_DIALOG open", Chat.Says(client));
        Chat.End(client, 0, 6);
        Assert.True(holes.Expects);
        Chat.Offer(client, 1, 7, Question.ToUpperInvariant());
        Assert.Equal((false, "action 7 True", ""), (holes.Expects, string.Join(", ", client.Sent), Chat.Says(client)));
        Assert.False(((EnbChatPanel)client.ChatPanel!).IsAsking264);
        Chat.Offer(client, 0, 8, Question);                             // once
        Assert.Equal("CONFIRMED_ACTION_DIALOG open", Chat.Says(client));
        Chat.End(client, 0, 8);
        Assert.Single(client.Sent);
        client.QuestionListener = null;
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AQuestionThatWasThereFirstIsAnsweredToo() => _client.With(client =>
    {
        var holes = new EnbNextWormholes(client);
        client.QuestionListener = holes;
        Chat.Offer(client, 0, 5, Question);
        holes.Expect();
        Chat.Frame(client);
        Assert.Equal((false, "action 5 True", ""), (holes.Expects, string.Join(", ", client.Sent), Chat.Says(client)));

        // Behind another question: that one stays.
        client.Sent.Clear();
        Chat.Offer(client, 0, 6, "Bo invites you to join a group.");
        Chat.Offer(client, 0, 7, Question);
        holes.Expect();
        Chat.Frame(client);
        Assert.Equal(("action 7 True", "CONFIRMED_ACTION_DIALOG open"), (string.Join(", ", client.Sent), Chat.Says(client)));
        Chat.End(client, 0, 6);
        Chat.Frame(client);
        Assert.Equal("", Chat.Says(client));
        Assert.Single(client.Sent);

        // One on the button of the chat.
        client.Sent.Clear();
        Chat.Offer(client, 1, 9, Question);
        Assert.True(((EnbChatPanel)client.ChatPanel!).IsAsking264);
        holes.Expect();
        Chat.Frame(client);
        Assert.Equal((false, "action 9 True", false), (holes.Expects, string.Join(", ", client.Sent), ((EnbChatPanel)client.ChatPanel!).IsAsking264));

        // One that the server says is over is not answered, though the window goes only in the next frame.
        client.Sent.Clear();
        Chat.Offer(client, 0, 10, Question);
        holes.Over(10, 0);
        holes.Expect();
        Assert.Equal((true, 0), (holes.Expects, client.Sent.Count));
        Chat.End(client, 0, 10);
        Chat.Frame(client);
        client.QuestionListener = holes = new EnbNextWormholes(client); // one that expects nothing

        // One whose time is over is not answered any more.
        client.Sent.Clear();
        Chat.Offer(client, 0, 8, Question);
        Chat.End(client, 0, 8);
        Chat.Frame(client);
        holes.Expect();
        Assert.True(holes.Expects);
        Assert.Empty(client.Sent);
        client.QuestionListener = null;
    });

    [Fact]
    public void ItIsExpectedForAMinuteAsToday()
    {
        using var world = new NextOwnWorld();
        var holes = new EnbNextWormholes(world.Client);
        foreach (var (text, wormhole) in new[] { (Question, true), ("WORMHOLE", true), ("a worm hole", false), ("wormhol", false), ("", false), ("the wormholes", true) })
        {
            Assert.Equal((text, wormhole), (text, text.Contains("wormhole", StringComparison.OrdinalIgnoreCase))); // EnbClient.AnswersItself
            byte[] bytes = System.Text.Encoding.Latin1.GetBytes(text);
            Assert.Null(holes.Answer(1, 0, bytes));
            holes.Expect();
            Assert.Equal((text, wormhole ? true : null), (text, holes.Answer(1, 0, bytes)));
            holes.Expect();
            world.Client.FrameTime += EnbNextWormholes.ExpectedTime - 1;
            Assert.Equal((text, wormhole ? true : null), (text, holes.Answer(1, 0, bytes)));
            holes.Expect();
            world.Client.FrameTime += EnbNextWormholes.ExpectedTime;
            Assert.Null(holes.Answer(1, 0, bytes));
            holes.Over(1, 0);
        }
        Assert.Empty(world.TakeSent());
    }

    [Fact]
    public void ItIsOpenedOnlyInSpace()
    {
        using var world = new NextOwnWorld();
        var holes = new EnbNextWormholes(world.Client);
        Assert.False(holes.Open(-1));
        world.Client.IsLoading = true;
        Assert.False(holes.Open(3));
        world.Client.IsLoading = false;
        world.SetDocked(true);
        Assert.False(holes.Open(3));
        world.SetDocked(false);
        Assert.Equal((false, 0), (holes.Expects, world.TakeSent().Length));
        ((IEnbInterfaceClient)world.Client).SendAbility(3);              // the shortcut
        string pressed = Assert.Single(world.TakeSent());
        Assert.True(holes.Open(3));
        Assert.Equal((pressed, true), (Assert.Single(world.TakeSent()), holes.Expects));
        world.Client.Lose();
        Assert.False(holes.Open(3));
    }

    /// <summary>All of it together, with the installed skills: with the option off a route goes over the gates; with it on it goes through the player's own wormhole, which the autopilot opens and which the client accepts.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ARouteThroughTheOwnWormhole() => Rig.With(rig =>
    {
        using var world = new NextOwnWorld(rig.Files);
        var play = new EnbNextPlay(world.Client);
        Assert.Same(play.Autopilot, world.Client.OwnPilot);
        Assert.Same(play.Wormholes, world.Client.QuestionListener);
        unsafe
        {
            fixed (byte* name = "Create Wormhole\0"u8) world.SetSkill(EnbSkillNames.Find(name), 9);
        }
        world.SetPilot((1, 2));
        var holes = System.Collections.Immutable.ImmutableArray.CreateBuilder<EnbRouteWormhole>();
        EnbNextRouteTravel.AddWormholes(holes, (9, 0), "");
        var hole = holes[0];
        world.SetPlace("", "");
        world.AddSystem(100, "Far");
        world.AddSector(1, 100, "Alpha");
        world.AddSector(2, 100, "Beta");
        world.AddSector(3, 100, "Gamma");
        world.AddSector(4, 100, hole.Destination);
        world.AddWay(1, 2);
        world.AddWay(2, 3);
        world.AddWay(3, 4);
        world.SetSector(1);
        play.Autopilot.IsAllowed = true;
        void Frame(uint time = 16)
        {
            world.Client.FrameTime += time;
            play.Step();
        }
        play.Routes.Choose(4);
        Frame();
        Assert.Equal((4, null), (play.Routes.Route.Count, play.Routes.NextWormhole));
        play.UsesWormholes = true;
        Frame();
        Assert.Equal(4, play.Routes.Route.Count);       // looked at once a second
        Frame(1000);
        Assert.Equal((2, hole), (play.Routes.Route.Count, play.Routes.NextWormhole));
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 500; i++) Frame();
        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
        world.TakeSent();
        Assert.True(play.Autopilot.Start());
        Frame();
        ((IEnbInterfaceClient)world.Client).SendAbility(hole.AbilityId);
        string[] sent = world.TakeSent();
        Assert.Equal((2, sent[1]), (sent.Length, sent[0]));
        Assert.True(play.Wormholes.Answer(9, 0, System.Text.Encoding.Latin1.GetBytes(Question)));
        world.SetSector(4);
        Frame();
        Assert.Equal("Destination reached", play.Autopilot.StopReason);

        // One of another pilot is not this client's to open (chunk 3 asks him).
        world.SetSector(1);
        Frame(1000);
        play.Routes.Travel = new(false, [hole with { Caster = "Ann" }]);
        play.Routes.Step();
        Assert.True(play.Autopilot.Start());
        Frame();
        Assert.Equal("Command refused", play.Autopilot.StopReason);
        Assert.Empty(world.TakeSent());

        play.UsesWormholes = false;
        world.SetFaction(2, "none", 1f);
        Frame(1000);
        Assert.Equal(4, play.Routes.Route.Count);
        play.Leave();
        Assert.Null(world.Client.OwnPilot);
        Assert.Null(world.Client.QuestionListener);
    });
}
