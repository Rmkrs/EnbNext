namespace EnbNext.Engine;

/// <summary>What the rooms of a station (<see cref="EnbStationRoom"/>) and the terminals in them are called where Next names them: in its lists, on its map and over its windows.</summary>
internal static class EnbStationNames
{
    /// <summary>A room, as the labels of the doors have it (00639630: To Hangar, To Main Deck, To Bazaar, To Lounge).</summary>
    public static string Room(uint room) => room switch { 0 => "Hangar", 1 => "Main Deck", 2 => "Bazaar", 3 => "Lounge", _ => "" };

    /// <summary>A terminal, as the hint under the mouse has it (00639ABC takes it out of 00B90BF8 by the kind).</summary>
    public static string? Terminal(uint type) => type switch
    {
        0 => "Refining", 1 => "Analyze", 2 => "Manufacturing", 3 => "Jobs", 4 => "Intergalactic Net",
        5 => "Customize Ship", 6 => "Customize Avatar", 7 => "Training", _ => null,
    };
}
