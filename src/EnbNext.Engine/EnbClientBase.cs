using System.Runtime.InteropServices;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The client (client.cpp; vtable 00B02D7C), the base of the sclient. Ported so far: the game objects, the player and the target; its connection
/// and what it sends are in EnbClientBase.Packets.cs. ClientBaseCtor 00726100 makes the rest too: +0x18 00763E00, the proximity system +8 0044BE90 and +0xC
/// 00455A90. The items it knows, +0xC94, are in EnbItemDefinition.cs.</summary>
public unsafe partial class EnbClientBase : IEnbGameObjectClient
{
    private const uint AlreadyThereText = 0x00B6E944, AddText = 0x00B94FF8, File = 0x00B94FC8;

    /// <summary>+0x1C: the game objects. A walk (client +0x24) starts at <see cref="EnbClientRegistry{T}.First"/>.</summary>
    public readonly EnbClientRegistry<EnbClientGameObject> GameObjects = new();

    /// <summary>What an object on the retail heap has where retail's has a pointer to the client: a weak handle, one for the client's
    /// life; 0 after <see cref="Destroy"/>.</summary>
    public nint Address { get; private set; }

    /// <summary>The client of an <see cref="Address"/>. A debug build says so when that client is gone: then an object or a state outlived
    /// it.</summary>
    public static EnbClientBase FromAddress(nint address)
    {
        var client = GCHandle.FromIntPtr(address).Target as EnbClientBase;
#if DEBUG
        if (client == null || client.Address != address) throw new InvalidOperationException("A state asks for a client that is gone.");
#endif
        return client!;
    }

    /// <summary>The objects that ask another one where it is, kept by <see cref="EnbPositionUpdateChecks.RefusesLink"/>; not in retail.</summary>
    internal EnbClientGameObject? FirstAsker;
    /// <summary>One of them asks an object that is not there (yet); not in retail.</summary>
    internal bool AsksMissing;

    /// <summary>+0x10BC: the time of the frame.</summary>
    public uint FrameTime;

    // The fields as the game objects and effects read them.
    uint IEnbGameObjectClient.Time10BC => FrameTime;
    float IEnbGameObjectClient.ZMin10D4 => SectorZMin;
    float IEnbGameObjectClient.ZMax10D8 => SectorZMax;
    float IEnbGameObjectClient.XMin10DC => SectorXMin;
    float IEnbGameObjectClient.YMin10E0 => SectorYMin;
    float IEnbGameObjectClient.XMax10E4 => SectorXMax;
    float IEnbGameObjectClient.YMax10E8 => SectorYMax;
    uint IEnbGameObjectClient.Id112C => PlayerObjectId;
    EnbClientGameObject? IEnbGameObjectClient.FindObject(uint id) => FindClientObjectByObjectId(id);
    void IEnbGameObjectClient.RemoveGameObjectAndNotify(uint id) => RemoveGameObject(id);

    /// <summary>vt+0x18: the sclient; none for the base.</summary>
    public virtual IEnbMainViewSClient? GetSClient() => null;

    /// <summary>vt+0x50: the live effect of the id. The effects are the sclient's.</summary>
    public virtual EnbEffectBase? FindLiveEffectById(uint id) => throw new NotSupportedException("The live effects (client +0x460) are the sclient's (EnbSClient)");

    /// <summary>00BE71D4: how many ms a packet needed to the server and back, 0 until the first answer. ProcessSetClientTimePacket 00737960 writes
    /// it, and the chat command "/latency set waggle" (007472A0). A global in retail; here each client has its own server.</summary>
    public uint RoundTripTime;

    /// <summary>+0x10D4 / +0x10D8: the sector's z range; +0x10DC / +0x10E0: the least x and y; +0x10E4 / +0x10E8: the greatest
    /// (00726100; ProcessServerParameters 00737F00 writes them).</summary>
    public float SectorZMin = -2500f, SectorZMax = 2500f, SectorXMin = -1000000f, SectorYMin = -1000000f, SectorXMax = 1000000f, SectorYMax = 1000000f;

    /// <summary>+0x112C: the player's object id (0 from 00726100). <see cref="SetPlayerObjectId"/> writes it.</summary>
    public uint PlayerObjectId;

    /// <summary>+0x1130: the object id of the player's ship, whose cargo and equipment the windows show. Only 00726A00 writes it, from packet 0x47 Client_Ship ("target"
    /// in the first notes; the target is 00744FE0, what the cockpit shows).</summary>
    public uint ShipObjectId;

    /// <summary>+0x1148: the splines.</summary>
    public EnbSplineDatabase* Splines { get; private set; }

    /// <summary>ClientBaseCtor 00726100, the part that is ported beside the fields: the spline database made and loaded from
    /// splines.wsd (00B94FB8) through the file factory (*PTR_00BC77DC); its answer is not looked at.</summary>
    public EnbClientBase()
    {
        Address = GCHandle.ToIntPtr(GCHandle.Alloc(this, GCHandleType.Weak));
        Splines = EnbSplineDatabase.New();
        Splines->LoadFile(EnbClientGameObject.Files!, "splines.wsd"u8);
        Items.Insert(NewNullItem(), uint.MaxValue);
        // 007262EB to 007262FC: srand(timeGetTime()), and the first draw goes to +0x1138 (00726300), which the start packet writes over before anybody reads it. (A test that gives the timer its time has the same row each time.)
        EnbCrtRand.Shared.State = EnbNext.RetailMath.EnbTimerOrigin.TimeGetTime();
        EnbCrtRand.Shared.Next();
    }

