namespace EnbNext.Engine;

/// <summary>Not in the original client: what the tooltip of each option says, in the window of the options of the Modern UI and in the menu of multibox. Each stands for itself and sends the player to no other row. A row that needs none is here too, without a text.</summary>
internal static class EnbOptionAbouts
{
    /// <param name="Text">What the option does; null: its name says it.</param>
    /// <param name="Needs">What is said under it, or in its place, while it cannot be changed.</param>
    internal readonly record struct About(string? Text, string? Needs = null)
    {
        public (string? Text, string? Hint) Says(bool enabled) => enabled ? (Text, null) : Text is null ? (Needs, null) : (Text, Needs);
    }

    private const string Enhanced = "Needs Enhanced Graphics.", Planner = "Needs Enable Route Planner.", Pilot = "Needs Enable Auto Pilot.", Arrow = "Needs Enable waypoint arrow.", Tracker = "Needs Enable mission tracker.", Strict = "Needs Strict targeting.", Modern = "Needs Enable Modern UI.",
        Labels = "Needs Always show labels on objects in view.", Values = "Turn off Use recommended values to change this.";

    /// <summary>The second tick beside each kind of label.</summary>
    internal static readonly About Icon = new("Shows the icon next to the label. Turn it off for the text alone.", "Needs Always show labels on objects in view, and the label of this kind.");

