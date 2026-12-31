using System.Text;

namespace EnbNext.Net7.Tests;

/// <summary>What the packets of the chat server do (0xA4, 0xA5, 0xA6): the lines of the chat, and what its windows hear.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbChatPacketTests : EnbEffectPacketTestBase
{
    private List<(int Kind, string Text, bool Plain)> Chat => Client.Chat;
    private List<string> Heard => Client.Heard;

    private (int, string)[] Said()
    {
        (int, string)[] said = [.. Chat.Select(static line => (line.Kind, line.Text))];
        Assert.All(Chat, static line => Assert.False(line.Plain));
        Chat.Clear();
        return said;
    }

    private static EnbPacketTestFrame Texts(EnbPacketTestFrame to, params string[] texts)
    {
        to.Int(texts.Length);
        foreach (string text in texts) to.Shared(text);
        return to;
    }

    private static EnbPacketTestFrame List(int kind, string channel, params string[] names) => Texts(Texts(new EnbPacketTestFrame().Int(kind).Shared(channel), names), "t");

    [Theory]
    [InlineData(0, "Friends:")]
    [InlineData(1, "Ignored:")]
    [InlineData(2, "Members of channel Market:")]
    [InlineData(3, "Active channels:")]
    public void AListWithoutItsWindowStandsInTheChat(int kind, string head)
    {
        Client.HasFriends = Client.HasIgnored = Client.HasChannels = Client.HasMembers = false;
        Run(0xA4, List(kind, "Market", "Megan", "Dax"));
        Assert.Equal([(0x17, head), (0x17, "Megan"), (0x17, "Dax")], Said());
        Run(0xA4, List(kind, "Market"));
        Assert.Equal([(0x17, head), (0x17, "<none>")], Said());
        Assert.Empty(Heard);
    }

    [Fact]
    public void AListGoesToItsWindow()
    {
        Run(0xA4, List(0, "", "a", "b"));
        Run(0xA4, List(1, "", "c"));
        Run(0xA4, List(2, "", "d"));            // the window of the channels shows channels: the members' own
        Run(0xA4, List(3, "", "e"));
        Client.PageA0 = 1;
        Run(0xA4, List(2, "", "f"));
        Assert.Equal(["friends a,b|t", "ignored c", "members d", "channels 0 e", "channels 1 f"], Heard);
        Assert.Empty(Chat);
        Run(0xA4, List(3, "", "g"));            // it shows who is in one: into the chat
        Assert.Equal([(0x17, "Active channels:"), (0x17, "g")], Said());
        foreach (int kind in (int[])[4, 5, -1]) Run(0xA4, List(kind, "", "h"));
        Client.HasChat = false;
        Run(0xA4, List(0, "", "h"));
        Assert.Empty(Chat);
        Assert.Equal(5, Heard.Count);
    }

    // over the ship, who, to whom, the channel, what was said
    private static EnbPacketTestFrame Event(int kind, string channel = "", string said = "", string over = "Over", string who = "Who", string whom = "Whom", int flag = 0, string more = "More", byte[]? data = null)
        => new EnbPacketTestFrame().Int(kind, flag).Shared(over).Shared(who).Shared(whom).Shared(channel).Shared(said).Shared(more).Int(data?.Length ?? 0).Byte(data ?? []);

    [Theory]
    [InlineData(1, 0, "Who logged in.")]
    [InlineData(2, 0, "Who logged out.")]
    [InlineData(6, 9, "[system] Who: said")]
    [InlineData(0xB, 9, "Who removed channel General.")]
    [InlineData(0xC, 9, "[General] Who invited said.")]
    [InlineData(0xD, 9, "[General] Who uninvited said.")]
    [InlineData(0xE, 9, "[General] Who gagged said.")]
    [InlineData(0xF, 9, "[General] Who ungagged said.")]
    [InlineData(0x10, 9, "[General] Who banned said.", "members- said")]
    [InlineData(0x11, 9, "[General] Who unbanned said.")]
    [InlineData(0x12, 9, "[General] Who kicked Whom.", "members- said")]
    [InlineData(0x13, 0, "Who is now ignoring said.", "ignored+ said")]
    [InlineData(0x14, 0, "Who is no longer ignoring said.", "ignored- said")]
    [InlineData(0x15, 0, "Who is now friends with said.", "friends+ said|More")]
    [InlineData(0x16, 0, "Who is no longer friends with said.", "friends- said")]
    [InlineData(0x17, 9, "[General] Who added Whom to the channel owner list.", "changed 23 General|Whom|False")]
    [InlineData(0x18, 9, "[General] Who removed Whom from the channel owner list.", "changed 24 General|Whom|False")]
    [InlineData(0x19, 0x13, "Only members of your Friends List may see if you are online.")]
    [InlineData(0x1A, 0x13, "All players may see you on their Friends List.")]
    [InlineData(0x1B, 0, "said has been gagged by GM Over.")]
    [InlineData(0x1C, 0, "GM Over has removed the gag on said.")]
    public void AnEventIsALineAndItsWindowHears(int kind, int colour, string line, params string[] heard)
    {
        Run(0xA5, Event(kind, "General`7", "said"));
        Assert.Equal([(colour, line)], Said());
        Assert.Equal(heard, Heard);
        Assert.Empty(Client.Lines);
        Client.HasFriends = Client.HasIgnored = Client.HasChannels = Client.HasMembers = false;
        Run(0xA5, Event(kind, "General`7", "said"));
        Assert.Equal([(colour, line)], Said());
        Client.HasChat = false;                 // nothing at all without the chat window
        Run(0xA5, Event(kind, "General`7", "said"));
        Assert.Empty(Chat);
    }

    [Fact]
    public void WhoLeavesAChannelLeavesBothWindows()
    {
        Client.PageA0 = 1;
        Run(0xA5, Event(0x10, "General", "Dax"));
        Run(0xA5, Event(0x12, "General", "Dax"));
        Assert.Equal(["channels- 1 Dax", "members- Dax", "channels- 1 Dax", "members- Dax"], Heard);
    }

    [Theory]
    [InlineData(0x17, "[General] The system has added Whom to the channel owner list.")]
    [InlineData(0x18, "[General] The system has removed Whom from the channel owner list.")]
    public void TheSystemHasNoName(int kind, string line)
    {
        Run(0xA5, Event(kind, "General", who: "", flag: 5));
        Assert.Equal([(9, line)], Said());
        Assert.Equal([$"changed {kind} General|Whom|True"], Heard);
    }

    [Theory]
    [InlineData("sECTOR 12", 2, "said")]
    [InlineData("Group", 4, "[Group] Who: said")]
    [InlineData("guild", 8, "[guild] Who: said")]
    [InlineData("general", 9, "[general] Who: said")]
    [InlineData("Out of Context`x", 10, "[Out of Context] Who: said")]
    [InlineData("New Players", 0xB, "[New Players] Who: said")]
    [InlineData("Market", 0xC, "[Market] Who: said")]
    [InlineData("12 fighters", 0xD, "[12 fighters] Who: said")]
    [InlineData("0 fighters", 0xF, "[0 fighters] Who: said")]
    [InlineData("-3", 0xF, "[-3] Who: said")]
    [InlineData("Terran", 0xE, "[Terran] Who: said")]
    [InlineData("Jenquai", 0xE, "[Jenquai] Who: said")]
    [InlineData("Progen", 0xE, "[Progen] Who: said")]
    [InlineData("Terrans", 0xF, "[Terrans] Who: said")]
    [InlineData("", 0xF, "[] Who: said")]
    public void WhatIsSaidHasTheColourOfItsChannelAndMarksTheSpeaker(string channel, int kind, string line)
    {
        Run(0xA5, Event(3, channel, "said"));
        Assert.Equal([(kind, line)], Said());
        Assert.Equal([$"mark Over {kind}"], Heard);
    }

    [Fact]
    public void ABroadcastHasNoName()
    {
        Run(0xA5, Event(5, "General", "said"));
        Assert.Equal([(7, "said")], Said());
        Assert.Equal(["mark Over 7"], Heard);
    }

    [Theory]
    [InlineData("<S>1Megan`At the gate", "sign At the gate|Megan|1")]
    [InlineData("<S>0`", "sign ||0")]
    [InlineData("<S>2Megan`x", null)]
    [InlineData("<S>/Megan`x", null)]
    [InlineData("<S>1Megan", null)]
    [InlineData("<T>1Megan`x", null)]
    [InlineData("<S1Megan`x", null)]
    [InlineData("S>1Megan`x", null)]
    [InlineData("xS>1Megan`x", null)]
    [InlineData("<S!1Megan`x", null)]
    [InlineData("", null)]
    public void ASignForTheGroupGoesToItsWindow(string said, string? sign)
    {
        Run(0xA5, Event(3, "group", said));
        Assert.Equal(sign == null, Chat.Count != 0);
        Assert.Equal([sign ?? "mark Over 4"], Heard);
        if (sign == null) return;
        Heard.Clear();
        Client.HasGroup = false;                // lost
        Run(0xA5, Event(3, "group", said));
        Client.HasGroup = true;
        Client.HasChat = false;                 // it needs no chat window
        Run(0xA5, Event(3, "group", said));
        Assert.Empty(Chat);
        Assert.Equal([sign], Heard);
        Heard.Clear();
        Client.HasChat = true;
        Run(0xA5, Event(4, "group", said));     // a whisper is no sign
        Assert.DoesNotContain(Heard, static heard => heard.StartsWith("sign"));
        Assert.NotEmpty(Chat);
        Heard.Clear();
        Said();
        Run(0xA5, Event(3, "Guild", said));     // another channel: said as it is
        Assert.Equal([(8, "[Guild] Who: " + said)], Said());
    }

    [Theory]
    [InlineData(7, '+')]
    [InlineData(8, '-')]
    public void WhoComesAndGoesIsHeardByTheWindows(int kind, char sign)
    {
        Run(0xA5, Event(kind, "Sector 5"));
        Assert.Empty(Heard);
        Run(0xA5, Event(kind, "Market`3", flag: 1));
        Client.HasMembers = false;
        Run(0xA5, Event(kind, "Market"));
        Client.HasChannels = false;
        Run(0xA5, Event(kind, "Market"));
        Assert.Equal([$"changed {kind} Market|Over|True", $"members{sign} Over", $"changed {kind} Market|Over|False", $"channels{sign} 1 Over", $"changed {kind} Market|Over|False"], Heard);
        Assert.Empty(Chat);
        Heard.Clear();
        Run(0xA5, Event(kind, "GUILD"));        // the guild's window asks again, open and in a guild
        Assert.Equal("guild", Heard[^1]);
        Client.GuildOpen = false;
        Run(0xA5, Event(kind, "guild"));
        Client.GuildOpen = true;
        Client.InGuild = false;
        Run(0xA5, Event(kind, "guild"));
        Client.InGuild = true;
        Client.HasGuild = false;
        Run(0xA5, Event(kind, "guild"));
        Assert.Single(Heard, static line => line == "guild");
    }

    [Fact]
    public void ANewChannelIsALineOverTheScreenToo()
    {
        Run(0xA5, Event(9, "Traders`1", flag: 1));
        Assert.Equal([(0xF, "[Traders] New Channel Created.")], Said());
        Assert.Equal(["changed 9 Traders||True"], Heard);
        Assert.Equal(["You have joined channel Traders|3000|MessageLine|7"], Client.Lines);
        Client.HasLines = false;
        Run(0xA5, Event(9, "Traders"));
        Assert.Equal([(0xF, "[Traders] New Channel Created.")], Said());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(0xA)]
    [InlineData(0x1D)]
    [InlineData(-1)]
    public void AnEventThatIsNoneDoesNothing(int kind)
    {
        Run(0xA5, Event(kind, "General", "said"));
        Assert.Empty(Chat);
        Assert.Empty(Heard);
    }

    [Fact]
    public void ALongLineEndsWithItsRoom()
    {
        string text = new('x', 3000);
        Run(0xA5, Event(6, "General", text));
        Assert.Equal([(9, ("[system] Who: " + text)[..0x3FF])], Said());
        Run(0xA5, Event(9, new string('c', 300)));
        Assert.Equal(0x7F, Client.Lines[^1].Split('|')[0].Length);
    }

    private static readonly byte[] s_speech = [3, 0, 0, 0, 1, 0, 3, 0, (byte)'H', (byte)'i', 0, 8, 0, 0, 0];

    private EnbClientAvatarObject Person(uint id)
    {
        var avatar = new EnbClientAvatarObject(EnbClientAvatarData.CreateDefault(0, 0, 0), 0, 0, null);
        avatar.Nlp ??= new EnbPlayerNlp { Personality = EnbPacketTestClient.Breathes() };
        Client.Avatars.Set(id, avatar);
        return avatar;
    }

    [Fact]
    public void AWhisperIsALineWithTheNameForTheAnswer()
    {
        Run(0xA5, Event(4, "", "psst", "Megan"));
        Run(0xA5, Event(4, "", "psst", "Megan", data: s_speech));       // nobody of that name in sight
        Assert.Equal([(3, "Who (private): psst"), (3, "Who (private): psst")], Said());
        string[] once = ["from Megan", "mark Megan 3", "from Megan"];
        Assert.Equal([.. once, .. once], Heard);
        Heard.Clear();
        Run(0xA5, Event(4, "", "psst", ""));            // without a name nothing
        Assert.Empty(Chat);
        Assert.Empty(Heard);
    }

    [Fact]
    public void WhoWhispersInSightSpeaks()
    {
        // Without a tree an object is called "Unknown".
        Add(5);
        Run(0xA5, Event(4, "", "psst", "Unknown", data: s_speech));     // he has no person
        Assert.Equal(["from Unknown", "mark Unknown 3", "from Unknown"], Heard);
        Said();
        Heard.Clear();
        var person = Person(5);
        try
        {
            Run(0xA5, Event(4, "", "psst", "Unknown", data: [1, 0, 9, 0, 1]));      // no end: only the line
            Assert.True(person.FE8.Buffer == null);
            Assert.Equal([(3, "Who (private): psst")], Said());
            Heard.Clear();
            Run(0xA5, Event(4, "", "psst", "Unknown", data: s_speech));
            Assert.Equal(1, person.F208);
            Assert.Equal([(3, "Who (private): psst")], Said());
            Assert.Equal(["speaker 5", "mark Unknown 3", "from Unknown"], Heard);
            Heard.Clear();
            Run(0xA5, Event(4, "", "psst", "Unknown", data: [3, 0, 0, 0, 8]));      // nothing to read in it
            Assert.Equal(["speaker 5"], Heard);
            Client.PlayerObjectId = 5;                                              // the player's own
            Run(0xA5, Event(4, "", "psst", "Unknown", data: s_speech));
            Assert.Single(Heard);
            Assert.Empty(Chat);
        }
        finally { Client.Avatars.ReleaseAll(); }
    }

    // What sounds while this is done.
    private static List<string> Sounds(Action act)
    {
        List<string> sounds = [];
        var before = EnbNext.RetailRender.EnbRslSoundSystem.LoadAudioResource;
        EnbNext.RetailRender.EnbRslSoundSystem.LoadAudioResource = (name, bus) =>
        {
            sounds.Add(Encoding.ASCII.GetString(name[..name.IndexOf((byte)0)]) + " " + bus);
            return null;
        };
        try { act(); }
        finally { EnbNext.RetailRender.EnbRslSoundSystem.LoadAudioResource = before; }
        return sounds;
    }

    [Fact]
    public void AWhisperAndANewPasswordSound()
    {
        Assert.Equal(["private_message_beep 2"], Sounds(() => Run(0xA5, Event(4, "", "psst", "Megan"))));
        Assert.Equal(["success_1.wav 2"], Sounds(() => Run(0xA6, Error(0, 0x16))));
        Assert.Empty(Sounds(() => Run(0xA6, Error(0, 0x15))));
    }

    [Fact]
    public void AnObjectIsFoundByItsWholeName()
    {
        Assert.Null(Client.FindObjectByName("Unknown"u8));
        var obj = Add(5);
        Assert.Same(obj, Client.FindObjectByName("Unknown"u8));
        foreach (var name in (string[])["unknown", "Unknow", "Unknown1", ""]) Assert.Null(Client.FindObjectByName(Encoding.ASCII.GetBytes(name)));
    }

    private static EnbPacketTestFrame Error(int error, int request, string channel = "Market") => new EnbPacketTestFrame().Int(error, request).Shared("Megan").Shared(channel).Shared("private");

    /// <summary>The line of each answer to each request. All of them were compared with those Next had read from the same function on its own (0073D170); the sum is that of these lines.</summary>
    [Fact]
    public void EveryErrorHasItsLine()
    {
        var all = new StringBuilder();
        for (int request = -1; request <= 0x22; request++)
        {
            for (int error = 0; error <= 20; error++)
            {
                Lines.Clear();
                Heard.Clear();
                Run(0xA6, Error(error, request));
                string said = string.Join("|", Said().Select(static line => line.Item1 + " " + line.Item2));
                all.Append(request).Append(' ').Append(error).Append(' ').Append(said).Append('\n');
                Assert.Equal(error > 18 ? [0x90] : [], Lines);
                Assert.Equal(request == 6 && error != 0 ? [$"refused {(error is 10 or 12 or 13 ? error : 2)}"] : [], Heard);
            }
        }

        Assert.Equal("D8540D08C8677B2E13453711567F2AFA", Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.Latin1.GetBytes(all.ToString())))[..32]);
    }

    [Fact]
    public void ASectorThatCannotBeEnteredIsNotTold()
    {
        Run(0xA6, Error(3, 6, "Sector 9"));
        Assert.Empty(Chat);
        Assert.Empty(Heard);
        Run(0xA6, Error(10, 6, "Sector 9"));
        Assert.Equal([(0x13, "You have been banned from entering channel: Sector 9")], Said());
        Client.HasChat = false;
        Run(0xA6, Error(3, 7));
        Assert.Empty(Chat);
    }
}
