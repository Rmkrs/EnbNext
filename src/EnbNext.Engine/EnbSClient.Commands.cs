using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Next's own, not retail's: what the player types is shown to it before the client looks for a command of its own in it ("/report", "/reconnect"). The host sets it.</summary>
public interface IEnbOwnCommands
{
    /// <summary>True: that was one of them, and it is done.</summary>
    bool Run(ReadOnlySpan<byte> line);
}

/// <summary>strtok 00A27187 over a text that is there until the end: the words between the delimiters, each with a 0 behind it that is written over the first delimiter. Without a delimiter the next word is all
/// that is left. Type: the CRT's own pointer (one for each thread in retail).</summary>
internal unsafe struct EnbCrtTokens(byte* text)
{
    private byte* _next = text;

    public byte* Next(ReadOnlySpan<byte> delimiters)
    {
        byte* p = _next;
        while (*p != 0 && delimiters.Contains(*p)) p++;
        byte* word = p;
        while (*p != 0 && !delimiters.Contains(*p)) p++;
        if (*p != 0) *p++ = 0;
        _next = p;
        return *word == 0 ? null : word;
    }
}

// What the player types that is for the client itself (sclient.cpp). What none of these takes goes to the server as a line of the chat.
public unsafe partial class EnbSClient
{
    private const int NoticeLine = 0x13, ErrorLine = 0x11, TipLine = 6, OwnLine = 0x17, EchoLine = 0x10;
    // SendPlayerAction, for the group.
    private const int GroupInvite = 0xA, GroupAccept = 0xB, GroupRefuse = 0xC, GroupDisband = 0xD, GroupRemove = 0xE, GroupKick = 0xF;

    /// <summary>Null: Next has no commands of its own (the host sets it).</summary>
    public IEnbOwnCommands? OwnCommands { get; set; }

    /// <summary>Not in the original client: Escape, when no window has taken it, before it brings the menu of the options (<see cref="HandleKey"/>); true: it was for that. Null: retail's interface.</summary>
    public Func<bool>? OwnEscape { get; set; }

    /// <summary>Not in the original client: "Send a report" of the help menus does this; null: there is no such line.</summary>
    public Action? OwnReport { get; set; }

    /// <summary>Not in the original client: the player has chosen other graphics options, and they are on.</summary>
    internal Action? OwnPictureChanged { get; set; }
    // _strncmp 00A26730 over the whole of the second one; _strnicmp 00A3EE70, _stricmp 00A2A9A0
    private static bool Starts(ReadOnlySpan<byte> text, ReadOnlySpan<byte> with) => text.StartsWith(with);
    private static bool StartsAnyCase(ReadOnlySpan<byte> text, ReadOnlySpan<byte> with) => text.Length >= with.Length && Same(text[..with.Length], with);
    private static bool Same(ReadOnlySpan<byte> text, ReadOnlySpan<byte> other) => Ascii.EqualsIgnoreCase(text, other);
    private static ReadOnlySpan<byte> TextAt(byte* text) => MemoryMarshal.CreateReadOnlySpanFromNullTerminated(text);

    /// <summary>vt+0x34, SClientProcessChatCommand 0074ABC0(text) (RET 4; raw) -&gt; it is a command of the client, and done.</summary>
    public bool RunCommand34(byte* command)
    {
        var text = TextAt(command);
        if (OwnCommands?.Run(text) == true) return true;
        IEnbInterfaceClient client = this;
        if (Starts(text, "/group"u8)) return RunGroupCommand(text); // 00B9A21C
        if (Starts(text, "/chat"u8)) return RunChatCommand(command, text); // 00B98534
        if (RunFlightCommand(text)) return true;

        // The table 00B980F8. (Retail keeps what stands behind the word and does nothing with it.)
        bool quit = false;
        if (StartsAnyCase(text, "/logoff"u8) || StartsAnyCase(text, "/log"u8) || (quit = StartsAnyCase(text, "/quit"u8))) // 00B9818C, 00B98184, 00B9817C
        {
            LogoffKind138C = 1;
            SendLogoff();
            if (quit) LogOff();
            return true;
        }
        if (StartsAnyCase(text, "/cam"u8)) // 00B9816C "/camp", its first four
        {
            AddChatMessage(ErrorLine, "Unable to camp - insufficient marshmallows."u8, false); // 00B9A1E8, as a packet 0x1D of its own (0089E120, 00736760)
            return true;
        }
        if (Starts(text, "/fps"u8)) // 00B9A1E0
        {
            bool on = DebugPage14EC != 1;
            DebugPage14EC = on ? 1 : 0;
            Byte1155 = on;
            AddChatMessage(OwnLine, on ? "FPS reporting enabled."u8 : "FPS reporting disabled."u8, false); // 00B9A1C4, 00B9A1A8
            return true;
        }
        // The profiler (00C40488) goes with the page 3 from here on; it is not ported.
        if (Same(text, "/resetship"u8)) // 00B9864C
        {
            if (ActiveView1350 is not { } shown || ResetShip1378 != 0 || (shown.GetClientViewBase() as EnbUiView)?.Object34 is not EnbQuestionWindow question) return true;
            ResetShip1378 = 1;
            question.Ask("YES_NO"u8, false, "This will reset all ship systems, leaving you vulnerable to attack.  Are you sure you want to continue?"u8, 0x140, false, false); // 00B7BC00, 00B9A12C
            return true;
        }
        if (Same(text, "/beacon"u8)) // 00B9A120
        {
            client.SendDistressBeacon(true);
            return true;
        }
        if (Same(text, "/beacon off"u8)) // 00B9A110
        {
            client.SendDistressBeacon(false);
            return true;
        }
        if (Same(text, "/rescue"u8)) // 00B9A104
        {
            client.SendRescueRequest(false);
            return true;
        }
        if (Same(text, "/starbase reset"u8) && IsInAvatarPresentation) // 00B9A0F0
        {
            (CockpitView135C as Packets.IEnbServerStation)?.Room60?.GoToSafeSpot00640150();
            return true;
        }
        if (Same(text, "/deco"u8)) // 00B9A0E8
        {
            // Without a main view retail reads through nothing.
            if (MainView1354?.Land is not { } land) return true;
            land.Field192 = !land.Field192;
            AddChatMessage(OwnLine, land.Field192 ? "Decoration rendering is on."u8 : "Decoration rendering is off."u8, false); // 00B9A0C4, 00B9A0A0
            return true;
        }
        if (Same(text, "/self tag on"u8)) return ShowOwnName(true, "Your own avatar name tag will now be displayed."u8); // 00B9A090, 00B9A054
        if (Same(text, "/self tag off"u8)) return ShowOwnName(false, "Your own avatar name tag will now be hidden."u8); // 00B9A044, 00B9A00C
        if (RunColourCommand(text) || RunHudCommand(text) || RunTellCommand(text) || RunReplyCommand(text) || RunChannelCommand(text)) return true;
        if (Starts(text, "/g "u8)) // 0074B11C
        {
            client.SendLine(command + 3, 1, null);
            return true;
        }
        if (StartsAnyCase(text, "/gu "u8)) // 00B9A004
        {
            client.SendLine(command + 4, 2, null);
            return true;
        }
        if (Same(text, "/art name"u8) && ShowNamesUnderMouse()) return true; // 00B99FF8
        if (text.SequenceEqual("/texture_flush"u8)) // 00B99F7C
        {
            EnbW3DAssetManager.Instance?.Dx8?.InvalidateTextures();
            AddChatMessage(0, "TEXTURES FLUSHED"u8, false); // 00B99F68
            return true;
        }
        return false; // 007281F0
    }

