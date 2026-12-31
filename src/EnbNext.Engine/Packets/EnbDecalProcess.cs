using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine.Packets;

/// <summary>Process_Packet of what a ship looks like beside its model: 0x10, its decals, 0x11, its colours,
/// and 0xB2, its name.</summary>
internal static unsafe class EnbDecalProcess
{
    // The render object of the object, not counted. Retail counts it (006F3BC0) for as long as the handler works on it; nothing in a handler lets the object go.
    private static EnbRenderObjClass? Shown(EnbClientGameObject obj)
    {
        if (obj.RenderObject is { } shown) return shown;
        EnbPacketProcess.ReportMissing();       // retail does nothing without a word
        return null;
    }

    /// <summary>0x10: 00735DF0. Not in retail: an sclient without the decals (+0x1334) is reported.</summary>
    public static bool Decal(EnbPacket* packet, object to)
    {
        var self = (EnbDecalPacket*)packet;
        var client = (EnbClientBase)to;
        var obj = client.FindClientObjectByObjectId((uint)self->GameId);
        if (obj == null || Shown(obj) is not { } shown) return true;
        if (((IEnbPacketSClient)client.GetSClient()!).DecalDefinitions1334 is { } definitions) EnbShipUtils.SetDecals(shown, self->Decals.Entries, definitions);
        else EnbPacketProcess.ReportMissing();
        return true;
    }

    /// <summary>0xB2: 00735FC0. The object keeps the name (+0xD8), then the model shows it. Not as in retail: a name of 32 letters without a 0 ends there; retail reads on into the
    /// colour.</summary>
    public static bool NameDecal(EnbPacket* packet, object to)
    {
        const int Most = 0x20;
        var self = (EnbNameDecalPacket*)packet;
        var obj = ((EnbClientBase)to).FindClientObjectByObjectId((uint)self->GameId);
        if (obj == null) return true;
        Span<byte> name = stackalloc byte[Most + 1];
        new ReadOnlySpan<byte>(self->Name, Most).CopyTo(name);
        name[Most] = 0;
        int length = name.IndexOf((byte)0);
        fixed (byte* text = name) obj.Text0D8.Assign(text, (uint)length);
        if (Shown(obj) is { } shown) EnbShipUtils.SetNameDecal(shown, name[..(length + 1)], self->Rgb);
        return true;
    }

    /// <summary>0x11: 00735ED0. The object keeps the regions (+0xC8), then the model gets their colours.</summary>
    public static bool Colorization(EnbPacket* packet, object to)
    {
        var self = (EnbColorizationPacket*)packet;
        var client = (EnbClientBase)to;
        var obj = client.FindClientObjectByObjectId((uint)self->GameId);
        if (obj == null) return true;
        fixed (EnbHeapVector<EnbRegionMaterialDef>* kept = &obj.RegionMaterialDefs) kept->Assign((EnbHeapVector<EnbRegionMaterialDef>*)&self->Regions);
        if (Shown(obj) is not { } shown) return true;
        if (((IEnbPacketSClient)client.GetSClient()!).EnvironmentMap1338 is not { } map)
        {
            EnbPacketProcess.ReportMissing();   // retail reads through the null
            return true;
        }
        EnbShipUtils.ColorizeShip(shown, new ReadOnlySpan<EnbShipColorizationEntry>(self->Regions.First, self->Regions.Count), map);
        return true;
    }
}
