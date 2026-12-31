using System.Numerics;
using System.Text;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The colour of an object on the radar (radar_data.cpp) and what the radar asks of each object (radar_system_data_cache.cpp).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbRadarDataTests : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly IEnbFileFactory? _savedFiles = EnbClientGameObject.Files;
    private readonly EnbReadFiles _read = new();
    private readonly List<(uint Text, int Line)> _reports = [];
    private readonly EnbClientBase _client;
    private uint _now = 1500;

    public EnbRadarDataTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, format, argument) => _reports.Add((argument.Text == null ? argument.Address : format, line));
        EnbClientGameObject.Files = new EnbRawFileFactory(Path.Combine(Path.GetTempPath(), "enb-no-such-folder"));
        EnbLegoDefinition.Registry.Clear();
        EnbReadFiles.Legos = EnbRetailIniDocument.Parse("");
        EnbPlayerRelationship.Forget();
        EnbTimerOrigin.Reset(() => _now);
        EnbTimerOrigin.GetMilliseconds(); // the origin
        _now += 1500; // half way through the second second
        _client = new() { FrameTime = 1000, PlayerObjectId = 9 };
        _client.LocalPlayer.Initialize(9);
        Group->Object.Property.State = 1;
        for (int i = 0; i < 5; i++) Member(i)->GameID.Value = -1;
        // Each section with its number as the first of each colour; the second colour of a pair is 0.1 more, the kind of pair is the second number.
        var text = new StringBuilder();
        string[] names = ["Neutral", "Attacking", "Group", "PVPAttackable", "Player", "KOS", "Shun", "Friendly", "Adore"], pairs = ["Target", "Mouse", "NotTarget", "JumpStart"];
        for (int i = 0; i < names.Length; i++)
        {
            text.Append($"[{names[i]}]\r\n");
            for (int k = 0; k < 4; k++) text.Append($"{pairs[k]}1={i + 1},{k + 1},0\r\n{pairs[k]}2={i + 1},{k + 1},8\r\n");
        }
        EnbPlayerRelationship.LoadGutterColours(new EnbIniTestDocs.TextFiles(text.ToString()), "gutter_color.ini");
        Add(9, 1);
    }

    public void Dispose()
    {
        _client.Destroy();
        EnbAuxDataTrees.Delete(_client.LocalPlayer.Player);
        EnbAuxDataTrees.Delete(_client.LocalPlayer.PlayerVar);
        EnbPlayerRelationship.Forget();
        EnbTimerOrigin.Reset();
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
        _client.TakeObjectsChanged();
        _reports.Clear();
        return obj;
    }

    private static void Set(EnbAuxDataValue<byte>* value) => (value->Value, value->Property.State) = (1, 1);

    [Fact]
    public void ItsColourGoesToAndFroByWhatIsChosen()
    {
        var ship = Add(5, 0);
        Assert.Null(EnbRadarData.FindOrCreate(ship, false));
        var data = EnbRadarData.FindOrCreate(ship, true)!;
        Assert.True(_client.TakeObjectsChanged());
        Assert.Same(ship, data.GetGameObject());
        Assert.Same(data, EnbRadarData.FindOrCreate(ship, false));
        Assert.Same(data, EnbRadarData.FindOrCreate(ship, true));
        Assert.Equal((EnbRadarChoice.None, false, new Vector3(7f, 3f, 0f)), (data.Choice, data.IsInGroup, data.Colour)); // Shun, no target

        Vector3 At(uint time)
        {
            _now = 1500 + time;
            data.Refresh();
            return data.Colour;
        }

        Assert.Equal((new(7f, 3f, 8f), new(7f, 3f, 8f), new(7f, 3f, 0f), new(7f, 3f, 0f), new(7f, 3f, 8f)), (At(2000), At(3000), At(3001), At(3999), At(4000)));
        data.Choose(EnbRadarChoice.UnderMouse);
        Assert.Equal((new(7f, 2f, 8f), new(7f, 2f, 0f)), (At(5000), At(5001)));
        data.Choose(EnbRadarChoice.Target);
        Assert.Equal((new(7f, 1f, 8f), new(7f, 1f, 0f), new(7f, 1f, 8f)), (At(6000), At(6500), At(7000)));
        Assert.Equal((MathF.Abs(250 * 0.001f - 0.5f) * 2f * 8f, MathF.Abs(875 * 0.001f - 0.5f) * 2f * 8f), (At(7250).Z, At(6875).Z));
        Assert.Equal(EnbRadarChoice.Target, data.Choice);
        data.Choose(EnbRadarChoice.None);
        Set(&((EnbShipAuxData*)ship.AuxDataTree)->IsRescueBeaconActive);
        Assert.Equal((new(7f, 4f, 8f), new(7f, 4f, 0f)), (At(8000), At(9500)));
        Assert.False(_client.TakeObjectsChanged());
        Assert.Empty(_reports);
        EnbAllocations.None(100, data.Refresh);
    }

    [Fact]
    public void ItHearsOfTheReactionTheGroupAndPvp()
    {
        var ship = Add(5, 1);
        var other = Add(6, 1);
        var data = EnbRadarData.FindOrCreate(ship, true)!;
        Assert.Equal(5f, data.Colour.X);
        _client.TakeObjectsChanged();

        ship.SetRelationship(new() { IsAttacking = 1 });
        Assert.True(_client.TakeObjectsChanged());
        Assert.Equal(5f, data.Colour.X); // with the next frame
        data.Refresh();
        Assert.Equal(2f, data.Colour.X);
        other.SetRelationship(new() { IsAttacking = 1 });
        Assert.False(_client.TakeObjectsChanged());
        ship.SetRelationship(EnbObjectRelationship.Default);

        Member(2)->GameID.Value = 5;
        var e = new EnbClientGroupEvent();
        EnbSignalMap.Game.Emit(ship.Address, ship, ref e);
        data.Refresh();
        Assert.Equal((true, 3f), (data.IsInGroup, data.Colour.X));
        Assert.True(EnbRadarData.FindOrCreate(other, true)!.IsInGroup == false);
        Member(2)->GameID.Value = -1;
        EnbSignalMap.Game.Emit(ship.Address, ship, ref e);
        data.Refresh();
        Assert.Equal((false, 5f), (data.IsInGroup, data.Colour.X));

        // Whether PvP has changed is asked for in each frame: of the object, or of the player's ship.
        _client.TakeObjectsChanged();
        data.Refresh();
        Assert.False(_client.TakeObjectsChanged());
        Set(&((EnbShipAuxData*)ship.AuxDataTree)->IsInPVP);
        ((EnbShipAuxData*)ship.AuxDataTree)->IsInPVP.Property.State = 2;
        data.Refresh();
        Assert.True(_client.TakeObjectsChanged());
        Assert.Equal(5f, data.Colour.X);
        Set(&((EnbShipAuxData*)_client.GetPlayerObject()!.AuxDataTree)->IsInPVP);
        data.Refresh();
        Assert.Equal(4f, data.Colour.X);
        // Still in PvP, and nothing has changed: the colours stay.
        var theirs = &((EnbShipAuxData*)ship.AuxDataTree)->IsInPVP;
        var own = &((EnbShipAuxData*)_client.GetPlayerObject()!.AuxDataTree)->IsInPVP;
        theirs->Property.State = own->Property.State = 1;
        _client.TakeObjectsChanged();
        data.Refresh();
        Assert.Equal((false, 4f), (_client.TakeObjectsChanged(), data.Colour.X));
        // Out of it: anew once more.
        theirs->Property.State = 2;
        theirs->Value = 0;
        data.Refresh();
        Assert.Equal(5f, data.Colour.X);
        Assert.True(_client.TakeObjectsChanged());
        Assert.Empty(_reports);

        // The event of another: told, and nothing else.
        var change = new EnbRelationshipChangeEvent { Object = other };
        EnbSignalMap.Game.Emit(ship.Address, other, ref change);
        EnbSignalMap.Game.Emit(ship.Address, other, ref e);
        Assert.Equal([(0x00B9F0A4u, 0xDD), (0x00B9F0A4u, 0xE3)], _reports);
        Assert.False(_client.TakeObjectsChanged());
        _reports.Clear();
        Assert.False(_client.HasPvpChangedWith(null));
        Assert.Equal([(0x00B7EAFCu, 0x11C9)], _reports);
    }

    [Fact]
    public void ItGoesWithItsObject()
    {
        int bound = EnbRadarData.BoundCount;
        var ship = EnbClientGameObject.Create(_client, 0, 5);
        _reports.Clear();
        int slots = EnbSignalMap.Game.SlotCount(ship.Address);
        EnbRadarData.FindOrCreate(ship, true);
        Assert.Equal((slots + 2, bound + 1), (EnbSignalMap.Game.SlotCount(ship.Address), EnbRadarData.BoundCount));
        ship.Destroy();
        Assert.Equal((slots, bound), (EnbSignalMap.Game.SlotCount(ship.Address), EnbRadarData.BoundCount));
        Assert.False(EnbRadarData.Delete(ship.Address));
        Assert.All(_reports, report => Assert.Equal((0x00B9516Cu, 0x27B), report)); // the end of the ship itself, which has no model here
        _reports.Clear();

        // Without a client: told each time, blue, and no crash.
        var bare = new EnbClientGameObject { ObjectType = 0x19 };
        var data = EnbRadarData.FindOrCreate(bare, true)!;
        Assert.Equal([(0x00B76408u, 0xD1), (0x00B76408u, 0xC9)], _reports);
        data.Refresh();
        Assert.Equal((Vector3.Zero, 2), (data.Colour, _reports.Count));
        bare.SetRelationship(EnbObjectRelationship.Default);
        Assert.Equal(3, _reports.Count);
        Assert.True(EnbRadarData.Delete(bare.Address));
    }

    private sealed class Placed : EnbClientGameObject
    {
        public Vector3 At;
        public int Asked;
        public Placed() { }
        public Placed(EnbClientBase client, byte type, uint id) : base(client, type, id) { }
        public override Vector3 GetPosition()
        {
            Asked++;
            return At;
        }
    }

    [Fact]
    public void TheScannerSeesWhatIsNearEnough()
    {
        var player = new Placed { ObjectType = 1 };
        var hulk = new Placed { ObjectType = 0x19, Radius = 3f, At = new Vector3(0f, 0f, 60f) };
        var cache = new EnbRadarSystemDataCache { Player = player, Place = Vector3.Zero, Radius = 7f, ScannerRange = 40f };
        bool Sees(EnbClientGameObject? obj, bool asked = true)
        {
            cache.SetObject(obj);
            if (asked) Assert.True(cache.CanBeTargeted());
            return cache.IsInRange();
        }

        cache.SetObject(player);
        Assert.True(cache.IsPlayer);
        Assert.True(Sees(hulk)); // no navigation data
        Assert.False(cache.IsPlayer);
        Assert.Equal(0, hulk.Asked);
        var navigation = EnbNavigationData.FindOrCreate(hulk.Address, true);
        navigation->Signature = 10f;
        Assert.True(cache.FindNavigationData() == navigation);
        Assert.True(cache.IsInRange()); // known
        Assert.False(Sees(hulk)); // 60 is not nearer than 3 + 7 + 10 + 40
        Assert.False(cache.IsInRange());
        Assert.Equal(1, hulk.Asked);
        hulk.At = new Vector3(0f, 0f, 59.99f);
        Assert.True(Sees(hulk));
        hulk.At = new Vector3(40f, 40f, 40f);
        Assert.False(Sees(hulk));
        hulk.At = new Vector3(34f, 34f, 34f);
        Assert.True(Sees(hulk));
        cache.Place = new Vector3(-10f, 0f, 0f);
        Assert.False(Sees(hulk));
        hulk.At = new Vector3(float.NaN, 0f, 0f);
        Assert.False(Sees(hulk));
        navigation->Signature = float.NaN;
        Assert.True(Sees(hulk));
        navigation->Signature = float.MaxValue;
        Assert.True(Sees(hulk));
        navigation->Signature = 0f;
        Assert.False(Sees(hulk));
        navigation->Byte14 = 1;
        Assert.True(Sees(hulk));

        // A decoration has its own range, and the scanner does not matter.
        var decoration = new Placed(_client, 0x25, 77) { Radius = 3f, At = new Vector3(49.9f, 0f, 0f) };
        var tree = (EnbDecorationAuxData*)decoration.AuxDataTree;
        tree->AppearsInRadar.Value = 1;
        tree->RadarRange.Value = 50f;
        Assert.True(Sees(decoration));
        decoration.At.X = 50f;
        Assert.False(Sees(decoration)); // from -10
        tree->RadarRange.Value = float.MaxValue;
        Assert.True(Sees(decoration));
        tree->AppearsInRadar.Value = 0;
        Assert.True(cache.CanBeTargeted()); // known until the next object
        cache.SetObject(decoration);
        Assert.False(cache.CanBeTargeted());
        Assert.Empty(_reports);

        // Not asked whether it is a target, no object, no player.
        Assert.False(Sees(hulk, false));
        cache.SetObject(null);
        Assert.False(cache.IsPlayer);
        Assert.False(cache.CanBeTargeted());
        Assert.Null(cache.GetRadarData(true));
        Assert.Null(cache.GetStarMapData(true));
        Assert.True(cache.FindNavigationData() == null);
        Assert.Equal([(0x00B9F37Cu, 0xA5), (0x00B9E6E0u, 0x98), (0x00B9E6E0u, 0x5D), (0x00B9E6E0u, 0x6B), (0x00B9E6E0u, 0x74)], _reports);
        _reports.Clear();
        cache.Player = null;
        cache.SetObject(null);
        Assert.False(cache.IsPlayer); // no object is not the player that is not there
        Assert.False(Sees(hulk));
        Assert.Equal([(0x00B9F370u, 0xA7)], _reports);
        cache.Player = player;
        Assert.True(cache.IsInRange()); // asked again
        cache.SetObject(hulk);
        Assert.Null(cache.GetRadarData(false));
        Assert.Null(cache.GetStarMapData(false));
        decoration.Destroy();
        hulk.Destroy();
        player.Destroy();
    }
}
