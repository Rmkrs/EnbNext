using System.Numerics;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>ClientGroupEvent (descriptor 00B9F188): who is in the player's group with an object has changed. What it carries, whether it is so now, is not read by its listener here; <see cref="EnbGroupWindow"/>
/// sends it.</summary>
public struct EnbClientGroupEvent;

/// <summary>What the mouse and the target choice make of an object on the radar (+8 of its data).</summary>
public enum EnbRadarChoice
{
    None = 0,
    UnderMouse = 1,
    Target = 2,
}

/// <summary>The colour an object has on the radar and the maps (radar_data.cpp 00B9F070, 0x7C bytes, vtable 00B06720 over the bound data 0079D0F0), bound to the object
/// (<see cref="EnbObjectDataMap{T}"/>, name of the type ".PAVRadarDataClass@@"). 007BB960 is reached by nothing.</summary>
public sealed class EnbRadarData
{
    private const uint File = 0x00B9F070, NoClient = 0x00B76408, OtherObject = 0x00B9F0A4;

    private static readonly EnbObjectDataMap<EnbRadarData> s_bound = new();

    /// <summary>How many objects have it.</summary>
    internal static int BoundCount => s_bound.Count;

    /// <summary>+4.</summary>
    private readonly EnbClientGameObject? _object04;

    /// <summary>+8.</summary>
    public EnbRadarChoice Choice { get; private set; }

    /// <summary>+0xC..+0x14: the colour now.</summary>
    public Vector3 Colour { get; private set; } = new(0f, 0.5f, 1f);

    /// <summary>+0x18..+0x74.</summary>
    private EnbGutterColours _colours18;

    /// <summary>For Next's own map: the first colour it has as a target.</summary>
    internal Vector3 TargetColour => _colours18.Target.First;

    /// <summary>+0x78: a ship of the player's group.</summary>
    public bool IsInGroup { get; private set; }

    /// <summary>007BB1D0(object) (raw): the colours of the object, and it listens on the map of the game (004F7EF0) for what the object is to the player and for the group. No object is asserted
    /// (00B9E6AC, line 0x49, behind the line 0x2A of what is below); no client is reported (lines 0xD1 and 0xC9).</summary>
    private EnbRadarData(EnbClientGameObject? obj)
    {
        _object04 = obj;
        if (obj is null)
        {
            EnbRetailReport.ReportAssertionFailure(0x00B9E6AC, 0x00B9E6B0, 0x2A);
            EnbRetailReport.ReportAssertionFailure(0x00B9E6AC, File, 0x49);
        }
        TakeColours();
        uint key = obj?.Address ?? 0;
        EnbSignalMap.Game.Connect<EnbRelationshipChangeEvent>(key, this, OnRelationship);
        EnbSignalMap.Game.Connect<EnbClientGroupEvent>(key, this, OnGroup);
        TakeGroup();
        Refresh();
    }

    /// <summary>0079D6D0 over 0079E300 (object, create): the data of the object; without any, null, or with <paramref name="create"/> new data bound to it.</summary>
    public static EnbRadarData? FindOrCreate(EnbClientGameObject obj, bool create)
    {
        if (s_bound.Find(obj.Address) is { } found) return found;
        if (!create) return null;
        var data = new EnbRadarData(obj);
        s_bound.Bind(obj.Address, data);
        return data;
    }

    /// <summary>0079F860, the first part of 0079D390, over 007BB420 and 007BB450: taken out, and it listens no more. Whether there was any.</summary>
    public static bool Delete(uint obj)
    {
        if (s_bound.Take(obj) is not { } data) return false;
        EnbSignalMap.Game.Disconnect<EnbRelationshipChangeEvent>(obj, data, OnRelationship);
        EnbSignalMap.Game.Disconnect<EnbClientGroupEvent>(obj, data, OnGroup);
        return true;
    }

    /// <summary>vt+0, 0079D130.</summary>
    public EnbClientGameObject? GetGameObject() => _object04;

    // 0079D1E0: the sclient of the object.
    private EnbClientBase? Client => _object04?.Client as EnbClientBase;

    // 007BB9F0 in line, five times: the colours of the object, and the star map has to look anew.
    private void TakeColours()
    {
        if (Client is not { } client)
        {
            EnbRetailReport.ReportFailIfTriggered(NoClient, File, 0xD1);
            return;
        }
        _colours18 = EnbPlayerRelationship.GetGutterColours(client, _object04!);
        client.MarkObjectsChanged();
    }

