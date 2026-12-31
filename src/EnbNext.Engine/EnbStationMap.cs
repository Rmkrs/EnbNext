using System.Collections.Immutable;
using System.Numerics;
using EnbNext.Assets;
using EnbNext.Presentation;

namespace EnbNext.Engine;

/// <summary>A labelled place in a room: a terminal, vendor or character (keyed as in Local) or a door.</summary>
internal readonly record struct EnbStationMapMark(string Key, string Name, EnbStationRosterKind Kind, Vector2 At);

/// <summary>A door of a room: where it stands, the way out through it, and how far its hall reaches beyond it.</summary>
internal readonly record struct EnbStationMapDoor(uint To, Vector2 At, Vector2 Out, float Reach);

/// <summary>One room for the station map and the click-to-walk: its walking grid (the same floor cells), places and doors.</summary>
internal sealed record EnbStationMapRoom(uint Room, EnbStationNavigation Navigation, ImmutableArray<EnbStationMapMark> Marks, ImmutableArray<EnbStationMapDoor> Doors);

/// <summary>Where a room lies on the whole-station map: rotated by (Cos, Sin), then moved by Offset; its name at LabelAt.</summary>
internal readonly record struct EnbStationMapPlacement(EnbStationMapRoom Room, float Cos, float Sin, Vector2 Offset, Vector2 LabelAt)
{
    public Vector2 ToMap(Vector2 local) => new(local.X * Cos - local.Y * Sin + Offset.X, local.X * Sin + local.Y * Cos + Offset.Y);
    public Vector2 ToRoom(Vector2 map) { var p = map - Offset; return new(p.X * Cos + p.Y * Sin, -p.X * Sin + p.Y * Cos); }
}

/// <summary>The whole station as one picture (north up: Min at the bottom left, one pixel per <see cref="PixelSize"/> units).</summary>
internal sealed record EnbStationMap(EnbTextureImage Floor, Vector2 Min, float PixelSize, ImmutableArray<EnbStationMapPlacement> Rooms)
{
    public Vector2 Max => Min + new Vector2(Floor.Width, Floor.Height) * PixelSize;
}

/// <summary>What of the station map is worked out alone from the grids of the rooms (<see cref="EnbNextStationWalk"/> draws with it).</summary>
internal static class EnbStationMaps
{
    /// <summary>A door whose own two axes on the floor are given.</summary>
    internal static EnbStationMapDoor FindWayOut(EnbStationNavigation grid, uint to, Vector2 at, Vector2 first, Vector2 second)
    {
        // The way out: the door's own axis that points away from the floor around it.
        Vector2 near = Vector2.Zero; int count = 0;
        for (int y = 0; y < grid.Height; y++)
            for (int x = 0; x < grid.Width; x++)
                if (!float.IsNaN(grid.FloorAt(x, y)) && Vector2.DistanceSquared(grid.CellCenter(x, y), at) < 25 * 25) { near += grid.CellCenter(x, y); count++; }
        var away = count > 0 ? at - near / count : Vector2.UnitX;
        var axes = new[] { first, second };
        var axis = axes.Where(a => a.LengthSquared() > 1e-6f).Select(Vector2.Normalize).DefaultIfEmpty(Vector2.UnitX)
            .MaxBy(a => MathF.Abs(Vector2.Dot(a, away)));
        var outward = Vector2.Dot(axis, away) >= 0 ? axis : -axis;
        // How far the hall beyond the door reaches.
        float reach = 0;
        for (int y = 0; y < grid.Height; y++)
            for (int x = 0; x < grid.Width; x++)
            {
                if (float.IsNaN(grid.FloorAt(x, y))) continue;
                var d = grid.CellCenter(x, y) - at;
                float along = Vector2.Dot(d, outward), across = MathF.Abs(d.X * outward.Y - d.Y * outward.X);
                if (across < 6) reach = MathF.Max(reach, along);
            }
        return new(to, at, outward, reach);
    }

    /// <summary>The floor of a room that is drawn: a piece by itself that is nowhere three cells wide is the top of a beam or a ledge, and only a stray line on the map.</summary>
    private static bool[] FindFloor(EnbStationNavigation grid)
    {
        int width = grid.Width, height = grid.Height;
        bool[] drawn = new bool[width * height], seen = new bool[width * height];
        var piece = new List<int>();
        for (int first = 0; first < seen.Length; first++)
        {
            if (seen[first] || float.IsNaN(grid.FloorAt(first % width, first / width))) continue;
            piece.Clear();
            piece.Add(first);
            seen[first] = true;
            bool wide = false;
            for (int n = 0; n < piece.Count; n++)
            {
                int around = 0;
                for (int y = Math.Max(0, piece[n] / width - 1); y <= Math.Min(height - 1, piece[n] / width + 1); y++)
                    for (int x = Math.Max(0, piece[n] % width - 1); x <= Math.Min(width - 1, piece[n] % width + 1); x++)
                    {
                        if (float.IsNaN(grid.FloorAt(x, y))) continue;
                        around++;
                        if (seen[y * width + x]) continue;
                        seen[y * width + x] = true;
                        piece.Add(y * width + x);
                    }
                wide |= around == 9;
            }
            if (wide) foreach (int cell in piece) drawn[cell] = true;
        }
        return drawn;
    }

