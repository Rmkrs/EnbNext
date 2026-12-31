using System.Numerics;
using System.Text;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What a room of a station is for who walks by himself (<see cref="EnbNextStationWalk"/>) and for the station map: its solid parts and floors, how high one walks there, what has a name, and its doors.</summary>
internal sealed record EnbNextRoomShape(int Room, List<(Vector3 A, Vector3 B, Vector3 C, bool Physical)> Surfaces, float Level, List<EnbStationMapMark> Marks, List<(uint To, Vector2 At, Vector2 First, Vector2 Second)> Doors);

// Not in the original client: a room as a shape, without going into it.
public sealed unsafe partial class EnbStationRoom
{
    /// <summary>The room behind a door, as the view counts them; -1: a wall.</summary>
    internal static int RoomBehind(EnbStationView view, int room, int door)
    {
        int way = room * MaxPlaces + door;
        return s_behind[way] < 0 || view.Info1B4 == null || view.Info1B4->FindRoom((uint)s_behind[way]) == null ? -1 : s_from[way];
    }

    /// <summary>Where he goes through to that room (<see cref="StepDoors"/>); null: no door leads there.</summary>
    internal Vector3? FindWayTo(int room)
    {
        for (int i = 0; i < MaxPlaces; i++)
        {
            if (RoomBehind(ViewB0, RoomAC, i) != room || s_ways[RoomAC * MaxPlaces + i] is not { Length: > 0 } bone) continue;
            var m = Mesh84.Model1C!.GetBoneTransform(bone);
            return new(m.M14, m.M24, m.M34);
        }

        return null;
    }

    /// <summary>He is near enough for a click, as <see cref="StepNearness"/> has it: of somebody, of a terminal.</summary>
    internal bool IsInReach(EnbRenderObjClass what, bool terminal) => PlayerCC?.Person04 is { } person && IsNear(person, what, terminal ? 5f : 6f);

    /// <summary>The model of the room with all that <see cref="Load"/> hangs into it and that stands in the way, made for this alone and let go again: nobody is in it, nothing is drawn, and its doors are shut. Null: there is no such model.</summary>
    internal static EnbNextRoomShape? ReadShape(EnbStationView view, int room)
    {
        if (view.Info1B4 == null || Make(view.GetModelName(room)) is not { } model) return null;
        try
        {
            int whose = view.Info1B4->Field18;
            string letter = LetterOf(whose);
            var info = view.Info1B4->FindRoom(room switch { 2 => 3u, 3 => 2u, _ => (uint)room });
            var extra = Make($"{letter}extra_{s_names[room]}{Ending(info)}");
            if (extra is not null) model.AddSubObject(extra);
            var marks = new List<EnbStationMapMark>();
            var doors = new List<(uint, Vector2, Vector2, Vector2)>();

            bool onWall = room == 0 && extra is not null;
            var on = onWall ? extra! : model;
            for (int i = 0; i < MaxPlaces; i++)
            {
                string bone = onWall ? $"wallterm{i:00}" : $"terminal{i:00}";
                var place = info == null || on.GetBoneIndex(bone) == 0 ? null : info->FindPlace((uint)i);
                if (place == null) continue;
                HangForShape(letter + (onWall ? "_wall_term" : "_monitor"), on, bone);
                if (EnbStationNames.Terminal((uint)place->Kind04) is { } name) marks.Add(new($"terminal/{room}/{i}", name, EnbStationRosterKind.Terminal, Flat(on.GetBoneTransform(bone))));
            }

            for (int i = 0; i < MaxPeople; i++)
            {
                string bone = $"avatar{i:00}";
                var who = info == null ? null : info->FindPerson((uint)i);
                if (who == null || who->Field1C != 0 || model.GetBoneIndex(bone) == 0) continue;
                if (who->Booth >= 0) HangForShape(s_booths[who->Booth], model, bone);
                string name = NameOf(who);
                if (!string.IsNullOrWhiteSpace(name)) marks.Add(new($"npc/{room}/{i}", name, who->Booth >= 0 ? EnbStationRosterKind.Vendor : EnbStationRosterKind.Character, Flat(model.GetBoneTransform(bone))));
            }

            float level = 0f;
            int count = 0;
            for (int i = 0; i < MaxPlaces; i++)
            {
                if (GetDoor(room, i).Bone is not { } bone || model.GetBoneIndex(bone) == 0) continue;
                int to = RoomBehind(view, room, i);
                HangForShape(to >= 0 ? letter + "bar06" : room == 0 ? HangarOf(whose) + s_walls[0] : $"{letter}bar{s_walls[room]}", model, bone);
                var at = model.GetBoneTransform(bone);
                level += at.M34;
                count++;
                if (to < 0) continue;
                marks.Add(new($"door/{room}/{to}", "To " + EnbStationNames.Room((uint)to), EnbStationRosterKind.Door, Flat(at)));
                doors.Add(((uint)to, Flat(at), new(at.M11, at.M21), new(at.M12, at.M22)));
            }

            if (Has(info, 2)) HangForShape(letter + "bar05", model, "bar");
            for (int i = 0; Has(info, 3) && $"table{i:00}" is var table && model.GetBoneIndex(table) != 0; i++) HangForShape(letter + "bar07", model, table);

            var surfaces = new List<(Vector3, Vector3, Vector3, bool)>();
            Collect(model, surfaces);
            extra?.ReleaseRef();
            return new(room, surfaces, count == 0 ? 0f : level / count, marks, doors);
        }
        finally { model.ReleaseRef(); }
    }