    // 007BB910
    private void TakeGroup()
    {
        if (Client is not { } client)
        {
            EnbRetailReport.ReportFailIfTriggered(NoClient, File, 0xC9);
            return;
        }
        IsInGroup = EnbPlayerRelationship.IsInLocalGroup(client, _object04!);
    }

    /// <summary>007BBA90(event, object) (RET 8; raw): the colours anew. The event of another object is reported (00B9F0A4, line 0xDD) and does nothing.</summary>
    private static void OnRelationship(object target, ref EnbRelationshipChangeEvent e, nuint key, object? sender)
    {
        var data = (EnbRadarData)target;
        if (sender != data._object04)
        {
            EnbRetailReport.ReportFailIfTriggered(OtherObject, File, 0xDD);
            return;
        }
        data.TakeColours();
    }

    /// <summary>007BBC00(event, object) (RET 8): the colours and whether it is in the group. Of another object: reported (line 0xE3).</summary>
    private static void OnGroup(object target, ref EnbClientGroupEvent e, nuint key, object? sender)
    {
        var data = (EnbRadarData)target;
        if (sender != data._object04)
        {
            EnbRetailReport.ReportFailIfTriggered(OtherObject, File, 0xE3);
            return;
        }
        data.TakeColours();
        data.TakeGroup();
    }

    /// <summary>007BB8C0(choice) (RET 4; raw): its data of the gutter is told of a change, when it has any.</summary>
    public void Choose(EnbRadarChoice choice)
    {
        if (Choice == choice) return;
        if (_object04 is { } obj) EnbGutterData.FindOrCreate(obj, false)?.SetChoice(choice);
        Choice = choice;
    }

    /// <summary>RadarObjectRenderDataRefresh 007BB570 (raw), once a frame: the colours anew when the player or the object came into PvP or out of it (0074D8B0). Then the target goes to and fro between its two
    /// colours within a second; what is under the mouse, a ship that calls for help and any other have the first of theirs in every second second and the second in the others.</summary>
    public void Refresh()
    {
        if (_object04 is { } obj && Client is { } client && client.HasPvpChangedWith(obj)) TakeColours();
        Colour = ColourOf(in _colours18, Choice);
    }

    /// <summary>For Next's own labels: the colour of its label. <paramref name="stays"/>: the label stays at its place under the mouse, so the mouse changes nothing. <paramref name="breathes"/>: it attacks the player, but the
    /// label has the colour it would have anyway, and becomes lighter and darker, up to 40% of the way to white.</summary>
    internal Vector3 LabelColour(bool stays, bool breathes)
    {
        var choice = stays && Choice == EnbRadarChoice.UnderMouse ? EnbRadarChoice.None : Choice;
        if (!breathes || Client is not { } client) return choice == Choice ? Colour : ColourOf(in _colours18, choice);
        var colour = ColourOf(in EnbPlayerRelationship.GetPeacefulColours(client, _object04!, true), choice);
        return colour + (Vector3.One - colour) * (.4f * EnbNextLabels.BreathAt(EnbTimerOrigin.GetMilliseconds()));
    }

    private Vector3 ColourOf(in EnbGutterColours colours, EnbRadarChoice choice)
    {
        uint time = EnbTimerOrigin.GetMilliseconds();
        EnbGutterColourPair pair;
        switch (choice)
        {
            case EnbRadarChoice.Target:
                pair = colours.Target;
                float part = MathF.Abs((float)(time % 1000 * 0.001f) - 0.5f);
                part += part;
                return new Vector3(
                    (float)((float)(pair.Second.X - pair.First.X) * part) + pair.First.X,
                    (float)((float)(pair.Second.Y - pair.First.Y) * part) + pair.First.Y,
                    (float)((float)(pair.Second.Z - pair.First.Z) * part) + pair.First.Z);
            case EnbRadarChoice.UnderMouse:
                pair = colours.Mouse;
                break;
            default:
                pair = _object04 is { } ship && ship.IsRescueBeaconActive() ? colours.JumpStart : colours.NotTarget;
                break;
        }
        return time % 2000 > 1000 ? pair.First : pair.Second;
    }
}

/// <summary>What the radar and the maps ask of one object after the other, each only once (radar_system_data_cache.cpp 00B9F32C, 0x34 bytes, a local of who asks). The caller sets the player and
/// from where the radar looks, then each object. 007BE210, 007BE260, 007BE2B0, 007BE300, 007BE520 and 007BE560 are reached by nothing.</summary>
public unsafe struct EnbRadarSystemDataCache
{
    private const uint NoObject = 0x00B9E6E0, File = 0x00B9F32C;

