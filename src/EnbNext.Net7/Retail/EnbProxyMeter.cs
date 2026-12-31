namespace EnbNext.Net7.Retail;

// Next's own, not the proxy's: how the connection is (EnbHostNetwork.Connection), and the word to the server when the host ends this itself.
internal sealed unsafe partial class EnbProxy
{
    /// <summary>Hears of each frame that goes to the client. Null: nobody asks.</summary>
    internal Net7ConnectionMeter? Meter;

    /// <summary>What the heartbeat says when the client has gone (0x1008, 0040EFC3), at once: the client closes, or logs in anew. As Next's own session does it (Net7Session.TrySendLocalClientLossNotificationAsync), only while he is in a sector.</summary>
    /// <param name="onTheWay">Also between two sectors: the new one has said nothing, and the player gives up.</param>
    internal void TellClientEnded(bool onTheWay = false)
    {
        using (Hold())
        {
            if (_ended || _saidEnded || Control.Id == 0 || !Control.Forwards && !onTheWay) return;
            _saidEnded = onTheWay;
            int id = Control.Id;
            SendFixed(Control, id, 0x1008, &id, 4);
        }
    }

    private bool _saidEnded;
}
