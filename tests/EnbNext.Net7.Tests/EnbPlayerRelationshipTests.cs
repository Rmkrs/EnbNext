using System.Numerics;
using System.Text;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>What an object is to the player and the colours that show it, 0070A010..0070CD50, 006FEEE0 and 0074D780.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbPlayerRelationshipTests : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly IEnbFileFactory? _savedFiles = EnbClientGameObject.Files;
    private readonly EnbReadFiles _read = new();
    private readonly List<(uint Text, int Line)> _reports = [];
    private readonly List<string> _logged = [];
    private readonly EnbClientBase _client;
    private readonly List<EnbRelationshipChangeEvent> _events = [];

    public EnbPlayerRelationshipTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, format, argument) =>
        {
            _reports.Add((argument.Text == null ? argument.Address : format, line));
            if (argument.Text != null) _logged.Add(Encoding.Latin1.GetString(argument.Text).TrimEnd('\0'));
        };
        EnbClientGameObject.Files = new EnbRawFileFactory(Path.Combine(Path.GetTempPath(), "enb-no-such-folder"));
        EnbLegoDefinition.Registry.Clear();
        EnbReadFiles.Legos = EnbRetailIniDocument.Parse("");
        EnbPlayerRelationship.Forget();
        _client = new() { FrameTime = 1000, PlayerObjectId = 9 };
        _client.LocalPlayer.Initialize(9);
        Group->Object.Property.State = 1;
        for (int i = 0; i < 5; i++) Member(i)->GameID.Value = -1;
        _reports.Clear();
    }

    public void Dispose()
    {
        _client.Destroy();
        EnbAuxDataTrees.Delete(_client.LocalPlayer.Player);
        EnbAuxDataTrees.Delete(_client.LocalPlayer.PlayerVar);
        EnbPlayerRelationship.Forget();
        EnbRetailReport.DiagnosticManager = _savedManager;
        EnbClientGameObject.Files = _savedFiles;
        EnbLegoDefinition.ReleaseIni();
        _read.Dispose();
    }

    private EnbGroupInfoAuxData* Group => &((EnbLocalPlayerAuxData*)_client.LocalPlayer.Player)->GroupInfo;
    private EnbGroupMemberAuxData* Member(int i) => (EnbGroupMemberAuxData*)Group->Members.Begin[i];

    private EnbClientGameObject Add(uint id, byte type)
    {
        var obj = EnbClientGameObject.Create(_client, type, id);
        _client.AddGameObject(obj);
        _reports.Clear();
        return obj;
    }

    private static void SetPvp(EnbClientGameObject obj, bool on)
    {
        var value = &((EnbShipAuxData*)obj.AuxDataTree)->IsInPVP;
        value->Value = on ? (byte)1 : (byte)0;
        value->Property.State = 1;
    }

    private static readonly string[] Names = ["Neutral", "Attacking", "Group", "PVPAttackable", "Player", "KOS", "Shun", "Friendly", "Adore"];

    // Each section with its number as the hue.
    private static string File(params string[] names)
    {
        var text = new StringBuilder();
        foreach (string name in names)
            text.Append('[').Append(name).Append("]\r\nTarget1=").Append(Array.IndexOf(Names, name) + 1)
                .Append(",0,0\r\nMouse1=0,0,0\r\nNotTarget1=0,0,0\r\nJumpStart1=0,0,0\r\n");
        return text.ToString();
    }

    private static void Load(string text) => EnbPlayerRelationship.LoadGutterColours(new EnbIniTestDocs.TextFiles(text), "gutter_color.ini");

    private string Kind(EnbClientGameObject obj) => Names[(int)EnbPlayerRelationship.GetGutterColours(_client, obj).Target.First.X - 1];

    [Fact]
    public void AStringMapFindsWhatItWasGiven()
    {
        EnbHeapStringMap<int> map = default;
        map.Construct();
        Assert.Equal((193, 0), (map.Buckets, map.Count));
        for (int i = 0; i < 193; i++) *map.FindOrAdd(Encoding.Latin1.GetBytes("name" + i)) = i;
        Assert.Equal((193, 193), (map.Buckets, map.Count));
        // It grows for one more before it looks, also for a name it has.
        Assert.Equal((192, 389, 193), (*map.FindOrAdd("name192"u8), map.Buckets, map.Count));
        Assert.Equal(0, *map.FindOrAdd("name193"u8));
        *map.FindOrAdd("name193"u8) = 193;
        *map.FindOrAdd(""u8) = 1000;
        Assert.Equal((389, 195), (map.Buckets, map.Count));
        for (int i = 0; i < 194; i++) Assert.Equal(i, *map.Find(Encoding.Latin1.GetBytes("name" + i)));
        Assert.Equal(1000, *map.Find(""u8));
        Assert.True(map.Find("Name1"u8) == null && map.Find("name"u8) == null && map.Find("name1933"u8) == null);
        map.Clear();
        Assert.Equal((389, 0), (map.Buckets, map.Count));
        Assert.True(map.Find("name1"u8) == null);
        *map.FindOrAdd("name1"u8) = 5;
        Assert.Equal((5, 1), (*map.Find("name1"u8), map.Count));
        map.Destruct();
    }

    [Fact]
    public void TheFileGivesEachSectionFourPairsOfColours()
    {
        Load("[KOS]\r\nTarget1=0.1,0.2,0.3\r\nTarget2=0.4,0.5,0.6\r\nMouse1=1,2,3\r\nNotTarget2=7,8,9\r\nJumpStart1=0.5,oops\r\nJumpStart2=4,5,6\r\n"
            + "[Shun]\r\nTarget1=9,9,9\r\nMouse1=9,9,9\r\nNotTarget1=9,9,9\r\nJumpStart1=9,9,9\r\nJumpStart2=1,2\r\n");
        // KOS: no NotTarget1 (its second colour does not help), a JumpStart1 that does not convert; Shun: a JumpStart2 that does not.
        Assert.Equal([(0x00B944E0u, 0x3F), (0x00B944B8u, 0x4A), (0x00B944B8u, 0x4A)], _reports);
        _reports.Clear();
        Assert.Equal(2, EnbPlayerRelationship.GutterColourCount);
        var obj = Add(5, 0);
        EnbPlayerRelationship.GetGutterColours(_client, obj);
        // Friendly and Adore are not in the file; all four are asked for at once, and only once.
        Assert.Equal([(0x00B94570u, 0x75), (0x00B94570u, 0x75)], _reports);
        Assert.Equal(["Friendly", "Adore"], _logged);
        EnbPlayerRelationship.GetGutterColours(_client, obj);
        Assert.Equal(2, _reports.Count);

        obj.SetRelationship(new() { Reaction = EnbReaction.KillOnSight });
        var kos = EnbPlayerRelationship.GetGutterColours(_client, obj);
        var grey = new Vector3(0.66f);
        Assert.Equal((new(0.1f, 0.2f, 0.3f), new(0.4f, 0.5f, 0.6f)), (kos.Target.First, kos.Target.Second));
        Assert.Equal((new(1, 2, 3), new(1, 2, 3)), (kos.Mouse.First, kos.Mouse.Second));
        Assert.Equal((grey, grey), (kos.NotTarget.First, kos.NotTarget.Second));
        Assert.Equal((new(0.5f, 0, 0), new(4, 5, 6)), (kos.JumpStart.First, kos.JumpStart.Second));

        // A name that is missing: grey, and nothing for the jump start.
        obj.SetRelationship(new() { Reaction = EnbReaction.Friendly });
        var friendly = EnbPlayerRelationship.GetGutterColours(_client, obj);
        Assert.Equal((grey, grey, grey, grey, grey, grey, Vector3.Zero, Vector3.Zero), (friendly.Target.First, friendly.Target.Second, friendly.Mouse.First,
            friendly.Mouse.Second, friendly.NotTarget.First, friendly.NotTarget.Second, friendly.JumpStart.First, friendly.JumpStart.Second));
    }

    [Fact]
    public void WhatWasTakenOutOfTheTableStays()
    {
        Load(File("Neutral", "KOS"));
        var rock = Add(5, 0x26);
        Assert.Equal("Neutral", Kind(rock));
        // The file once more, with other colours: the table has them, Neutral was taken before.
        Load("[Neutral]\r\nTarget1=7,0,0\r\nMouse1=0,0,0\r\nNotTarget1=0,0,0\r\nJumpStart1=0,0,0\r\n");
        Assert.Equal((2, "Neutral"), (EnbPlayerRelationship.GutterColourCount, Kind(rock)));
        EnbPlayerRelationship.ReleaseGutterColours();
        Assert.Equal((0, "Neutral"), (EnbPlayerRelationship.GutterColourCount, Kind(rock)));
        Assert.Empty(_reports);
        // One that is asked for the first time now is not there any more.
        var foe = new EnbClientGameObject { ObjectType = 0x21 };
        foe.SetRelationship(new() { IsAttacking = 1 });
        Assert.Equal(0.66f, EnbPlayerRelationship.GetGutterColours(_client, foe).Target.First.X);
        Assert.Equal(["Attacking"], _logged);
    }

    [Fact]
    public void NoFileIsReportedAndLogged()
    {
        EnbPlayerRelationship.LoadGutterColours(EnbClientGameObject.Files!, "gutter_color.ini");
        Assert.Equal([(0x00B754E4u, 0x60), (0x00B94544u, 0x61)], _reports);
        Assert.Equal(["gutter_color.ini"], _logged);
        Assert.Equal(0, EnbPlayerRelationship.GutterColourCount);
    }

    [Fact]
    public void WhatIsNeitherFriendNorFoeIsNeutral()
    {
        Load(File(Names));
        for (int type = 0; type < 256; type++)
        {
            var obj = new EnbClientGameObject { ObjectType = (byte)type };
            obj.SetRelationship(new() { Reaction = EnbReaction.Adore, IsAttacking = 1 });
            Assert.Equal(type is 0 or 1 or 2 or 0xB or 0xC or 0x1C or 0x21 ? "Attacking" : "Neutral", Kind(obj));
        }
        Assert.Empty(_reports);
    }

    [Fact]
    public void AnObjectWithoutAPlayerIsShownByItsReaction()
    {
        Load(File(Names));
        var obj = Add(5, 0);
        Assert.Equal((EnbReaction.Shun, (byte)0, "Shun"), (obj.Relationship.Reaction, obj.Relationship.IsAttacking, Kind(obj)));
        foreach (var (reaction, kind) in new[] { (0u, "KOS"), (1u, "Shun"), (2u, "Friendly"), (3u, "Adore") })
        {
            obj.SetRelationship(new() { Reaction = (EnbReaction)reaction });
            Assert.Equal(kind, Kind(obj));
        }
        Assert.Empty(_reports);
        // What there is no reaction for is reported each time, and is Shun.
        foreach (uint reaction in (uint[])[4, uint.MaxValue])
        {
            obj.SetRelationship(new() { Reaction = (EnbReaction)reaction });
            Assert.Equal("Shun", Kind(obj));
            Assert.Equal([(0x00B6E944u, 0x12D)], _reports);
            _reports.Clear();
        }
    }

    [Fact]
    public void APlayerIsOfTheGroupAnEnemyOrAPlayer()
    {
        Load(File(Names));
        var other = Add(5, 1);
        // The player has no ship yet: reported (no "avatar"), and no enemy.
        Assert.Equal("Player", Kind(other));
        Assert.Equal([(0x00B7FAD4u, 0x11AC)], _reports);
        var own = Add(9, 1);
        Assert.Equal("Player", Kind(other));
        foreach (var (ownPvp, otherPvp) in new[] { (true, false), (false, true), (true, true) })
        {
            SetPvp(own, ownPvp);
            SetPvp(other, otherPvp);
            Assert.Equal(ownPvp && otherPvp ? "PVPAttackable" : "Player", Kind(other));
        }
        Assert.Equal("Player", Kind(own));
        // The reaction of a player does not show.
        other.SetRelationship(new() { Reaction = EnbReaction.KillOnSight });
        Assert.Equal("PVPAttackable", Kind(other));
        Member(4)->GameID.Value = 5;
        Assert.Equal(("Group", false), (Kind(other), _client.IsAttackableInPvp(other)));
        other.SetRelationship(new() { IsAttacking = 1 });
        Assert.Equal("Attacking", Kind(other));
        Assert.Empty(_reports);
        Assert.False(_client.IsAttackableInPvp(null));
        Assert.Equal([(0x00B7EAFCu, 0x11A9)], _reports);
    }

    [Fact]
    public void TheGroupIsAskedForPlayersOnly()
    {
        var other = Add(5, 1);
        var ship = Add(6, 0);
        for (int i = 0; i < 5; i++)
        {
            Assert.False(EnbPlayerRelationship.IsInLocalGroup(_client, other));
            Member(i)->GameID.Value = 5;
            Assert.True(EnbPlayerRelationship.IsInLocalGroup(_client, other));
            Member(i)->GameID.Value = 6;
        }
        Assert.False(EnbPlayerRelationship.IsInLocalGroup(_client, ship));
        Assert.Empty(_reports);
        Group->Object.Property.State = 0;
        Member(0)->GameID.Value = 5;
        Assert.False(EnbPlayerRelationship.IsInLocalGroup(_client, other));
        var tree = _client.LocalPlayer.Player;
        _client.LocalPlayer.Player = null;
        Assert.False(EnbPlayerRelationship.IsInLocalGroup(_client, other));
        Assert.False(EnbPlayerRelationship.IsInLocalGroup(_client, ship));
        _client.LocalPlayer.Player = tree;
        Assert.Equal([(0x00B945B0u, 0xD2), (0x00B78154u, 0xCF)], _reports);
    }

    private static void Heard(object target, ref EnbRelationshipChangeEvent e, nuint key, object? sender)
    {
        Assert.Equal((nuint)e.Object.Address, key);
        Assert.Same(e.Object, sender);
        // The object has the new one already.
        Assert.Equal((e.Now.Reaction, e.Now.IsAttacking), (e.Object.Relationship.Reaction, e.Object.Relationship.IsAttacking));
        ((EnbPlayerRelationshipTests)target)._events.Add(e);
    }

    private (uint, EnbReaction, byte, EnbReaction, byte)[] TakeEvents()
    {
        var events = _events.Select(e => (e.Object.ObjectId, e.Before.Reaction, e.Before.IsAttacking, e.Now.Reaction, e.Now.IsAttacking)).ToArray();
        _events.Clear();
        return events;
    }

    [Fact]
    public void ThePacketsChangeItAndTellWhoListens()
    {
        var a = Add(5, 0);
        var b = Add(6, 0);
        var c = Add(7, 0);
        foreach (var obj in new[] { a, b }) EnbSignalMap.Game.Connect<EnbRelationshipChangeEvent>(obj.Address, this, Heard);
        try
        {
            var one = new EnbRelationshipPacket { GameId = 5, Reaction = 0, IsAttacking = 7 };
            EnbPlayerRelationship.Update(_client, &one);
            EnbPlayerRelationship.Update(_client, &one);
            Assert.Equal([(5, EnbReaction.Shun, 0, EnbReaction.KillOnSight, 7), (5, EnbReaction.KillOnSight, 7, EnbReaction.KillOnSight, 7)], TakeEvents());
            Assert.Empty(_reports);
            one.GameId = 4;
            EnbPlayerRelationship.Update(_client, &one);
            Assert.Equal([(0x00B76A24u, 0x136)], _reports);
            _reports.Clear();

            // The list ends at the first that is not there, without a word.
            EnbReactionUpdatePacket reactions = default;
            reactions.Updates.Construct();
            foreach (var (id, reaction) in new[] { (5u, 3), (6u, 2), (4u, 2), (7u, 2) }) reactions.Updates.Append(new EnbReactionUpdate { GameId = id, Reaction = reaction });
            EnbPlayerRelationship.Update(_client, &reactions);
            reactions.Updates.Destruct();
            Assert.Equal([(5, EnbReaction.KillOnSight, 7, EnbReaction.Adore, 7), (6, EnbReaction.Shun, 0, EnbReaction.Friendly, 0)], TakeEvents());
            Assert.Equal(EnbReaction.Shun, c.Relationship.Reaction);

            EnbAttackingUpdatePacket attacks = default;
            attacks.IsAttacking = 1;
            attacks.GameIds.Construct();
            foreach (uint id in (uint[])[6, 5, 4, 7]) attacks.GameIds.Append(id);
            EnbPlayerRelationship.Update(_client, &attacks);
            Assert.Equal([(6, EnbReaction.Friendly, 0, EnbReaction.Friendly, 1), (5, EnbReaction.Adore, 7, EnbReaction.Adore, 1)], TakeEvents());
            Assert.Equal(0, c.Relationship.IsAttacking);
            attacks.IsAttacking = 0;
            EnbPlayerRelationship.Update(_client, &attacks);
            attacks.GameIds.Destruct();
            Assert.Equal((0, 0, 0), (a.Relationship.IsAttacking, b.Relationship.IsAttacking, c.Relationship.IsAttacking));
            Assert.Empty(_reports);
        }
        finally
        {
            foreach (var obj in new[] { a, b }) EnbSignalMap.Game.Disconnect<EnbRelationshipChangeEvent>(obj.Address, this, Heard);
        }
    }

    [Fact]
    public void AskingAndChangingTakesNothingFromTheHeap()
    {
        Load(File(Names));
        var other = Add(5, 1);
        SetPvp(Add(9, 1), true);
        SetPvp(other, true);
        var ship = Add(6, 0);
        var rock = Add(7, 0x26);
        EnbReactionUpdatePacket reactions = default;
        reactions.Updates.Construct();
        reactions.Updates.Append(new EnbReactionUpdate { GameId = 6, Reaction = 2 });
        float sum = 0;
        for (int round = 0; round < 2; round++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++)
            {
                EnbPlayerRelationship.Update(_client, &reactions);
                sum += EnbPlayerRelationship.GetGutterColours(_client, other).Target.First.X + EnbPlayerRelationship.GetGutterColours(_client, ship).Target.First.X
                    + EnbPlayerRelationship.GetGutterColours(_client, rock).Target.First.X;
            }
            if (round == 1) Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        }
        reactions.Updates.Destruct();
        Assert.Equal(2000f * (4 + 8 + 1), sum);
        Assert.Empty(_reports);
    }
}
