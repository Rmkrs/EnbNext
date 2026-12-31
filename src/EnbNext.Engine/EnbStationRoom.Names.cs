using System.Numerics;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

// The names over the people and what stands of their guilds, and the floor under who walks.
public sealed unsafe partial class EnbStationRoom
{
    private const string Root = "ROOTTRANSFORM";       // 00B6F8DC

    /// <summary>How the names of the other players look: in the player's group and not.</summary>
    private static readonly Vector3 s_group = new(0.66f, 0f, 0.66f), s_others = new(0.33f, 0.33f, 0.99f);

    // 0063AC60 (raw), in its order: the player's own only when he wants to see it; then all of them follow the heads. A guild is looked up when its rank has changed.
    partial void StepNames()
    {
        if (PlayerCC is not { } player) return;
        bool shows = Options?.GetBoolean("Show_Self_Name"u8) == true && player.Person04 is { } own && !own.IsBodyHidden();       // 00B8B4FC
        player.Name0C?.SetHidden(!shows);
        player.Guild10?.SetHidden(!shows);
        if (shows)
        {
            PlaceNames(player);
            if (Client40!.GetPlayerObject() is { } ship) UpdateGuild(player, ship, (Client40 as EnbClientBase)?.GetOwnGuildName() != null, Vector3.Zero);
        }

        foreach (var occupant in People13C)
            if (occupant is not null) PlaceNames(occupant);

        Span<byte> name = stackalloc byte[EnbClientAvatarData.NameSize + 1];
        bool open = ViewB0.HasPanel;
        foreach (var pair in _othersD4)
        {
            var other = pair.Value;
            if (open)
            {
                if (other.Name0C is { Field440: 1 } fades) fades.RestartText(2);
                continue;
            }

            PlaceNames(other);
            if (other.Speaks20 > 0f && (other.Speaks20 -= FrameSeconds) < 0f)
            {
                other.Speaks20 = 0f;
                other.Name0C!.SetTextWidgetText(FirstName(other.Person04!.AvatarData, name), 0);        // +0x1CC of the person: only the first name comes back
                other.Name0C.SetBlinking(false);
            }

            bool inGroup = IsInGroup(pair.Key);
            if (other.Speaks20 <= 0f && other.Name0C is { } text) EnbStationOccupant.SetColour(text, inGroup ? s_group : s_others);
            if (Client40!.GetSClient() is EnbSClient sclient && sclient.FindClientObjectByObjectId(pair.Key) is { } theirs) UpdateGuild(other, theirs, theirs.GetGuildName() != null, inGroup ? s_group : s_others);
        }
    }

    private static void UpdateGuild(EnbStationOccupant occupant, EnbClientGameObject ship, bool hasOne, Vector3 colour)
    {
        if (occupant.Guild10 is null || ship.GetGuildRank() == occupant.Rank34) return;
        if (hasOne) occupant.TakeGuild(ship, colour);
        else
        {
            occupant.Tag24.Assign(0u, 0);
            occupant.Rank34 = -1;
        }

        occupant.Guild10.SetTextWidgetText(EnbStationOccupant.TextOf(in occupant.Tag24), 0);
    }

    // 00641EB0(occupant) (RET 4): one of the five of the player's group has this id.
    private bool IsInGroup(uint id)
    {
        if (Client40!.GetSClient() is not EnbSClient sclient || !sclient.IsInGroup()) return false;
        var group = sclient.FindGroup();
        if (group == null) return false;
        for (var member = group->Members.Begin; member < group->Members.End; member++)
            if ((uint)((EnbGroupMemberAuxData*)*member)->GameID.Value == id) return true;
        return false;
    }

    // Where a text stands on the picture for a place in the world; behind the camera it is far away. Its axes stay.
    private void Place(EnbInterfaceTextElementRenderObj text, Vector3 at)
    {
        var seen = EnbLooksPicture.Project(ViewB0.Camera6C!, at);
        text.ValidateTransform();
        var m = text.Transform;
        (m.M14, m.M24, m.M34) = seen.Z < 0f ? (seen.X * 640f, seen.Y * -480f, 0f) : (3000f, 3000f, 0f);         // 00AEF780, 00AF8420
        text.SetTransform(in m);
    }

    /// <summary>0063F490(occupant) (RET 4): his name 1.5 over his head and his guild 0.5: as large as he is near, twice at most; farther than fifty, or with a wall between, they fade. While a terminal is open there is no name.</summary>
    public void PlaceNames(EnbStationOccupant occupant)
    {
        if ((occupant.Person04 ?? occupant.Ambient08) is not { } person || occupant.Name0C is not { } name) return;
        if (ViewB0.HasTerminal)
        {
            name.SetHidden(true);
            return;
        }

        var root = person.GetBoneTransform(Root);
        float height = person.F234 + 1f;        // 0077D9F0
        var over = new Vector3(root.M14, root.M24, root.M34 + (height + 1.5f));         // 00AF8424
        Place(name, over);
        var guild = occupant.Guild10;
        if (guild is not null) Place(guild, new Vector3(root.M14, root.M24, root.M34 + (height + 0.5f)));

        var camera = ViewB0.Camera6C!;
        camera.ValidateTransform();
        var from = new Vector3(camera.Transform.M14, camera.Transform.M24, camera.Transform.M34);
        float x = over.X - from.X, y = over.Y - from.Y, z = over.Z - from.Z;
        float scale = 25f / MathF.Sqrt(z * z + y * y + x * x);        // 00AF841C
        if (scale > 2f) scale = 2f;
        name.SetTextScale(scale);
        guild?.SetTextScale(scale);
        if (IsWallBetween(from, over) || scale < 0.5f)
        {
            if (name.Field440 == 1) name.RestartText(2);
            if (guild is { Field440: 1 }) guild.RestartText(2);
            return;
        }

        name.SetHidden(false);
        if (name.Field440 == 2) name.RestartText(0);
        if (guild is null) return;
        guild.SetHidden(false);
        if (guild.Field440 == 2) guild.RestartText(0);
    }

    // 00640F50(person) (RET 4): from over his head a box of one goes fifty down: what of the room is a floor (type 4) carries him. What it is of (+0x23C) says how his steps sound.
    partial void PutOnFloor(EnbClientAvatarObject person)
    {
        float[] at = person.F330;
        var from = new Vector3(at[3], at[7], at[11] + (person.F234 + 1f));
        bool hit = IsInTheWay(from, new Vector3(0f, 0f, -50f), 0.5f, 4, out var result);
        if (hit)
        {
            at[3] = 0f * result.Fraction + from.X;
            at[7] = 0f * result.Fraction + from.Y;
            at[11] = -50f * result.Fraction + from.Z;
        }

        person.F23C = result.SurfaceType;
    }
}
