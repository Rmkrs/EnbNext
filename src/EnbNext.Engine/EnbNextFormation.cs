using EnbNext.Net7.Retail;
using EnbNext.RetailMath;

namespace EnbNext.Engine;

public unsafe partial class EnbSClient
{
    /// <summary>Not in the original client: how often the server has offered this client a formation.</summary>
    public int FormationOffers { get; private set; }
    // The name that was taken from the line; while it stands there the server has not sent one itself.
    private nint _nameOfTheLine;
    /// <summary>The name in the player's data is the one of the server's line, and not one that it sent with the group.</summary>
    public bool IsFormationNamedByTheLine => _nameOfTheLine != 0 && FindGroup() is var group && group != null && (nint)group->FormationName.Value == _nameOfTheLine;

    // "Block formation initiated." to everybody in the group but the leader. The name ("FormationName") comes behind it, but not always: after a change of the sector the player's data are empty (LeaveSector), and the server does not tell again what it takes
    // for known. Then "Form up" stayed grey (on a planet). The line says the name too.
    private void HearFormation(ReadOnlySpan<byte> text)
    {
        text = text.TrimEnd((byte)0);
        if (!text.EndsWith(" formation initiated."u8)) return;
        var kind = text[..^" formation initiated."u8.Length];
        if (!(kind.SequenceEqual("Block"u8) || kind.SequenceEqual("Pipe"u8) || kind.SequenceEqual("Slot Back"u8) || kind.SequenceEqual("Slot"u8)) || !IsInGroup() || IsGroupLeader()) return;
        FormationOffers++;
        var name = &FindGroup()->FormationName;
        if (EnbGadget.TextOf(name->Value).Length != 0) return;
        Span<byte> copy = stackalloc byte[kind.Length + 1];
        kind.CopyTo(copy);
        copy[^1] = 0;
        EnbRuntimeHeap.Free(name->Value);
        fixed (byte* start = copy) name->Value = EnbRuntimeHeap.StrDup(start);
        name->Property.State = 2;
        _nameOfTheLine = (nint)name->Value;
    }
}

/// <summary>What Next does for a formation by itself (Next's own), on the ported client: a member joins it, a leader makes his after the launch and offers it again when somebody came later, and one that the server left out is mended. Each is a
/// request the player could make in the window of the group. Once a frame, behind <see cref="EnbNextRoutes.Step"/>.</summary>
public sealed unsafe class EnbNextFormation(EnbSClient client)
{
    // What the window of the group asks for (005A21F0): the three formations, to join, to end it.
    internal const int Slot = 4, Block = 5, Pipe = 6, Join = 7, Break = 9;

    /// <summary>So long a member may be out of its place before it is mended, between two mendings, and for one step of it (milliseconds).</summary>
    public const uint Grace = 6000, Interval = 20000, StepTime = 5000;

    private byte[] _name = [];
    private bool _launched, _refreshes;
    // The offer to a member: open until he flies in the formation or the leader has ended it.
    private bool _open, _hasAsked, _warped;
    private uint _askedAt;
    private int _offers;
    private int _again, _step, _type;
    private uint _since, _at;
    private bool _isOut, _hasMended;

    /// <summary>The player's option: he joins a formation that his leader makes.</summary>
    public bool JoinsByItself { get; set; }
    /// <summary>The leader is another client of the player's own, and his ship warps.</summary>
    public Func<bool>? LeaderWarps { get; set; }
    /// <summary>False: the ship must not be mended now, because the autopilot is about to fly on.</summary>
    public Func<bool>? MayMend { get; set; }
    /// <summary>The time of the last question to join; null: none yet.</summary>
    public uint? AskedToJoin => _hasAsked ? _askedAt : null;

    /// <summary>There is a formation to join: the server has said so, with the same name as before too, or this one has come into the sector of the leader who flies in one.</summary>
    public void Offered() => (_open, _hasAsked, _warped) = (true, false, false);
    /// <summary>The same when nobody has offered it yet.</summary>
    public void OfferedLate()
    {
        if (!_open) Offered();
    }
    /// <summary>He has ended it.</summary>
    public void Withdrawn() => _open = false;

    /// <summary>What a leader makes after the launch: 0 none, 1 pipe, 2 slot, 3 block.</summary>
    public int AfterLaunch { get; set; }
    /// <summary>One of his other clients in the group is still in the station: the server offers a formation only to those in space.</summary>
    public bool MembersAreDocked { get; set; }
    /// <summary>True: one of his other clients says it flies in the formation, and here its ship does not. Null: he has none.</summary>
    public Func<bool>? IsOneLeftOut { get; set; }

    /// <summary>Somebody came into space later: the leader offers his formation again.</summary>
    public void OfferAgain() => _refreshes = true;

    /// <summary>The autopilot waits for this.</summary>
    public bool IsMending => _step != 0 || _isOut && client.FrameTime - _since >= Grace && HasRested;

    private bool HasRested => !_hasMended || client.FrameTime - _at >= Interval;

    /// <summary>The ship whose place this one keeps, as the server said last (0x41); null: it flies by itself.</summary>
    public static uint? LeaderOf(EnbClientGameObject ship)
    {
        var state = ship.PositionState;
        if (state == null || state->Vt->KeepsPrevious(state) || state->Vt->Kind(state) is not (3 or 4 or 5 or 8 or 0xB)) return null;
        var node = ((EnbOwnedPositionState*)state)->State;
        while (node != null)
        {
            if (node->Vt == EnbParentRelativeSpatialState.Table) return ((EnbParentRelativeSpatialState*)node)->ParentObjectId;
            if (node->Vt == EnbSpatialTransition.Table || node->Vt == EnbFixedSpatialTransition.Table) node = ((EnbSpatialTransition*)node)->End;
            else if (node->Vt == EnbCubicSpatialTransition.Table) node = ((EnbCubicSpatialTransition*)node)->End;
            else break;
        }
        return null;
    }

