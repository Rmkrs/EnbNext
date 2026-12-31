using EnbNext.Engine.Packets;

namespace EnbNext.Engine;

public unsafe partial class EnbSClient
{
    /// <summary>What Next answers for the player; null: he is asked, as in retail.</summary>
    public EnbNextAnswers? OwnAnswers { get; set; }

    /// <summary>Yes to an invitation into a group, as the button of its question says it (00597650).</summary>
    internal void AcceptInvitation() => ((IEnbInterfaceClient)this).SendPlayerAction(0xB, PlayerObjectId, 0);
}

/// <summary>Not in the original client: two questions that the player's options answer with yes, "Auto-accept group invites" and "Auto-accept trade" (Net7AutomaticActions). Only what comes while the option is on: a question that is there already stays the player's.</summary>
public sealed class EnbNextAnswers
{
    private bool _agrees, _otherAgrees;

    public bool TakesInvitations { get; set; }
    public bool TakesTrades { get; set; }

    /// <summary>What the server says of the trade (0x1F). True: the other one has just agreed, and now the player does. Once for each yes: when something of the trade changes the server takes both back, and the other one agrees anew.</summary>
    /// <param name="partner">0: nobody trades with him.</param>
    internal bool AgreesTo(byte told, uint partner)
    {
        if (told is EnbTradeProcess.Confirmed or EnbTradeProcess.NotConfirmed)
        {
            _agrees = told == EnbTradeProcess.Confirmed;
            return false;
        }

        if (told is EnbTradeProcess.Begins or EnbTradeProcess.Ends or EnbTradeProcess.Done) _agrees = false; // the window of the last one may still say so
        bool before = _otherAgrees;
        _otherAgrees = told == EnbTradeProcess.OtherConfirmed && partner != 0;
        return _otherAgrees && !before && !_agrees && TakesTrades;
    }
}
