using EnbNext.RetailMath;

namespace EnbNext.Engine;

// What the player does with another one in a room of a station.
public sealed unsafe partial class EnbStationRoom
{
    private EnbStationPlayerMenu? Menu => Signs1F8 as EnbStationPlayerMenu;

    partial void MakeSigns()
    {
        Signs1F8 = new EnbStationPlayerMenu(Client40);
        Signs1F8.Load();
    }

    partial void OpenSigns()
    {
        Menu?.Fill();
        Menu?.Open();
    }

    // 0063DFE0, in its order, while the menu is open: not beside a window; whoever has left is told and closes it, and so does one who is busy or walks. What was chosen is done, and the player stands.
    partial void StepApproach()
    {
        if (Menu is not { Open7C: true } menu) return;
        if (ViewB0.HasPanel) menu.Close();
        var sclient = Client40!.GetSClient()!;
        if (FindOther((uint)FieldC8) is not { } other)
        {
            fixed (byte* text = "The player you are interacting with has left the area.\0"u8) sclient.AddChatMessage(0x13, text, false);        // 00B8B67C
            menu.Close();
            return;
        }

        if ((other.Doing18 & 0x3E) != 0 || other.Person04 is { Way318.Count: not 0 })
        {
            menu.Close();
            return;
        }

        int chosen = menu.TakeChosen();
        if (chosen == 0) return;
        switch (chosen)
        {
            case EnbStationPlayerMenu.Chat:
                if (other.Person04 is not { } person || sclient.ChatPanel127C is not { } chat) break;
                byte* name = stackalloc byte[EnbClientAvatarData.NameSize + 1];
                person.AvatarData.Bytes.AsSpan(0xD4, EnbClientAvatarData.NameSize).CopyTo(new Span<byte>(name, EnbClientAvatarData.NameSize));
                name[EnbClientAvatarData.NameSize] = 0;
                chat.SelectPlayer(name);
                sclient.OpenTell00744E70(false);
                break;
            case EnbStationPlayerMenu.Trade:
                if (ViewB0.Trade1A4 is { Open7C: false }) sclient.SendPlayerAction(0x14, other.Id00, 0);
                break;
            case EnbStationPlayerMenu.Invite:
                sclient.SendPlayerAction(0xA, other.Id00, 0);
                break;
        }

        menu.Close();
        StandStill();
    }
}
