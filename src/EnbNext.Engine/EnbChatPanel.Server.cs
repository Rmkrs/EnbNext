using EnbNext.Engine.Packets;

namespace EnbNext.Engine;

/// <summary>What the packets of the server ask of the chat (0x5F, 0xA4..0xA6). Retail keeps each of the five windows at a place of its own, +0xD8..+0xE8, and none is there while another one is open; here the one that is open
/// (+0xF8) says itself which it is. Without its window a list goes into the lines.</summary>
public unsafe partial class EnbChatPanel : IEnbServerChat
{
    void IEnbServerChat.SetSpeaker(uint id) => SetTarget(id, false);
    IEnbServerFriends? IEnbServerChat.FriendsDC => PageF8 as IEnbServerFriends;
    IEnbServerFound? IEnbServerChat.FoundF8 => (PageF8 as EnbGroupFinderWindow)?.FoundA8;
    IEnbServerIgnored? IEnbServerChat.IgnoredD8 => PageF8 as IEnbServerIgnored;
    IEnbServerChannels? IEnbServerChat.ChannelsE4 => PageF8 as IEnbServerChannels;
    IEnbServerMembers? IEnbServerChat.MembersE8 => PageF8 as IEnbServerMembers;
    IEnbServerGuild? IEnbServerChat.GuildE0 => PageF8 as IEnbServerGuild;
}