    private bool ShowOwnName(bool on, ReadOnlySpan<byte> said)
    {
        var option = Options is { } options ? options.FindBoolean("Show_Self_Name"u8) : null; // 00B8B4FC
        if (option == null) return true;
        option->Value = on ? (byte)1 : (byte)0;
        AddChatMessage(OwnLine, said, false);
        return true;
    }

    // 0074B203: for those who made the game. (00BE5F20, who writes the names, is the client itself: EnbRadarSystem has it.)
    private bool ShowNamesUnderMouse()
    {
        if (GetShipObject() is not { } ship) return false;
        EnbHeapString name = default;
        name.Construct();
        ship.GetDisplayName(ref name);
        bool found = name.Span.IndexOf("[DEV]"u8) >= 0; // 00B99FF0
        name.Destruct();
        if (!found || MainView1354?.Radar80 is not EnbRadarSystem radar) return false;
        radar.ShowsNames4D = !radar.ShowsNames4D;
        AddChatMessage(OwnLine, radar.ShowsNames4D ? "Showing of objects under mouse."u8 : "No longer showing name of objects under mouse."u8, false); // 00B99FC8, 00B99F90
        return true;
    }

    // HandleGroupSlashCommand 00747510 (raw): the whole word, its case too.
    private bool RunGroupCommand(ReadOnlySpan<byte> text)
    {
        IEnbInterfaceClient client = this;
        if (Connection1124 == null)
        {
            EnbRetailReport.ReportAssertionFailure(0x00B70A60, SourceFile, 0xAC1);
            return false;
        }
        bool invite = text.SequenceEqual("/group invite"u8); // 00B98DD0
        if (invite || text.SequenceEqual("/group kick"u8)) // 00B98D80
        {
            if (GetMainViewTarget() is { } target) client.SendPlayerAction(invite ? GroupInvite : GroupKick, target.ObjectId, 0);
            else AddChatMessage(ErrorLine, invite ? "Cannot invite - no target."u8 : "Target required."u8, false); // 00B98DB0, 00B98D6C
            return true;
        }
        int action = text.SequenceEqual("/group accept"u8) ? GroupAccept // 00B98DA0
            : text.SequenceEqual("/group refuse"u8) ? GroupRefuse // 00B98D90
            : text.SequenceEqual("/group disband"u8) ? GroupDisband // 00B98D58
            : text.SequenceEqual("/group remove"u8) ? GroupRemove : 0; // 00B98D48
        if (action != 0)
        {
            client.SendPlayerAction(action, PlayerObjectId, 0);
            return true;
        }
        if (!text.SequenceEqual("/group help"u8)) return false; // 00B98D38
        AddChatMessage(TipLine, "Usage: /group [invite | accept | refuse | disband | kick | help]"u8, false); // 00B98CE8
        AddChatMessage(TipLine, "For commands that need an object to act on, the target is used."u8, false); // 00B98C9C
        return true;
    }

    // HandleEmoteSlashCommand 00747C70 (raw): the first letters are enough.
    private bool RunFlightCommand(ReadOnlySpan<byte> text)
    {
        int kind = Starts(text, "/wave"u8) ? 0 // 00B7C994
            : Starts(text, "/loop"u8) ? 1 // 00B7CA2C
            : Starts(text, "/dive"u8) ? 2 // 00B7CA1C
            : Starts(text, "/roll"u8) || Starts(text, "/rightroll"u8) ? 3 // 00B98DE8, 00B7C9E0
            : Starts(text, "/leftroll"u8) ? 4 // 00B7CA00
            : Starts(text, "/spin"u8) || Starts(text, "/rightspin"u8) ? 5 // 00B98DE0, 00B7C9A8
            : Starts(text, "/leftspin"u8) ? 6 : -1; // 00B7C9C8
        if (kind < 0) return false;
        // Not as in retail, which sends it for the docked ship too, where nobody sees it: these belong to space. In a station "/wave" is the person's, and the others do nothing.
        if (IsInAvatarPresentation) return kind != 0 || WaveInStation(text);
        ((IEnbInterfaceClient)this).SendShipEmote(kind);
        return true;
    }