    /// <summary>Lays the rooms out as one station and draws it.</summary>
    internal static EnbStationMap? Compose(IReadOnlyList<EnbStationMapRoom> rooms)
    {
        try
        {
            if (rooms.Count == 0) return null;
            static (float Cos, float Sin) Turn(Vector2 from, Vector2 to)
            {
                float angle = MathF.Atan2(to.Y, to.X) - MathF.Atan2(from.Y, from.X);
                return (MathF.Cos(angle), MathF.Sin(angle));
            }
            var hub = rooms[0];
            foreach (var r in rooms) if (r.Room == 1) { hub = r; break; }
            var placements = new List<EnbStationMapPlacement>();
            static EnbStationMapDoor? Door(EnbStationMapRoom room, uint to)
            {
                foreach (var door in room.Doors) if (door.To == to && door.Out != default) return door;
                return null;
            }
            var (hc, hs) = Door(hub, 0) is { } down ? Turn(down.Out, -Vector2.UnitY) : (1f, 0f);
            var center = new EnbStationMapPlacement(hub, hc, hs, Vector2.Zero, default);
            placements.Add(center);
            foreach (var room in rooms)
            {
                if (room == hub) continue;
                if (Door(hub, room.Room) is not { } hubDoor || Door(room, hub.Room) is not { } roomDoor) continue;
                Vector2 hubOut = hubDoor.Out, roomOut = roomDoor.Out;
                // Hall end to hall end: the room's door faces back at the hub's door.
                var outward = center.ToMap(hubDoor.At + hubOut) - center.ToMap(hubDoor.At);
                var hubEnd = center.ToMap(hubDoor.At + hubOut * hubDoor.Reach);
                var (c, s) = Turn(roomOut, -outward);
                var turned = new EnbStationMapPlacement(room, c, s, Vector2.Zero, default);
                placements.Add(turned with { Offset = hubEnd - turned.ToMap(roomDoor.At + roomOut * roomDoor.Reach) });
            }
            // Bounds and each room's name point (the middle of its floor).
            var min = new Vector2(float.MaxValue); var max = new Vector2(float.MinValue);
            var floors = placements.ConvertAll(static p => FindFloor(p.Room.Navigation));
            for (int i = 0; i < placements.Count; i++)
            {
                var p = placements[i]; var grid = p.Room.Navigation;
                Vector2 sum = Vector2.Zero; int count = 0;
                for (int y = 0; y < grid.Height; y++)
                    for (int x = 0; x < grid.Width; x++)
                    {
                        if (!floors[i][y * grid.Width + x]) continue;
                        var at = p.ToMap(grid.CellCenter(x, y));
                        min = Vector2.Min(min, at); max = Vector2.Max(max, at);
                        if (grid.Walkable(x, y)) { sum += at; count++; }
                    }
                placements[i] = p with { LabelAt = count > 0 ? sum / count : p.ToMap(grid.CellCenter(grid.Width / 2, grid.Height / 2)) };
            }
            if (min.X > max.X) return null;
            min -= new Vector2(4); max += new Vector2(4);
            float size = MathF.Max(EnbStationNavigation.Cell, MathF.Max(max.X - min.X, max.Y - min.Y) / 900);
            int width = Math.Max(1, (int)MathF.Ceiling((max.X - min.X) / size)), height = Math.Max(1, (int)MathF.Ceiling((max.Y - min.Y) / size));
            // Each pixel: none (0), floor (1, with its height against the room's level) or something standing on it (2).
            // The pixel kinds, heights and colours are scratch (rented, cleared): the texture copies the colours.
            int area = width * height;
            var kind = System.Buffers.ArrayPool<byte>.Shared.Rent(area); var rise = System.Buffers.ArrayPool<float>.Shared.Rent(area);
            var pixels = System.Buffers.ArrayPool<EnbColor32>.Shared.Rent(area);
            Array.Clear(kind, 0, area); Array.Clear(pixels, 0, area);
            try
            {
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    var at = min + new Vector2((x + .5f) * size, (height - y - .5f) * size);
                    for (int r = 0; r < placements.Count; r++)
                    {
                        var grid = placements[r].Room.Navigation;
                        if (!grid.TryCell(placements[r].ToRoom(at), out int gx, out int gy) || !floors[r][gy * grid.Width + gx]) continue;
                        int i = y * width + x;
                        kind[i] = grid.Obstructed(gx, gy) ? (byte)2 : (byte)1;
                        rise[i] = grid.FloorAt(gx, gy) - grid.Level;
                        break;
                    }
                }
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    int i = y * width + x;
                    if (kind[i] == 0) continue;
                    bool edge = x == 0 || y == 0 || x == width - 1 || y == height - 1 || kind[i - 1] == 0 || kind[i + 1] == 0 || kind[i - width] == 0 || kind[i + width] == 0;
                    float h = Math.Clamp(rise[i] / 10f, -1, 1);
                    pixels[i] = edge ? new(150, 170, 215, 255)
                        : kind[i] == 2 ? new(96, 112, 150, 240)
                        : new((byte)(52 + 34 * h), (byte)(66 + 40 * h), (byte)(104 + 50 * h), 235);
                }
            return new(EnbTextureImage.CreateRuntimeArgb8(width, height, pixels.AsSpan(0, area)), min, size, [.. placements]);
            }
            finally
            {
                System.Buffers.ArrayPool<byte>.Shared.Return(kind); System.Buffers.ArrayPool<float>.Shared.Return(rise);
                System.Buffers.ArrayPool<EnbColor32>.Shared.Return(pixels);
            }
        }
        catch (Exception e)
        {
            System.Diagnostics.Trace.WriteLine("Station map: " + e.Message);
            return null;
        }
    }
}
