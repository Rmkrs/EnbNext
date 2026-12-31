namespace EnbNext.Engine;

/// <summary>A sector a text names: its id, name, system and the jumps from here (null: no route known).</summary>
internal readonly record struct EnbNamedSector(uint Sector, string Name, string System, int? Jumps);