    // Not in the original client: the person of the player waves his hand, as with "Wave" in the menu of the chat ("handwave"; one of the personalities that only the game's own people have calls it "wave"). Words behind it
    // are said with it, when the chat speaks to those in the room; false: the line goes where the chat says.
    private bool WaveInStation(ReadOnlySpan<byte> text)
    {
        int words = text.IndexOf((byte)' ');
        if (words >= 0 && text[words..].Trim((byte)' ').IsEmpty) words = -1;
        if (words >= 0 && ((ChatPanel as EnbChatPanel)?.Channel148 ?? 0) > 1) return false;
        if (FindAvatar(PlayerObjectId) is not { Nlp.Personality: { } personality } person) return true;
        var wave = personality.FindBanim("handwave\0"u8) >= 0 ? "/handwave"u8 : personality.FindBanim("wave\0"u8) >= 0 ? "/wave"u8 : default;
        if (wave.IsEmpty) return true;
        var rest = words < 0 ? default : text[words..];
        byte[] line = new byte[wave.Length + rest.Length + 1];
        wave.CopyTo(line);
        rest.CopyTo(line.AsSpan(wave.Length));
        fixed (byte* start = line)
        {
            if (rest.IsEmpty) ((IEnbInterfaceClient)this).PlayEmote00781760(person, start);
            else ((IEnbInterfaceClient)this).SubmitLine(start);
        }
        return true;
    }

    // 00745FF0(text) (RET 4; raw): what the chat server is asked for. A wrong word is no command, and says nothing.
    private bool RunChatCommand(byte* command, ReadOnlySpan<byte> text)
    {
        if ((ChatPanel as EnbChatPanel)?.Command(text) == true) return true;
        byte* copy = (byte*)EnbRetailHeap.AllocateMemory((uint)text.Length + 1);
        new ReadOnlySpan<byte>(command, text.Length + 1).CopyTo(new Span<byte>(copy, text.Length + 1));
        bool done = AskChatServer(new EnbCrtTokens(copy));
        EnbRetailHeap.FreeMemory(copy);
        return done;
    }

    private bool AskChatServer(EnbCrtTokens words)
    {
        var space = " "u8; // 00B6E948
        byte* word = words.Next(space);
        if (word == null || !TextAt(word).SequenceEqual("/chat"u8)) return false;
        word = words.Next(space);
        if (word == null) return false;
        var verb = TextAt(word);
        if (verb.SequenceEqual("channel"u8)) // 00B98BD4
        {
            byte* channel = words.Next(space);
            word = channel == null ? null : words.Next(space);
            if (word == null) return false;
            verb = TextAt(word);
            if (verb.SequenceEqual("create"u8)) return Ask(4, null, channel, null); // 00B98BCC
            if (verb.SequenceEqual("remove"u8)) return Ask(5, null, channel, null); // 00B7F2C8
            if (verb.SequenceEqual("enter"u8)) return Ask(6, null, channel, words.Next(space)); // 00B98BC4: the password may be left out
            if (verb.SequenceEqual("exit"u8)) return Ask(7, null, channel, null); // 00B79928
            if (verb.SequenceEqual("members"u8)) return Ask(0x1B, null, channel, null); // 00B98B80
            if (verb.SequenceEqual("say"u8)) return With(0, null, channel, words.Next(default)); // 00B98BC0
            if (verb.SequenceEqual("access"u8)) return With(0x15, null, channel, words.Next(space)); // 00B98B78
            if (verb.SequenceEqual("password"u8)) return With(0x16, null, channel, words.Next(space)); // 00B98B58
            int what = verb.SequenceEqual("ban"u8) ? 0xE : verb.SequenceEqual("unban"u8) ? 0xF // 00B98BBC, 00B98BB4
                : verb.SequenceEqual("gag"u8) ? 0x10 : verb.SequenceEqual("ungag"u8) ? 0x11 // 00B98BB0, 00B98BA8
                : verb.SequenceEqual("invite"u8) ? 0xC : verb.SequenceEqual("uninvite"u8) ? 0xD // 00B98BA0, 00B98B94
                : verb.SequenceEqual("kick"u8) ? 0x14 // 00B98B8C
                : verb.SequenceEqual("owner"u8) ? 0x12 : verb.SequenceEqual("unowner"u8) ? 0x13 : -1; // 00B98B70, 00B98B64
            if (what < 0) return false;
            byte* person = words.Next(space);
            return person != null && Ask(what, person, channel, null);
        }
        if (verb.SequenceEqual("tell"u8)) // 00B98B50
        {
            byte* person = words.Next(space);
            byte* said = person == null ? null : words.Next(default);
            return said != null && Ask(1, person, null, said);
        }
        if (verb.SequenceEqual("all"u8)) return With(3, null, null, words.Next(default)); // 00B98B4C
        int about = verb.SequenceEqual("ignore"u8) ? 0xA : verb.SequenceEqual("unignore"u8) ? 0xB // 00B98B44, 00B98B38
            : verb.SequenceEqual("friend"u8) ? 8 : verb.SequenceEqual("unfriend"u8) ? 9 // 00B98B30, 00B98B24
            : verb.SequenceEqual("gmgag"u8) ? 0x1F : verb.SequenceEqual("gmungag"u8) ? 0x20 : -1; // 00B98B1C, 00B98B10
        if (about >= 0)
        {
            byte* person = words.Next(default);
            return person != null && Ask(about, person, null, null);
        }
        if (verb.SequenceEqual("list"u8)) // 00B81AE8
        {
            word = words.Next(space);
            if (word == null) return false;
            verb = TextAt(word);
            int list = verb.SequenceEqual("ignores"u8) ? 0x17 : verb.SequenceEqual("friends"u8) ? 0x18 // 00B98B04, 00B98AF8
                : verb.SequenceEqual("channels"u8) ? 0x19 : verb.SequenceEqual("all_channels"u8) ? 0x1A : -1; // 00B98AEC, 00B98ADC
            return list >= 0 && Ask(list, null, null, null);
        }
        if (!verb.SequenceEqual("help"u8)) return false; // 00B98AD4
        for (int i = 0; ChatHelp(i) is { IsEmpty: false } line; i++) AddChatMessage(OwnLine, line, false);
        return true;
    }

