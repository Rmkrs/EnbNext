using System.Runtime.InteropServices;
using EnbNext.Net7.Retail;
using EnbNext.RetailRender;

namespace EnbNext.Engine.Packets;

/// <summary>The cockpit (MainView +0x1D0) as the server's packets use it.</summary>
public unsafe interface IEnbServerCockpit
{
    /// <summary>005820C0: the window of what can be mined opens with the target of the scanner (true), or closes.</summary>
    void ShowHarvest(bool on);
    /// <summary>00581F90: the wreck may be looted; its window opens when the scanner has it as its target.</summary>
    void AllowLoot(EnbClientGameObject hulk);
    /// <summary>00584690: one's ship is a wreck: who can help, and what it costs.</summary>
    void ShowIncapacitated(EnbIncapacitanceDetailsPacket* packet);
}

/// <summary>Process_Packet of 0x66, 0x67, 0x69, 0x6A, 0x6B, 0x7F, 0x8C and 0x91 (0x67 raw as well).</summary>
internal static unsafe class EnbInterfaceProcess
{
    private const uint False = 0x00B6F5E0, NoGadget = 0x00B76BEC, NoObject = 0x00B7EAFC;

    private static IEnbPacketSClient SClient(object to) => (IEnbPacketSClient)((EnbClientBase)to).GetSClient()!;

    /// <summary>0x66: 007397D0. Type 0 is the window of what can be mined, 0 to open it; any other type is asserted (line 0x7CA). Without a cockpit nothing, also for those.</summary>
    public static bool OpenInterface(EnbPacket* packet, object to)
    {
        var self = (EnbOpenInterfacePacket*)packet;
        if (SClient(to).ServerCockpit1D0 is not { } cockpit) return true;
        if (self->UiType == 0) cockpit.ShowHarvest(self->UiChange == 0);
        else EnbRetailReport.ReportAssertionFailure(False, EnbPacketProcess.File, 0x7CA);
        return true;
    }

    /// <summary>0x67: 00739180. The gadget of that name in the view that is shown: 1 hides its picture, 2 shows it, 4 turns it on, 8 off, 0x10 lets it flash with arrows, 0x20 no more. One that is not there is
    /// reported (line 0x73B). Not in retail: without a view that has gadgets as well; retail reads through the null.</summary>
    public static bool Gadget(EnbPacket* packet, object to)
    {
        var self = (EnbGadgetPacket*)packet;
        var sclient = SClient(to);
        byte[]? name = self->Name == null ? null : MemoryMarshal.CreateReadOnlySpanFromNullTerminated(self->Name).ToArray();
        if (sclient.Gadgets1278?.FindByName(name) is not { } gadget)
        {
            EnbRetailReport.ReportFailIfTriggered(NoGadget, EnbPacketProcess.File, 0x73B);
            return true;
        }
        int what = self->Function;
        var picture = gadget.AsRenderObjectGadget();
        if ((what & 1) != 0) picture?.SetHidden(true);
        if ((what & 2) != 0) picture?.SetHidden(false);
        if ((what & 4) != 0) gadget.SetEnabled(true);
        if ((what & 8) != 0) gadget.SetEnabled(false);
        if (sclient.ActiveView1350 is not { } view) return true;
        if ((what & 0x10) != 0) gadget.StartFlash(true, view.GetClientViewBase() as IEnbGadgetView);
        if ((what & 0x20) != 0) gadget.StopFlash();
        return true;
    }

    /// <summary>0x69: 007393D0. Arrows show where to click on an object, or no more. An unknown object is reported (line 0x76F).</summary>
    public static bool ClickIndicator(EnbPacket* packet, object to)
    {
        var self = (EnbClickIndicatorPacket*)packet;
        if (((EnbClientBase)to).FindClientObjectByObjectId((uint)self->ObjId) is not { } obj) EnbRetailReport.ReportFailIfTriggered(NoObject, EnbPacketProcess.File, 0x76F);
        else EnbGutterData.FindOrCreate(obj, true)!.ShowArrows(self->TurnOn != 0, SClient(to).MainView1354);
        return true;
    }

    /// <summary>0x6A: 007383D0. Somebody speaks, at once or when those before him in his channel are done. (Before the sound has begun nobody does.)</summary>
    public static bool Sound(EnbPacket* packet, object to)
    {
        var self = (EnbSoundPacket*)packet;
        var speech = EnbSpeechChannels.Current;
        if (speech == null || self->SoundName == null) return true;
        var name = MemoryMarshal.CreateReadOnlySpanFromNullTerminated(self->SoundName);
        if (self->Queue == 0) speech->PlayNow(name, self->Channel);
        else speech->Queue(name, self->Channel);
        return true;
    }

    /// <summary>0x6B: 007384A0. 0: what a channel says ends; 1: and nothing waits there; 2: both, in all of them.</summary>
    public static bool SoundCommand(EnbPacket* packet, object to)
    {
        var self = (EnbSoundCommandPacket*)packet;
        var speech = EnbSpeechChannels.Current;
        if (speech == null) return true;
        switch (self->Command)
        {
            case 0: speech->Stop(self->Channel); break;
            case 1:
                speech->Stop(self->Channel);
                speech->Empty(self->Channel);
                break;
            case 2:
                for (int i = 0; i < 0x10; i++)
                {
                    speech->Stop(i);
                    speech->Empty(i);
                }
                break;
        }
        return true;
    }

    /// <summary>0x7F: 00739330.</summary>
    public static bool ManufactureSet(EnbPacket* packet, object to)
    {
        SClient(to).ManufacturingLabObjectId = ((EnbManufactureSetPacket*)packet)->ManufactureId;
        return true;
    }

    /// <summary>0x8C: 007396F0. An unknown wreck does nothing.</summary>
    public static bool LootHulk(EnbPacket* packet, object to)
    {
        if (SClient(to).ServerCockpit1D0 is { } cockpit && ((EnbClientBase)to).FindClientObjectByObjectId(((EnbLootHulkPermissionPacket*)packet)->HulkGameId) is { } hulk) cockpit.AllowLoot(hulk);
        return true;
    }

    /// <summary>0x91: 00739CD0: a line of the chat.</summary>
    public static bool RescueConfirmation(EnbPacket* packet, object to)
    {
        SClient(to).AddChatMessage(5, ((EnbRescueConfirmationPacket*)packet)->Text.CStr(), false);
        return true;
    }
}