    public void Ask(int what) => ((IEnbInterfaceClient)client).SendGroupRequest(0, what);

    public void Step()
    {
        var group = client.FindGroup();
        bool isIn = client.IsInGroup(), leads = client.IsGroupLeader(), docked = client.IsInAvatarPresentation, inSpace = !docked && !client.IsLoading;
        int formation = group == null ? 0 : (int)group->Formation.Value;
        var name = group == null ? default : EnbGadget.TextOf(group->FormationName.Value);

        bool join = Joins(isIn && !leads, name, formation, inSpace);
        int make = 0;
        if (docked) _launched = true;
        else if (_launched && inSpace && group != null && !(leads && isIn && formation == 0 && AfterLaunch != 0 && MembersAreDocked))
        {
            _launched = false;
            if (isIn && formation == 0)
            {
                if (leads) make = AfterLaunch switch { 1 => Pipe, 2 => Slot, 3 => Block, _ => 0 };
                else join |= JoinsByItself && name.Length != 0;
            }
        }
        int again = Again(isIn && leads && AfterLaunch != 0, formation, inSpace);
        if (join) Ask(Join);
        if (make != 0) Ask(make);
        if (again != 0) Ask(again);
        Mend(isIn && leads, formation);
    }

    // One that was named in a station waits for the launch.
    private bool Joins(bool follows, ReadOnlySpan<byte> name, int formation, bool inSpace)
    {
        if (!follows) name = default;
        if (!name.SequenceEqual(_name))
        {
            (_open, _hasAsked) = (name.Length != 0, false);
            _name = name.ToArray();
        }
        if (_offers != client.FormationOffers)
        {
            _offers = client.FormationOffers;
            Offered();
        }
        if (!follows || !JoinsByItself || formation != 0) _open = false;
        return _open && inSpace && IsTimeToAsk();
    }

    // At once when the offer comes. A ship that warps cannot join, nor can anybody while the leader warps: then once when that warp has ended.
    private bool IsTimeToAsk()
    {
        if (IsWarping(client.GetPlayerObject()) || LeaderWarps?.Invoke() == true)
        {
            _warped = true;
            return false;
        }
        if (_hasAsked && !_warped) return false;
        (_hasAsked, _askedAt, _warped) = (true, client.FrameTime, false);
        return true;
    }

    /// <summary>The ship warps or gets ready for it.</summary>
    public static bool IsWarping(EnbClientGameObject? ship)
    {
        if (ship is null || !ship.IsShip() || ship.AuxDataTree == null) return false;
        var data = (EnbShipAuxData*)ship.AuxDataTree;
        return data->PrivateWarpState.Property.State != 0 && data->PrivateWarpState.Value is 1 or 2;
    }

    // As a player would do it: he ends it, and when the server says that it has ended he makes the same again.
    private int Again(bool can, int formation, bool inSpace)
    {
        if (!can)
        {
            (_refreshes, _again) = (false, 0);
            return 0;
        }
        if (!inSpace) return 0;
        if (_again != 0)
        {
            if (formation != 0) return 0;
            int make = _again;
            _again = 0;
            return make;
        }
        if (!_refreshes) return 0;
        _refreshes = false;
        if (formation is not (Slot or Block or Pipe)) return 0;
        _again = formation;
        return Break;
    }

    // After a change of the sector the server can leave out the place (0x41) of somebody who flies in the formation. Another formation and back: then it tells the places of all.
    private void Mend(bool leads, int formation)
    {
        if (!leads || IsOneLeftOut is not { } isOneLeftOut || _step == 0 && MayMend?.Invoke() == false)
        {
            (_isOut, _step) = (false, 0);
            return;
        }
        uint now = client.FrameTime;
        if (_step == 1)
        {
            if (formation is Slot or Block or Pipe && formation != _type)
            {
                if (!CanChange()) return;
                Ask(_type);
                (_step, _at) = (2, now);
            }
            else if (now - _at > StepTime) (_step, _at) = (0, now); // refused
            return;
        }
        if (_step == 2)
        {
            if (formation == _type || formation is not (Slot or Block or Pipe)) (_step, _isOut) = (0, false);
            else if (now - _at > StepTime && CanChange())
            {
                Ask(_type);
                _at = now;
            }
            return;
        }
        if (formation is not (Slot or Block or Pipe) || client.IsLoading || client.IsInAvatarPresentation || !isOneLeftOut())
        {
            _isOut = false;
            return;
        }
        if (!_isOut)
        {
            (_isOut, _since) = (true, now);
            return;
        }
        if (now - _since < Grace || !HasRested || !CanChange()) return;
        _type = formation;
        Ask(formation == Pipe ? Slot : Pipe);
        (_step, _at, _hasMended) = (1, now, true);
    }

    // Not while the ship warps or gets ready for it.
    private bool CanChange()
    {
        if (client.IsLoading || client.IsInAvatarPresentation || client.Mode != 0 || client.GetPlayerObject() is not { } ship || !ship.IsShip()) return false;
        var data = (EnbShipAuxData*)ship.AuxDataTree;
        return !(data->PrivateWarpState.Property.State != 0 && data->PrivateWarpState.Value is 1 or 2) && !(data->IsIncapacitated.Property.State != 0 && data->IsIncapacitated.Value != 0);
    }
}
