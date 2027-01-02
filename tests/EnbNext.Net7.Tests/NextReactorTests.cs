using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>"Tell my group when my reactor is low": one line in the chat of the group for each fall, and only in a fight.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class NextReactorTests : IDisposable
{
    private const int Me = 9, Foe = 10, Friend = 11;
    private readonly EnbSClientChatLineTests _client = new();
    public void Dispose() => _client.Dispose();

    /// <summary>Once for each fall, and again only after it was ten points above the limit, or full.</summary>
    [Theory]
    [InlineData(50, "60 52 51 50 49 48 20", "50")]
    [InlineData(50, "60 50 51 50 55 50 59 50 60 50", "50 50")]
    [InlineData(50, "80 47 46", "47")]
    [InlineData(50, "40 30 10", "")]
    [InlineData(50, "51 50 53 50", "50")]
    [InlineData(90, "100 90 99 90 100 88", "90 88")]
    [InlineData(10, "0 12 9 20 10", "10")]
    public void ItFallsOnce(int limit, string levels, string told)
    {
        var level = new EnbFallingLevel();
        var said = new List<int>();
        foreach (int now in levels.Split(' ').Select(int.Parse)) if (level.FallsTo(limit, now)) said.Add(now);
        Assert.Equal(told, string.Join(' ', said));
    }

    private sealed class Seat
    {
        public long Now = 1_000_000;
        public required EnbSClientChatLineTests.Client Client;
        public required EnbNextCombat Combat;
        public required EnbNextReactor Reactor;
        public EnbMultiboxOptions Options = new(ReactorMessage: true);

        public void Level(float part)
        {
            var energy = &((EnbShipAuxData*)((EnbSClient)Client).GetShipObject()!.AuxDataTree)->EnergyPercent;
            energy->Object.Property.State = 1;
            (energy->LastValue, energy->LastTime, energy->Ended) = (part, 0, true);
            Reactor.Step(Options);
        }

        public void Fall(float to = .5f)
        {
            Level(.8f);
            Level(to);
        }

        public void Hit(int source, int victim) => EnbSClientChatLineTests.Packet(Client, 0x64, new EnbPacketTestFrame().Float(5f, -2f).Int(4, 3, source, victim));

        public string[] Take()
        {
            string[] said = [.. Client.Sent];
            Client.Sent.Clear();
            return said;
        }
    }

    private void With(Action<Seat> body) => _client.With(client =>
    {
        foreach (int id in (int[])[Foe, Friend]) client.AddGameObject(EnbClientGameObject.Create(client, (byte)(id == Friend ? 1 : 0), (uint)id));
        var combat = new EnbNextCombat(client, static () => 1);
        var seat = new Seat { Client = client, Combat = combat, Reactor = new(client, combat) };
        combat.Clock = () => seat.Now;
        combat.Collects = true;
        EnbStationRoomNameTests.Join(client, Friend);
        client.Sent.Clear();
        body(seat);
        combat.Collects = false;
    });

    private static string Line(int level) => $"line My reactor is at {level}%. 1 none";

    [InstalledRetailFact(windowsOnly: true)]
    public void TheGroupIsToldInAFight() => With(s =>
    {
        // Not without a fight: a warp drains it too.
        s.Fall();
        Assert.Empty(s.Take());
        s.Hit(Foe, Me);
        s.Fall(.47f);
        Assert.Equal([Line(47)], s.Take());
        // Never more than one within half a minute, and one that came too early is not made up for.
        s.Now += EnbNextReactor.Pause - 1;
        s.Hit(Me, Foe);
        s.Fall();
        Assert.Empty(s.Take());
        s.Now += 1;
        s.Level(.45f);
        Assert.Empty(s.Take());
        s.Fall();
        Assert.Equal([Line(50)], s.Take());
        // The fight is over ten seconds behind its last hit.
        s.Now += EnbNextReactor.Pause;
        s.Fall();
        Assert.Empty(s.Take());
        // Hits between others are none of his; one of his group's is.
        s.Hit(Foe, 78);
        s.Fall();
        Assert.Empty(s.Take());
        s.Hit(Foe, Friend);
        s.Fall();
        Assert.Equal([Line(50)], s.Take());
        // The places of the group that are empty have the number 0: a hit by nobody is none of theirs.
        s.Now += EnbNextReactor.Pause;
        s.Hit(0, 78);
        s.Fall();
        Assert.Empty(s.Take());
        // Attacked, and nobody has hit yet.
        s.Now += EnbNextReactor.Pause;
        var foe = ((EnbSClient)s.Client).FindClientObjectByObjectId(Foe)!;
        foe.SetRelationship(foe.Relationship with { IsAttacking = 1 });
        s.Fall(0f);
        Assert.Equal([Line(0)], s.Take());
        EnbAllocations.None(200, () => s.Reactor.Step(s.Options));
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void OffOrAloneNothingIsSaid() => With(s =>
    {
        s.Options = new();
        s.Hit(Foe, Me);
        s.Fall();
        Assert.Empty(s.Take());
        // Switched on with a low one: that is no fall.
        s.Options = new(ReactorMessage: true, ReactorMessagePercent: 70);
        s.Level(.5f);
        Assert.Empty(s.Take());
        s.Level(.9f);
        s.Level(.7f);
        Assert.Equal([Line(70)], s.Take());
        // Without a group.
        s.Now += EnbNextReactor.Pause;
        s.Hit(Foe, Me);
        var group = ((EnbSClient)s.Client).FindGroup();
        group->Object.Property.State = 0;
        s.Level(.9f);
        s.Level(.6f);
        Assert.Empty(s.Take());
        group->Object.Property.State = 1;
    });

    /// <summary>The server tells that the ship is out of order, and a moment later a reactor of 0. That is no fall, nor is the low one the ship comes back with.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void NothingIsSaidOfAShipThatIsOutOfOrder() => With(s =>
    {
        void Out(byte value)
        {
            var at = &((EnbShipAuxData*)((EnbSClient)s.Client).GetShipObject()!.AuxDataTree)->IsIncapacitated;
            (at->Property.State, at->Value) = (1, value);
        }

        s.Hit(Foe, Me);
        s.Level(.8f);
        Out(1);
        s.Level(.8f);
        s.Level(0f);
        Assert.Empty(s.Take());
        Out(0);
        s.Hit(Foe, Me);
        s.Level(.2f);
        Assert.Empty(s.Take());
        s.Fall();
        Assert.Equal([Line(50)], s.Take());
    });

    [Fact]
    public void TheLevelStaysWithinItsLimits() => Assert.Equal((10, 90, 50, false), (new EnbMultiboxOptions(ReactorMessagePercent: 0).ReactorMessageLevel, new EnbMultiboxOptions(ReactorMessagePercent: 100).ReactorMessageLevel,
        new EnbMultiboxOptions().ReactorMessageLevel, new EnbMultiboxOptions().ReactorMessage));
}