    private bool Ask(int what, byte* player, byte* channel, byte* text)
    {
        ((IEnbInterfaceClient)this).SendChatRequest(what, player, channel, text);
        return true;
    }

    // One that needs a text.
    private bool With(int what, byte* player, byte* channel, byte* text) => text != null && Ask(what, player, channel, text);

    // 00B9808C
    private static ReadOnlySpan<byte> ChatHelp(int i) => i switch
    {
        0 => "/chat tell PERSON TEXT..."u8, // 00B98514
        1 => "/chat all TEXT"u8, // 00B98500
        2 => "/chat ignore PERSON"u8, // 00B984E8
        3 => "/chat unignore PERSON"u8, // 00B984CC
        4 => "/chat friend PERSON"u8, // 00B984B4
        5 => "/chat unfriend PERSON"u8, // 00B98498
        6 => "/chat list channels"u8, // 00B98480
        7 => "/chat list all_channels"u8, // 00B98464
        8 => "/chat list ignores"u8, // 00B9844C
        9 => "/chat list friends"u8, // 00B98434
        10 => "/chat channel CHANNEL create "u8, // 00B98410
        11 => "/chat channel CHANNEL remove "u8, // 00B983EC
        12 => "/chat channel CHANNEL enter [PASSWORD]"u8, // 00B983BC
        13 => "/chat channel CHANNEL exit "u8, // 00B98398
        14 => "/chat channel CHANNEL say TEXT"u8, // 00B98370
        15 => "/chat channel CHANNEL invite PERSON"u8, // 00B98344
        16 => "/chat channel CHANNEL uninvite PERSON"u8, // 00B98314
        17 => "/chat channel CHANNEL ban\tPERSON"u8, // 00B982EC
        18 => "/chat channel CHANNEL unban PERSON"u8, // 00B982C0
        19 => "/chat channel CHANNEL gag PERSON"u8, // 00B98298
        20 => "/chat channel CHANNEL ungag PERSON"u8, // 00B9826C
        21 => "/chat channel CHANNEL owner PERSON"u8, // 00B98240
        22 => "/chat channel CHANNEL unowner PERSON"u8, // 00B98214
        23 => "/chat channel CHANNEL access TYPE"u8, // 00B981EC
        24 => "/chat channel CHANNEL password PASSWORD"u8, // 00B981BC
        25 => "/chat channel CHANNEL members"u8, // 00B98198
        _ => default,
    };

    // ---- the colours of the chat ----

    // 00747FA0 (raw)
    private bool RunColourCommand(ReadOnlySpan<byte> text)
    {
        if (Starts(text, "/resetcolor"u8)) // 00B99A04
        {
            s_firstColours.CopyTo(ChatColours13CC, 0);
            KeepChatColours();
            AddChatMessage(NoticeLine, "All text colors have been reset to default values."u8, false); // 00B999C4
            return true;
        }
        bool set = Starts(text, "/setcolor"u8); // 00B999B8
        if (!set && !Starts(text, "/seecolor"u8)) return false; // 00B992CC
        byte* copy = stackalloc byte[0x100];
        CopyBounded(copy, 0x100, text);
        var words = new EnbCrtTokens(copy);
        var between = " \t"u8; // 00B94F9C
        words.Next(between);
        byte* kindWord = words.Next(between);
        if (!set)
        {
            int shown = kindWord == null ? -1 : ColourKind(TextAt(kindWord));
            if (shown >= 0) AddChatMessage(shown, ColourNow(shown), true);
            else
            {
                if (kindWord != null) AddChatMessage(TipLine, "Invalid type specified."u8, true); // 00B98E20
                AddChatMessage(TipLine, "Usage: /seecolor <type>"u8, false); // 00B992B0
                AddChatMessage(TipLine, ColourTypes, false);
            }
            return true;
        }
        byte* red = words.Next(between), green = words.Next(between), blue = words.Next(between);
        if (kindWord == null || red == null || green == null || blue == null)
        {
            AddChatMessage(TipLine, "Usage: /setcolor <type> <red> <green> <blue>"u8, false); // 00B99468
            AddChatMessage(TipLine, ColourTypes, false);
            AddChatMessage(TipLine, "red, green & blue = numbers between 0.0 to 1.0."u8, false); // 00B992D8
            return true;
        }
        int kind = ColourKind(TextAt(kindWord));
        if (kind >= 0)
        {
            // 00765E40: each part 0 to 1.
            ChatColours13CC[kind] = new Vector3(Part(red), Part(green), Part(blue));
            AddChatMessage(kind, NewColour(kind), true);
            // Only this one: another one may be tried in the options just now. Without that the others are there already as they are here.
            KeepChatColour(kind);
        }
        else
        {
            AddChatMessage(TipLine, "Invalid type specified. No text colors have changed."u8, true); // 00B994A0
            AddChatMessage(TipLine, "Usage: /setcolor <type> <red> <green> <blue>"u8, false); // 00B99468
            AddChatMessage(TipLine, ColourTypes, false);
            AddChatMessage(TipLine, "red, green & blue = numbers between 0.0 and 1.0."u8, false); // 00B99340
        }
        return true;

        static float Part(byte* number)
        {
            float part = EnbItemInfo.ToReal(TextAt(number));
            return part < 0f ? 0f : part > 1f ? 1f : part;
        }
    }