    /// <summary>00B068F4: an object of this range is seen from everywhere.</summary>
    private const float Everywhere = float.MaxValue;

    /// <summary>+0: the player.</summary>
    public EnbClientGameObject? Player;
    /// <summary>+4 and +0x10: the place and the radius of the one who looks.</summary>
    public Vector3 Place;
    public float Radius;
    /// <summary>+0x18: how far the scanner reaches.</summary>
    public float ScannerRange;

    /// <summary>+0x1C.</summary>
    public EnbClientGameObject? Object { get; private set; }
    /// <summary>+0x14: the object is the player.</summary>
    public bool IsPlayer { get; private set; }

    // +0x30..+0x33: the two answers and whether they are known.
    private bool _canBeTargeted30, _isTargetKnown31, _isInRange32, _isRangeKnown33;

    /// <summary>RadarObjectContextSetClientGameObject 007BE080(object) (RET 4; raw): nothing is known of it yet.</summary>
    public void SetObject(EnbClientGameObject? obj)
    {
        Object = obj;
        IsPlayer = obj is not null && obj == Player;
        _canBeTargeted30 = _isTargetKnown31 = _isInRange32 = _isRangeKnown33 = false;
    }

    private readonly bool HasObject(int line)
    {
        if (Object is not null) return true;
        EnbRetailReport.ReportFailIfTriggered(NoObject, File, line);
        return false;
    }

    /// <summary>007BE0D0(create) (RET 4; raw): the colour of the object. No object: reported (line 0x5D). Retail has a field for it (+0x20) and never fills it.</summary>
    public readonly EnbRadarData? GetRadarData(bool create) => HasObject(0x5D) ? EnbRadarData.FindOrCreate(Object!, create) : null;

    /// <summary>007BE120(create) (RET 4): its data of the gutter (line 0x64).</summary>
    public readonly EnbGutterData? GetGutterData(bool create) => HasObject(0x64) ? EnbGutterData.FindOrCreate(Object!, create) : null;

    /// <summary>007BE170(create) (RET 4): its data of the star map (line 0x6B).</summary>
    public readonly EnbStarMapObjectPresentation? GetStarMapData(bool create) => HasObject(0x6B) ? EnbStarMapObjectPresentation.FindOrCreate(Object!, create) : null;

    /// <summary>007BE1C0: its navigation data, or null (line 0x74).</summary>
    public readonly EnbNavigationData* FindNavigationData() => HasObject(0x74) ? EnbNavigationData.FindOrCreate(Object!.Address, false) : null;

    /// <summary>007BE350: whether it can be a target at all (<see cref="EnbClientGameObject.CanBeTargeted"/>). No object: reported (line 0x98), and asked again the next time.</summary>
    public bool CanBeTargeted()
    {
        if (_isTargetKnown31) return _canBeTargeted30;
        if (!HasObject(0x98)) return false;
        _canBeTargeted30 = Object!.CanBeTargeted();
        _isTargetKnown31 = true;
        return _canBeTargeted30;
    }

    /// <summary>007BE3A0 (raw): the scanner sees it: a decoration within its own "RadarRange", anything else within its signature and the scanner's range; always one without navigation data, one
    /// that is marked so (+0x14), and one of the greatest range, also one whose range is no number. It must be known to be a target (00B9F37C, line 0xA5), and there must be an object (0xA6) and
    /// a player (00B9F370, 0xA7).</summary>
    public bool IsInRange()
    {
        if (_isRangeKnown33) return _isInRange32;
        if (!_canBeTargeted30)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9F37C, File, 0xA5);
            return false;
        }
        if (!HasObject(0xA6)) return false;
        if (Player is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9F370, File, 0xA7);
            return false;
        }
        var obj = Object!;
        float range = Everywhere;
        if (obj.ObjectType == 0x25 && obj.AuxDataTree != null) range = ((EnbDecorationAuxData*)obj.AuxDataTree)->RadarRange.Value;
        else
        {
            var navigation = EnbNavigationData.FindOrCreate(obj.Address, false);
            if (navigation != null && navigation->Byte14 == 0) range = navigation->Signature + ScannerRange;
        }
        _isInRange32 = range == Everywhere || float.IsNaN(range) || EnbClientDistance.IsWithin(Place, Radius, obj.GetPosition(), obj.GetDistanceRadius(), range);
        _isRangeKnown33 = true;
        return _isInRange32;
    }
}