    /// <summary>By the id of the row where that is a name of its own, else by what stands there.</summary>
    internal static readonly Dictionary<string, About> Rows = new(StringComparer.Ordinal)
    {
        ["scope/game"] = new("Whether your camera, interface and chat color settings are for this character only, or the same for all your characters. Graphics and sound stay separate for each character."),
        ["scope/navigation"] = new("Whether the route planner, the autopilot and the layout of your interface are for this character only, or the same for all."),
        ["scope/chat"] = new("Whether your chat tabs are for this character only, or the same for all your characters."),

        ["camera/0"] = new("Moves the camera closer when something gets between it and your ship."),
        ["camera/1"] = new("Shows your ship from outside as it goes into warp and arrives. Off: the camera stays behind your ship."),
        ["camera/2"] = new("Watches what your tractor beam pulls in. Not while you are under attack."),
        ["camera/3"] = new("Shows your ship flying into the gate. Off: you jump sooner, without the film."),
        ["camera/4"] = new("Shows your ship landing on a planet and taking off again. Off: both go faster, without the film."),
        ["camera/5"] = new("Shows your ship flying into and out of a station. Off: you dock sooner, without the film."),
        ["camera/6"] = new("On your bridge, turns the view to the side when you open a window such as the map. Off: you keep looking ahead."),

        ["controls/group"] = default,
        ["Next target in context"] = new("The next target of the same kind as your last one."),
        ["Previous target in context"] = new("The previous target of the same kind as your last one."),
        ["Next target (no context)"] = new("The next target of any kind."),
        ["Previous target (no context)"] = new("The previous target of any kind."),
        ["Use target"] = new("Does what your target is for: loot, mine, land, dock or jump. For loot and mining, press it again for each item."),
        ["Vault"] = new("Your vault. In space you can only look at it, and only with the Modern UI."),
        ["Sector Map"] = new("In a station, the map of the station."),
        ["Damage meter"] = new("Works once you have turned on the damage meter under Quality of Life."),
        ["Multibox"] = new("The settings for playing several characters. Works once you have turned on local multiboxing under Quality of Life."),
        ["My characters"] = new("The list of your characters. Works once you have turned on local multiboxing under Quality of Life."),
        ["Start/stop stopwatch"] = new("Works once you have turned on the stopwatch under Quality of Life."),
        ["Reset stopwatch"] = new("Works once you have turned on the stopwatch under Quality of Life."),

        ["interface/0"] = new("How long you point at something before its tooltip appears: left is at once, right is just over a second. Hold Alt to see it right away."),

        ["graphics/recommended"] = new("Uses good values for the five settings below. Turn it off to set them yourself."),
        ["graphics/0"] = new("How bright the picture is. Move it right if space is too dark.", Values),
        ["graphics/1"] = new("How much detail things have on planets. Lower it if the game is slow there.", Values),
        ["graphics/2"] = new("How finely the ground of a planet is drawn. Lower it if the game is slow there.", Values),
        ["graphics/3"] = new("How much detail things have in space and inside stations. At low values parts of a station can disappear.", Values),
        ["graphics/4"] = new("How sharp surfaces look. Keep it at the right unless your graphics card has very little memory.", Values),
        ["graphics/size"] = new("The size of the game window. Borderless fills the whole screen."),
        ["graphics/whose"] = new("Whether the window size, its place and the UI Scale are the same for all characters, or remembered for this one."),
        ["graphics/card"] = new("Which graphics card draws the game. Choose the fast one if your PC picks the wrong one."),

        ["advanced/0"] = new("Turns on the improvements ticked below. They need more from your graphics card."),
        ["advanced/1"] = new("A soft glow around bright things, such as suns and engines.", Enhanced),
        ["advanced/strength"] = new("How strong the glow is.", "Needs Bloom."),
        ["advanced/2"] = new("Keeps more detail in very bright and very dark places.", Enhanced),
        ["advanced/3"] = new("Draws everything at double size and shrinks it, for smoother edges. This asks more of your graphics card.", Enhanced),
        ["advanced/4"] = new("Keeps surfaces sharp when you see them at an angle.", Enhanced),
        ["advanced/capped"] = new("Limits how many pictures per second the game draws. That saves power and keeps your PC quieter."),
        ["advanced/cap"] = new("More than your screen can show makes little difference.", "Needs Frame rate cap."),
        ["advanced/limited"] = new("A lower limit while you are in another window. Handy when you play several characters at once."),
        ["advanced/limit"] = new(null, "Needs Background frame rate cap."),
        ["advanced/scale"] = new("How large windows and text are. They grow with your screen by themselves; the percentage comes on top of that, as far as there is room. \"System\" is as 100%, but never smaller than your Windows setting."),
        ["advanced/textures"] = new("Use a texture pack you have added, or the original look. It never changes your game files."),

        ["sound/0"] = default,
        ["sound/1"] = default,
        ["sound/2"] = new("How loud spoken voices are."),
        ["sound/doppler"] = new("Makes a sound rise and fall in pitch as a ship flies past you."),
        ["sound/mute"] = new("Silences the game while you are in another window."),

        ["Auto-accept group invites"] = new("Joins a group as soon as anybody invites you, without asking."),
        ["Tell my group when my reactor is low"] = new("Writes a line such as \"My reactor is at 50%.\" to your group chat when your reactor falls to the level you choose. Only in a fight, and at most once every 30 seconds. Turn it on for each of your characters."),
        ["Reactor level"] = new("How full your reactor is when your group is told. It is told again only after your reactor has risen 10% above this.", "Needs Tell my group when my reactor is low."),
        ["Discord Rich Presence"] = new("Shows on your Discord profile where you are, your profession, your level and how long you have been playing."),
        ["Share character name"] = new("Also shows your character's name on Discord.", "Needs Discord Rich Presence."),

        ["Enable Route Planner"] = new("Click a sector on the galaxy map and EnbNext shows you the way there."),
        ["Enable Auto Pilot"] = new("Adds an \"A\" button to your engine controls that flies the planned route for you. It stops when you take over.", Planner),
        ["Autopilot prefers my routes"] = new("When you saved a route between the place where you enter a sector and the gate you need, the autopilot flies it, in either direction. Otherwise it takes the game's own way.", Pilot),
        ["Warp route"] = new("How your way to a target in the sector is picked.\n" + string.Join("\n", EnbWarpPlanner.Names.Select(static (name, i) => name + ": " + EnbWarpPlanner.Abouts[i]))),
        ["Use wormholes in routes"] = new("Lets a route use the wormholes that you or your other characters can open. The autopilot opens them for you.", Planner),
        ["Shade map outside the sector"] = new("Darkens the sector map outside the sector, so you see where it ends."),
        ["Enable map markers"] = new("Lets you put your own markers with notes on the sector map. Right-click a marker to change it."),
        ["Enable waypoint arrow"] = new("Shows an arrow to your waypoint. Click a marker on the map or type /way to set one; right-click the arrow to remove it."),
        ["Arrow size"] = new(null, Arrow),
        ["Show distance"] = new("Shows how far away the waypoint is, under the arrow.", Arrow),
        ["Always show height difference"] = new("Shows how far above or below you the waypoint is. Off: point at the small mark under the arrow to see it.", Arrow),

        ["Auto-accept trade"] = new("Agrees to a trade as soon as the other player does, with anybody and whatever is in it. Best only for trades between your own characters."),
        ["Auto form up"] = new("Joins your group leader's formation as soon as there is one."),
        ["Enable damage meter"] = new("Adds a button to your engine controls that opens a damage meter."),
        ["Encounter pause"] = new("How long without a hit before the damage meter counts the fight as over.", "Needs Enable damage meter."),
        ["Enable Loot all button"] = new("Adds a button that takes everything out of a wreck or an asteroid."),
        ["Enable local multiboxing"] = new("For playing several characters on this PC at once. Adds a button with its own settings. Turn it on for each of them."),
        ["Enable mission tracker"] = new("Keeps the missions you track on your screen, with what to do next."),
        ["Track new missions automatically"] = new("Tracks every new mission you get.", Tracker),
        ["Show in stations"] = new("Shows the mission tracker in stations too.", Tracker),
        ["Tracker background"] = new("A background behind the tracker, so it is easier to read.", Tracker),
        ["Show clock"] = new("The time on your screen. Right-click it for 12 or 24 hours, the seconds and the date. Drag it where you want it."),
        ["Show stopwatch"] = new("A stopwatch on your screen. It runs on when you change sector, dock or log out, until you close the game."),
        ["Tooltips in a fixed position"] = new("Shows tooltips in one place at the lower right instead of at your mouse. You can move that place in Edit mode."),
        ["Mouse look and strafing in stations"] = new("In stations, hold a mouse button to look around, and step sideways instead of turning with the left and right keys."),
        ["Mouse look speed"] = new(null, "Needs Mouse look and strafing in stations."),
        ["Camera turn speed"] = new("How far the camera turns when you hold Ctrl and move the mouse."),
        ["Walk with W, A, S and D"] = new("In stations, W walks forward, S back, and A and D step sideways. Off: your usual keys.", "Needs Mouse look and strafing in stations."),
        ["Strict targeting"] = new("The keys for the next and previous target in context stay with one kind: only asteroids, only gates or only enemies. Skips asteroids that are mined out."),
        ["Separate types of harvestables"] = new("Also keeps each type apart, such as asteroids and hydrocarbon deposits.", Strict),
        ["Same kind of enemy only"] = new("Stays with enemies that have the same name as the last one.", Strict),
        ["Hide warp tunnel"] = new("No light and no lines around your own ship and your group's while you are in warp."),
        ["Offer to send lag reports to the developer"] = new("When the game stutters or freezes, the chat offers to send a report to the developer. Nothing is sent unless you choose to."),
        ["Send them without asking"] = new("Sends such a report by itself. The chat tells you when it does.", "Needs Offer to send lag reports to the developer."),
        ["Keep the last 10 minutes for a black box file"] = new("Remembers your last 10 minutes of play, without names or chat, to help find a problem. You can save it from the Help menu. It also goes with a lag report you send."),
        ["Send it with lag reports sent without asking"] = new("Adds the black box to lag reports that are sent by themselves.", "Needs lag reports that are sent without asking, and the black box."),

        ["Enable Modern UI"] = new("The modern interface. Turn it off to play with the original one."),
        ["Chat text size"] = new(null, Modern),
        ["Percentages on hull, shield and energy bars"] = new("Shows the percentage on the bars of you, your target and your group.", Modern),
        ["Portrait on your own frame"] = new("Shows your face beside your bars. Off: the frame is narrower.", Modern),
        ["Percentages on experience bars"] = new("Shows how far you are to the next level, in percent.", Modern),
        ["Experience values on experience bars"] = new("Shows your experience and how much you need, in numbers.", Modern),
        ["Right-click on target to cancel targeting"] = new("Right-click the target frame to let go of your target. Its menu no longer opens then.", Modern),
        ["Hide corpses in space (loot them from Local)"] = new("Hides wrecks in space. You can still loot them from the Local window.", Modern),
        ["Hide harvestables you cannot mine"] = new("Hides asteroids, gas clouds and the like while you cannot mine them. They also leave the Local window, and your target keys skip them. In a group, one of your characters that can mine is enough to show them, with local multiboxing on.", Modern),
        ["Keep the Local window open on Escape"] = new("Escape closes your other windows, but not Local.", Modern),
        ["Connection indicator in the button bar"] = new("Adds signal bars to the button bar. Point at them for details of your connection.", Modern),
        ["Attacker names on damage you take"] = new("Shows who hit you, under the damage number.", Modern),
        ["modern/rail"] = new("The strip along the edges with icons for things outside your view. Off: you no longer see those icons.", Modern),
        ["modern/chattimes"] = new(null, Modern),
        ["modern/chathistory"] = new("Keeps your chat when you log in again. Turning this off deletes what was kept for this character.", Modern),
        ["modern/chatlogs"] = new("Saves the chat of every session as a text file on your PC.", Modern),

        ["Always show labels on objects in view"] = new("Always shows the name, level and distance of what you can see, not only of your target."),
        ["Hostile NPCs"] = new("Enemies, and anyone else who attacks you, except players.", Labels),
        ["Other NPCs"] = new(null, Labels),
        ["Players"] = new(null, Labels),
        ["Stations, starbases and gates"] = new(null, Labels),
        ["Planets"] = new(null, Labels),
        ["Navigation points"] = new(null, Labels),
        ["Asteroids and resources"] = new(null, Labels),
        ["Loot and items"] = new(null, Labels),
        ["Everything else"] = new(null, Labels),
    };

