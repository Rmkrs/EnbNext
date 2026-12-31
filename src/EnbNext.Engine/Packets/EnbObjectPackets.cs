using System.Numerics;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine.Packets;

// The packets of an object's life: 0x04, 0x05, 0x07, 0x26, 0x37, 0x38, 0x47, 0x4A. The names of the fields are those of retail's
// log texts (vt+0x10). A field without a comment "never set" is read from the frame in the order of the constructor. Process. The
// scope of the profiler around each (009EA930, 009EAA50) is left out.

/// <summary>0x04 Create (constructor 0087FA70, table 00B0A140).</summary>
public unsafe struct EnbCreatePacket
{
    public EnbPacket Base;
    public int GameId;                  // +0x0C
    public float Scale;                 // +0x10
    public short BaseAsset;             // +0x14
    public sbyte Type;                  // +0x16
    public Vector3 HsvShift;            // +0x18
    public int Slot18;                  // +0x24: what vt+0x18 answers; never set

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbCreatePacket), &Process, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbCreatePacket>(Table);
        EnbPacketReader.Bytes(from, &self->GameId, 4);
        EnbPacketReader.Bytes(from, &self->Scale, 4);
        EnbPacketReader.Bytes(from, &self->BaseAsset, 2);
        EnbPacketReader.Bytes(from, &self->Type, 1);
        EnbPacketReader.Bytes(from, &self->HsvShift, 12);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 0x17;   // 0087FC30

    /// <summary>ProcessCreateObjectPacket 00733700: the game object of the type, its render object (type 8: a light), its mounts, into the client. Type 0x0A makes an influence object over the
    /// render object too, whose own id counts down, and the game object then shows nothing. Without a render object retail reports and then reads through the null; here the object goes again.
    /// <para>Not as in retail: an id never stands in the registry twice. An object of the id goes first, as 0x07 lets it go. In retail the new one is linked beside it (007274D0), hides it or
    /// stays hidden behind it, and with the 0x07 only one goes: the other comes to light, which nobody can remove, with links nobody asked about; that way two objects hung on one another and
    /// the process died. The proxy part sends that 0x07 itself with /POPT, which is on by default.</para> <para>Not as in retail: what stops a Create after the object is made takes the object
    /// with it, and what it had by then; the fault goes on to the packet loop, which reports it and does the next packet. An asset that is not there or does not load is no such case: 006F51D0
    /// gives the model "missing" for it, and the object stays, as in retail. Retail ends at a list of states that is not there (0045C22A) and at a section that names nothing to show (0073395B
    /// on, the null's count).</para></summary>
    private static bool Process(EnbPacket* packet, object to)
    {
        var self = (EnbCreatePacket*)packet;
        var client = (EnbClientBase)to;
        var assets = client.GetSClient() as IEnbBaseAssetClient;
        while (client.GameObjects.Find((uint)self->GameId) is not null) EnbRemovePacket.Remove(client, (uint)self->GameId);
        var obj = EnbClientGameObject.Create(client, (byte)self->Type, (uint)self->GameId);
        EnbRenderObjClass? shown = null, nothing = null;
        bool stands = false;
        try
        {
            shown = self->Type == 8 ? new EnbLightClass(0)
                : EnbBaseAssetRenderObjectFactory.CreateClientBaseAssetRenderObject(self->BaseAsset, assets, self->Scale, new ReadOnlySpan<float>(&self->HsvShift, 3));
            if (shown == null)
            {
                EnbRetailReport.ReportAssertionFailure(0x00B78C78, EnbPacketProcess.File, 0xE1);
                return true;
            }
            if (self->Type == 2) shown.SetLodBias(0.1f);
            obj.SetRenderObj(shown, self->BaseAsset, self->Scale);
            obj.LoadMountTable(self->BaseAsset);
            client.AddGameObject(obj);
            if (self->Type == 0x0A)
            {
                var influence = new EnbInfluenceObject(assets, --client.NextOwnId, shown, EnbBaseAssetRenderObjectFactory.Basset!,
                    EnbGameFiles.Factory, EnbRetailReport.ReportAssertionFailure);
                influence.SetTrackedObject(client.FindClientObjectByObjectId((uint)self->GameId));
                client.InfluenceObjects.Register(influence.Node);
                nothing = new EnbNullRenderObjClass("NULL");
                obj.SetRenderObj(nothing, -1, 1f);
            }
            stands = true;
            return true;
        }
        finally
        {
            nothing?.ReleaseRef();
            shown?.ReleaseRef();
            if (!stands) TakeBack(client, obj, (uint)self->GameId);
        }
    }

    /// <summary>The object of a Create that did not come to its end: as 0x07 when the client has it already.</summary>
    private static void TakeBack(EnbClientBase client, EnbClientGameObject obj, uint id)
    {
        if (client.GameObjects.Find(id) is not null)
        {
            EnbRemovePacket.Remove(client, id);
            return;
        }
        obj.DestroyMounts();
        obj.Destroy();
    }
}