    // 00B9937C
    private static ReadOnlySpan<byte> ColourTypes => "type = context, ooc, broadcast, tell, group, npc, tip, local, guild, general, ooc_channel, new_player, market, private, race, class, echo, error_context, error_ooc, error_system, combat, warning."u8;

    private static int ColourKind(ReadOnlySpan<byte> word)
    {
        if (Same(word, "context"u8)) return 0; // 00B999AC
        if (Same(word, "ooc"u8)) return 1; // 00B9997C
        if (Same(word, "broadcast"u8)) return 2; // 00B99940
        if (Same(word, "tell"u8)) return 3; // 00B98B50
        if (Same(word, "reply"u8)) return 3; // 00B99904
        if (Same(word, "group"u8)) return 4; // 00B7F978
        if (Same(word, "npc"u8)) return 5; // 00B73CFC
        if (Same(word, "tip"u8)) return 6; // 00B998AC
        if (Same(word, "local"u8)) return 7; // 00B99880
        if (Same(word, "guild"u8)) return 8; // 00B97190
        if (Same(word, "general"u8)) return 9; // 00B99814
        if (Same(word, "ooc_channel"u8)) return 10; // 00B997C8
        if (Same(word, "new_player"u8)) return 11; // 00B99780
        if (Same(word, "market"u8)) return 12; // 00B9973C
        if (Same(word, "private"u8)) return 13; // 00B996F4
        if (Same(word, "race"u8)) return 14; // 00B73FB0
        if (Same(word, "class"u8)) return 15; // 00B99678
        if (Same(word, "echo"u8)) return 16; // 00B99638
        if (Same(word, "error_context"u8)) return 17; // 00B99604
        if (Same(word, "error_ooc"u8)) return 18; // 00B995C4
        if (Same(word, "error_system"u8)) return 19; // 00B9957C
        if (Same(word, "combat"u8)) return 20; // 00B99544
        if (Same(word, "warning"u8)) return 21; // 00B99508
        return -1;
    }

    private static ReadOnlySpan<byte> NewColour(int kind) => kind switch
    {
        0 => "This is the new (In Context) color."u8, // 00B99980
        1 => "This is the new (Out of Context) color."u8, // 00B9994C
        2 => "This is the new Broadcast message color."u8, // 00B9990C
        3 => "This is the new tell & reply color."u8, // 00B99314
        4 => "This is the new group messaging color."u8, // 00B998D4
        5 => "This is the new (NPC) color."u8, // 00B998B0
        6 => "This is the new (Tip) color."u8, // 00B99888
        7 => "This is the new local messaging color."u8, // 00B99850
        8 => "This is the new guild messaging color."u8, // 00B99820
        9 => "This is the new general channel messaging color."u8, // 00B997D8
        10 => "This is the new ooc channel messaging color."u8, // 00B99790
        11 => "This is the new player channel messaging color."u8, // 00B99744
        12 => "This is the new market channel messaging color."u8, // 00B99700
        13 => "This is the new private channel messaging color."u8, // 00B996B8
        14 => "This is the new race channel messaging color."u8, // 00B99680
        15 => "This is the new class channel messaging color."u8, // 00B99640
        16 => "This is the new (Echo) color."u8, // 00B99614
        17 => "This is the new (In Context Error) color."u8, // 00B995D0
        18 => "This is the new (Out of Context Error) color."u8, // 00B9958C
        19 => "This is the new (System Error) color."u8, // 00B9954C
        20 => "This is the new combat messaging color."u8, // 00B99514
        21 => "This is the new warning color."u8, // 00B994E0
        _ => default,
    };

    private static ReadOnlySpan<byte> ColourNow(int kind) => kind switch
    {
        0 => "This is the current (In Context) color."u8, // 00B99280
        1 => "This is the current (Out of Context) color."u8, // 00B9924C
        2 => "This is the current Broadcast message color."u8, // 00B99214
        3 => "This is the current tell & reply color."u8, // 00B98DF0
        4 => "This is the current group messaging color."u8, // 00B991E0
        5 => "This is the current (NPC) color."u8, // 00B991B8
        6 => "This is the current (Tip) color."u8, // 00B99190
        7 => "This is the current local messaging color."u8, // 00B9915C
        8 => "This is the current guild messaging color."u8, // 00B99128
        9 => "This is the current general channel messaging color."u8, // 00B990E8
        10 => "This is the current ooc channel messaging color."u8, // 00B990AC
        11 => "This is the current new player channel messaging color."u8, // 00B99068
        12 => "This is the current market channel messaging color."u8, // 00B99028
        13 => "This is the current private channel messaging color."u8, // 00B98FE8
        14 => "This is the current race channelmessaging color."u8, // 00B98FAC
        15 => "This is the current class channel messaging color."u8, // 00B98F6C
        16 => "This is the current (Echo) color."u8, // 00B98F44
        17 => "This is the current (In Context Error) color."u8, // 00B98F0C
        18 => "This is the current (Out of Context Error) color."u8, // 00B98ED0
        19 => "This is the current (System Error) color."u8, // 00B98E9C
        20 => "This is the current combat messaging color."u8, // 00B98E68
        21 => "This is the current warning color."u8, // 00B98E3C
        _ => default,
    };

