using EnbNext.Engine;
using EnbNext.Engine.Packets;
using Whole = EnbNext.Net7.Tests.EnbHostLoopTests.Client;

namespace EnbNext.Net7.Tests;

/// <summary>The face at the top of the window of the skills in the whole client, as the program makes it: in space, in a station and on the way between, with the window closed and with it open; nobody is held when it is gone.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class NextSkillsFaceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enb-skills-face-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void TheFaceIsThereInSpaceAndInAStationAndGoesWithTheWindow() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: new(ModernUi: true), options: server.Options with { ProxyFeatures = Net7FeatureFlags.None });
        var session = NextTypingTests.Enters(client, false);
        uint id = session.PlayerObjectId;
        var person = Comes("Jenna");
        var all = client.Own.Things!.Modern!.Chat.Person;
        var skills = all.Skills;
        void Turns(int count = 5)
        {
            for (int i = 0; i < count; i++) Assert.True(client.Host.Turn());
        }

        EnbClientAvatarObject Comes(string name)
        {
            var made = EnbSkillPageTests.Person(1, 2, name);
            session.Avatars.Set(id, made);
            made.F221 = 1;
            made.AddRef(); // the test's own
            return made;
        }

        bool HasFace() => skills.Elements.OfType<EnbOwnView>().Any();
        EnbClientAvatarObject? Shown() => ((EnbOwnFace)typeof(EnbOwnSkills).GetField("_face", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(skills)!).Person;
        // The client has made another object of him, or still has the one: one that it has not any more is nobody's but the test's.
        void Follows(string where)
        {
            var now = session.TakeAvatar(id)!;
            if (now != person) Assert.Equal((where, 1), (where, person.RefCount));
            person.ReleaseRef();
            person = now;
        }

        // Opened and closed some times; what else shows him (his frame in space, the room of a station) stays as it is.
        void Opens(string where)
        {
            Turns();
            Follows(where);
            int before = person.RefCount;
            for (int i = 0; i < 4; i++)
            {
                all.Toggle(skills);
                Turns();
                Assert.True(skills.IsOpen && HasFace(), where);
                Assert.Same(person, Shown());
                Assert.True(person.RefCount > before, where);
                all.Toggle(skills);
                Turns();
                Assert.False(skills.IsOpen, where);
                Assert.Null(Shown());
                Assert.Equal((where, before), (where, person.RefCount));
            }
        }

        Opens("space");

        // Into the station with the window open: it closes, as all do there, and the face goes with it.
        all.Toggle(skills);
        Turns();
        EnbStationTestWorld.Dock(session, 0x1234);
        EnbStationTestWorld.Tell(session);
        Turns(20);
        Assert.True(session.IsInAvatarPresentation && !skills.IsOpen);
        Opens("station");

        // Out of it with the window open.
        all.Toggle(skills);
        Turns();
        Assert.True(HasFace());
        session.CloseStation(false, 0x1234, 0);
        Turns(20);
        Assert.False(session.IsInAvatarPresentation || skills.IsOpen);
        Opens("space again");

        // Another sector, with the window open: all who were there go, and the next one who is he has another object.
        all.Toggle(skills);
        Turns();
        Assert.True(HasFace());
        session.LoadingView!.BeginWithoutNames();
        session.IsLoading = true;
        session.LeaveSector();
        client.Until(() => Shown() is null, "the face goes while the client loads");
        Assert.True(skills.IsOpen);
        ((EnbLoadingView)session.LoadingView).End();
        session.IsLoading = false;
        if (session.GetPlayerObject() is null) session.AddGameObject(EnbClientGameObject.Create(session, 1, id));
        var old = person;
        person = Comes("Another");
        client.Until(() => Shown() == person && HasFace(), "the face of the new one");
        client.Until(() => old.RefCount == 1, "nobody holds the old one");
        old.ReleaseRef();

        // The end of the session with the window open: only the client has him, and the test.
        client.Own.Leaves(session);
        Assert.False(skills.IsOpen);
        Assert.Null(Shown());
        Assert.Equal(2, person.RefCount);
        person.ReleaseRef();
        Assert.DoesNotContain(client.Told, static text => text.Contains("FAULT", StringComparison.Ordinal));
    });
}
