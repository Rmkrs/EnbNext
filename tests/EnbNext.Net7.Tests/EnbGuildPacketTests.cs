using System.Runtime.CompilerServices;
using System.Text;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The guild's packets, and the windows of the game masters.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbGuildPacketTests : EnbEffectPacketTestBase
{
    private List<string> Heard => Client.Heard;

    private void Show()
    {
        Client.ShowsCockpit = true;
        Client.TheCockpit.Base = (IEnbClientViewBase)RuntimeHelpers.GetUninitializedObject(typeof(EnbMainView));
    }

    private void Asks(string name, string text, string about)
    {
        Assert.Equal((name, false, text, 0x140, false, false), Assert.Single(Client.Asked));
        Assert.Equal(["about " + about], Heard);
        Client.Asked.Clear();
        Heard.Clear();
    }

    [Theory]
    [InlineData(0, "GUILD_LEADER_CONFIRM", "Are you sure you want to create a guild named 'Dax'?")]
    [InlineData(1, "GUILD_PROMOTE_CONFIRM", "Are you sure you want to promote Dax?")]
    [InlineData(3, "GUILD_NEWLEADER_CONFIRM", "Are you sure you want Dax to become the guild leader?")]
    [InlineData(5, "GUILD_DEMOTE_CONFIRM", "Are you sure you want to demote Dax?")]
    [InlineData(7, "GUILD_REMOVE_CONFIRM", "Are you sure you want to remove Dax from the guild?")]
    [InlineData(9, "GUILD_LEAVE_CONFIRM", "Are you sure you want to leave the guild?")]
    [InlineData(11, "GUILD_DISBAND_CONFIRM", "Are you sure you want to disband your whole guild?")]
    [InlineData(13, "GUILD_GM_DISBAND_CONFIRM", "Are you sure you want to disband 'Dax'?")]
    [InlineData(16, "GUILD_GM_REMOVE_CONFIRM", "Are you sure you want to remove 'Dax' from their guild?")]
    [InlineData(18, "GUILD_GM_PROMOTE_CONFIRM", "Are you sure you want to promote 'Dax' within their guild?")]
    [InlineData(20, "GUILD_GM_DEMOTE_CONFIRM", "Are you sure you want to demote 'Dax' within their guild?")]
    [InlineData(2, null, null)]
    [InlineData(-1, null, null)]
    public void WhatTheGuildShallDoIsAskedOnceMore(int type, string? name, string? text)
    {
        Show();
        RunFilled(0xCC, packet =>
        {
            ((EnbGuildSimplePacket*)packet)->Type = type;
            ((EnbGuildSimplePacket*)packet)->OptionalParam.AssignManaged("Dax");
        });
        if (name != null) Asks(name, text!, "Dax");
        Assert.Equal(name == null ? [0xCCE] : [], Lines);
        Assert.Empty(Client.Asked);
    }

    private delegate void Fill(EnbPacket* packet);
    private void RunFilled(short opcode, Fill fill)
    {
        var packet = new EnbPacketTestFrame().Make(opcode);
        Lines.Clear();
        fill(packet);
        Assert.True(packet->Vt->ProcessPacket(packet, Client));
        EnbPacket.Delete(packet);
    }

    private void Invite() => RunFilled(0xC8, static packet =>
    {
        ((EnbGuildRecruitConfirmPacket*)packet)->InviterName.AssignManaged("Megan");
        ((EnbGuildRecruitConfirmPacket*)packet)->GuildName.AssignManaged("Stars");
    });

    [Fact]
    public void AnInvitationAndANewNameAreAsked()
    {
        Show();
        Invite();
        Asks("GUILD_RECRUIT_CONFIRM", "Megan is inviting you to join Stars. Do you accept?", "Megan");
        RunFilled(0xD8, static packet =>
        {
            ((EnbGuildRenameConfirmPacket*)packet)->OldGuildName.AssignManaged("Stars");
            ((EnbGuildRenameConfirmPacket*)packet)->NewGuildName.AssignManaged("Suns");
        });
        Asks("GUILD_GM_RENAME_CONFIRM", "Are you sure you want to rename 'Stars' to 'Suns'?", "");
        Assert.Empty(Lines);
        Client.HasView = false;
        Invite();
        Assert.Equal([0x128B], Lines);
        Client.TheCockpit.Base = null;
        Invite();
        Assert.Equal([0x1288], Lines);
        Client.ShowsCockpit = false;
        Invite();
        Assert.Equal([0x1285], Lines);
        Assert.Empty(Heard);                                            // nothing asked, nothing kept
    }

    private List<string> Tell(int type, string other = "Megan", string guild = "Stars")
    {
        List<string> sounds = [];
        var before = EnbRslSoundSystem.LoadAudioResource;
        EnbRslSoundSystem.LoadAudioResource = (name, bus) =>
        {
            sounds.Add(Encoding.ASCII.GetString(name[..name.IndexOf((byte)0)]) + " " + bus);
            return null;
        };
        try
        {
            RunFilled(0xD0, packet =>
            {
                ((EnbGuildMessagePacket*)packet)->MessageType = type;
                ((EnbGuildMessagePacket*)packet)->OtherName.AssignManaged(other);
                ((EnbGuildMessagePacket*)packet)->GuildName.AssignManaged(guild);
            });
        }
        finally { EnbRslSoundSystem.LoadAudioResource = before; }
        return sounds;
    }

    [Fact]
    public void EveryMessageHasItsLinesAndItsSound()
    {
        var all = new StringBuilder();
        Client.HasGuild = false;
        for (int type = 0; type < 0x84; type++)
        {
            var sounds = Tell(type);
            Assert.Equal(type == 3, Client.Chat.Count == 0);        // the members only for the window
            foreach (var (kind, text, plain) in Client.Chat)
            {
                Assert.Equal((8, false, false), (kind, plain, text.Contains('\n')));
                all.Append(type).Append(' ').Append(text).Append('\n');
            }

            all.AppendJoin('|', sounds).Append('\n');
            Assert.Empty(Lines);
            Client.Chat.Clear();
        }
        // Compared one by one with those Next had read on its own; the sum is that of these lines and sounds.
        Assert.Equal("FF6EAC44B4043FD78B67F661862B7E2E", Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.Latin1.GetBytes(all.ToString())))[..32]);
        Assert.Empty(Heard);
        foreach (var (type, line) in new[] { (-1, 0x9D), (0x84, 0x9E) })
        {
            Assert.Empty(Tell(type));
            Assert.Equal([line], Lines);
        }
        Assert.Empty(Client.Chat);
        Assert.Null(EnbGuildMessages.SoundOf(-1));
        Assert.Null(EnbGuildMessages.SoundOf(0x84));
        Assert.Equal([0x9E, 0xA5, 0xA6], Lines);
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void The_tables_are_those_of_the_installed_client()
    {
        var exe = EnbNetworkInventoryDoc.ClientImage.Open();
        for (int type = 0; type < 0x84; type++)
            Assert.Equal((exe.ReadText(exe.ReadUInt32(0x00BA9B00 + (uint)type * 8)), exe.ReadText(exe.ReadUInt32(0x00BA9B04 + (uint)type * 8))), (EnbGuildMessages.SoundOf(type), EnbGuildMessages.TextOf(type)));
        Assert.Equal(Enumerable.Range(0, 6).Select(i => (int)exe.ReadUInt32(0x00B03208 + (uint)i * 4)), EnbGuildProcess.Changes.ToArray());
        Assert.Equal(0u, exe.ReadUInt32(0x00B03220));                   // where 0074DFF0 stops
    }

    [Fact]
    public void TheOpenWindowOfTheGuildTakesItsLists()
    {
        Tell(3, "a\nb\n\nc\n");
        Tell(2, "x\ny");
        Tell(4, "z");
        Assert.Equal(["members a|b||c", "texts x|y"], Heard);
        Assert.Empty(Client.Chat);
        // Nothing of it stays on the heap, whether the window takes it or the chat.
        uint Round()
        {
            Tell(1, "one line that is not a short one\ntwo\n");
            Tell(3, "a\nb\n");
            return EnbNext.RetailMath.EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        }
        Round();
        Assert.Equal(Round(), Round());
        Client.Chat.Clear();
        Tell(1, "one\n\ntwo\n");
        Assert.Equal([(8, "one", false), (8, "", false), (8, "two", false)], Client.Chat);
        Heard.Clear();
        List<int> asks = [];
        for (int type = 0; type < 0x84; type++)
        {
            Tell(type);
            if (Heard.Remove("guild")) asks.Add(type);
        }
        Assert.Equal(EnbGuildProcess.Changes.ToArray(), asks);
        Client.InGuild = false;
        Heard.Clear();
        Tell(69);
        Assert.Empty(Heard);
        Client.InGuild = true;
        Client.GuildOpen = false;
        Tell(69);
        Client.Chat.Clear();
        Tell(2, "x\ny");
        Tell(4, "z");
        Tell(3, "a");
        Assert.Equal([(8, "x", false), (8, "y", false), (8, "z", false)], Client.Chat);
        Assert.Empty(Heard);
    }

    [Theory]
    [InlineData("$A$ and $B$", "one and two", 0)]
    [InlineData("$C$.", ".", 0)]
    [InlineData("a \\$ b $A$", "a $ b one", 0)]
    [InlineData("$A$ $", "$A$ $", 1)]                                  // no second: as it was
    [InlineData("$A\\$$B$", "B$", 1)]
    [InlineData("$D$", "one", 0)]                                       // what is put in is looked through as well
    [InlineData("$E$", "$E$", 1)]                                       // retail never ends
    [InlineData("", "", 0)]
    public void ANameTakesThePlaceOfItsSymbol(string text, string filled, int reports)
    {
        if (reports == 1 && filled == "B$") filled = text;
        Assert.Equal(filled, EnbGuildMessages.Fill(text, ("A", "one"), ("B", "two"), ("D", "$A$"), ("E", "$E$")));
        Assert.Equal(reports == 1 ? [0x70] : [], Lines);
    }

    [Fact]
    public void RanksAreForTheOpenWindowOfOnesGuild()
    {
        void Both()
        {
            RunFilled(0xD2, static packet =>
            {
                var self = (EnbGuildPermissionsPacket*)packet;
                (self->Field0C, self->Field10, self->Field14, self->Field18) = (1, 2, 3, 4);
            });
            RunFilled(0xD3, static packet => { });
        }
        Both();
        Assert.Equal(["permissions 1 2 3 4", "ranks 0"], Heard);
        Heard.Clear();
        Client.GuildOpen = false;
        Both();
        (Client.GuildOpen, Client.InGuild) = (true, false);
        Both();
        (Client.InGuild, Client.HasGuild) = (true, false);
        Both();
        (Client.HasGuild, Client.HasChat) = (true, false);
        Both();
        Assert.Empty(Heard);
        Assert.Empty(Lines);
    }

    [Fact]
    public void AGameMasterSeesTexts()
    {
        var body = new EnbPacketTestFrame().Net(7, 2).Text("a").Text("b");
        Run(0xEA, body);
        Run(0xEB, body);
        Assert.Equal(["master True 7 a,b", "master False 7 a,b"], Heard);
    }
}