    /// <summary>The menu of multibox, by the keys of its rows.</summary>
    internal static readonly Dictionary<string, string?> Multibox = new(StringComparer.Ordinal)
    {
        [EnbOwnMultiboxMenu.Scope] = "Whether these settings are for this character only, or the same for all. \"All characters\" is easiest: the characters that follow need them too.",
        ["panel"] = "A list of your characters and where they are, with buttons to start and invite them.",
        [EnbOwnMultiboxMenu.Saved] = "Which of your saved groups the panel shows. This does not start anyone.",
        [EnbOwnMultiboxMenu.Focus] = "Shows this character large and the others as small pictures. Click a picture to switch.",
        [EnbOwnMultiboxMenu.NameSize] = null,
        [EnbOwnMultiboxMenu.Hides] = "In space the small pictures show only space and the ship. The interface comes back by itself for 5 seconds when something opens, a private message arrives or the hull is hit, and as long as a question or a trade waits for you.",
        ["presence"] = "Shows all your characters as one on Discord. Turn it on for each of them.",
        ["invite"] = "Invites all your characters into a group once they are in the game. Set it on the one that starts the group.",
        ["target"] = "This character takes the same target as your leader. They have to fly in a formation.",
        ["fire"] = "This character fires all weapons when your leader does. They have to fly in a formation.",
        ["dock"] = "This character docks and lands with your leader. They have to fly in a formation; the leader goes in last.",
        ["wormhole"] = "This character goes through wormholes with your leader, and opens them if it has the skill.",
        ["harvest"] = "Your leader can mine with this character's prospecting skill, from its own screen. Turn it on for both.",
        ["reactor"] = "Shows the reactor energy of your other characters in the group frame. Turn it on for each of them.",
        ["shortcuts"] = "How many round buttons your other characters get in the group frame. Put one of their shortcuts in each and use it from here. Only for the leader.",
        ["formation"] = "The formation your leader makes after leaving a station or logging in.",
        ["launch"] = "This character leaves the station when your leader does.",
        ["inside"] = "This character walks after your leader inside stations.",
        ["spawn"] = "This character arrives in the station at the same spot as your leader.",
        ["distance"] = "How close this character walks behind your leader. Lower is closer.",
    };

    internal static About? Of(EnbModernOptionRow row) => Rows.TryGetValue(row.Id, out var its) || Rows.TryGetValue(row.Label, out its) ? its : null;

    /// <summary>The row with what is to be said of it as it stands now.</summary>
    internal static EnbModernOptionRow With(EnbModernOptionRow row)
    {
        var (text, needs) = Of(row)?.Says(row.Enabled) ?? default;
        var (beside, besideNeeds) = row.Kind == EnbModernOptionKind.Check && row.SideId is not null ? Icon.Says(row.SideEnabled) : default;
        return text is null && beside is null ? row : row with { About = text, Needs = needs, SideAbout = beside, SideNeeds = besideNeeds };
    }
}