/// <summary>0x05 Start (constructor 008A66A0, table 00B0BC00).</summary>
public unsafe struct EnbStartPacket
{
    public EnbPacket Base;
    public int PlayerId;                // +0x0C

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbStartPacket), &Process, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbStartPacket>(Table);
        EnbPacketReader.Bytes(from, &self->PlayerId, 4);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 4;      // 008A67F0

    /// <summary>ProcessStartPacket 00733440: the sector begins. The client asks for the time and answers with the id.</summary>
    private static bool Process(EnbPacket* packet, object to)
    {
        int id = ((EnbStartPacket*)packet)->PlayerId;
        var client = (EnbClientBase)to;
        var sclient = (IEnbPacketSClient)to;
        sclient.StartId1138 = id;
        sclient.PrepareMainViewForStart();
        sclient.ResetLoadedMap();
        client.SendRequestTime();
        EnbStartAckPacket answer;
        EnbStartAckPacket.Construct(&answer, id);
        client.SendPacket(&answer.Base);
        return true;
    }
}

/// <summary>0x07 Remove (constructor 008A1780, table 00B0B6E8).</summary>
public unsafe struct EnbRemovePacket
{
    public EnbPacket Base;
    public int GameId;                  // +0x0C
    public int Slot18;                  // +0x10: what vt+0x18 answers; never set

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbRemovePacket), &Process, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbRemovePacket>(Table);
        EnbPacketReader.Bytes(from, &self->GameId, 4);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 4;      // 008A18D0

    /// <summary>ProcessRemovePacket 007362F0: the avatar of the id goes, but not while the cockpit is shown; then the object, with
    /// what is mounted on it.</summary>
    private static bool Process(EnbPacket* packet, object to)
    {
        Remove((EnbClientBase)to, (uint)((EnbRemovePacket*)packet)->GameId);
        return true;
    }

    internal static void Remove(EnbClientBase client, uint id)
    {
        if (client.GetSClient() is IEnbPacketSClient sclient && !IEnbPacketSClient.IsInAvatarPresentationMode(sclient)) sclient.Avatars.Remove(id);
        var obj = client.FindClientObjectByObjectId(id);
        client.RemoveGameObject(id);
        if (obj == null) return;
        obj.DestroyMounts();
        obj.Destroy();
    }
}

/// <summary>0x26 Change_Base_Asset (constructor 0087E560, table 00B0A050).</summary>
public unsafe struct EnbChangeBaseAssetPacket
{
    public EnbPacket Base;
    public int GameId;                  // +0x0C
    public int BaseAsset;               // +0x10
    public float Scale;                 // +0x14
    public Vector3 HsvShift;            // +0x18
    public int Slot18;                  // +0x24: what vt+0x18 answers; never set

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbChangeBaseAssetPacket), &Process, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbChangeBaseAssetPacket>(Table);
        EnbPacketReader.Bytes(from, &self->GameId, 4);
        EnbPacketReader.Bytes(from, &self->BaseAsset, 4);
        EnbPacketReader.Bytes(from, &self->Scale, 4);
        EnbPacketReader.Bytes(from, &self->HsvShift, 12);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 0x18;   // 0087E710

    /// <summary>00737400: another render object for an object there is. When it is the player's own ship and the cockpit is shown, the cockpit takes the ship
    /// anew. Without a render object retail reads through the null; here the old one stays. A light (type 8) keeps its light too, reported once: its data are
    /// written into it in every frame (006FC9A0), in retail into whatever object stands there.</summary>
    private static bool Process(EnbPacket* packet, object to)
    {
        var self = (EnbChangeBaseAssetPacket*)packet;
        var client = (EnbClientBase)to;
        if (client.FindClientObjectByObjectId((uint)self->GameId) is not { } obj) return true;
        if (obj.ObjectType == 8)
        {
            EnbPacketProcess.ReportMissing();
            return true;
        }
        var sclient = client.GetSClient();
        var shown = EnbBaseAssetRenderObjectFactory.CreateClientBaseAssetRenderObject(self->BaseAsset, sclient as IEnbBaseAssetClient, self->Scale,
            new ReadOnlySpan<float>(&self->HsvShift, 3));
        if (shown == null)
        {
            EnbPacketProcess.ReportMissing();
            return true;
        }
        try { obj.SetRenderObj(shown, self->BaseAsset, self->Scale); }
        finally { shown.ReleaseRef(); }
        if (obj.IsActivePlayerType() && IEnbPacketSClient.IsInAvatarPresentationMode(sclient)) EnbClientGameObject.OnLocalPlayerSpaceObjectInitialized(sclient!);
        return true;
    }
}

