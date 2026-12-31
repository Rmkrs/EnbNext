using System.Numerics;
using System.Text;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>What the interface asks a game object, 006F5980..006F5F60, 006FF330..00700860, 00728300..007283F0.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbClientObjectNameTests : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly IEnbFileFactory? _savedFiles = EnbClientGameObject.Files;
    private readonly Action<uint, uint, int>? _savedReport = EnbClientGameObject.ReportFailIfTriggered;
    private readonly EnbReadFiles _read = new();
    private readonly List<(uint Text, int Line)> _reports = [];
    private readonly EnbClientBase _client;

    public EnbClientObjectNameTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, text) => _reports.Add((text.Address, line));
        EnbClientGameObject.ReportFailIfTriggered = EnbRetailReport.ReportFailIfTriggered;
        EnbClientGameObject.Files = new EnbRawFileFactory(Path.Combine(Path.GetTempPath(), "enb-no-such-folder"));
        EnbLegoDefinition.Registry.Clear();
        EnbReadFiles.Legos = EnbRetailIniDocument.Parse("");
        _client = new() { FrameTime = 1000, PlayerObjectId = 9, ShipObjectId = 9 };
    }

    public void Dispose()
    {
        _client.Destroy();
        EnbRetailReport.DiagnosticManager = _savedManager;
        EnbClientGameObject.ReportFailIfTriggered = _savedReport;
        EnbClientGameObject.Files = _savedFiles;
        EnbLegoDefinition.ReleaseIni();
        _read.Dispose();
    }

    private EnbClientGameObject Add(uint id, byte type)
    {
        var obj = EnbClientGameObject.Create(_client, type, id);
        _client.AddGameObject(obj);
        // Its Lego controller reports that it has no tree.
        if (obj.AuxDataTree == null)
        {
            Assert.Equal([(0x00B95210u, 0x27)], _reports);
            _reports.Clear();
        }
        return obj;
    }

    private static EnbShipAuxData* Ship(EnbClientGameObject obj) => (EnbShipAuxData*)obj.AuxDataTree;

    private static void Set(EnbAuxDataString* to, string? text, uint state = 1)
    {
        if (text != null)
        {
            EnbRuntimeHeap.Free(to->Value);
            fixed (byte* bytes = Encoding.Latin1.GetBytes(text + "\0")) to->Value = EnbRuntimeHeap.StrDup(bytes);
        }
        to->Property.State = state;
    }

    private delegate void Fill(ref EnbHeapString text);

    // The text goes in the place of the one that is there.
    private static string Text(Fill fill)
    {
        EnbHeapString text = default;
        text.Construct();
        text.AssignManaged("before");
        fill(ref text);
        string result = text.ToString();
        text.Destruct();
        return result;
    }

    [Fact]
    public void WhatKindItIs()
    {
        for (int type = 0; type < 256; type++)
        {
            var obj = new EnbClientGameObject { ObjectType = (byte)type };
            Assert.Equal(type is 0 or 1 or 2 or 3 or 4 or 0xB or 0xC or 0x18 or 0x19 or 0x22 or 0x23 or 0x26, obj.CanBeTargeted());
            Assert.Equal((type < 2, type == 0xB, type == 0x1C, type == 0x26), (obj.IsShip(), obj.IsStargate(), obj.IsTurret(), obj.IsHarvestable()));
        }
        // A type 0x25 as it says itself, valid or not.
        var sign = Add(3, 0x25);
        Assert.False(sign.CanBeTargeted());
        ((EnbDecorationAuxData*)sign.AuxDataTree)->AppearsInRadar.Value = 1;
        Assert.True(sign.CanBeTargeted());
    }

    [Fact]
    public void WhetherItIsInPvpAndWhetherThatChanged()
    {
        var obj = Add(3, 1);
        var value = &Ship(obj)->IsInPVP;
        foreach (var (state, on, isIn, changed) in new[] { (0u, 1, false, false), (1u, 1, true, false), (1u, 0, false, false), (2u, 0, false, true), (3u, 1, true, true) })
        {
            value->Value = (byte)on;
            value->Property.State = state;
            Assert.Equal((isIn, changed), (obj.IsInPvp(), obj.HasPvpChanged()));
        }
        // One without a tree, and one whose tree has no such property.
        foreach (byte type in (byte[])[2, 3]) Assert.False(Add(10u + type, type).IsInPvp());
        Assert.Empty(_reports);
    }

    [Theory]
    [InlineData((byte)1, "Pilot", "Ship", "Pilot")]
    [InlineData((byte)1, null, "Ship", "Ship")]
    [InlineData((byte)1, "Pilot", null, "Pilot")]
    [InlineData((byte)0, "Pilot", "Ship", "Ship")]
    [InlineData((byte)0, "Pilot", null, "Pilot")]
    [InlineData((byte)0, null, null, "Unknown")]
    [InlineData((byte)1, null, null, "Unknown")]
    [InlineData((byte)1, "", "Ship", "")]
    public void APlayersNameComesFirstForAPlayer(byte type, string? owner, string? name, string expected)
    {
        var obj = Add(3, type);
        var ship = Ship(obj);
        Set(&ship->Owner, "not valid", 0);
        Set(&ship->Name, "not valid", 0);
        if (owner != null) Set(&ship->Owner, owner);
        if (name != null) Set(&ship->Name, name);
        Assert.Equal(expected, Text(obj.GetPlainName));
        Assert.Equal(expected, Text(obj.GetDisplayName));
        // With a title: only for what is no type 0; the rank for want of a title.
        Set(&ship->Rank, "Ensign");
        Assert.Equal(type == 0 ? expected : "Ensign " + expected, Text(obj.GetDisplayName));
        Set(&ship->Title, "");
        Assert.Equal(type == 0 ? expected : "Ensign " + expected, Text(obj.GetDisplayName));
        Set(&ship->Title, "The Great");
        Assert.Equal(type == 0 ? expected : "The Great " + expected, Text(obj.GetDisplayName));
        Set(&ship->Title, null, 0);
        Set(&ship->Rank, null, 0);
        Assert.Equal((expected, expected), (Text(obj.GetDisplayName), Text(obj.GetPlainName)));
        Assert.Empty(_reports);
    }

    [Fact]
    public void ANameWithoutATreeOrAnOwner()
    {
        Assert.Equal("Unknown", Text(Add(3, 2).GetDisplayName));
        var planet = Add(4, 3);
        Set(&((EnbPlanetAuxData*)planet.AuxDataTree)->Name, "Zweihander");
        Assert.Equal(("Zweihander", "Zweihander"), (Text(planet.GetDisplayName), Text(planet.GetPlainName)));
        var text = planet.FindAuxDataText("Name"u8);
        Assert.True(text == &((EnbPlanetAuxData*)planet.AuxDataTree)->Name);
        Assert.True(planet.FindAuxDataText("Owner"u8) == null);
        text->Property.State = 0;
        Assert.True(planet.FindAuxDataText("Name"u8) == null);
        Assert.Empty(_reports);
    }

    [Fact]
    public void TheNameIsTakenWhenAPartOfItChanged()
    {
        var obj = Add(3, 1);
        var ship = Ship(obj);
        Set(&ship->Owner, "Pilot");
        bool taken = true;
        Assert.Equal("before", Text((ref EnbHeapString text) => taken = obj.TakeChangedDisplayName(ref text)));
        Assert.False(taken);
        foreach (nint part in new[] { (nint)(&ship->Owner), (nint)(&ship->Name), (nint)(&ship->Rank), (nint)(&ship->Title) })
        {
            var text = (EnbAuxDataString*)part;
            uint state = text->Property.State;
            text->Property.State = 2;
            Assert.Equal("Pilot", Text((ref EnbHeapString result) => taken = obj.TakeChangedDisplayName(ref result)));
            Assert.True(taken);
            text->Property.State = state;
        }
    }

    [Fact]
    public void TheLevelInBrackets()
    {
        var obj = Add(3, 0);
        var level = &Ship(obj)->CombatLevel;
        level->Value = 12;
        Assert.Equal(" (0)", Text(obj.GetLevelText));
        level->Property.State = 1;
        Assert.Equal(" (12)", Text(obj.GetLevelText));
        level->Value = int.MinValue;
        Assert.Equal(" (-2147483648)", Text(obj.GetLevelText));
        Assert.Equal(" (0)", Text(Add(4, 2).GetLevelText));
    }

    [Fact]
    public void TheGuildAndItsTag()
    {
        var own = Add(9, 1);
        var other = Add(3, 1);
        var ship = Ship(other);
        var colour = new Vector3(7, 7, 7);
        Set(&ship->GuildName, "Traders");
        Assert.Equal((false, -1), (other.HasGuild(), other.GetGuildRank()));
        Assert.Equal("before", Text(other.GetGuildTag));
        Assert.False(other.GetGuildTagColour(ref colour));
        Assert.Equal(new Vector3(7, 7, 7), colour);
        ship->GuildRank.Value = (EnbGuildRank)3;
        Set(&ship->GuildRankName, "Officer");
        ship->SameGuildTagColor.Value = new() { X = 1, Y = 2, Z = 3 };
        ship->OtherGuildTagColor.Value = new() { X = 4, Y = 5, Z = 6 };
        Assert.Equal((true, 3, false, -1), (other.HasGuild(), other.GetGuildRank(), _client.HasOwnGuild(), _client.GetOwnGuildRank()));
        void Check(string guild, string tag, Vector3 shown)
        {
            Set(&Ship(own)->GuildName, guild);
            Assert.Equal(tag, Text(other.GetGuildTag));
            Assert.True(other.GetGuildTagColour(ref colour));
            Assert.Equal(shown, colour);
        }
        // Read without a test whether it is valid; the capitals count, and the whole name.
        ship->GuildRank.Property.State = ship->GuildName.Property.State = 0;
        Check("traders", "[Traders]", new(4, 5, 6));
        Check("Trader", "[Traders]", new(4, 5, 6));
        Check("Traders2", "[Traders]", new(4, 5, 6));
        Check("", "[Traders]", new(4, 5, 6));
        Check("Traders", "[Traders Officer]", new(1, 2, 3));
        // A guild without a name.
        Set(&ship->GuildName, "", 0);
        Check("Traders", "[]", new(4, 5, 6));
        Check("", "[ Officer]", new(1, 2, 3));
        Set(&ship->GuildName, "Traders", 0);
        Assert.Empty(_reports);
        // The player's own ship is gone: reported each time, and nobody's guild is the own one.
        _client.ShipObjectId = 0;
        Check("Traders", "[Traders]", new(4, 5, 6));
        Assert.Equal([(0x00B91268u, 0x1A3), (0x00B91268u, 0x1A3)], _reports);
        _reports.Clear();
        Assert.Equal((false, -1, false), (_client.HasOwnGuild(), _client.GetOwnGuildRank(), _client.HasOwnGuildChanged()));
        Assert.Equal([(0x00B91268u, 0x1AB), (0x00B91268u, 0x1BB)], _reports);
        _client.ShipObjectId = 3;
        Assert.Equal((true, 3), (_client.HasOwnGuild(), _client.GetOwnGuildRank()));
    }

    [Fact]
    public void WhatIsNoShipHasNoGuildAndAShipWithoutATreeIsReported()
    {
        var rock = Add(4, 0x26);
        var colour = Vector3.One;
        Assert.Equal((false, -1, false), (rock.HasGuild(), rock.GetGuildRank(), rock.IsRescueBeaconActive()));
        Assert.True(rock.GetGuildName() == null);
        Assert.False(rock.GetGuildTagColour(ref colour));
        Assert.Empty(_reports);
        var bare = new EnbClientGameObject { ObjectType = 1 };
        Assert.Equal((false, -1, false), (bare.HasGuild(), bare.GetGuildRank(), bare.IsRescueBeaconActive()));
        Assert.True(bare.GetGuildName() == null);
        Assert.Equal("before", Text(bare.GetGuildTag));
        Assert.Equal([(0x00B78154u, 0x97F), (0x00B78154u, 0x993), (0x00B78154u, 0xA1E), (0x00B78154u, 0x989), (0x00B78154u, 0x97F)], _reports);
    }

    [Fact]
    public void WhetherAnythingOfTheGuildChanged()
    {
        var obj = Add(9, 1);
        var ship = Ship(obj);
        EnbAuxDataProperty*[] parts = [&ship->GuildName.Property, &ship->GuildRank.Property, &ship->GuildRankName.Property, &ship->SameGuildTagColor.Property, &ship->OtherGuildTagColor.Property];
        foreach (var part in parts) part->State = 1;
        Assert.False(obj.HasGuildChanged());
        foreach (var part in parts)
        {
            part->State = 2;
            Assert.True(obj.HasGuildChanged() && _client.HasOwnGuildChanged());
            part->State = 1;
        }
        Assert.False(_client.HasOwnGuildChanged() || Add(4, 0x26).HasGuildChanged());
        Assert.False(obj.IsRescueBeaconActive());
        ship->IsRescueBeaconActive.Value = 1;
        Assert.True(obj.IsRescueBeaconActive());
        Assert.Empty(_reports);
    }

    [Fact]
    public void AskingTakesNothingFromEitherHeap()
    {
        Add(9, 1);
        var obj = Add(3, 1);
        var ship = Ship(obj);
        Set(&ship->Owner, "A name that is longer than what a string keeps for the next text");
        Set(&ship->Title, "The Great", 2);
        Set(&ship->GuildName, "Traders");
        ship->GuildRank.Value = (EnbGuildRank)1;
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        var colour = Vector3.One;
        void Ask()
        {
            EnbHeapString text = default;
            text.Construct();
            obj.GetDisplayName(ref text);
            obj.GetPlainName(ref text);
            obj.TakeChangedDisplayName(ref text);
            obj.GetLevelText(ref text);
            obj.GetGuildTag(ref text);
            text.Destruct();
            _ = obj.GetGuildTagColour(ref colour) | obj.HasGuildChanged() | obj.IsInPvp() | obj.HasPvpChanged() | obj.CanBeTargeted();
            obj.FindAuxDataText("Name"u8);
        }
        for (int i = 0; i < 100; i++) Ask();
        long before = GC.GetAllocatedBytesForCurrentThread();
        uint blocks = heap->GetUsedBlocks();
        for (int i = 0; i < 1000; i++) Ask();
        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
        Assert.Equal(blocks, heap->GetUsedBlocks());
    }
}