    // 00765BE0
    internal static ReadOnlySpan<Vector3> FirstChatColours => s_firstColours;
    private static readonly Vector3[] s_firstColours =
    [
        new(0.31f, 1f, 0f),
        new(0.9f, 0.9f, 0.9f),
        new(1f, 0.6f, 0f),
        new(0.99f, 0.33f, 0.99f),
        new(0.8f, 0.2f, 0.8f),
        new(0.31f, 1f, 0f),
        new(0.31f, 1f, 0f),
        new(1f, 0.6f, 0f),
        new(0.7f, 0.7f, 1f),
        new(1f, 0.1f, 0.3f),
        new(0.33f, 0.99f, 0.99f),
        new(0.5f, 0.5f, 1f),
        new(0.5f, 1f, 0.5f),
        new(1f, 1f, 1f),
        new(0.8f, 0.8f, 0.8f),
        new(0.9f, 0.9f, 0.5f),
        new(0.9f, 0.9f, 0.9f),
        new(0.99f, 0.33f, 0.33f),
        new(0.9f, 0.9f, 0.9f),
        new(0.9f, 0.9f, 0.9f),
        new(0.9f, 0.9f, 0.9f),
        new(0.99f, 0.33f, 0.33f),
        new(0.9f, 0.9f, 0.9f),
        new(0.33f, 0.99f, 0.99f),
    ];

    // ---- the frame of the ships and stations ----

    // 00749020 (raw)
    private bool RunHudCommand(ReadOnlySpan<byte> text)
    {
        ReadOnlySpan<byte> near = "Gutter_Icon_Min_Distance"u8, far = "Gutter_Icon_Max_Distance"u8, least = "Gutter_Icon_Min_Scale"u8; // 00B99D4C, 00B99D2C, 00B99D10
        var options = Options!;
        if (Starts(text, "/resethud"u8)) // 00B99D98
        {
            AddChatMessage(1, "Hud option values have been reset."u8, false); // 00B99D6C
            options.FindFloat(near)->Value = 1000f;
            options.FindFloat(far)->Value = 6000f;
            options.FindFloat(least)->Value = 0.5f;
            return true;
        }
        if (!Starts(text, "/sethud"u8)) return false; // 00B99D04
        byte* copy = stackalloc byte[0x100];
        CopyBounded(copy, 0x100, text);
        var words = new EnbCrtTokens(copy);
        var between = " \t"u8; // 00B94F9C
        words.Next(between);
        byte* word = words.Next(between), number = words.Next(between);
        if (word != null)
        {
            var kind = TextAt(word);
            float from = options.GetFloat(near), to = options.GetFloat(far);
            bool isNear = Same(kind, "closedist"u8), isFar = !isNear && Same(kind, "fardist"u8); // 00B99CF8, 00B99CC0
            if (!isNear && !isFar && !Same(kind, "minscale"u8)) AddChatMessage(NoticeLine, "Invalid type specified."u8, true); // 00B99C8C, 00B98E20
            else if (number == null)
            {
                if (isNear) SayNumber("Current HUD closedist value is %d."u8, (int)from); // 00B99CCC
                else if (isFar) SayNumber("Current HUD fardist value is %d."u8, (int)to); // 00B99C98
                else SayReal("Current HUD minscale value is %0.2f."u8, options.GetFloat(least)); // 00B99C60
                return true;
            }
            else
            {
                float value = EnbItemInfo.ToReal(TextAt(number));
                if (isNear || isFar)
                {
                    if (value is >= 100f and <= 20000f) // 00AEA214, 00B032F4
                    {
                        if (isNear && to <= value) SayNumber("closedist must be less than fardist. Current fardist is %d."u8, (int)to); // 00B99C18
                        else if (isFar && value <= from) SayNumber("fardist must be more than closedist. Current closedist is %d"u8, (int)from); // 00B99B78
                        else
                        {
                            SayNumber(isNear ? "HUD closedist value is now set at %d."u8 : "HUD fardist value is now set at %d."u8, (int)value); // 00B99BE8, 00B99B4C
                            options.FindFloat(isNear ? near : far)->Value = value;
                        }
                        return true;
                    }
                    AddChatMessage(NoticeLine, isNear ? "closedist value out of range."u8 : "fardist value out of range."u8, true); // 00B99BC4, 00B99B28
                }
                else
                {
                    if (value is >= 0.25f and <= 1f) // 00AE7A38
                    {
                        SayReal("HUD minscale value is now set at %0.2f"u8, value); // 00B99AF8
                        options.FindFloat(least)->Value = value;
                        return true;
                    }
                    AddChatMessage(NoticeLine, "minscale value out of range."u8, true); // 00B99AD4
                }
            }
        }
        AddChatMessage(TipLine, "Usage: /sethud <type> <value>"u8, false); // 00B99AB0
        AddChatMessage(TipLine, "type = closedist, fardist, minscale"u8, false); // 00B99A84
        AddChatMessage(TipLine, "value = between 100 & 20000 for closedist, fardist"u8, false); // 00B99A44
        AddChatMessage(TipLine, "value = between 0.25 & 1.0 for minscale"u8, false); // 00B99A14
        return true;
    }