    /// <summary>The part of ClientBaseDtor 00726C60 at 00726ED4, after the game objects: the splines deleted.</summary>
    public void DeleteSplines()
    {
        if (Splines != null) EnbSplineDatabase.Delete(Splines);
        Splines = null;
    }

    /// <summary>The parts of ClientBaseDtor 00726C60 that are ported, in its order: the game objects, the items, the splines, the registry itself. Then nothing names the client any
    /// more and its handle goes.</summary>
    public virtual void Destroy()
    {
        DeleteGameObjects();
        DeleteItems();
        DeleteSplines();
        GameObjects.RemoveAll();
        GCHandle.FromIntPtr(Address).Free();
        Address = 0;
    }

    /// <summary>+0x1140: an object came or went since the star map last asked.</summary>
    private bool _objectsChanged;

    /// <summary>FindClientObjectByObjectId 00727070: the object of the id. None: the whole list is walked, and an object that
    /// has the id after all is reported (00B6E944, line 0xA5), but the answer is null either way.</summary>
    public EnbClientGameObject? FindClientObjectByObjectId(uint id)
    {
        if (GameObjects.Find(id) is { } found) return found.NodeObject;
        for (var node = GameObjects.First; node is not null; node = EnbClientRegistry<EnbClientGameObject>.Next(node))
            if (node.NodeObject!.ObjectId == id) EnbRetailReport.ReportAssertionFailure(AlreadyThereText, File, 0xA5);
        return null;
    }

    /// <summary>ClientGetPlayerObject 00726940 (vt+0x28): the same search for +0x112C.</summary>
    public EnbClientGameObject? GetPlayerObject() => FindClientObjectByObjectId(PlayerObjectId);

    /// <summary>ClientGetTargetObject 00726A30 (vt+0x30): the same search for +0x1130.</summary>
    public EnbClientGameObject? GetShipObject() => FindClientObjectByObjectId(ShipObjectId);

    /// <summary>ClientSetShipObjectId 00726A00 (vt+0x2C): the id before.</summary>
    public uint SetShipObjectId(uint id)
    {
        uint before = ShipObjectId;
        ShipObjectId = id;
        return before;
    }

    /// <inheritdoc/>
    public void MarkObjectsChanged() => _objectsChanged = true;

    /// <summary>StarMapContextRequiresLabelRebuild 00728430: +0x1140, cleared by the question.</summary>
    public bool TakeObjectsChanged()
    {
        bool changed = _objectsChanged;
        _objectsChanged = false;
        return changed;
    }

    /// <summary>ClientAddGameObject 007274D0: the object linked under its id. A second object of an id is linked like any other,
    /// behind the first of its bucket, so the id then finds the one nearer to the bucket's first. The search after it reports
    /// (00B94FF8, line 0xDE) when the id is not there, which cannot be.</summary>
    public void ClientAddGameObject(EnbClientGameObject obj)
    {
        _objectsChanged = true;
        GameObjects.Insert(obj, obj.ObjectId);
        if (GameObjects.Find(obj.ObjectId) is null) EnbRetailReport.ReportAssertionFailure(AddText, File, 0xDE);
    }

    /// <summary>ClientRemoveGameObject 00727600: the object of the id out of the registry; null, and nothing marked, when there is
    /// none. The caller deletes it.</summary>
    public EnbClientGameObject? ClientRemoveGameObject(uint id)
    {
        if (GameObjects.Find(id) is not { } node) return null;
        _objectsChanged = true;
        var obj = node.NodeObject;
        GameObjects.Remove(node);
        if (obj is not null) EnbPositionUpdateChecks.Forget(this, obj);
        return obj;
    }

    /// <summary>vt+0x40: ClientAddGameObject; the sclient's own (00744B90) tells the main view too.</summary>
    public virtual void AddGameObject(EnbClientGameObject obj) => ClientAddGameObject(obj);

    /// <summary>vt+0x44: ClientRemoveGameObject; the sclient's own (00744BD0) tells the main view too.</summary>
    public virtual EnbClientGameObject? RemoveGameObject(uint id) => ClientRemoveGameObject(id);

    /// <summary>The first loop of ClientBaseDtor 00726C60: until the list is empty, the first object out of the registry, its
    /// mounts dropped (vt+8 00725120, which removes and deletes what is mounted on it) and it deleted (vt+0(1)).</summary>
    public void DeleteGameObjects()
    {
        while (GameObjects.First is { } node)
        {
            GameObjects.Remove(node);
            var obj = node.NodeObject!;
            EnbPositionUpdateChecks.Forget(this, obj);
            obj.DestroyMounts();
            obj.Destroy();
        }
    }
}
