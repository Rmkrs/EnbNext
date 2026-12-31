using EnbNext.Net7.Retail;

namespace EnbNext.Engine.Packets;

/// <summary>Process_Packet of the trade between players: 0x1F.</summary>
internal static unsafe class EnbTradeProcess
{
    internal const byte Begins = 0, Ends = 1, Done = 2, Confirmed = 3, NotConfirmed = 4, OtherConfirmed = 5, OtherNotConfirmed = 6;

    /// <summary>0x1F: TradePacketClass::Process_Packet 00739DE0: what the server says goes to the window of the trade in the view that is shown (the main view's +0x1E4, that of a station +0x1A4): it opens for the partner of the packet, it ends, it is done, and who has said yes. Another number
    /// says nothing, and so does each of them while there is no window. In a station the others see that the player trades (00640110).</summary>
    public static bool Trade(EnbPacket* packet, object to)
    {
        var self = (EnbTradePacket*)packet;
        var client = (IEnbPacketSClient)((EnbClientBase)to).GetSClient()!;
        bool inStation = IEnbPacketSClient.IsInAvatarPresentationMode(client);
        var station = inStation ? client.CockpitView135C as EnbStationView : null;
        var room = station?.Shown60;
        if ((inStation ? station?.Trade1A4 : client.MainView1354?.Interface1E4 as EnbPlayerTradeWindow) is not { } trade) return true;
        switch (self->Type)
        {
            case Begins:
                client.TradePartner1134 = (uint)self->PartnerId;
                trade.Open();
                room?.SetDoing(EnbStationView.Trades);
                break;
            case Ends:
                trade.Close();
                client.TradePartner1134 = 0;
                room?.SetDoing(0);
                break;
            case Done:
                trade.SetDone();
                client.TradePartner1134 = 0;
                room?.SetDoing(0);
                break;
            case Confirmed or NotConfirmed: trade.SetConfirmed(self->Type == Confirmed); break;
            case OtherConfirmed or OtherNotConfirmed: trade.SetOtherConfirmed(self->Type == OtherConfirmed); break;
        }
        if (client is EnbSClient { OwnAnswers: { } answers } own && answers.AgreesTo(self->Type, own.TradePartnerObjectId)) trade.Agree(); // Next's own
        return true;
    }
}