    // FormatAndAddChatMessage 0074DF70 (cdecl): 0x1FF letters at most.
    private void SayNumber(ReadOnlySpan<byte> format, int number)
    {
        Span<byte> text = stackalloc byte[0x200];
        var line = new EnbCrtSnprintf(text, format);
        line.Int(number);
        line.End();
        fixed (byte* p = text) AddChatMessage(NoticeLine, p, false);
    }

    private void SayReal(ReadOnlySpan<byte> format, float number)
    {
        Span<byte> text = stackalloc byte[0x200];
        var line = new EnbCrtSnprintf(text, format);
        line.Float(number);
        line.End();
        fixed (byte* p = text) AddChatMessage(NoticeLine, p, false);
    }

    private void SayTold(byte* name, byte* said)
    {
        Span<byte> text = stackalloc byte[0x200];
        var line = new EnbCrtSnprintf(text, "To %s: %s"u8); // 00B8C89C
        line.Str(TextAt(name));
        line.Str(TextAt(said));
        line.End();
        text[^1] = 0;
        fixed (byte* p = text) AddChatMessage(EchoLine, p, false);
    }

    // CopyCStringBounded 004A1590: as many as there is room for, and a 0.
    private static void CopyBounded(byte* to, int room, ReadOnlySpan<byte> text)
    {
        int count = Math.Min(text.Length, room - 1);
        text[..count].CopyTo(new Span<byte>(to, count));
        to[count] = 0;
    }

    // 0073FEF0: without the white space at both ends.
    private static byte* Trim(byte* text)
    {
        byte* end = text + TextAt(text).Length;
        while (IsSpace(*text)) text++;
        while (end > text && IsSpace(end[-1])) end--;
        *end = 0;
        return text;

        static bool IsSpace(byte c) => c is (byte)' ' or >= 9 and <= 13;
    }

    // ---- to one player, and to a channel ----

    // "/t" and "/r" are whole words, "/tell" and "/reply" only a beginning.
    private static int BodyOf(ReadOnlySpan<byte> text, ReadOnlySpan<byte> word, ReadOnlySpan<byte> letter)
        => Starts(text, word) ? word.Length + 1 : Starts(text, letter) && (text.Length == 2 || text[2] == ' ') ? 3 : 0;

    // HandleTellSlashCommand 00749590 (raw). Without a chat: reported (line 0xCB9), and retail ends at the name it cannot give it.
    private bool RunTellCommand(ReadOnlySpan<byte> text)
    {
        int at = BodyOf(text, "/tell"u8, "/t"u8); // 00B99E04, 00B99DC8
        if (at == 0) return false;
        if (ChatPanel is null) EnbRetailReport.ReportAssertionFailure(0x00B99DF4, SourceFile, 0xCB9);
        byte* copy = stackalloc byte[0x200];
        CopyBounded(copy, 0x200, text);
        byte* name = null, said = null;
        if (at < TextAt(copy).Length)
        {
            // 00740050(text, " ", 2)
            var words = new EnbCrtTokens(copy + at);
            name = words.Next(" "u8);
            said = name == null ? null : words.Next(default);
        }
        if (said == null)
        {
            AddChatMessage(TipLine, at == 6 ? "Usage: /tell <player> <message>."u8 : "Usage: /t <player> <message>."u8, false); // 00B99DCC, 00B99DA4
            return true;
        }
        name = Trim(name);
        said = Trim(said);
        if (FindAvatar(PlayerObjectId) is { } person) Tell(person, name, said);
        ChatPanel?.SelectPlayer(name);
        return true;
    }

    private void Tell(EnbClientAvatarObject person, byte* name, byte* said)
    {
        person.ReadLine(said);
        ((IEnbInterfaceClient)this).SendChatRequest(1, name, null, said, person);
        SayTold(name, said);
    }

    // HandleReplySlashCommand 00749A70 (raw): to who wrote last, or the menu of those who did.
    private bool RunReplyCommand(ReadOnlySpan<byte> text)
    {
        int at = BodyOf(text, "/reply"u8, "/r"u8); // 00B99E40, 00B99E3C
        if (at == 0) return false;
        // Retail reads through a chat that is not there.
        if (ChatPanel is not EnbChatPanel chat) return true;
        byte* copy = stackalloc byte[0x200];
        CopyBounded(copy, 0x200, text);
        if (at >= TextAt(copy).Length) chat.OpenReplyMenu(true);
        else if (GiveLength(chat.LastWriter) == 0) AddChatMessage(ErrorLine, "Unable to reply - nothing to reply to."u8, false); // 00B99E0C
        else if (FindAvatar(PlayerObjectId) is { } person)
            fixed (byte* name = chat.LastWriter) Tell(person, name, copy + at);
        return true;
    }

    // 00749ED0 (raw): a line to a channel that the player hears, or to his private one.
    private bool RunChannelCommand(ReadOnlySpan<byte> text)
    {
        ReadOnlySpan<byte> name;
        if (FindChannel(text, out var option, out var known))
        {
            if (text.Length > 4 && text[4] != ' ') return false;
            name = Options!.GetBoolean(option) ? known : default;
            if (name.IsEmpty)
            {
                AddChatMessage(ErrorLine, "Not monitoring that channel."u8, false); // 00B99E90
                return true;
            }
        }
        else
        {
            if (!Starts(text, "/rad"u8) || text.Length > 4 && text[4] != ' ') return false; // 00B99E88
            name = ChatPanel is EnbChatPanel chat ? chat.PrivateName : default;
            if (GiveLength(name) == 0)
            {
                AddChatMessage(ErrorLine, "Not monitoring a private channel."u8, false); // 00B99E60
                return true;
            }
        }
        byte* copy = stackalloc byte[0x200];
        CopyBounded(copy, 0x200, text);
        var words = new EnbCrtTokens(copy);
        words.Next(" "u8);
        byte* said = words.Next(default);
        if (said != null) said = Trim(said);
        if (said == null || *said == 0) AddChatMessage(ErrorLine, "No message to send."u8, false); // 00B99E48
        else fixed (byte* channel = name) Ask(0, null, channel, said);
        return true;
    }