    // Some have no text of their own: then it is the name of the person.
    internal static string NameOf(EnbStationPerson* who)
    {
        string name = Encoding.Latin1.GetString(who->Name08.Span);
        if (!string.IsNullOrWhiteSpace(name)) return name;
        byte* text = stackalloc byte[2 * EnbClientAvatarData.NameSize + 2];
        int length = EnbClientAvatarData.FullName(EnbClientAvatarData.From(&who->Looks20), text);
        return Encoding.Latin1.GetString(text, length);
    }

    private static Vector2 Flat(in EnbMatrix3D m) => new(m.M14, m.M24);

    // The model has it alone.
    private static void HangForShape(string name, EnbRenderObjClass on, string bone) => Hang(name, on, bone, false)?.ReleaseRef();

    /// <summary>Every triangle that a step (type 2) or a fall (4) is asked against, of the parts that <see cref="EnbRenderObjClass.CastOBBox"/> asks.</summary>
    internal static void Collect(EnbRenderObjClass obj, List<(Vector3 A, Vector3 B, Vector3 C, bool Physical)> into)
    {
        obj.ValidateTransform();
        switch (obj)
        {
            case EnbMeshClass mesh:
                int type = mesh.GetCollisionType();
                if ((type & 6) == 0 || mesh.Model is not { } geometry) return;
                var m = mesh.Transform;
                for (int i = 0; i < geometry.PolygonCount * 3; i += 3) into.Add((Corner(geometry, in m, i), Corner(geometry, in m, i + 1), Corner(geometry, in m, i + 2), (type & 2) != 0));
                break;
            case EnbHLodClass lod:
                if ((lod.Bits & EnbRenderObjBits.SubObjectTransformsDirty) != 0) lod.UpdateSubObjectTransforms();
                foreach (var part in lod.Levels[lod.LodCount - 1].SubObjects) Collect(part.RenderObj, into);
                foreach (var part in lod.AdditionalModels.SubObjects) Collect(part.RenderObj, into);
                break;
            default:
                for (int i = 0; i < obj.GetNumSubObjects(); i++)
                {
                    if (obj.GetSubObject(i) is not { } part) continue;
                    Collect(part, into);
                    part.ReleaseRef();
                }

                break;
        }
    }

    private static Vector3 Corner(EnbMeshModelClass geometry, in EnbMatrix3D m, int index)
    {
        var p = geometry.Positions[geometry.PolygonIndices[index]];
        return new(m.M11 * p.X + m.M12 * p.Y + m.M13 * p.Z + m.M14, m.M21 * p.X + m.M22 * p.Y + m.M23 * p.Z + m.M24, m.M31 * p.X + m.M32 * p.Y + m.M33 * p.Z + m.M34);
    }
}
