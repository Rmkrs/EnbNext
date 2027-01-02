using System.Text;

namespace EnbNext.Engine;

/// <summary>Hears what the server writes into the chat (0x1D), before the chat has it (<see cref="EnbSClient.OwnEars"/>).</summary>
public interface IEnbOwnEars
{
    void ServerSaid(int kind, ReadOnlySpan<byte> text);
}

// Mining as the player's other clients see it and ask for it: each is what the player does with the scanner's button and with the window of the things that can be taken.
public unsafe partial class EnbSClient
{
    internal const int ProspectAction = 0x11, MinedInventory = 0x12;

    /// <summary>Null: nobody listens.</summary>
    public IEnbOwnEars? OwnEars { get; set; }

    internal void HearServer(int kind, ReadOnlySpan<byte> text)
    {
        HearFormation(text);
        OwnPilot?.ServerSaid(kind, text);
        OwnEars?.ServerSaid(kind, text);
    }

    private EnbCockpitWindow? CockpitWindow => MainView1354?.Interface1D0 as EnbCockpitWindow;

    /// <summary>What is mined: its window is open.</summary>
    public virtual EnbClientGameObject? Mined => CockpitWindow?.CurrentHarvest114;

    /// <summary>The server has not closed that window yet, and so the asteroid is this client's alone; the button of the window lets go of <see cref="Mined"/> at once.</summary>
    public virtual bool HoldsMined => CockpitWindow?.HarvestCC is { Open7C: true };

    /// <summary>The press on the button of that window: the mining ends.</summary>
    public virtual void EndMining() => CockpitWindow?.LeaveHarvest();

    /// <summary>The scanner's button "Prospect" for that object: the server opens the window, or closes it.</summary>
    public void Prospect(uint target) => ((IEnbInterfaceClient)this).SendPlayerAction(ProspectAction, target, 0);

    /// <summary>A click into a slot of that window: all of it goes into the hold.</summary>
    public void TakeMined(int slot) => ((IEnbInterfaceClient)this).SendInventoryTransaction(MinedInventory, slot, 0, -1, -1);

    /// <summary>A line for the chat that Next has made.</summary>
    public void SayPlain(int kind, string text)
    {
        fixed (byte* line = Encoding.Latin1.GetBytes(text + "\0")) AddChatMessage(kind, line, true);
    }
}