    private static int GiveLength(ReadOnlySpan<byte> text) => text.IndexOf((byte)0) is >= 0 and int end ? end : text.Length;

    private static bool FindChannel(ReadOnlySpan<byte> text, out ReadOnlySpan<byte> option, out ReadOnlySpan<byte> name)
    {
        option = name = default;
        if (Starts(text, "/gen"u8))   // 00B99F60, 00B7D0C8, 00B6EC9C
        {
            option = "Channel_General"u8;
            name = "General\0"u8;
        }
        if (Starts(text, "/ooc"u8))   // 00B99F58, 00B7D0B8, 00B99F54
        {
            option = "Channel_OOC"u8;
            name = "OOC\0"u8;
        }
        if (Starts(text, "/mkt"u8))   // 00B99F4C, 00B7D0A4, 00B971D0
        {
            option = "Channel_Market"u8;
            name = "Market\0"u8;
        }
        if (Starts(text, "/new"u8))   // 00B99F44, 00B7D090, 00B971C0
        {
            option = "Channel_Newbie"u8;
            name = "New Players\0"u8;
        }
        if (Starts(text, "/jen"u8))   // 00B99F3C, 00B7D068, 00B6EE40
        {
            option = "Channel_Jenquai"u8;
            name = "Jenquai\0"u8;
        }
        if (Starts(text, "/ter"u8))   // 00B99F34, 00B7D07C, 00B6EE4C
        {
            option = "Channel_Terran"u8;
            name = "Terran\0"u8;
        }
        if (Starts(text, "/pro"u8))   // 00B99F2C, 00B7D054, 00B6EE38
        {
            option = "Channel_Progen"u8;
            name = "Progen\0"u8;
        }
        if (Starts(text, "/exp"u8))   // 00B99F24, 00B7D03C, 00B99F18
        {
            option = "Channel_Explorers"u8;
            name = "Explorers\0"u8;
        }
        if (Starts(text, "/tra"u8))   // 00B99F10, 00B7D014, 00B99F04
        {
            option = "Channel_Traders"u8;
            name = "Tradesmen\0"u8;
        }
        if (Starts(text, "/war"u8))   // 00B99EFC, 00B7D028, 00B99EF0
        {
            option = "Channel_Warriors"u8;
            name = "Warriors\0"u8;
        }
        if (Starts(text, "/sen"u8))   // 00B99EE8, 00B7CFFC, 00B99EDC
        {
            option = "Channel_Sentinels"u8;
            name = "Sentinels\0"u8;
        }
        if (Starts(text, "/def"u8))   // 00B99ED4, 00B7CFE4, 00B99EC8
        {
            option = "Channel_Defenders"u8;
            name = "Defenders\0"u8;
        }
        if (Starts(text, "/enf"u8))   // 00B99EC0, 00B7CFCC, 00B99EB4
        {
            option = "Channel_Enforcers"u8;
            name = "Enforcers\0"u8;
        }
        return !name.IsEmpty;
    }

    // ---- a line without a command ----

    /// <summary>The middle of SubmitChatInput 0065CCD0 (raw): a line of the player goes where the chat says (its +0x148; to all when there is no chat). In a station his person says it, and what it finds of
    /// words goes out as a line too.</summary>
    void IEnbInterfaceClient.SubmitLine(byte* text)
    {
        IEnbInterfaceClient client = this;
        var chat = ChatPanel as EnbChatPanel;
        switch (chat?.Channel148 ?? 0)
        {
            case 0:
                Speak(4);
                break;
            case 1:
                Speak(3);
                break;
            case 2:
                if (IsInGuild()) client.SendLine(text, 2, null);
                else AddChatMessage(ErrorLine, "Not in a guild."u8, false); // 00B7CF2C
                break;
            case 3:
                if (IsInGroup()) client.SendLine(text, 1, null);
                else AddChatMessage(ErrorLine, "Not in a group."u8, false); // 00B7CF18
                break;
            case 4:
                Say(chat!.PrivateName, "Not subscribed to any channels."u8); // 00B8C874
                break;
            case 5:
                Say(chat!.PublicName, "Not monitoring any public channels."u8); // 00B8C848
                break;
            case 6 or 7 or 8 or 9:
                var teller = FindAvatar(PlayerObjectId);
                teller?.ReadLine(text);
                fixed (byte* name = chat!.Player)
                {
                    client.SendChatRequest(1, name, null, text, teller);
                    if (*text != '/') SayTold(name, text);
                }
                break;
        }

        void Speak(int kind)
        {
            if (!IsInAvatarPresentation)
            {
                client.SendLine(text, kind, null);
                return;
            }
            if (FindAvatar(PlayerObjectId) is not { } person) return;
            client.PlayEmote00781760(person, text);
            if (!person.FE8.HasText()) return;
            // Retail has room for 0x200.
            byte* words = stackalloc byte[Math.Max(0x200, person.FE8.Length() + 1)];
            *words = 0;
            person.FE8.AppendTexts(words);
            client.SendLine(words, kind, null);
        }

        void Say(ReadOnlySpan<byte> channel, ReadOnlySpan<byte> none)
        {
            if (GiveLength(channel) == 0) AddChatMessage(ErrorLine, none, false);
            else fixed (byte* name = channel) client.SendChatRequest(0, null, name, text);
        }
    }
}
