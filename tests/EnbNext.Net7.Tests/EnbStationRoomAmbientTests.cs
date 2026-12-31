using System.Reflection;
using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;
using static EnbNext.Net7.Tests.EnbStationRoomTests;
using static EnbNext.Net7.Tests.EnbStationTestWorld;

namespace EnbNext.Net7.Tests;

/// <summary>Somebody of a station who walks about, by the installed file of the Progen and their lounge.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbStationRoomAmbientTests : IDisposable
{
    private const string Drusus = "Drusus Cauponius";
    private readonly EnbSClientSequenceTests _around = new();

    public void Dispose()
    {
        EnbSoundDelayedRelease.StartOver();
        _around.Dispose();
    }

    private static void InLounge(Action<Rig, Visitor, EnbStationRoom> body, string name = Drusus, int whose = 2, int room = 3) => With((rig, client) =>
    {
        EnbSClientSequenceTests.Meet(client, 9, "Jenna", "Vale");
        Dock(client);
        TellAll(client, whose, [], [], [new(room, 0, 8, 3, "Host", name, "")]);
        client.Countdown = 0;
        Run(client, rig, 1);
        Enter(rig, client, room);
        body(rig, client, client.Room);
    });

    private static T Field<T>(object of, string name)
    {
        for (var type = of.GetType(); type is not null; type = type.BaseType)
            if (type.GetField(name, BindingFlags.NonPublic | BindingFlags.Instance) is { } field) return (T)field.GetValue(of)!;
        throw new ArgumentException(name);
    }

    /// <summary>In a station of the others he is not in their file (the installed client has the file of the Progen only), and his place stays empty. In the hangar, for the others have an extra model there alone.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    public void NotInTheStationsOfOthers(int whose) => InLounge((_, _, room) =>
    {
        Assert.NotNull(room.ExtraBC);
        var occupant = Assert.Single(room.People13C, x => x is not null)!;
        Assert.Equal((null, null), (occupant.Ambient08, occupant.Person04));
    }, Drusus, whose, 0);

    [InstalledRetailFact(windowsOnly: true)]
    public void AsTheFileSays() => InLounge((rig, client, room) =>
    {
        var occupant = room.People13C[0]!;
        var person = occupant.Ambient08!;
        Assert.Null(occupant.Person04);
        Assert.Equal(EnbAmbientAvatarObject.ActsByItself, person.Kind);

        // The file once more, by hand.
        using var ini = new EnbIniClass();
        Assert.True(ini.LoadFile(EnbClientGameObject.Files!, "pstarbase_ambient.ini"));
        byte[] section = Encoding.ASCII.GetBytes(Drusus), text = new byte[0x80];
        int N(string key, int otherwise) => ini.GetInt(section, Encoding.ASCII.GetBytes(key), otherwise);
        string S(string key)
        {
            Array.Clear(text);
            ini.GetString(section, Encoding.ASCII.GetBytes(key), ""u8, text);
            return Encoding.Latin1.GetString(text).Split('\0')[0];
        }

        Assert.Equal((N("MinWait", 5), N("MaxWait", 15), N("RelocateChance", 33), N("ActionChance", 67)), (Field<int>(person, "_least"), Field<int>(person, "_most"), Field<int>(person, "_walks"), Field<int>(person, "_acts")));
        Assert.Equal(ini.GetBool(section, "Sequential"u8, false), person.IsSequential);
        var before = Field<EnbHeapVector<EnbMatrix3D>>(person, "_before").Entries.ToArray();
        var places = Field<EnbHeapVector<EnbMatrix3D>>(person, "_places").Entries.ToArray();
        Assert.Equal((8, 8), (before.Length, places.Length));
        for (int i = 0; i < 8; i++)
        {
            int bone = N($"Location{i:00}", 0);
            Assert.Equal(room.ExtraBC!.GetBoneTransform($"{S("OffsetBoneName")}{bone:00}"), before[i]);
            Assert.Equal(room.ExtraBC.GetBoneTransform($"{S("DestBoneName")}{bone:00}"), places[i]);
            Assert.NotEqual(before[i], places[i]);
        }

        Assert.Equal([201, 205, 206], person.Actions.ToArray().Select(a => a.Number));
        int from = 0;
        for (int i = 0; i < 3; i++)
        {
            var action = person.Actions[i];
            int share = N($"Chance{i:00}", 1);
            Assert.Equal((from, from + share - 1), (action.From, action.To));
            Assert.Equal((S($"ExtraName{i:00}"), S($"ExtraAnim{i:00}")), (Encoding.Latin1.GetString(action.Model.Span), Encoding.Latin1.GetString(action.Animation.Span)));
            from += share;
        }

        Assert.Equal(100, from);

        // He stands on his first place, a person like the others, and there is a gadget over him.
        Assert.Equal((places[0].M14, places[0].M24), (person.F330[3], person.F330[7]));
        Assert.Equal((places[0].M11, places[0].M21), (person.F330[0], person.F330[4]));
        Assert.Equal(1, person.F204);
        Assert.Equal(0, person.F2F4 & 1);         // he walks
        Assert.Same(client.View.Scene70, person.PeekScene());
        Assert.NotNull(occupant.Gadget14);
        Assert.Same(person.F2BC, occupant.Gadget14!.Object30);
    });

    /// <summary>He goes with the room, which goes with the station.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void HeGoesWithTheRoom()
    {
        EnbAmbientAvatarObject? person = null;
        InLounge((rig, client, room) =>
        {
            person = room.People13C[0]!.Ambient08!;
            person.AddRef();
            Enter(rig, client, 1);
            Assert.Null(person.PeekScene());
            Enter(rig, client, 3);
            Assert.Same(person, client.Room.People13C[0]!.Ambient08);        // the room keeps him
            Assert.Same(client.View.Scene70, person.PeekScene());
        });
        Assert.Equal((1, null), (person!.RefCount, person.PeekScene()));      // what is counted here
    }

    /// <summary>He goes about: with time he is at another of his places.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void HeGoesAbout() => InLounge((rig, client, room) =>
    {
        var person = room.People13C[0]!.Ambient08!;
        int place = person.Place;
        float x = person.F330[3], y = person.F330[7];
        for (int i = 0; i < 6000 && (person.Place == place || MathF.Abs(person.F330[3] - x) + MathF.Abs(person.F330[7] - y) < 1f); i++)
        {
            rig.Pass(100);
            Run(client, rig, 1);
        }

        Assert.NotEqual(place, person.Place);
        Assert.True(MathF.Abs(person.F330[3] - x) + MathF.Abs(person.F330[7] - y) >= 1f);
        Assert.True(client.View.Shown50 == 3);
    });

    /// <summary>Whom the file does not know, or without a file or without the model of the extras, there is nobody; the room is as it was.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void Nobody()
    {
        InLounge((_, _, room) =>
        {
            Assert.Null(room.People13C[0]!.Ambient08);
            Assert.Null(room.People13C[0]!.Gadget14);
            room.Step();
        }, "Nobody");
        InLounge((_, _, room) => Assert.Null(room.People13C[0]!.Ambient08), whose: 0);
        InLounge((_, _, room) =>
        {
            Assert.Null(room.ExtraBC);
            Assert.Null(room.People13C[0]!.Ambient08);
        }, room: 1);
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void AHundredTimesLeaveNothing() => InLounge((rig, client, room) =>
    {
        // The same chance each time: what somebody does by chance has its movement read when it comes for the first time, and that stays loaded.
        var random = EnbGameRandom.Bdbb84;
        void Round()
        {
            EnbGameRandom.Bdbb84 = random;
            Enter(rig, client, 1);
            Assert.Null(client.Room.People13C[0]?.Ambient08);
            Enter(rig, client, 3);
            Assert.NotNull(client.Room.People13C[0]!.Ambient08);
        }

        static int Movements()
        {
            int count = 0;
            foreach (var head in EnbW3DAssetManager.Instance!.HAnims.Animations.Buckets)
                for (var entry = head; entry is not null; entry = entry.NextInHash) count++;
            return count;
        }

        // What somebody does while he waits hangs on the clock too, so a movement can come late (seen at rounds 114, 152 and 332 of 400): a round that reads one is left out, all the others together leave nothing.
        for (int i = 0; i < 125; i++) Round();
        int more = 0, counted = 0;
        for (int i = 0; i < 100; i++)
        {
            int movements = Movements();
            uint blocks = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
            Round();
            if (Movements() != movements) continue;
            more += (int)(EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks() - blocks);
            counted++;
        }
        Assert.True(more <= 0 && counted > 90, $"{more} {counted}");
        _ = room;
    });
}