/// <summary>0x37 Client_Avatar (constructor 00877470, table 00B09D1C).</summary>
public unsafe struct EnbClientAvatarPacket
{
    public EnbPacket Base;
    public int AvatarId;                // +0x0C
    public int Slot18;                  // +0x10: what vt+0x18 answers; never set

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbClientAvatarPacket), &Process, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbClientAvatarPacket>(Table);
        EnbPacketReader.Bytes(from, &self->AvatarId, 4);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 4;      // 008775C0

    /// <summary>ProcessClientAvatarPacket 00733590: which object is the player's; it is always shown with all its detail. Retail reads the
    /// object and its render object without a test; here nothing changes when one is not there.</summary>
    private static bool Process(EnbPacket* packet, object to)
    {
        var client = (EnbClientBase)to;
        uint id = (uint)((EnbClientAvatarPacket*)packet)->AvatarId;
        if (client.FindClientObjectByObjectId(id)?.RenderObject is not { } shown)
        {
            EnbPacketProcess.ReportMissing();
            return true;
        }
        client.SetPlayerObjectId(id);
        shown.SetLodBias(1e9f);
        return true;
    }
}

/// <summary>0x38 Spline (constructor 008A5870, table 00B0BB3C): a block as large as its first field says. Not as in retail: a length the
/// frame does not hold, or a negative one, is refused and the packet has no block, where retail takes one of that size and leaves in it what
/// the memory held.</summary>
public unsafe struct EnbSplinePacket
{
    public EnbPacket Base;
    public int BlockSize;               // +0x0C
    public byte* Block;                 // +0x10

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbSplinePacket), &Process, &BodySize, &Delete);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbSplinePacket>(Table);
        EnbPacketReader.Bytes(from, &self->BlockSize, 4);
        self->Block = null;
        self->BlockSize = EnbPacketReader.Within(from, self->BlockSize);
        if (self->BlockSize == 0) return &self->Base;
        self->Block = (byte*)EnbRetailHeap.AllocateMemory((uint)self->BlockSize);
        EnbPacketReader.Bytes(from, self->Block, self->BlockSize);
        return &self->Base;
    }

    /// <summary>008A5840 with 008A5930.</summary>
    private static void* Delete(EnbPacket* self, byte flags)
    {
        EnbRetailHeap.FreeMemory(((EnbSplinePacket*)self)->Block);
        return EnbPacketBase.Delete(self, flags);
    }

    private static int BodySize(EnbPacket* self) => ((EnbSplinePacket*)self)->BlockSize + 4;    // 008A5A30

    /// <summary>00737C10: the splines of the block, new or in place of the old ones. A refused block changes none.</summary>
    private static bool Process(EnbPacket* packet, object to)
    {
        var self = (EnbSplinePacket*)packet;
        ((EnbClientBase)to).Splines->ApplyPacket(self->Block, self->BlockSize);
        return true;
    }
}

/// <summary>0x47 Client_Ship (constructor 008A4820, table 00B0BA18).</summary>
public unsafe struct EnbClientShipPacket
{
    public EnbPacket Base;
    public int ShipId;                  // +0x0C

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbClientShipPacket), &Process, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbClientShipPacket>(Table);
        EnbPacketReader.Bytes(from, &self->ShipId, 4);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 4;      // 008A4970

    /// <summary>00733660: the client's vt+0x2C, whose answer is not looked at.</summary>
    private static bool Process(EnbPacket* packet, object to)
    {
        ((EnbClientBase)to).SetShipObjectId((uint)((EnbClientShipPacket*)packet)->ShipId);
        return true;
    }
}

/// <summary>0x4A Create Attachment (constructor 00876B30, table 00B09C74): three numbers in network order, unlike the other
/// packets of this file.</summary>
public unsafe struct EnbCreateAttachmentPacket
{
    public EnbPacket Base;
    public int Field0C;                 // +0x0C: never set
    public uint ParentId;               // +0x10
    public uint ChildId;                // +0x14
    public uint Slot;                   // +0x18
    public int Slot18;                  // +0x1C: what vt+0x18 answers; never set

    public static readonly EnbPacketVt* Table = EnbPacketBase.MakeTable(typeof(EnbCreateAttachmentPacket), &Process, &BodySize);

    public static EnbPacket* Create(EnbPacketEnvelope* from)
    {
        var self = EnbPacketBase.Create<EnbCreateAttachmentPacket>(Table);
        EnbPacketReader.Network32(from, &self->ParentId);
        EnbPacketReader.Network32(from, &self->ChildId);
        EnbPacketReader.Network32(from, &self->Slot);
        return &self->Base;
    }

    private static int BodySize(EnbPacket* self) => 0xC;    // 00876CA0

    /// <summary>00733BB0: the second object is mounted on the first one's place; both have to be there. Not as in retail: an object that is carried already
    /// moves, and a ring or a chain of more than 64 is refused (<see cref="EnbClientGameObject.MoveOnto"/>).</summary>
    private static bool Process(EnbPacket* packet, object to)
    {
        var self = (EnbCreateAttachmentPacket*)packet;
        var client = (EnbClientBase)to;
        var mount = client.FindClientObjectByObjectId(self->ParentId);
        var mounted = client.FindClientObjectByObjectId(self->ChildId);
        if (mount != null && mounted != null) mount.MoveOnto(mounted, (int)self->Slot);
        return true;
    }
}
