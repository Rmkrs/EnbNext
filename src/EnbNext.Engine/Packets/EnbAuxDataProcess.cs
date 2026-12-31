using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine.Packets;

/// <summary>Process_Packet of the data of the objects and of the kinds of items: 0x1B, 0x1C, 0x25.</summary>
internal static unsafe class EnbAuxDataProcess
{
    /// <summary>0x1B: ProcessObjectOrLocalAuxDataPacket 007364C0. Without an id the data are the player's own (+0x12C0), else those of the object (+0x88); an object that is not there is
    /// passed over.</summary>
    public static bool AuxData(EnbPacket* packet, object to)
    {
        var self = (EnbAuxDataPacket*)packet;
        var client = (EnbClientBase)to;
        if (self->GameId == 0) Apply(client.LocalPlayer.Player, self, client);
        else if (client.FindClientObjectByObjectId((uint)self->GameId) is { } obj) Apply(obj.AuxDataTree, self, client);
        return true;
    }

    /// <summary>0x1C: ProcessPlayerVarAuxDataPacket 00736650. The id is the number of the tree in +0x12C8, which has one. Not as in retail: any other number is reported and changes nothing,
    /// where retail takes what lies behind that one for a tree.</summary>
    public static bool PlayerVar(EnbPacket* packet, object to)
    {
        var self = (EnbAuxDataPacket*)packet;
        var client = (EnbClientBase)to;
        if (self->GameId != 0) EnbRetailReport.ReportFailIfTriggered(0x00B6F5E0, EnbPacketProcess.File, 0);
        else Apply(client.LocalPlayer.PlayerVar, self, client);
        return true;
    }

    // Not as in retail: a tree that is not there yet is passed over; retail reads through the null.
    private static void Apply(EnbAuxDataObject* tree, EnbAuxDataPacket* self, EnbClientBase client)
    {
        if (tree == null) return;
        long now = client.ServerTimeOffset;
        EnbByteBuffer view = default;
        view.ConstructView(self->Data, self->DataSize, 0x400, copy: false);
        EnbFrameTexts.BeginTree(); // Next's own
        bool whole = EnbAuxDataDelta.Apply(tree, &view, &now);
        EnbFrameTexts.EndTree(whole, view.Position);
        view.Destruct();
    }

    /// <summary>0x25: 007371B0. The first packet of an id makes the item (00831340) and puts it in the client's registry (+0xC94); a later one is only compared: another type (0x4D2) or another
    /// name (0x4D3) is reported.</summary>
    public static bool ItemBase(EnbPacket* packet, object to)
    {
        var self = (EnbItemBasePacket*)packet;
        var client = (EnbClientBase)to;
        if (client.FindItem(self->ItemId) is { } known)
        {
            if (self->ItemType != known.ItemType0C) EnbRetailReport.ReportAssertionFailure(0x00B95F48, EnbPacketProcess.File, 0x4D2);
            if (self->Name.Compare(in known.Name14) != 0) EnbRetailReport.ReportAssertionFailure(0x00B95F20, EnbPacketProcess.File, 0x4D3);
            return true;
        }
        var item = new EnbItemDefinition(self->ItemId, self->Field14, self->Field18, self->Info, self->Field58, self->Field5A, self->ItemType, self->Field5C, self->Field50, self->Field54, self->Field60,
            self->Field64, in self->Name, in self->Text30, in self->Text40);
        client.Items.Insert(item, self->ItemId);
        return true;
    }
}
