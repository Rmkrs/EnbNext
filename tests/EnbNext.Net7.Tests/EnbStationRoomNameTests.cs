using System.Numerics;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;
using static EnbNext.Net7.Tests.EnbStationRoomTests;
using static EnbNext.Net7.Tests.EnbStationTestWorld;

namespace EnbNext.Net7.Tests;

/// <summary>The names over the people in a room of a station, and the floor that carries them.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbStationRoomNameTests : IDisposable
{
    private readonly EnbSClientSequenceTests _around = new();

    public void Dispose()
    {
        EnbSoundDelayedRelease.StartOver();
        _around.Dispose();
    }

    private static void Set(EnbAuxDataString* text, string to)
    {
        EnbRuntimeHeap.Free(text->Value);
        fixed (byte* p = System.Text.Encoding.Latin1.GetBytes(to + "\0")) text->Value = EnbRuntimeHeap.StrDup(p);
    }

    private static Vector3 At(in EnbMatrix3D m) => new(m.M14, m.M24, m.M34);

    // The main deck of a Terran station: the player, Loric beside him, a barkeeper.
    private static void OnDeck(Action<Rig, Visitor, EnbStationRoom, EnbStationOccupant> body) => With((rig, client) =>
    {
        EnbSClientSequenceTests.Meet(client, 9, "Jenna", "Vale");
        EnbSClientSequenceTests.Meet(client, 77, "Loric", "Vale");
        Dock(client);
        TellAll(client, 0, [], [], [.. Enumerable.Range(0, 14).Select(i => new Who(1, i, 8, 0, "Barkeeper", "Moe", "Tender"))]);
        client.Countdown = 0;
        Run(client, rig, 1);
        Enter(rig, client, 1);
        var room = client.Room;
        room.Byte1FC = room.Byte1FD = false;
        var at = At(room.PlayerCC!.Person04!.Transform);
        Packet(client, 0x9E, new EnbPacketTestFrame().Int(77).Float(0f, at.X, at.Y, at.Z).Int(1, 1));
        body(rig, client, room, room.FindOther(77)!);
    });

    // The camera so far from the place of his name, in the open over the station, looking at it.
    private static void Look(EnbStationRoom room, EnbStationOccupant who, float far, float side = 0f)
    {
        var name = Over(who, 1.5f);
        var m = EnbMatrix3D.Identity;       // it looks down
        (m.M14, m.M24, m.M34) = (name.X + side, name.Y + 0.5f * side, name.Z + far);
        room.ViewB0.Camera6C!.SetTransform(in m);
    }

    private static Vector3 Over(EnbStationOccupant who, float more)
    {
        var person = who.Person04!;
        var root = person.GetBoneTransform("ROOTTRANSFORM");
        return new Vector3(root.M14, root.M24, root.M34 + (person.F234 + 1f + more));
    }

    private static void Lift(EnbStationOccupant who, float z)
    {
        var m = who.Person04!.Transform;
        m.M34 = z;
        who.Person04.SetTransform(in m);
    }

    /// <summary>Where a name stands and how large it is, by hand: the camera looks straight down on it.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhereTheyStand() => OnDeck((_, _, room, loric) =>
    {
        Lift(loric, 3000f);         // no wall is there
        var (name, guild) = (loric.Name0C!, loric.Guild10!);
        foreach (var (far, scale) in new[] { (5f, 2f), (12.5f, 2f), (20f, 1.25f), (25f, 1f), (49f, 25f / 49f) })
        {
            Look(room, loric, far, 1f);
            name.SetHidden(true);
            guild.SetHidden(true);
            room.PlaceNames(loric);
            float real = MathF.Min(2f, 25f / MathF.Sqrt(far * far + 1.25f));
            Assert.Equal(real, name.Field2F4, 0.001f);
            Assert.InRange(real, scale - 0.05f, scale + 0.001f);
            Assert.Equal(name.Field2F4, guild.Field2F4);
            Assert.False(name.IsHidden() || guild.IsHidden());
            var seen = EnbLooksPicture.Project(room.ViewB0.Camera6C!, Over(loric, 1.5f));
            Assert.Equal((seen.X * 640f, seen.Y * -480f, 0f), (name.Transform.M14, name.Transform.M24, name.Transform.M34));
            var below = EnbLooksPicture.Project(room.ViewB0.Camera6C!, Over(loric, 0.5f));
            Assert.Equal((below.X * 640f, below.Y * -480f, 0f), (guild.Transform.M14, guild.Transform.M24, guild.Transform.M34));
            Assert.NotEqual(seen.X, below.X);
            Assert.NotEqual(0f, seen.Y);
        }

        // Farther than fifty they fade, once; near again they come back.
        name.RestartText(1);
        guild.RestartText(1);
        Look(room, loric, 51f);
        room.PlaceNames(loric);
        Assert.Equal((2, 2), (name.Field440, guild.Field440));
        Look(room, loric, 40f);
        name.SetHidden(true);
        guild.SetHidden(true);
        room.PlaceNames(loric);
        Assert.Equal((0, 0, false, false), (name.Field440, guild.Field440, name.IsHidden(), guild.IsHidden()));
        name.RestartText(1);
        Look(room, loric, 40f);
        room.PlaceNames(loric);
        Assert.Equal(1, name.Field440);     // it stands: nothing begins anew
        // One that comes just now is not told to go.
        name.RestartText(0);
        guild.RestartText(0);
        Look(room, loric, 60f);
        room.PlaceNames(loric);
        Assert.Equal((0, 0), (name.Field440, guild.Field440));

        // Behind the camera they are far outside of the picture.
        Look(room, loric, -10f);
        room.PlaceNames(loric);
        Assert.Equal((3000f, 3000f, 0f), (name.Transform.M14, name.Transform.M24, name.Transform.M34));
        Assert.Equal((3000f, 3000f), (guild.Transform.M14, guild.Transform.M24));

        // Without a guild's text there is only the name; without a person there is nothing.
        loric.Guild10 = null;
        Look(room, loric, 20f);
        room.PlaceNames(loric);
        Assert.NotEqual(3000f, name.Transform.M14);
        loric.Guild10 = guild;
        room.PlaceNames(new EnbStationOccupant());
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AWallHidesThem() => OnDeck((_, _, room, loric) =>
    {
        // Somewhere around him a wall of the deck is nearer than forty; far over the station there is none.
        var name = loric.Name0C!;
        int Fades()
        {
            int count = 0;
            for (int i = 0; i < 16; i++)
            {
                var m = EnbMatrix3D.Identity;
                var at = Over(loric, 1.5f);
                (m.M14, m.M24, m.M34) = (at.X + 40f * MathF.Cos(i * MathF.PI / 8f), at.Y + 40f * MathF.Sin(i * MathF.PI / 8f), at.Z);
                room.ViewB0.Camera6C!.SetTransform(in m);
                name.RestartText(1);
                room.PlaceNames(loric);
                if (name.Field440 == 2) count++;
            }

            return count;
        }

        Assert.NotEqual(0, Fades());
        Lift(loric, 3000f);
        Assert.Equal(0, Fades());
    });

    /// <summary>The player's own name only when he wants to see it, and not without his body; the others' while no window is open.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhoseNamesThereAre() => OnDeck((rig, client, room, loric) =>
    {
        var player = room.PlayerCC!;
        client.Options!.FindBoolean("Show_Self_Name"u8)->Value = 0;
        Run(client, rig, 1);
        Assert.True(player.Name0C!.IsHidden() && player.Guild10!.IsHidden());
        client.Options!.FindBoolean("Show_Self_Name"u8)->Value = 1;
        player.Person04!.SetBodyHidden(false);
        room.Walk(client, rig);
        Assert.False(player.Name0C.IsHidden());
        Assert.NotEqual((0f, 0f), (player.Name0C.Transform.M14, player.Name0C.Transform.M24));
        player.Guild10.SetHidden(false);
        player.Person04.SetBodyHidden(true);
        room.StepOnce();
        Assert.True(player.Name0C.IsHidden() && player.Guild10.IsHidden());
        player.Person04.SetBodyHidden(false);

        // Those of the station have theirs without asking.
        var moe = room.People13C.First(x => x?.Person04 is not null)!;
        (moe.Name0C!.Transform.M14, loric.Name0C!.Transform.M14) = (7f, 7f);
        room.StepOnce();
        Assert.NotEqual(7f, moe.Name0C.Transform.M14);
        Assert.NotEqual(7f, loric.Name0C.Transform.M14);

        // While a window is open the others' fade and stay where they are; those of the station hide.
        var view = (EnbStationView)room.ViewB0;
        view.OpenWindow(EnbStationView.Jobs, 0);
        Assert.True(view.HasPanel);
        loric.Name0C.RestartText(1);
        moe.Name0C!.SetHidden(false);
        (moe.Name0C!.Transform.M14, loric.Name0C!.Transform.M14) = (7f, 7f);
        room.StepOnce();
        Assert.Equal((7f, 2), (loric.Name0C.Transform.M14, loric.Name0C.Field440));
        Assert.Equal((7f, true), (moe.Name0C.Transform.M14, moe.Name0C.IsHidden()));
        view.AskToLeave();
        Run(client, rig, 2);
        Assert.False(view.HasPanel);
        room.StepOnce();
        Assert.NotEqual(7f, loric.Name0C.Transform.M14);

        // Whose colour it is: not of the group, of the group.
        Assert.Equal(new Vector3(0.33f, 0.33f, 0.99f), Colour(loric));
        loric.Name0C.Colour494.X = 0.9f;
        room.StepOnce();
        Assert.Equal(new Vector3(0.33f, 0.33f, 0.99f), Colour(loric));
        Assert.Equal(loric.Name0C.Colour494, loric.Name0C.Colour4A4);
    });

    private static Vector3 Colour(EnbStationOccupant who) => new(who.Name0C!.Colour494.X, who.Name0C.Colour494.Y, who.Name0C.Colour494.Z);

    /// <summary>Who speaks shows points for two seconds, in a colour of his own.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhoSpeaks() => OnDeck((rig, client, room, loric) =>
    {
        fixed (byte* who = "Loric\0"u8.ToArray()) ((EnbNext.Engine.Packets.IEnbServerRoom)room).MarkSpeaker(who, new Vector3(0.1f, 0.2f, 0.3f));
        Assert.Equal(("\".....\"", 2f), (Text(loric.Name0C), loric.Speaks20));
        loric.Name0C!.SetBlinking(true);
        room.StepOnce();
        float first = loric.Speaks20;
        Assert.InRange(first, 1f, 2f);
        Assert.Equal(new Vector3(0.1f, 0.2f, 0.3f), Colour(loric));
        for (int i = 0; i < 400 && loric.Speaks20 > 0f; i++) Run(client, rig, 1);
        Assert.Equal(("Loric", 0f, (byte)0), (Text(loric.Name0C), loric.Speaks20, loric.Name0C.Byte4E6));
        Assert.Equal(new Vector3(0.33f, 0.33f, 0.99f), Colour(loric));
    });

    /// <summary>The group of the player by its ids.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void OfTheGroup() => OnDeck((_, client, room, loric) =>
    {
        var group = Join(client, 77);
        room.StepOnce();
        Assert.Equal(new Vector3(0.66f, 0f, 0.66f), Colour(loric));
        ((EnbGroupMemberAuxData*)group->Members.Begin[4])->GameID.Value = 78;
        room.StepOnce();
        Assert.Equal(new Vector3(0.33f, 0.33f, 0.99f), Colour(loric));
    });

    // The player's group, with one more in its last place.
    internal static EnbGroupInfoAuxData* Join(EnbSClient client, int id)
    {
        EnbAuxDataName name = default;
        name.Construct(EnbAuxDataNames.GroupInfo);
        var group = (EnbGroupInfoAuxData*)EnbAuxDataTrees.FindObject(client.LocalPlayer.Player, &name);
        Assert.True(group != null);
        group->Object.Property.State = 1;
        var member = (EnbGroupMemberAuxData*)group->Members.Begin[4];
        Set(&member->Name, "Loric");
        member->GameID.Value = id;
        Assert.True(client.IsInGroup());
        return group;
    }

    /// <summary>A guild is told when its rank has changed.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheirGuilds() => OnDeck((_, client, room, loric) =>
    {
        var ship = EnbClientGameObject.Create(client, 1, 77);
        client.AddGameObject(ship);
        var data = (EnbShipAuxData*)ship.AuxDataTree;
        Assert.True(data != null);
        room.StepOnce();
        Assert.Equal(("", -1), (Text(loric.Guild10), loric.Rank34));
        Set(&data->GuildName, "Traders");
        Set(&data->GuildRankName, "Officer");
        data->GuildRank.Value = (EnbGuildRank)3;
        Assert.Equal(3, ship.GetGuildRank());
        room.StepOnce();
        EnbHeapString tag = default;
        tag.Construct();
        ship.GetGuildTag(ref tag);
        string expected = System.Text.Encoding.Latin1.GetString(tag.Span);
        tag.Destruct();
        Assert.NotEqual("", expected);
        Assert.Equal((expected, 3), (Text(loric.Guild10), loric.Rank34));
        // The same rank: nothing is asked again.
        loric.Guild10!.SetTextWidgetText("mine\0"u8, 0);
        room.StepOnce();
        Assert.Equal("mine", Text(loric.Guild10));
        // He has left it.
        data->GuildRank.Value = (EnbGuildRank)(-1);
        EnbRuntimeHeap.Free(data->GuildName.Value);
        data->GuildName.Value = null;
        room.StepOnce();
        Assert.Equal((" ", -1), (Text(loric.Guild10), loric.Rank34));
    });

    /// <summary>The floor of the deck is found from fifty over it at most; over nothing he stays where he is.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheFloor() => OnDeck((_, _, room, loric) =>
    {
        var person = loric.Person04!;
        room.AnimatePeople();
        float floor = person.F330[11];
        person.F330[11] = floor + 20f;
        person.F23C = 0x77;
        room.AnimatePeople();
        Assert.Equal(floor, person.F330[11], 0.01f);
        Assert.NotEqual(0x77, person.F23C);
        int kind = person.F23C;
        person.F330[11] = floor + 100f;
        room.AnimatePeople();
        Assert.Equal((floor + 100f, 0), (person.F330[11], person.F23C));
        person.F330[11] = floor - 1f;       // a little under it: from over his head it is found
        room.AnimatePeople();
        Assert.Equal((floor, kind), (MathF.Round(person.F330[11], 2) == MathF.Round(floor, 2) ? floor : person.F330[11], person.F23C));

        // The player as well.
        var own = room.PlayerCC!.Person04!;
        own.ClearWay(false);
        own.F330[11] += 5f;
        room.AnimatePeople();
        Assert.InRange(own.F330[11], floor - 1f, floor + 1f);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AQuietFrameMakesNothing() => OnDeck((rig, client, room, loric) =>
    {
        client.Options!.FindBoolean("Show_Self_Name"u8)->Value = 1;
        Join(client, 77);
        Run(client, rig, 30);
        room.StepNamesNow();
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++) room.StepNamesNow();
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        _ = loric;
    });
}

file static class RoomSteps
{
    private static readonly System.Reflection.MethodInfo s_names = typeof(EnbStationRoom).GetMethod("StepNames", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<EnbStationRoom, Action> s_made = [];

    public static void StepNamesNow(this EnbStationRoom room) => s_made.GetValue(room, static x => s_names.CreateDelegate<Action>(x))();
    public static void StepOnce(this EnbStationRoom room) => room.StepNamesNow();
    public static void Walk(this EnbStationRoom room, EnbSClient client, Rig rig)
    {
        Run(client, rig, 1);
        room.PlayerCC!.Person04!.SetBodyHidden(false);
        room.StepNamesNow();
    }
}
